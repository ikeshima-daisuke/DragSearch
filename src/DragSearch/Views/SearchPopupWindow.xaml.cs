using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DragSearch.Services;
using static DragSearch.Services.NativeMethods;

namespace DragSearch.Views;

/// <summary>
/// 虫眼鏡・YouTube・コピー・貼り付けを並べた小窓。表示とクリック通知だけを担当する。
/// クリックしてもフォーカスを奪わない(奪うと Ctrl+C の送り先が自分になる)。
/// </summary>
public partial class SearchPopupWindow : Window
{
    /// <summary>ツールバーのボタンが押された。</summary>
    internal event Action<PopupAction>? Clicked;

    /// <summary>
    /// 直近に表示したツールバー本体の位置と大きさ(物理ピクセル)。押下がこの中なら小窓を閉じない。
    /// WPF の Window は OS の最小幅(SM_CXMINTRACK)を生成時に内部で固定するため、窓自体は
    /// 横に伸びる(150% で 132 DIP)。伸びた部分は WM_NCHITTEST で HTTRANSPARENT を返し、クリックを下のアプリへ通す。
    /// </summary>
    internal PixelRect Bounds { get; private set; }

    /// <summary>
    /// ツールバー(影の余白込み)の大きさ。DIP。表示位置の計算に使う。
    /// 寸法を code-behind に写さないよう、XAML のレイアウトを測って求める。
    /// </summary>
    internal Size MeasureChipSizeDip()
    {
        ChipHost.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return ChipHost.DesiredSize;
    }

    /// <summary>小窓を生成する。表示は <see cref="ShowAt"/> で行う。</summary>
    public SearchPopupWindow()
    {
        InitializeComponent();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            // WS_EX_NOACTIVATE だけではクリック起因のアクティブ化を防げないため、ここでも拒否する
            case WM_MOUSEACTIVATE:
                handled = true;
                return new IntPtr(MA_NOACTIVATE);

            // ツールバー本体の外(横に伸びた透明部分)はヒットさせず、下のアプリへクリックを通す
            case WM_NCHITTEST:
                int x = (short)(lParam.ToInt64() & 0xFFFF);
                int y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                if (!Bounds.Contains(x, y))
                {
                    handled = true;
                    return new IntPtr(HTTRANSPARENT);
                }
                break;
        }
        return IntPtr.Zero;
    }

    /// <summary>ツールバーの左上が物理ピクセルの画面座標 (x, y) に来るように表示する。</summary>
    internal void ShowAt(int x, int y, double scale, bool lightTheme)
    {
        ApplyTheme(lightTheme);

        if (!IsVisible)
        {
            // Show() は Left/Top(DIP)で位置を決めるので近い値を入れておき、直後に物理座標で正確に置き直す
            Left = x / scale;
            Top = y / scale;
            Show();
        }
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);

        // 押下判定はツールバー本体の実測位置から求める(XAML の寸法を code-behind に写さない)
        Point topLeft = Toolbar.PointToScreen(new Point(0, 0));
        Point bottomRight = Toolbar.PointToScreen(new Point(Toolbar.ActualWidth, Toolbar.ActualHeight));
        Bounds = new PixelRect(
            (int)Math.Round(topLeft.X),
            (int)Math.Round(topLeft.Y),
            (int)Math.Round(bottomRight.X - topLeft.X),
            (int)Math.Round(bottomRight.Y - topLeft.Y));
    }

    private void ApplyTheme(bool light)
    {
        Resources["ChipBackground"] = Brush(light ? "#F9F9F9" : "#2C2C2C");
        Resources["ChipHover"] = Brush(light ? "#EDEDED" : "#383838");
        Resources["ChipBorder"] = Brush(light ? "#E0E0E0" : "#3F3F3F");
        // ダークでは暗いアクセント色が背景に溶けるので、Win11 のダーク用アクセントに倣って白を混ぜる
        Color accent = SystemParameters.WindowGlassColor;
        Resources["ChipGlyph"] = new SolidColorBrush(light ? accent : Lighten(accent, 0.45));
    }

    private static Color Lighten(Color c, double amount) => Color.FromRgb(
        (byte)(c.R + (255 - c.R) * amount),
        (byte)(c.G + (255 - c.G) * amount),
        (byte)(c.B + (255 - c.B) * amount));

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private void SearchButton_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Raise(e, PopupAction.Search);

    private void YouTubeButton_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Raise(e, PopupAction.YouTube);

    private void CopyButton_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Raise(e, PopupAction.Copy);

    private void PasteButton_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Raise(e, PopupAction.Paste);

    private void Raise(MouseButtonEventArgs e, PopupAction action)
    {
        e.Handled = true;
        Clicked?.Invoke(action);
    }
}
