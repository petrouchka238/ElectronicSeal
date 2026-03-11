using Avalonia.Controls;
using ElectronicSeal.Desktop.ViewModels;

namespace ElectronicSeal.Desktop.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        var vm = new LoginViewModel();
        vm.OnLoginSuccess = () => Close();
        DataContext = vm;
        Loaded += async (_, _) => await vm.InitAsync();
    }
}
