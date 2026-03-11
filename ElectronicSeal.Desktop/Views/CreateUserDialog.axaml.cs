using Avalonia.Controls;
using ElectronicSeal.Desktop.ViewModels;

namespace ElectronicSeal.Desktop.Views;

public partial class CreateUserDialog : Window
{
    public CreateUserDialog()
    {
        InitializeComponent();
        var vm = new CreateUserViewModel();
        vm.OnSuccess = () => Close(true);
        DataContext = vm;
        if (CancelButton != null)
            CancelButton.Click += (_, _) => Close(false);
    }
}
