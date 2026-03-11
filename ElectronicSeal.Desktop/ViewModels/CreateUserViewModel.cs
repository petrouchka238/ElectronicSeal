using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ElectronicSeal.Core.Services;

namespace ElectronicSeal.Desktop.ViewModels;

public partial class CreateUserViewModel : ViewModelBase
{
    private readonly UserAuthService _authService = new();

    [ObservableProperty] private string _loginId = "";
    [ObservableProperty] private string _displayName = "";
    [ObservableProperty] private string _sealText = "";
    [ObservableProperty] private string _initialPassword = "";
    [ObservableProperty] private bool _isAdmin = false;
    [ObservableProperty] private string _errorMessage = "";
    [ObservableProperty] private bool _isBusy = false;

    public Action? OnSuccess { get; set; }

    [RelayCommand]
    private async Task CreateAsync()
    {
        if (string.IsNullOrWhiteSpace(LoginId))
        { ErrorMessage = "ログインIDを入力してください"; return; }
        if (string.IsNullOrWhiteSpace(SealText))
        { ErrorMessage = "印鑑の文字（苗字）を入力してください"; return; }
        if (string.IsNullOrWhiteSpace(InitialPassword) || InitialPassword.Length < 6)
        { ErrorMessage = "初期パスワードは6文字以上で入力してください"; return; }

        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var (success, error) = await _authService.CreateUserAsync(
                LoginId, InitialPassword, SealText, DisplayName, IsAdmin);

            if (success)
                OnSuccess?.Invoke();
            else
                ErrorMessage = error;
        }
        finally { IsBusy = false; }
    }
}
