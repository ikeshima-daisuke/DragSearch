using Microsoft.Win32;

namespace DragSearch.Services;

/// <summary>Run キーの自アプリ用の値を読み書きする OS 境界。</summary>
internal interface IRunKey
{
    string? Read();
    void Write(string value);
    void Remove();
}

/// <summary>Windows サインイン時の自動起動の登録状態を判定・切替する。</summary>
internal sealed class StartupRegistration
{
    private readonly IRunKey _key;
    private readonly string _exePath;

    public StartupRegistration(IRunKey key, string exePath)
    {
        _key = key;
        _exePath = exePath;
    }

    /// <summary>登録先のパスが現在の exe と違っていても、値があれば有効とみなす。</summary>
    public bool IsEnabled => !string.IsNullOrEmpty(_key.Read());

    /// <exception cref="InvalidOperationException">exe のパスが分からない(登録しても何も起動しない)</exception>
    public void Enable()
    {
        if (string.IsNullOrWhiteSpace(_exePath))
        {
            throw new InvalidOperationException("実行ファイルのパスが取得できないため、自動起動を登録できません");
        }
        _key.Write($"\"{_exePath}\"");
    }

    public void Disable() => _key.Remove();
}

/// <summary>HKCU の Run キーを実際に読み書きする <see cref="IRunKey"/>。</summary>
internal sealed class RegistryRunKey : IRunKey
{
    private const string SubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SubKey);
        return key?.GetValue(AppInfo.Name) as string;
    }

    public void Write(string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SubKey);
        key.SetValue(AppInfo.Name, value);
    }

    public void Remove()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SubKey, writable: true);
        key?.DeleteValue(AppInfo.Name, throwOnMissingValue: false);
    }
}
