using System.Diagnostics;

namespace DragSearch.Services;

/// <summary>Chrome があれば URL を渡して起動し、無ければ既定ブラウザで開く。</summary>
internal sealed class BrowserLauncher
{
    private readonly ChromeLocator _locator;

    public BrowserLauncher(ChromeLocator locator)
    {
        _locator = locator;
    }

    /// <summary>URL は http(s) のみ渡す前提(<see cref="SearchTargetResolver"/> がそれ以外を作らない)。</summary>
    public void Open(Uri uri)
    {
        string? chrome = _locator.Find();
        if (chrome is not null)
        {
            // 完成した URL を単一引数で渡す。選択文字は全てパーセントエンコード済みなので Chrome のスイッチにはならない
            var psi = new ProcessStartInfo(chrome) { UseShellExecute = false };
            psi.ArgumentList.Add(uri.AbsoluteUri);
            Process.Start(psi)?.Dispose();
            return;
        }

        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
    }
}
