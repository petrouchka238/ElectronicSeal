using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// X.509自己署名証明書の生成・管理サービス
/// 電子署名の「作成者特定」要件を満たすための証明書を扱う
/// </summary>
public class CertificateService
{
    private readonly string _certDirectory;

    public CertificateService()
    {
        _certDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ElectronicSeal", "certificates");
        Directory.CreateDirectory(_certDirectory);
    }

    /// <summary>
    /// 印鑑プロファイル用の自己署名証明書を新規生成してPFXファイルに保存
    /// </summary>
    /// <param name="profile">印鑑プロファイル</param>
    /// <param name="pfxPassword">PFXファイルのパスワード</param>
    /// <returns>生成したPFXファイルのパス</returns>
    public string CreateSelfSignedCertificate(SealProfile profile, string pfxPassword)
    {
        // RSA-4096 キーペアを生成
        using var rsa = RSA.Create(4096);

        // 証明書の Subject Distinguished Name
        var distinguishedName = new X500DistinguishedName(
            $"CN={profile.SealText}, OU=ElectronicSeal, O={profile.Name}, C=JP");

        // 証明書リクエスト生成
        var certRequest = new CertificateRequest(
            distinguishedName,
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        // 証明書拡張を追加
        certRequest.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(false, false, 0, false));

        certRequest.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation,
                critical: true));

        certRequest.CertificateExtensions.Add(
            new X509SubjectKeyIdentifierExtension(certRequest.PublicKey, false));

        // 有効期間：10年
        var notBefore = DateTimeOffset.UtcNow.AddMinutes(-5);  // 時刻ずれ対策
        var notAfter = notBefore.AddYears(10);

        // 自己署名証明書を生成
        var certificate = certRequest.CreateSelfSigned(notBefore, notAfter);

        // PFXとしてエクスポート
        var pfxBytes = certificate.Export(X509ContentType.Pfx, pfxPassword);

        var fileName = $"{SanitizeFileName(profile.Name)}_{DateTime.Now:yyyyMMddHHmmss}.pfx";
        var pfxPath = Path.Combine(_certDirectory, fileName);
        File.WriteAllBytes(pfxPath, pfxBytes);

        return pfxPath;
    }

    /// <summary>
    /// PFXファイルから証明書を読み込む
    /// </summary>
    public X509Certificate2 LoadCertificate(string pfxPath, string password)
    {
        var pfxBytes = File.ReadAllBytes(pfxPath);
        return X509CertificateLoader.LoadPkcs12(pfxBytes, password,
            X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
    }

    /// <summary>
    /// 証明書の情報を取得
    /// </summary>
    public CertificateInfo GetCertificateInfo(X509Certificate2 cert)
    {
        return new CertificateInfo
        {
            Subject = cert.Subject,
            Thumbprint = cert.Thumbprint,
            NotBefore = cert.NotBefore,
            NotAfter = cert.NotAfter,
            SerialNumber = cert.SerialNumber,
            IssuerName = cert.Issuer,
            PublicKeyAlgorithm = cert.PublicKey.Oid.FriendlyName ?? "Unknown"
        };
    }

    /// <summary>
    /// データ（文書ハッシュ）にデジタル署名を施す
    /// </summary>
    /// <param name="dataHash">署名対象データのSHA-256ハッシュ</param>
    /// <param name="certificate">秘密鍵を含む証明書</param>
    /// <returns>RSA署名バイト列</returns>
    public byte[] SignData(byte[] dataHash, X509Certificate2 certificate)
    {
        var rsa = certificate.GetRSAPrivateKey()
            ?? throw new InvalidOperationException("証明書に秘密鍵が含まれていません。");

        return rsa.SignHash(dataHash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    /// <summary>
    /// デジタル署名を検証する
    /// </summary>
    public bool VerifySignature(byte[] dataHash, byte[] signature, X509Certificate2 certificate)
    {
        var rsa = certificate.GetRSAPublicKey()
            ?? throw new InvalidOperationException("証明書に公開鍵が含まれていません。");

        return rsa.VerifyHash(dataHash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    /// <summary>
    /// ファイル名に使えない文字を除去
    /// </summary>
    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Where(c => !invalid.Contains(c)));
    }
}

/// <summary>証明書情報の表示用DTO</summary>
public class CertificateInfo
{
    public string Subject { get; set; } = string.Empty;
    public string Thumbprint { get; set; } = string.Empty;
    public DateTime NotBefore { get; set; }
    public DateTime NotAfter { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public string IssuerName { get; set; } = string.Empty;
    public string PublicKeyAlgorithm { get; set; } = string.Empty;

    public bool IsExpired => DateTime.Now > NotAfter;
    public bool IsValid => DateTime.Now >= NotBefore && DateTime.Now <= NotAfter;
}
