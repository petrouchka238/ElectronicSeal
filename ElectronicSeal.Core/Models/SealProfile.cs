using System.ComponentModel;

namespace ElectronicSeal.Core.Models;

/// <summary>印鑑プロファイル（印鑑の設定）</summary>
public class SealProfile : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public string Id { get; set; } = Guid.NewGuid().ToString();

    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set { _name = value; Notify(nameof(Name)); }
    }

    public string SealText { get; set; } = string.Empty;   // 印面の文字（苗字 or 会社名）
    public SealType SealType { get; set; } = SealType.Personal;
    public int SizePixels { get; set; } = 200;             // 印鑑画像サイズ
    public string CertificatePath { get; set; } = string.Empty;  // PFXファイルパス
    public string CertificateThumbprint { get; set; } = string.Empty;
    public bool ShowDate { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
