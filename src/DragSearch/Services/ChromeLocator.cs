using Microsoft.Win32;

namespace DragSearch.Services;

/// <summary>App Paths を読む先のレジストリハイブ。</summary>
internal enum AppPathsHive
{
    LocalMachine,
    CurrentUser,
}

/// <summary>App Paths の chrome.exe 既定値を読む OS 境界。</summary>
internal interface IAppPathsReader
{
    string? ReadChromeDefault(AppPathsHive hive);
}

/// <summary>レジストリの App Paths から chrome.exe の場所を解決する。全体インストールをユーザーインストールより優先する。</summary>
internal sealed class ChromeLocator
{
    private readonly IAppPathsReader _reader;
    private readonly Func<string, bool> _fileExists;

    public ChromeLocator(IAppPathsReader reader, Func<string, bool> fileExists)
    {
        _reader = reader;
        _fileExists = fileExists;
    }

    /// <summary>見つからなければ null。</summary>
    public string? Find()
    {
        foreach (var hive in new[] { AppPathsHive.LocalMachine, AppPathsHive.CurrentUser })
        {
            string? value = _reader.ReadChromeDefault(hive);
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }
            string path = value.Trim().Trim('"');
            if (_fileExists(path))
            {
                return path;
            }
        }
        return null;
    }
}

/// <summary>実際のレジストリを読む <see cref="IAppPathsReader"/>。</summary>
internal sealed class RegistryAppPathsReader : IAppPathsReader
{
    private const string SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe";

    public string? ReadChromeDefault(AppPathsHive hive)
    {
        var root = hive == AppPathsHive.LocalMachine ? Registry.LocalMachine : Registry.CurrentUser;
        using var key = root.OpenSubKey(SubKey);
        return key?.GetValue(null) as string;
    }
}
