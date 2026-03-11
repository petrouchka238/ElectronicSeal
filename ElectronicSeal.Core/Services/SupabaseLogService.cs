using System.Net.Http.Json;
using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// 印鑑生成・捺印ログをSupabaseに送信するサービス
/// 第三者管理者が不正使用を検出できるようにする
/// </summary>
public class SupabaseLogService
{
    private static readonly HttpClient _http = new();
    private const string ProjectUrl = "https://bkjjkwogjlbwdlhvecad.supabase.co";
    private const string AnonKey = "sb_publishable_sL8xh_mVs-5uyNYAHZ0N_A_URZ6YeDm";

    static SupabaseLogService()
    {
        _http.DefaultRequestHeaders.TryAddWithoutValidation("apikey", AnonKey);
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Bearer {AnonKey}");
        _http.Timeout = TimeSpan.FromSeconds(10);
    }

    /// <summary>
    /// 印鑑PNG生成イベントをSupabaseに記録する
    /// </summary>
    public async Task LogSealGenerationAsync(
        string sealId,
        string profileName,
        string sealText,
        string userName,
        string machineName)
    {
        var payload = new
        {
            seal_id = sealId,
            profile_name = profileName,
            seal_text = sealText,
            user_name = userName,
            machine_name = machineName,
            generated_at = DateTime.UtcNow.ToString("o"),
            app_version = "1.0.0"
        };

        await PostAsync("seal_generations", payload);
    }

    /// <summary>
    /// PDF捺印イベントをSupabaseに記録する
    /// </summary>
    public async Task LogSealStampingAsync(
        string sealId,
        string profileName,
        string sealText,
        string userName,
        string machineName,
        string documentName,
        string documentHash)
    {
        var payload = new
        {
            seal_id = sealId,
            profile_name = profileName,
            seal_text = sealText,
            user_name = userName,
            machine_name = machineName,
            document_name = documentName,
            document_hash = documentHash,
            stamped_at = DateTime.UtcNow.ToString("o"),
            app_version = "1.0.0"
        };

        await PostAsync("seal_stampings", payload);
    }

    /// <summary>印鑑PNG生成ログを新しい順で取得する（管理者用）</summary>
    public async Task<List<SealGenerationLog>> GetSealGenerationsAsync(int limit = 300)
    {
        try
        {
            var url = $"{ProjectUrl}/rest/v1/seal_generations?order=generated_at.desc&limit={limit}";
            var result = await _http.GetFromJsonAsync<List<SealGenerationLog>>(url);
            return result ?? [];
        }
        catch { return []; }
    }

    /// <summary>PDF捺印ログを新しい順で取得する（管理者用）</summary>
    public async Task<List<SealStampingLog>> GetSealStampingsAsync(int limit = 300)
    {
        try
        {
            var url = $"{ProjectUrl}/rest/v1/seal_stampings?order=stamped_at.desc&limit={limit}";
            var result = await _http.GetFromJsonAsync<List<SealStampingLog>>(url);
            return result ?? [];
        }
        catch { return []; }
    }

    private static async Task PostAsync(string table, object payload)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post, $"{ProjectUrl}/rest/v1/{table}");
            request.Content = JsonContent.Create(payload);
            request.Headers.TryAddWithoutValidation("Prefer", "return=minimal");
            var response = await _http.SendAsync(request);
            // 失敗してもメイン処理は継続（ログ送信エラーは無視）
        }
        catch
        {
            // ネットワークエラー等は無視（オフライン環境でも動作継続）
        }
    }
}
