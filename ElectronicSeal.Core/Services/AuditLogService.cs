using System.Text.Json;
using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// 捺印操作の監査ログを管理するサービス
/// JSON形式でローカルに保存する
/// </summary>
public class AuditLogService
{
    private readonly string _logDirectory;
    private readonly string _logFilePath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public AuditLogService()
    {
        _logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ElectronicSeal", "audit");
        Directory.CreateDirectory(_logDirectory);
        _logFilePath = Path.Combine(_logDirectory, "seal_audit_log.json");
    }

    /// <summary>
    /// 捺印記録を追加する
    /// </summary>
    public async Task AddRecordAsync(SealRecord record)
    {
        var records = await LoadAllRecordsAsync();
        records.Add(record);
        await SaveAllRecordsAsync(records);
    }

    /// <summary>
    /// すべての捺印記録を取得する
    /// </summary>
    public async Task<List<SealRecord>> LoadAllRecordsAsync()
    {
        if (!File.Exists(_logFilePath))
            return [];

        try
        {
            var json = await File.ReadAllTextAsync(_logFilePath);
            return JsonSerializer.Deserialize<List<SealRecord>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// 特定のプロファイルIDの記録を取得
    /// </summary>
    public async Task<List<SealRecord>> GetRecordsByProfileAsync(string profileId)
    {
        var all = await LoadAllRecordsAsync();
        return all.Where(r => r.SealProfileId == profileId)
                  .OrderByDescending(r => r.SealedAt)
                  .ToList();
    }

    /// <summary>
    /// 記録を日付でフィルタして取得
    /// </summary>
    public async Task<List<SealRecord>> GetRecordsByDateRangeAsync(DateTime from, DateTime to)
    {
        var all = await LoadAllRecordsAsync();
        return all.Where(r => r.SealedAt >= from && r.SealedAt <= to)
                  .OrderByDescending(r => r.SealedAt)
                  .ToList();
    }

    private async Task SaveAllRecordsAsync(List<SealRecord> records)
    {
        var json = JsonSerializer.Serialize(records, JsonOptions);
        await File.WriteAllTextAsync(_logFilePath, json, System.Text.Encoding.UTF8);
    }
}
