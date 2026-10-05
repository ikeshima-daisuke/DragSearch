using Microsoft.Win32;

namespace DragSearch.Services;

/// <summary>Windows のライト / ダーク設定をレジストリから読む。</summary>
internal static class ThemeDetector
{
    private const string SubKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>アプリ用の設定(小窓の配色に使う)。</summary>
    public static bool IsAppLightTheme() => ReadFlag("AppsUseLightTheme");

    /// <summary>タスクバー等のシステム用の設定(トレイアイコンの色に使う)。</summary>
    public static bool IsSystemLightTheme() => ReadFlag("SystemUsesLightTheme");

    private static bool ReadFlag(string valueName)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SubKey);
            return key?.GetValue(valueName) is not int value || value != 0;
        }
        catch
        {
            return true;
        }
    }
}
