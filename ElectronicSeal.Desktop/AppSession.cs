using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Desktop;

/// <summary>ログイン中ユーザーのセッション情報</summary>
public static class AppSession
{
    public static AppUser? CurrentUser { get; set; }
}
