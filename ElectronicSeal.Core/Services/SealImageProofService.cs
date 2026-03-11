using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using ElectronicSeal.Core.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Png.Chunks;
using SixLabors.ImageSharp.PixelFormats;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// 印鑑画像（PNG）に電子証明を埋め込むサービス
///
/// 【ハッシュ一致の保証】
/// SkiaSharpとImageSharpでは内部のPNGエンコード形式が異なる。
/// そのため rawSealPng をそのままハッシュしても、
/// ImageSharpが保存したPNGからは同じハッシュが得られない。
///
/// 解決策：署名前に rawSealPng を一度 NormalizePng() で ImageSharp経由の
/// 標準形式に変換し、その後ハッシュ→署名→メタデータ埋め込みを行う。
/// 検証時も同じ StripAndNormalize() を通すため、ハッシュが一致する。
///
/// 処理フロー（生成）:
///   rawSkiaPng
///     → NormalizePng()（ImageSharpで再エンコード・ESチャンクなし）→ normalizedPng
///     → SHA256(normalizedPng) = imageHash
///     → RSA.Sign(imageHash) = signature
///     → RFC3161 timestamp for imageHash
///     → EmbedMetadataInPng(normalizedPng, ...) → signedPng
///
/// 処理フロー（検証）:
///   signedPng
///     → StripAndNormalize()（ESチャンク除去・ImageSharp再エンコード）→ strippedPng
///     → SHA256(strippedPng) == storedImageHash  → 改ざんチェック
///     → RSA.Verify(strippedHash, signature)     → 署名チェック
/// </summary>
public class SealImageProofService
{
    private readonly CertificateService _certService;
    private readonly TimestampService _timestampService;
    private readonly AuditLogService _auditService;

    private const string MetadataKeyword = "ElectronicSeal";
    private const string MetadataKeywordHuman = "ElectronicSeal-Summary";

    // 生成・検証で同じエンコード設定を使うことが重要
    private static readonly PngEncoder CanonicalEncoder = new()
    {
        CompressionLevel = PngCompressionLevel.DefaultCompression,
        TransparentColorMode = PngTransparentColorMode.Preserve
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public SealImageProofService(
        CertificateService certService,
        TimestampService timestampService,
        AuditLogService auditService)
    {
        _certService = certService;
        _timestampService = timestampService;
        _auditService = auditService;
    }

    /// <summary>
    /// 印鑑PNG画像に電子証明（署名・タイムスタンプ）を埋め込んで返す
    /// </summary>
    public async Task<(byte[] SignedPng, SealRecord Record)> EmbedProofAsync(
        byte[] rawSealPng,
        SealProfile profile,
        string pfxPassword,
        bool useTimestamp = true)
    {
        // ── Step 1: 正規化 ─────────────────────────────────────────────
        // SkiaSharp の PNG を ImageSharp の標準形式に変換する。
        // StripAndNormalize() と同じエンコーダ設定で保存するため、
        // 検証時の strippedPng と同じバイト列になることが保証される。
        var normalizedPng = StripAndNormalize(rawSealPng);

        // ── Step 2: ハッシュ・署名 ───────────────────────────────────────
        var imageHash = SHA256.HashData(normalizedPng);
        var imageHashB64 = Convert.ToBase64String(imageHash);

        var cert = _certService.LoadCertificate(profile.CertificatePath, pfxPassword);
        var certInfo = _certService.GetCertificateInfo(cert);
        var signature = _certService.SignData(imageHash, cert);
        var publicKeyB64 = Convert.ToBase64String(
            cert.GetRSAPublicKey()!.ExportSubjectPublicKeyInfo());

        // ── Step 3: RFC3161 タイムスタンプ ──────────────────────────────
        TimestampResult? tsResult = null;
        if (useTimestamp)
            tsResult = await _timestampService.GetTimestampForHashAsync(imageHash);

        // ── Step 4: メタデータ構築 ───────────────────────────────────────
        var now = DateTime.UtcNow;
        var metadata = new SealProofMetadata
        {
            SealText = profile.SealText,
            SealType = profile.SealType.ToString(),
            SealedAtUtc = now.ToString("o"),
            UserName = Environment.UserName,
            MachineName = Environment.MachineName,
            ImageHashBase64 = imageHashB64,
            SignatureAlgorithm = "RSA-4096-SHA256",
            SignatureBase64 = Convert.ToBase64String(signature),
            CertificateSubject = certInfo.Subject,
            CertificateThumbprint = certInfo.Thumbprint,
            PublicKeyBase64 = publicKeyB64,
            CertificateExpiresUtc = certInfo.NotAfter.ToUniversalTime().ToString("o"),
            TimestampTokenBase64 = tsResult?.TokenBase64,
            TimestampAuthorityUrl = tsResult?.TsaUrl,
            TimestampUtc = tsResult?.Timestamp?.ToString("o"),
            AppVersion = "1.0.0"
        };

        // ── Step 5: 正規化済みPNGにメタデータを埋め込む ──────────────────
        // normalizedPng（ESチャンクなし）をベースにするため、
        // StripAndNormalize(signedPng) = normalizedPng になる
        var metadataJson = JsonSerializer.Serialize(metadata, JsonOptions);
        var signedPng = EmbedMetadataInPng(normalizedPng, metadataJson, metadata, now);

        // ── Step 6: 監査ログ ────────────────────────────────────────────
        var record = new SealRecord
        {
            SealProfileId = profile.Id,
            SealProfileName = profile.Name,
            DocumentPath = "(画像)",
            DocumentHash = imageHashB64,
            OutputPath = "(PNG埋め込み)",
            SealedAt = now,
            SignatureHex = Convert.ToHexString(signature),
            CertificateSubject = certInfo.Subject,
            CertificateThumbprint = certInfo.Thumbprint,
            TimestampToken = tsResult?.TokenBase64,
            TimestampAuthority = tsResult?.TsaUrl,
            TimestampTime = tsResult?.Timestamp,
            IsVerified = true
        };
        await _auditService.AddRecordAsync(record);

        return (signedPng, record);
    }

    /// <summary>
    /// PNG画像の電子証明を検証する
    /// </summary>
    public SealVerificationResult Verify(byte[] signedPng)
    {
        var result = new SealVerificationResult();
        try
        {
            // メタデータを読み出す
            using var stream = new MemoryStream(signedPng);
            using var image = Image.Load<Rgba32>(stream);
            var pngMeta = image.Metadata.GetFormatMetadata(PngFormat.Instance);

            var chunk = pngMeta.TextData.FirstOrDefault(t => t.Keyword == MetadataKeyword);
            if (chunk.Keyword != MetadataKeyword || string.IsNullOrEmpty(chunk.Value))
            {
                result.Summary = "この画像には電子印鑑の証明情報が含まれていません。";
                return result;
            }

            var metadata = JsonSerializer.Deserialize<SealProofMetadata>(chunk.Value);
            if (metadata == null)
            {
                result.Summary = "証明情報の読み取りに失敗しました（JSON解析エラー）。";
                return result;
            }
            result.Metadata = metadata;

            // ── ① 画像整合性チェック ────────────────────────────────────
            // signedPng から ESチャンクを除去・正規化 → strippedPng
            // 生成時の normalizedPng と同じ処理パスなのでハッシュが一致するはず
            var strippedPng = StripAndNormalize(signedPng);
            var computedHash = SHA256.HashData(strippedPng);
            var storedHash = Convert.FromBase64String(metadata.ImageHashBase64);

            result.IsImageIntact = computedHash.SequenceEqual(storedHash);

            // ── ② RSA署名の検証 ─────────────────────────────────────────
            if (!string.IsNullOrEmpty(metadata.PublicKeyBase64) &&
                !string.IsNullOrEmpty(metadata.SignatureBase64))
            {
                try
                {
                    using var rsa = RSA.Create();
                    rsa.ImportSubjectPublicKeyInfo(
                        Convert.FromBase64String(metadata.PublicKeyBase64), out _);
                    result.IsSignatureValid = rsa.VerifyHash(
                        computedHash,
                        Convert.FromBase64String(metadata.SignatureBase64),
                        HashAlgorithmName.SHA256,
                        RSASignaturePadding.Pkcs1);
                }
                catch { result.IsSignatureValid = false; }
            }

            // ── ③ RFC3161 タイムスタンプの検証 ──────────────────────────
            if (!string.IsNullOrEmpty(metadata.TimestampTokenBase64))
            {
                try
                {
                    var tokenBytes = Convert.FromBase64String(metadata.TimestampTokenBase64);
                    result.IsTimestampValid =
                        new TimestampService().VerifyTimestamp(tokenBytes, computedHash);
                }
                catch
                {
                    result.IsTimestampValid = false;
                    result.Warnings.Add("タイムスタンプの検証に失敗しました。");
                }
            }
            else
            {
                result.Warnings.Add("タイムスタンプなし（オフライン捺印）");
            }

            // サマリー文字列を生成
            var sb = new StringBuilder();
            sb.AppendLine(result.IsImageIntact  ? "✔ 画像整合性: 改ざんなし" : "✘ 画像整合性: 改ざんを検出！");
            sb.AppendLine(result.IsSignatureValid ? "✔ 電子署名: 有効" : "✘ 電子署名: 無効");
            if (!string.IsNullOrEmpty(metadata.TimestampTokenBase64))
                sb.AppendLine(result.IsTimestampValid ? "✔ タイムスタンプ: 有効" : "✘ タイムスタンプ: 無効");
            else
                sb.AppendLine("  タイムスタンプ: なし（オフライン捺印）");

            if (metadata.TimestampUtc != null && DateTime.TryParse(metadata.TimestampUtc, out var ts))
                sb.AppendLine($"  TSA認証時刻: {ts.ToLocalTime():yyyy/MM/dd HH:mm:ss}");

            result.Summary = sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            result.Summary = $"検証エラー: {ex.Message}";
        }
        return result;
    }

    /// <summary>
    /// PNGを ImageSharp の正規形式に変換する（ElectronicSealチャンクも除去）
    /// 生成時・検証時で同じ関数を使うことでハッシュ一致を保証する
    /// </summary>
    private static byte[] StripAndNormalize(byte[] pngBytes)
    {
        using var input = new MemoryStream(pngBytes);
        using var image = Image.Load<Rgba32>(input);

        // ElectronicSeal* チャンクをすべて除去
        var pngMeta = image.Metadata.GetFormatMetadata(PngFormat.Instance);
        var toRemove = pngMeta.TextData
            .Where(t => t.Keyword.StartsWith("ElectronicSeal"))
            .ToList();
        foreach (var c in toRemove) pngMeta.TextData.Remove(c);

        using var output = new MemoryStream();
        image.SaveAsPng(output, CanonicalEncoder);  // 常に同じエンコーダ設定
        return output.ToArray();
    }

    /// <summary>
    /// 正規化済みPNGにメタデータチャンクを追加して保存する
    /// </summary>
    private static byte[] EmbedMetadataInPng(
        byte[] normalizedPng,    // StripAndNormalize済みのバイト列を渡すこと
        string metadataJson,
        SealProofMetadata metadata,
        DateTime sealTime)
    {
        using var input = new MemoryStream(normalizedPng);
        using var image = Image.Load<Rgba32>(input);
        var pngMeta = image.Metadata.GetFormatMetadata(PngFormat.Instance);

        // 機械可読JSON（検証用）
        pngMeta.TextData.Add(new PngTextData(MetadataKeyword, metadataJson,
            string.Empty, "電子印鑑証明"));

        // 人間が読めるサマリー
        pngMeta.TextData.Add(new PngTextData(MetadataKeywordHuman,
            BuildHumanSummary(metadata, sealTime), string.Empty, "電子印鑑サマリー"));

        using var output = new MemoryStream();
        image.SaveAsPng(output, CanonicalEncoder);  // 同じエンコーダ設定
        return output.ToArray();
    }

    private static string BuildHumanSummary(SealProofMetadata m, DateTime sealTime)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== 電子印鑑 証明情報 ===");
        sb.AppendLine($"印面文字 : {m.SealText}");
        sb.AppendLine($"捺印日時 : {sealTime.ToLocalTime():yyyy/MM/dd HH:mm:ss}");
        sb.AppendLine($"捺印者   : {m.UserName}@{m.MachineName}");
        sb.AppendLine($"証明書   : {m.CertificateSubject}");
        if (m.TimestampUtc != null && DateTime.TryParse(m.TimestampUtc, out var ts))
            sb.AppendLine($"TSA時刻  : {ts.ToLocalTime():yyyy/MM/dd HH:mm:ss} ({m.TimestampAuthorityUrl})");
        else
            sb.AppendLine("TSA時刻  : なし（オフライン捺印）");
        sb.AppendLine("=========================");
        return sb.ToString();
    }

    /// <summary>証明が埋め込まれたPNGをファイルに保存する</summary>
    public async Task<string> SaveSignedSealAsync(
        byte[] signedPng, string outputDirectory, SealProfile profile,
        string? sealTextOverride = null)
    {
        Directory.CreateDirectory(outputDirectory);
        var ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var text = Sanitize(sealTextOverride ?? profile.SealText);
        var name = string.IsNullOrEmpty(text)
            ? $"seal_{ts}.png"
            : $"seal_{text}_{ts}.png";
        var path = Path.Combine(outputDirectory, name);
        await File.WriteAllBytesAsync(path, signedPng);
        return path;
    }

    private static string Sanitize(string s) =>
        string.Concat(s.Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
}
