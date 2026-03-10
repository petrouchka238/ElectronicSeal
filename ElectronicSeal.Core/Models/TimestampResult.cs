namespace ElectronicSeal.Core.Models;

/// <summary>RFC3161タイムスタンプ取得結果</summary>
public class TimestampResult
{
    public bool Success { get; set; }
    public DateTime? Timestamp { get; set; }         // TSAが証明した時刻（UTC）
    public byte[]? TokenBytes { get; set; }          // DERエンコードされたトークン
    public string? TokenBase64 => TokenBytes != null ? Convert.ToBase64String(TokenBytes) : null;
    public string? TsaUrl { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SerialNumber { get; set; }        // タイムスタンプシリアル番号
}
