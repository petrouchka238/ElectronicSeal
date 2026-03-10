namespace ElectronicSeal.Core.Models;

/// <summary>印鑑プロファイル（印鑑の設定）</summary>
public class SealProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;       // 表示名
    public string SealText { get; set; } = string.Empty;   // 印面の文字（苗字 or 会社名）
    public SealType SealType { get; set; } = SealType.Personal;
    public int SizePixels { get; set; } = 200;             // 印鑑画像サイズ
    public string CertificatePath { get; set; } = string.Empty;  // PFXファイルパス
    public string CertificateThumbprint { get; set; } = string.Empty;
    public bool ShowDate { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
