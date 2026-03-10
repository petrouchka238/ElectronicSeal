using System.Text.Json;
using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// 印鑑プロファイルの永続化管理サービス
/// </summary>
public class ProfileService
{
    private readonly string _profilesPath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public ProfileService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ElectronicSeal");
        Directory.CreateDirectory(dir);
        _profilesPath = Path.Combine(dir, "profiles.json");
    }

    public async Task<List<SealProfile>> LoadProfilesAsync()
    {
        if (!File.Exists(_profilesPath))
            return [];

        try
        {
            var json = await File.ReadAllTextAsync(_profilesPath);
            return JsonSerializer.Deserialize<List<SealProfile>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task SaveProfileAsync(SealProfile profile)
    {
        var profiles = await LoadProfilesAsync();
        var existing = profiles.FindIndex(p => p.Id == profile.Id);
        if (existing >= 0)
            profiles[existing] = profile;
        else
            profiles.Add(profile);

        var json = JsonSerializer.Serialize(profiles, JsonOptions);
        await File.WriteAllTextAsync(_profilesPath, json, System.Text.Encoding.UTF8);
    }

    public async Task DeleteProfileAsync(string profileId)
    {
        var profiles = await LoadProfilesAsync();
        profiles.RemoveAll(p => p.Id == profileId);
        var json = JsonSerializer.Serialize(profiles, JsonOptions);
        await File.WriteAllTextAsync(_profilesPath, json, System.Text.Encoding.UTF8);
    }
}
