namespace ElectronicSeal.Core.Models;

/// <summary>
/// PNG画像に埋め込む電子証明メタデータ
/// PNGのtEXtチャンク(キー:"ElectronicSeal")にJSON形式で保存される
/// </summary>
public class SealProofMetadata
{
    /// <summary>印面の文字（苗字等）</summary>
    public string SealText { get; set; } = string.Empty;

    /// <summary>印鑑の種別</summary>
    public string SealType { get; set; } = string.Empty;

    /// <summary>捺印日時（UTC・ISO8601）</summary>
    public string SealedAtUtc { get; set; } = string.Empty;

    /// <summary>捺印者のOSユーザー名</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>捺印したPCのホスト名</summary>
    public string MachineName { get; set; } = string.Empty;

    /// <summary>
    /// 画像本体のSHA-256ハッシュ（Base64）
    /// ※ このメタデータチャンクを除いた純粋な画像バイトのハッシュ
    /// </summary>
    public string ImageHashBase64 { get; set; } = string.Empty;

    /// <summary>署名アルゴリズム</summary>
    public string SignatureAlgorithm { get; set; } = "RSA-4096-SHA256";

    /// <summary>
    /// imageHashBase64 に対するRSA署名（Base64）
    /// 証明書の秘密鍵で署名し、公開鍵で検証可能
    /// </summary>
    public string SignatureBase64 { get; set; } = string.Empty;

    /// <summary>証明書のSubject DN</summary>
    public string CertificateSubject { get; set; } = string.Empty;

    /// <summary>証明書のSHA-1サムプリント（識別子）</summary>
    public string CertificateThumbprint { get; set; } = string.Empty;

    /// <summary>証明書の公開鍵（Base64 DER）- 検証用</summary>
    public string PublicKeyBase64 { get; set; } = string.Empty;

    /// <summary>証明書の有効期限（UTC）</summary>
    public string CertificateExpiresUtc { get; set; } = string.Empty;

    /// <summary>RFC3161タイムスタンプトークン（Base64 DER）</summary>
    public string? TimestampTokenBase64 { get; set; }

    /// <summary>タイムスタンプ認証局（TSA）URL</summary>
    public string? TimestampAuthorityUrl { get; set; }

    /// <summary>TSAが証明した時刻（UTC・ISO8601）</summary>
    public string? TimestampUtc { get; set; }

    /// <summary>アプリのバージョン</summary>
    public string AppVersion { get; set; } = "1.0.0";

    // 検証用ヘルパー
    public DateTime? GetSealedAt() =>
        DateTime.TryParse(SealedAtUtc, out var dt) ? dt.ToUniversalTime() : null;

    public DateTime? GetTimestampTime() =>
        TimestampUtc != null && DateTime.TryParse(TimestampUtc, out var dt)
            ? dt.ToUniversalTime() : null;
}

/// <summary>証明検証の結果</summary>
public class SealVerificationResult
{
    public bool IsSignatureValid { get; set; }
    public bool IsTimestampValid { get; set; }
    public bool IsImageIntact { get; set; }
    public SealProofMetadata? Metadata { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = [];

    public bool IsFullyValid => IsSignatureValid && IsImageIntact;
}
