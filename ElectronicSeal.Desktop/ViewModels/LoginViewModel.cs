using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ElectronicSeal.Core.Models;
using ElectronicSeal.Core.Services;

namespace ElectronicSeal.Desktop.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly UserAuthService _authService = new();

    [ObservableProperty] private string _loginId = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _errorMessage = "";
    [ObservableProperty] private bool _isBusy = false;

    // パスワード変更モード
    [ObservableProperty] private bool _isChangingPassword = false;
    [ObservableProperty] private string _newPassword = "";
    [ObservableProperty] private string _confirmPassword = "";

    // 初回セットアップモード
    [ObservableProperty] private bool _isFirstRunSetup = false;
    [ObservableProperty] private string _setupSealText = "";
    [ObservableProperty] private string _setupDisplayName = "";

    public AppUser? LoggedInUser { get; private set; }

    // ログイン成功時に呼ばれるコールバック
    public Action? OnLoginSuccess { get; set; }

    public async Task InitAsync()
    {
        IsBusy = true;
        try
        {
            IsFirstRunSetup = await _authService.IsFirstRunAsync();
            if (IsFirstRunSetup)
                ErrorMessage = "初回セットアップ：管理者アカウントを作成してください";
        }
        catch { }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsFirstRunSetup)
        {
            await CreateFirstAdminAsync();
            return;
        }

        if (string.IsNullOrWhiteSpace(LoginId) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "ログインIDとパスワードを入力してください";
            return;
        }

        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var (user, error) = await _authService.LoginAsync(LoginId, Password);
            if (user == null)
            {
                ErrorMessage = error;
                return;
            }

            LoggedInUser = user;

            if (user.MustChangePassword)
            {
                IsChangingPassword = true;
                ErrorMessage = "初回ログインのため、新しいパスワードを設定してください";
                return;
            }

            AppSession.CurrentUser = user;
            OnLoginSuccess?.Invoke();
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < 6)
        {
            ErrorMessage = "パスワードは6文字以上で入力してください";
            return;
        }
        if (NewPassword != ConfirmPassword)
        {
            ErrorMessage = "パスワードが一致しません";
            return;
        }

        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var (success, error) = await _authService.ChangePasswordAsync(LoggedInUser!.Id, NewPassword);
            if (!success)
            {
                ErrorMessage = error;
                return;
            }

            LoggedInUser.MustChangePassword = false;
            AppSession.CurrentUser = LoggedInUser;
            OnLoginSuccess?.Invoke();
        }
        finally { IsBusy = false; }
    }

    private async Task CreateFirstAdminAsync()
    {
        if (string.IsNullOrWhiteSpace(LoginId) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "ログインIDとパスワードを入力してください";
            return;
        }
        if (Password.Length < 6)
        {
            ErrorMessage = "パスワードは6文字以上で入力してください";
            return;
        }
        if (string.IsNullOrWhiteSpace(SetupSealText))
        {
            ErrorMessage = "印鑑の文字（苗字）を入力してください";
            return;
        }

        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var (success, error) = await _authService.CreateUserAsync(
                LoginId, Password, SetupSealText, SetupDisplayName, isAdmin: true);

            if (!success)
            {
                ErrorMessage = error;
                return;
            }

            // 作成したアカウントでログイン
            var (user, loginError) = await _authService.LoginAsync(LoginId, Password);
            if (user == null)
            {
                ErrorMessage = loginError;
                return;
            }

            // 初回作成のため must_change_password をスキップ
            AppSession.CurrentUser = user;
            OnLoginSuccess?.Invoke();
        }
        finally { IsBusy = false; }
    }
}
