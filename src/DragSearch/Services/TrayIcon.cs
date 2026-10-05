using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hardcodet.Wpf.TaskbarNotification;

namespace DragSearch.Services;

/// <summary>タスクトレイのアイコンとメニュー(一時停止 / 自動起動 / 終了)。表示だけを担当する。</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly MenuItem _pauseItem;
    private readonly MenuItem _startupItem;

    public event Action<bool>? PauseChanged;
    public event Action<bool>? StartupChanged;
    public event Action? ExitRequested;

    public TrayIcon(bool startupEnabled)
    {
        _pauseItem = new MenuItem { Header = "一時停止(_P)", IsCheckable = true };
        _pauseItem.Click += (_, _) => PauseChanged?.Invoke(_pauseItem.IsChecked);

        _startupItem = new MenuItem { Header = "Windows 起動時に自動起動(_S)", IsCheckable = true, IsChecked = startupEnabled };
        _startupItem.Click += (_, _) => StartupChanged?.Invoke(_startupItem.IsChecked);

        var exitItem = new MenuItem { Header = "終了(_X)" };
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        var menu = new ContextMenu();
        menu.Items.Add(_pauseItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(exitItem);

        _icon = new TaskbarIcon
        {
            ToolTipText = AppInfo.Name,
            ContextMenu = menu,
            IconSource = RenderGlyph(ThemeDetector.IsSystemLightTheme()),
        };
    }

    /// <summary>登録の失敗などで実際の状態と食い違ったときにチェックを戻す。</summary>
    public void SetStartupChecked(bool enabled) => _startupItem.IsChecked = enabled;

    /// <summary>機能が使えない状態をバルーン通知で知らせる。</summary>
    public void ShowError(string message) => _icon.ShowBalloonTip(AppInfo.Name, message, BalloonIcon.Error);

    /// <summary>.ico を持たず、Segoe Fluent Icons の検索グリフを描いてアイコンにする。</summary>
    private static ImageSource RenderGlyph(bool lightTaskbar)
    {
        const int size = 32;
        var text = new FormattedText(
            "",
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            26,
            lightTaskbar ? Brushes.Black : Brushes.White,
            1.0);

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public void Dispose() => _icon.Dispose();
}
