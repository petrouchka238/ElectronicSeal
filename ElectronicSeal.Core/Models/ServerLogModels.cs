using System.Text.Json.Serialization;

namespace ElectronicSeal.Core.Models;

/// <summary>Supabase seal_generations テーブルの1行</summary>
public class SealGenerationLog
{
    [JsonPropertyName("seal_id")]      public string SealId { get; set; } = "";
    [JsonPropertyName("profile_name")] public string ProfileName { get; set; } = "";
    [JsonPropertyName("seal_text")]    public string SealText { get; set; } = "";
    [JsonPropertyName("user_name")]    public string UserName { get; set; } = "";
    [JsonPropertyName("machine_name")] public string MachineName { get; set; } = "";
    [JsonPropertyName("generated_at")] public string GeneratedAt { get; set; } = "";
    [JsonPropertyName("app_version")]  public string AppVersion { get; set; } = "";

    public string GeneratedAtLocal => DateTime.TryParse(GeneratedAt, null,
        System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
        ? dt.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss") : GeneratedAt;
}

/// <summary>Supabase seal_stampings テーブルの1行</summary>
public class SealStampingLog
{
    [JsonPropertyName("seal_id")]       public string SealId { get; set; } = "";
    [JsonPropertyName("profile_name")]  public string ProfileName { get; set; } = "";
    [JsonPropertyName("seal_text")]     public string SealText { get; set; } = "";
    [JsonPropertyName("user_name")]     public string UserName { get; set; } = "";
    [JsonPropertyName("machine_name")]  public string MachineName { get; set; } = "";
    [JsonPropertyName("document_name")] public string DocumentName { get; set; } = "";
    [JsonPropertyName("document_hash")] public string DocumentHash { get; set; } = "";
    [JsonPropertyName("stamped_at")]    public string StampedAt { get; set; } = "";
    [JsonPropertyName("app_version")]   public string AppVersion { get; set; } = "";

    public string StampedAtLocal => DateTime.TryParse(StampedAt, null,
        System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
        ? dt.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss") : StampedAt;

    public string ShortHash => DocumentHash.Length >= 16 ? DocumentHash[..16] + "..." : DocumentHash;
}
