using System.Text.Json.Serialization;

namespace ElectronicSeal.Core.Models;

public class AppUser
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("login_id")]
    public string LoginId { get; set; } = "";

    [JsonPropertyName("password_hash")]
    public string PasswordHash { get; set; } = "";

    [JsonPropertyName("salt")]
    public string Salt { get; set; } = "";

    [JsonPropertyName("seal_text")]
    public string SealText { get; set; } = "";

    [JsonPropertyName("display_name")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("is_admin")]
    public bool IsAdmin { get; set; }

    [JsonPropertyName("must_change_password")]
    public bool MustChangePassword { get; set; }

    public string DisplayLabel => DisplayName ?? LoginId;
}
