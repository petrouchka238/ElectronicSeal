namespace ElectronicSeal.Core.Models;

/// <summary>捺印記録（監査ログ）</summary>
public class SealRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string SealProfileId { get; set; } = string.Empty;
    public string SealProfileName { get; set; } = string.Empty;
    public string DocumentPath { get; set; } = string.Empty;
    public string DocumentHash { get; set; } = string.Empty;   // SHA-256
    public string OutputPath { get; set; } = string.Empty;
    public DateTime SealedAt { get; set; } = DateTime.UtcNow;
    public string? TimestampToken { get; set; }                // RFC3161 タイムスタンプトークン（Base64）
    public string? TimestampAuthority { get; set; }
    public DateTime? TimestampTime { get; set; }               // TSAが証明した時刻
    public string? SignatureHex { get; set; }                  // デジタル署名（16進数）
    public string? CertificateSubject { get; set; }
    public string? CertificateThumbprint { get; set; }
    public bool IsVerified { get; set; } = false;
    public string UserName { get; set; } = Environment.UserName;
    public string MachineName { get; set; } = Environment.MachineName;
}
