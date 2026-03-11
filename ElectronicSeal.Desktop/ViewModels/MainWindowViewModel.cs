using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ElectronicSeal.Core.Models;
using ElectronicSeal.Core.Services;

namespace ElectronicSeal.Desktop.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly ProfileService _profileService = new();
    private readonly CertificateService _certService = new();
    private readonly SealImageService _imageService = new();
    private readonly AuditLogService _auditService = new();
    private readonly TimestampService _timestampService = new();
    private readonly SupabaseLogService _supabaseLog = new();
    private readonly UserAuthService _userAuthService = new();

    // ──── ログインユーザー ────
    public string CurrentUserName => AppSession.CurrentUser?.DisplayLabel ?? "";
    public string CurrentUserSealText => AppSession.CurrentUser?.SealText ?? "";
    public bool IsAdmin => AppSession.CurrentUser?.IsAdmin ?? false;

    // ──── 管理者: ユーザー管理 ────
    [ObservableProperty] private ObservableCollection<AppUser> _allUsers = [];
    [ObservableProperty] private AppUser? _selectedAdminUser;

    // ──── 管理者: サーバーログ ────
    [ObservableProperty] private ObservableCollection<SealGenerationLog> _serverGenerationLogs = [];
    [ObservableProperty] private ObservableCollection<SealStampingLog> _serverStampingLogs = [];
    [ObservableProperty] private bool _isLoadingServerLogs = false;
    [ObservableProperty] private string _serverLogStatus = "「更新」ボタンを押してログを取得してください。";

    // ──── プロファイル管理 ────
    [ObservableProperty] private ObservableCollection<SealProfile> _profiles = [];
    [ObservableProperty] private SealProfile? _selectedProfile;

    // ──── 捺印設定 ────
    [ObservableProperty] private string _pfxPassword = string.Empty;
    [ObservableProperty] private bool _useTimestamp = true;
    [ObservableProperty] private string _outputDirectory = string.Empty;

    // ──── PDF捺印（旧機能）────
    [ObservableProperty] private string _inputPdfPath = string.Empty;
    [ObservableProperty] private string _outputPdfPath = string.Empty;

    // ──── UI状態 ────
    [ObservableProperty] private bool _isBusy = false;
    [ObservableProperty] private string _statusMessage = "印鑑プロファイルを選択するか、新規作成してください。";
    [ObservableProperty] private int _selectedTabIndex = 0;

    // ──── 印鑑プレビュー ────
    [ObservableProperty] private Bitmap? _sealPreviewBitmap;

    // ──── 捺印結果 ────
    [ObservableProperty] private string _lastGeneratedPath = string.Empty;
    [ObservableProperty] private ObservableCollection<SealRecord> _recentRecords = [];

    // ──── 検証結果 ────
    [ObservableProperty] private string _verifyFilePath = string.Empty;
    [ObservableProperty] private string _verifyResult = string.Empty;
    [ObservableProperty] private bool _verifySuccess = false;

    public MainWindowViewModel()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        OutputDirectory = Path.Combine(appData, "ElectronicSeal", "seals");
        _ = LoadProfilesAsync();
        if (IsAdmin) _ = LoadAllUsersAsync();
    }

    private async Task LoadProfilesAsync()
    {
        var list = await _profileService.LoadProfilesAsync();
        Profiles = new ObservableCollection<SealProfile>(list);
        var records = await _auditService.LoadAllRecordsAsync();
        RecentRecords = new ObservableCollection<SealRecord>(
            records.OrderByDescending(r => r.SealedAt).Take(30));
        if (Profiles.Count > 0)
            SelectedProfile = Profiles[0];
    }

    partial void OnSelectedProfileChanged(SealProfile? value)
    {
        if (value != null) RefreshPreview(value);
    }

    public void RefreshPreview(SealProfile? profile = null)
    {
        var p = profile ?? SelectedProfile;
        if (string.IsNullOrWhiteSpace(CurrentUserSealText)) return;
        try
        {
            var pngBytes = _imageService.GeneratePersonalSeal(
                CurrentUserSealText, sizePixels: 200, showDate: p?.ShowDate ?? false, sealDate: DateTime.Today);
            using var ms = new MemoryStream(pngBytes);
            SealPreviewBitmap = new Bitmap(ms);
        }
        catch { /* プレビュー失敗は無視 */ }
    }

    // ════════════════════════════════════
    // 印鑑画像生成（メイン機能）
    // ════════════════════════════════════

    /// <summary>
    /// 電子証明付き印鑑PNGを生成する（Word/Excel等への貼り付け用）
    /// </summary>
    [RelayCommand]
    private async Task GenerateSealImageAsync()
    {
        if (!ValidateProfileAndPassword()) return;

        IsBusy = true;
        StatusMessage = "電子証明付き印鑑画像を生成中...";
        try
        {
            // 透かし・管理ログ用のユニークID生成
            var sealId = Guid.NewGuid().ToString();

            // Step1: 印鑑PNG（透かしID入り）を生成
            var rawPng = _imageService.GeneratePersonalSeal(
                CurrentUserSealText,
                sizePixels: 300,
                showDate: SelectedProfile!.ShowDate,
                sealDate: DateTime.Today,
                sealId: sealId);

            // Step2: 電子証明（署名・タイムスタンプ）を埋め込む
            var proofService = new SealImageProofService(
                _certService, _timestampService, _auditService);

            var (signedPng, record) = await proofService.EmbedProofAsync(
                rawPng, SelectedProfile!, PfxPassword, UseTimestamp);

            // Step3: ファイル保存
            var outputPath = await proofService.SaveSignedSealAsync(
                signedPng, OutputDirectory, SelectedProfile!, CurrentUserSealText);
            record.OutputPath = outputPath;

            LastGeneratedPath = outputPath;
            RecentRecords.Insert(0, record);
            if (RecentRecords.Count > 30) RecentRecords.RemoveAt(30);

            // Step4: プレビュー更新（証明入りPNG）
            using var ms = new MemoryStream(signedPng);
            SealPreviewBitmap = new Bitmap(ms);

            // Step5: Supabaseに生成ログを送信（バックグラウンド・エラー無視）
            _ = _supabaseLog.LogSealGenerationAsync(
                sealId,
                SelectedProfile!.Name,
                CurrentUserSealText,
                Environment.UserName,
                Environment.MachineName);

            var tsInfo = record.TimestampTime.HasValue
                ? $"\nタイムスタンプ: {record.TimestampTime.Value.ToLocalTime():yyyy/MM/dd HH:mm:ss} ({record.TimestampAuthority})"
                : "\n（オフライン：タイムスタンプなし）";

            StatusMessage = $"生成完了！\n保存先: {outputPath}{tsInfo}\n管理ID: {sealId[..8]}\n\nこのPNGをWordやExcelにコピー&ペーストまたは挿入してください。";

            // 保存フォルダを自動で開く
            OpenFolder(OutputDirectory);
        }
        catch (Exception ex)
        {
            StatusMessage = $"エラー: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    /// <summary>フォルダをOSのファイルマネージャーで開く（Windows: Explorer / Mac: Finder）</summary>
    public static void OpenFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath)) return;
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Process.Start("explorer.exe", folderPath);
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                Process.Start("open", folderPath);
            else
                Process.Start(new ProcessStartInfo { FileName = folderPath, UseShellExecute = true });
        }
        catch { /* フォルダを開けない場合は無視 */ }
    }

    /// <summary>
    /// 生成済みの印鑑画像の電子証明を検証する
    /// </summary>
    [RelayCommand]
    private void VerifySealImage()
    {
        if (string.IsNullOrWhiteSpace(VerifyFilePath) || !File.Exists(VerifyFilePath))
        {
            VerifyResult = "検証するPNGファイルを指定してください。";
            VerifySuccess = false;
            return;
        }

        try
        {
            var proofService = new SealImageProofService(
                _certService, _timestampService, _auditService);
            var pngBytes = File.ReadAllBytes(VerifyFilePath);
            var result = proofService.Verify(pngBytes);

            VerifySuccess = result.IsFullyValid;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine(result.Summary);
            if (result.Metadata != null)
            {
                sb.AppendLine($"\n【証明情報詳細】");
                sb.AppendLine($"印面文字: {result.Metadata.SealText}");
                sb.AppendLine($"捺印日時: {result.Metadata.GetSealedAt()?.ToLocalTime():yyyy/MM/dd HH:mm:ss}");
                sb.AppendLine($"捺印者: {result.Metadata.UserName}@{result.Metadata.MachineName}");
                sb.AppendLine($"証明書: {result.Metadata.CertificateSubject}");
                sb.AppendLine($"証明書期限: {result.Metadata.CertificateExpiresUtc}");
                if (result.Metadata.TimestampUtc != null)
                    sb.AppendLine($"TSA時刻: {result.Metadata.GetTimestampTime()?.ToLocalTime():yyyy/MM/dd HH:mm:ss}");
            }
            foreach (var w in result.Warnings)
                sb.AppendLine($"⚠ {w}");
            VerifyResult = sb.ToString();
        }
        catch (Exception ex)
        {
            VerifyResult = $"検証エラー: {ex.Message}";
            VerifySuccess = false;
        }
    }

    // ════════════════════════════════════
    // PDF捺印（従来機能）
    // ════════════════════════════════════

    [RelayCommand]
    private async Task SealPdfAsync()
    {
        if (!ValidateProfileAndPassword()) return;
        if (string.IsNullOrWhiteSpace(InputPdfPath) || !File.Exists(InputPdfPath))
        { StatusMessage = "入力PDFファイルを指定してください。"; return; }

        if (string.IsNullOrWhiteSpace(OutputPdfPath))
        {
            var dir = Path.GetDirectoryName(InputPdfPath) ?? "";
            var name = Path.GetFileNameWithoutExtension(InputPdfPath);
            OutputPdfPath = Path.Combine(dir, $"{name}_sealed.pdf");
        }

        IsBusy = true;
        StatusMessage = "PDF捺印処理中...";
        try
        {
            var sealId = Guid.NewGuid().ToString();
            var pdfService = new PdfSealService(
                _imageService, _certService, _timestampService, _auditService);
            var record = await pdfService.SealPdfAsync(
                InputPdfPath, OutputPdfPath, SelectedProfile!, PfxPassword,
                useTimestamp: UseTimestamp, sealId: sealId);

            // Supabaseに捺印ログを送信（バックグラウンド・エラー無視）
            _ = _supabaseLog.LogSealStampingAsync(
                sealId,
                SelectedProfile!.Name,
                CurrentUserSealText,
                Environment.UserName,
                Environment.MachineName,
                Path.GetFileName(InputPdfPath),
                record.DocumentHash ?? "");

            StatusMessage = $"PDF捺印完了！\n出力: {record.OutputPath}\n管理ID: {sealId[..8]}";
            RecentRecords.Insert(0, record);
            if (RecentRecords.Count > 30) RecentRecords.RemoveAt(30);
        }
        catch (Exception ex)
        {
            StatusMessage = $"エラー: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    // ════════════════════════════════════
    // プロファイル管理
    // ════════════════════════════════════

    [RelayCommand]
    private void NewProfile()
    {
        var profile = new SealProfile { Name = "新しい印鑑", SealText = "氏", SealType = SealType.Personal };
        Profiles.Add(profile);
        SelectedProfile = profile;
        StatusMessage = "新しいプロファイルを作成しました。苗字を入力し「設定を保存」してください。";
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (SelectedProfile == null) return;
        await _profileService.SaveProfileAsync(SelectedProfile);
        StatusMessage = $"プロファイル「{SelectedProfile.Name}」を保存しました。";
        RefreshPreview();
    }

    [RelayCommand]
    private async Task CreateCertificateAsync()
    {
        if (SelectedProfile == null) { StatusMessage = "プロファイルを選択してください。"; return; }
        if (string.IsNullOrWhiteSpace(PfxPassword) || PfxPassword.Length < 4)
        { StatusMessage = "証明書パスワードを4文字以上で入力してください。"; return; }

        IsBusy = true;
        StatusMessage = "RSA-4096証明書を生成中...（10〜30秒かかることがあります）";
        try
        {
            var pfxPath = await Task.Run(() =>
                _certService.CreateSelfSignedCertificate(SelectedProfile, PfxPassword));
            SelectedProfile.CertificatePath = pfxPath;
            var cert = _certService.LoadCertificate(pfxPath, PfxPassword);
            var info = _certService.GetCertificateInfo(cert);
            SelectedProfile.CertificateThumbprint = info.Thumbprint;
            await _profileService.SaveProfileAsync(SelectedProfile);
            OnPropertyChanged(nameof(SelectedProfile));
            StatusMessage = $"証明書を生成しました！\n保存先: {pfxPath}\n有効期限: {info.NotAfter:yyyy/MM/dd}まで（10年間）";
        }
        catch (Exception ex) { StatusMessage = $"証明書生成エラー: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task DeleteProfileAsync()
    {
        if (SelectedProfile == null) return;
        var name = SelectedProfile.Name;
        await _profileService.DeleteProfileAsync(SelectedProfile.Id);
        Profiles.Remove(SelectedProfile);
        SelectedProfile = Profiles.FirstOrDefault();
        StatusMessage = $"プロファイル「{name}」を削除しました。";
    }

    // ════════════════════════════════════
    // ユーザー管理（管理者専用）
    // ════════════════════════════════════

    private async Task LoadAllUsersAsync()
    {
        var users = await _userAuthService.GetAllUsersAsync();
        AllUsers = new ObservableCollection<AppUser>(users);
    }

    [RelayCommand]
    private async Task AddUserAsync()
    {
        var dialog = new ElectronicSeal.Desktop.Views.CreateUserDialog();
        var mainWindow = Avalonia.Application.Current?.ApplicationLifetime is
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime lt
            ? lt.MainWindow : null;
        var result = await dialog.ShowDialog<bool?>(mainWindow);
        if (result == true)
            await LoadAllUsersAsync();
    }

    [RelayCommand]
    private async Task DeleteAdminUserAsync()
    {
        if (SelectedAdminUser == null) return;
        if (SelectedAdminUser.Id == AppSession.CurrentUser?.Id)
        {
            StatusMessage = "自分自身は削除できません。";
            return;
        }
        var success = await _userAuthService.DeleteUserAsync(SelectedAdminUser.Id);
        if (success)
        {
            AllUsers.Remove(SelectedAdminUser);
            SelectedAdminUser = null;
            StatusMessage = "ユーザーを削除しました。";
        }
    }

    [RelayCommand]
    private void Logout()
    {
        AppSession.CurrentUser = null;
        if (Avalonia.Application.Current?.ApplicationLifetime is
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime lt)
        {
            var loginWindow = new ElectronicSeal.Desktop.Views.LoginWindow();
            loginWindow.Closed += (_, _) =>
            {
                if (AppSession.CurrentUser == null)
                {
                    lt.Shutdown();
                    return;
                }
                var mainWindow = new ElectronicSeal.Desktop.Views.MainWindow
                {
                    DataContext = new MainWindowViewModel()
                };
                lt.MainWindow = mainWindow;
                mainWindow.Show();
            };
            lt.MainWindow?.Close();
            lt.MainWindow = loginWindow;
            loginWindow.Show();
        }
    }

    // ════════════════════════════════════
    // サーバーログ閲覧（管理者専用）
    // ════════════════════════════════════

    [RelayCommand]
    private async Task RefreshServerLogsAsync()
    {
        if (!IsAdmin) return;
        IsLoadingServerLogs = true;
        ServerLogStatus = "サーバーからログを取得中...";
        try
        {
            var gens = await _supabaseLog.GetSealGenerationsAsync();
            var stamps = await _supabaseLog.GetSealStampingsAsync();
            ServerGenerationLogs = new ObservableCollection<SealGenerationLog>(gens);
            ServerStampingLogs = new ObservableCollection<SealStampingLog>(stamps);
            ServerLogStatus = $"PNG生成: {gens.Count}件　PDF捺印: {stamps.Count}件　（最終更新: {DateTime.Now:HH:mm:ss}）";
        }
        catch (Exception ex)
        {
            ServerLogStatus = $"取得エラー: {ex.Message}";
        }
        finally { IsLoadingServerLogs = false; }
    }

    // ════════════════════════════════════
    // ヘルパー
    // ════════════════════════════════════

    private bool ValidateProfileAndPassword()
    {
        if (SelectedProfile == null)
        { StatusMessage = "印鑑プロファイルを選択してください。"; return false; }
        if (string.IsNullOrWhiteSpace(SelectedProfile.CertificatePath) ||
            !File.Exists(SelectedProfile.CertificatePath))
        { StatusMessage = "証明書（PFXファイル）が見つかりません。「証明書を生成」してください。"; return false; }
        if (string.IsNullOrWhiteSpace(PfxPassword))
        { StatusMessage = "証明書パスワードを入力してください。"; return false; }
        return true;
    }
}
