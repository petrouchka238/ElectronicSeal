using System.Net.Http.Json;
using System.Security.Cryptography;
using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Core.Services;

public class UserAuthService
{
    private static readonly HttpClient _http = new();
    private const string ProjectUrl = "https://bkjjkwogjlbwdlhvecad.supabase.co";
    private const string AnonKey = "sb_publishable_sL8xh_mVs-5uyNYAHZ0N_A_URZ6YeDm";

    static UserAuthService()
    {
        _http.DefaultRequestHeaders.TryAddWithoutValidation("apikey", AnonKey);
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Bearer {AnonKey}");
        _http.Timeout = TimeSpan.FromSeconds(15);
    }

    public async Task<(AppUser? user, string error)> LoginAsync(string loginId, string password)
    {
        try
        {
            var response = await _http.GetAsync(
                $"{ProjectUrl}/rest/v1/app_users?login_id=eq.{Uri.EscapeDataString(loginId)}&select=*");
            if (!response.IsSuccessStatusCode)
                return (null, "サーバー接続エラー");

            var users = await response.Content.ReadFromJsonAsync<List<AppUser>>();
            var user = users?.FirstOrDefault();
            if (user == null)
                return (null, "ログインIDまたはパスワードが違います");

            if (!VerifyPassword(password, user.PasswordHash, user.Salt))
                return (null, "ログインIDまたはパスワードが違います");

            return (user, "");
        }
        catch (Exception ex)
        {
            return (null, $"接続エラー: {ex.Message}");
        }
    }

    public async Task<(bool success, string error)> ChangePasswordAsync(string userId, string newPassword)
    {
        try
        {
            var (hash, salt) = HashPassword(newPassword);
            var payload = new { password_hash = hash, salt, must_change_password = false };

            using var request = new HttpRequestMessage(
                HttpMethod.Patch,
                $"{ProjectUrl}/rest/v1/app_users?id=eq.{Uri.EscapeDataString(userId)}");
            request.Content = System.Net.Http.Json.JsonContent.Create(payload);
            request.Headers.TryAddWithoutValidation("Prefer", "return=minimal");

            var response = await _http.SendAsync(request);
            return response.IsSuccessStatusCode ? (true, "") : (false, "更新に失敗しました");
        }
        catch (Exception ex)
        {
            return (false, $"エラー: {ex.Message}");
        }
    }

    public async Task<List<AppUser>> GetAllUsersAsync()
    {
        try
        {
            var response = await _http.GetAsync($"{ProjectUrl}/rest/v1/app_users?select=*&order=created_at.asc");
            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<List<AppUser>>() ?? [];
        }
        catch { return []; }
    }

    public async Task<(bool success, string error)> CreateUserAsync(
        string loginId, string initialPassword, string sealText, string displayName, bool isAdmin)
    {
        try
        {
            var (hash, salt) = HashPassword(initialPassword);
            var payload = new
            {
                login_id = loginId,
                password_hash = hash,
                salt,
                seal_text = sealText,
                display_name = displayName,
                is_admin = isAdmin,
                must_change_password = true
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{ProjectUrl}/rest/v1/app_users");
            request.Content = System.Net.Http.Json.JsonContent.Create(payload);
            request.Headers.TryAddWithoutValidation("Prefer", "return=minimal");

            var response = await _http.SendAsync(request);
            if (response.IsSuccessStatusCode) return (true, "");

            var body = await response.Content.ReadAsStringAsync();
            return (false, body.Contains("unique") ? "そのログインIDは既に使われています" : "作成に失敗しました");
        }
        catch (Exception ex)
        {
            return (false, $"エラー: {ex.Message}");
        }
    }

    public async Task<bool> DeleteUserAsync(string userId)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"{ProjectUrl}/rest/v1/app_users?id=eq.{Uri.EscapeDataString(userId)}");
            var response = await _http.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> IsFirstRunAsync()
    {
        try
        {
            var response = await _http.GetAsync($"{ProjectUrl}/rest/v1/app_users?select=id&limit=1");
            if (!response.IsSuccessStatusCode) return false;
            var users = await response.Content.ReadFromJsonAsync<List<AppUser>>();
            return users?.Count == 0;
        }
        catch { return false; }
    }

    public static (string hash, string salt) HashPassword(string password)
    {
        var saltBytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(saltBytes);
        var salt = Convert.ToBase64String(saltBytes);
        return (ComputeHash(password, salt), salt);
    }

    public static bool VerifyPassword(string password, string storedHash, string salt)
    {
        var computed = ComputeHash(password, salt);
        return CryptographicOperations.FixedTimeEquals(
            Convert.FromBase64String(computed),
            Convert.FromBase64String(storedHash));
    }

    private static string ComputeHash(string password, string salt)
    {
        var saltBytes = Convert.FromBase64String(salt);
        using var kdf = new Rfc2898DeriveBytes(password, saltBytes, 100000, HashAlgorithmName.SHA256);
        return Convert.ToBase64String(kdf.GetBytes(32));
    }
}
