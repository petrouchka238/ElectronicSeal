using Avalonia.Controls;

namespace ElectronicSeal.Desktop.Views;

public partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
        var closeBtn = this.FindControl<Button>("CloseButton");
        if (closeBtn != null) closeBtn.Click += (_, _) => Close();
    }

    /// <summary>指定タブを選択状態で開く（0:使い方, 1:法的効力, 2:技術的仕組み）</summary>
    public void SelectTab(int tabIndex)
    {
        var tabControl = this.FindControl<TabControl>("HelpTabControl");
        if (tabControl != null && tabIndex >= 0 && tabIndex < tabControl.Items.Count)
            tabControl.SelectedIndex = tabIndex;
    }
}
