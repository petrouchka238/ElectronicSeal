using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ElectronicSeal.Desktop.ViewModels;

namespace ElectronicSeal.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        WireUpControls();
    }

    private void WireUpControls()
    {
        // ── ファイルダイアログ（PDF入出力） ──
        WireButton("BrowseInputButton", OnBrowseInputClicked);
        WireButton("BrowseOutputButton", OnBrowseOutputClicked);
        WireButton("BrowseVerifyButton", OnBrowseVerifyClicked);

        // ── 保存先フォルダ参照 ──
        WireButton("BrowseFolderButton", OnBrowseFolderClicked);

        // ── メニュー ──
        WireMenuItem("HelpGuideMenuItem",  () => OpenHelp(0));
        WireMenuItem("HelpProofMenuItem",  () => OpenHelp(1));
        WireMenuItem("HelpLegalMenuItem",  () => OpenHelp(2));
        WireMenuItem("AboutMenuItem",      () => OpenHelp(0));
        WireMenuItem("OpenFolderMenuItem", OnOpenFolderMenuClicked);
        WireMenuItem("ExitMenuItem",       () => Close());
    }

    private void WireButton(string name, EventHandler<RoutedEventArgs> handler)
    {
        var btn = this.FindControl<Button>(name);
        if (btn != null) btn.Click += handler;
    }

    private void WireMenuItem(string name, Action action)
    {
        var item = this.FindControl<MenuItem>(name);
        if (item != null) item.Click += (_, _) => action();
    }

    // ────────────────────────────────
    // PDF ファイルダイアログ
    // ────────────────────────────────

    private async void OnBrowseInputClicked(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "入力PDFファイルを選択",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("PDFファイル") { Patterns = ["*.pdf"] }]
        });
        if (files.Count > 0 && DataContext is MainWindowViewModel vm)
            vm.InputPdfPath = files[0].TryGetLocalPath() ?? string.Empty;
    }

    private async void OnBrowseOutputClicked(object? sender, RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "出力PDFファイルの保存先を選択",
            DefaultExtension = "pdf",
            SuggestedFileName = "document_sealed.pdf",
            FileTypeChoices = [new FilePickerFileType("PDFファイル") { Patterns = ["*.pdf"] }]
        });
        if (file != null && DataContext is MainWindowViewModel vm)
            vm.OutputPdfPath = file.TryGetLocalPath() ?? string.Empty;
    }

    private async void OnBrowseVerifyClicked(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "検証する印鑑PNGファイルを選択",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("PNGファイル") { Patterns = ["*.png"] }]
        });
        if (files.Count > 0 && DataContext is MainWindowViewModel vm)
            vm.VerifyFilePath = files[0].TryGetLocalPath() ?? string.Empty;
    }

    // ────────────────────────────────
    // 保存先フォルダ参照
    // ────────────────────────────────

    private async void OnBrowseFolderClicked(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "印鑑画像の保存先フォルダを選択",
            AllowMultiple = false
        });
        if (folders.Count > 0 && DataContext is MainWindowViewModel vm)
            vm.OutputDirectory = folders[0].TryGetLocalPath() ?? vm.OutputDirectory;
    }

    // ────────────────────────────────
    // メニューハンドラー
    // ────────────────────────────────

    private void OnOpenFolderMenuClicked()
    {
        if (DataContext is MainWindowViewModel vm)
            MainWindowViewModel.OpenFolder(vm.OutputDirectory);
    }

    private void OpenHelp(int tabIndex)
    {
        var helpWindow = new HelpWindow
        {
            // ヘルプウィンドウが開いたら指定タブを選択
        };

        // タブ選択はHelpWindowに公開メソッドで渡す
        helpWindow.SelectTab(tabIndex);
        helpWindow.ShowDialog(this);
    }
}
