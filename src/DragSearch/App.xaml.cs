using System.IO;
using System.Windows;
using System.Windows.Threading;
using DragSearch.Services;
using DragSearch.Views;

namespace DragSearch;

/// <summary>アプリの起動処理と部品の配線のみを担当する。メイン画面は持たず常駐する。</summary>
public partial class App : Application
{
    private static readonly TimeSpan PopupLifetime = TimeSpan.FromSeconds(5);
    private const int PopupOffsetDip = 4;

    private Mutex? _singleInstance;
    private MouseHook? _hook;
    private DragSelectionDetector? _detector;
    private SearchPopupWindow? _popup;
    private TrayIcon? _tray;
    private DispatcherTimer? _lifetimeTimer;
    private StartupRegistration? _startup;
    private readonly SelectedTextGrabber _grabber = new();
    private readonly BrowserLauncher _launcher = new(new ChromeLocator(new RegistryAppPathsReader(), File.Exists));
    private DateTime _popupShownAtUtc;
    private volatile bool _paused;
    private bool _grabbing;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, "DragSearch_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _startup = new StartupRegistration(new RegistryRunKey(), Environment.ProcessPath ?? "");

        _popup = new SearchPopupWindow();
        _popup.Clicked += OnPopupClicked;

        // 表示のたびに Start() し直す単発タイマー(寿命ちょうどで1回だけ判定する)
        _lifetimeTimer = new DispatcherTimer { Interval = PopupLifetime };
        _lifetimeTimer.Tick += (_, _) => HandlePopupEvent(new PopupEvent(PopupEventKind.Tick, 0, 0));

        _tray = new TrayIcon(_startup.IsEnabled);
        _tray.PauseChanged += paused =>
        {
            _paused = paused;
            if (paused)
            {
                HidePopup();
            }
        };
        _tray.StartupChanged += OnStartupChanged;
        _tray.ExitRequested += Shutdown;

        // しきい値は Windows 自身の判定(ダブルクリックの許容距離・ドラッグ開始距離)に合わせる。
        // DPI に応じた物理ピクセルで返るので、固定値を渡すと高 DPI で厳しすぎてダブルクリックを取りこぼす(2026-09-14 実機で観測)
        _detector = new DragSelectionDetector(
            dragThresholdPx: Math.Max(NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDRAG), NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDRAG)),
            TimeSpan.FromMilliseconds(NativeMethods.GetDoubleClickTime()),
            doubleClickDistancePx: Math.Max(NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDOUBLECLK), NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDOUBLECLK)));
        _hook = new MouseHook(OnMouseEvent);
        if (!_hook.IsInstalled)
        {
            WriteErrorLog(new InvalidOperationException("マウスフックを張れませんでした"));
            _tray.ShowError("マウスの監視を開始できませんでした。選択しても虫眼鏡は出ません(詳細は %LocalAppData%\\DragSearch\\error.log)");
        }
    }

    /// <summary>フックスレッドで呼ばれる。判定だけ行い、必要なものを UI スレッドへ投げる。</summary>
    private void OnMouseEvent(MouseHookEvent e)
    {
        if (_paused)
        {
            return;
        }

        switch (e.Kind)
        {
            case MouseEventKind.LeftDown:
            case MouseEventKind.OtherDown:
                Dispatcher.BeginInvoke(() => HandlePopupEvent(new PopupEvent(PopupEventKind.MouseDown, e.X, e.Y)));
                break;
            case MouseEventKind.Wheel:
                Dispatcher.BeginInvoke(() => HandlePopupEvent(new PopupEvent(PopupEventKind.Wheel, e.X, e.Y)));
                break;
        }

        if (_detector!.Feed(e.Kind, e.X, e.Y, e.CursorIsIBeam, DateTime.UtcNow) is { } selection)
        {
            Dispatcher.BeginInvoke(() => ShowPopup(selection));
        }
    }

    private void ShowPopup(SelectionCompleted selection)
    {
        if (_popup is null)
        {
            // 終了処理の後にフックスレッドから届いた分
            return;
        }
        var (workArea, scale) = ScreenInfo.At(selection.X, selection.Y);
        Size chip = _popup.MeasureChipSizeDip();
        int width = (int)Math.Round(chip.Width * scale);
        int height = (int)Math.Round(chip.Height * scale);
        var (x, y) = PopupPlacement.Place(selection.X, selection.Y, width, height, workArea, (int)Math.Round(PopupOffsetDip * scale));

        _popup.ShowAt(x, y, scale, ThemeDetector.IsAppLightTheme());
        _popupShownAtUtc = DateTime.UtcNow;
        _lifetimeTimer?.Stop();
        _lifetimeTimer?.Start();
    }

    private void HandlePopupEvent(PopupEvent e)
    {
        if (_popup is null || !_popup.IsVisible)
        {
            return;
        }
        if (PopupDismissPolicy.ShouldDismiss(e, _popup.Bounds, _popupShownAtUtc, DateTime.UtcNow, PopupLifetime))
        {
            HidePopup();
        }
    }

    private void HidePopup()
    {
        _lifetimeTimer?.Stop();
        if (_popup is { IsVisible: true })
        {
            _popup.Hide();
        }
    }

    private async void OnPopupClicked(PopupAction action)
    {
        if (_grabbing)
        {
            // 前回の処理(クリップボードの退避〜復元、キー送信)が終わるまで重ねて動かさない。
            // 小窓はあえて消さずに残す。消すと「押したのに何も起きない」が何の合図もなく起き、
            // ユーザーは押し直すこともできない
            return;
        }
        HidePopup();
        _grabbing = true;
        try
        {
            switch (action)
            {
                case PopupAction.Copy:
                    await _grabber.CopyAsync();
                    break;
                case PopupAction.Paste:
                    KeyboardShortcut.SendCtrl(NativeMethods.VK_V);
                    break;
                case PopupAction.Search:
                    string? text = await _grabber.GrabAsync();
                    if (SearchTargetResolver.Resolve(text) is { } uri)
                    {
                        _launcher.Open(uri);
                    }
                    break;
                case PopupAction.YouTube:
                    string? ytText = await _grabber.GrabAsync();
                    if (SearchTargetResolver.ResolveYouTube(ytText) is { } ytUri)
                    {
                        _launcher.Open(ytUri);
                    }
                    break;
                // ボタンを増やして振り分けを書き忘れたら、黙って検索されるのではなくログに残す
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, "未対応のボタンです");
            }
        }
        catch (StuckKeysException ex)
        {
            // ログだけでは誰も気づかず、以後の入力が意図しないショートカットになり続ける。
            // 物理キーを押して離せば戻るので、残っている可能性のあるキーを名指ししてその場で伝える
            WriteErrorLog(ex);
            _tray?.ShowError(ex.UserMessage);
        }
        catch (Exception ex)
        {
            WriteErrorLog(ex);
        }
        finally
        {
            _grabbing = false;
        }
    }

    private void OnStartupChanged(bool enable)
    {
        try
        {
            if (enable)
            {
                _startup!.Enable();
            }
            else
            {
                _startup!.Disable();
            }
        }
        catch (Exception ex)
        {
            WriteErrorLog(ex);
            _tray!.SetStartupChecked(_startup!.IsEnabled);
        }
    }

    private static void WriteErrorLog(Exception ex)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Name);
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"), $"{DateTime.Now:O} {ex}{Environment.NewLine}");
        }
        catch
        {
            // ログすら書けない状況では諦める
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hook?.Dispose();
        _tray?.Dispose();
        _lifetimeTimer?.Stop();
        _popup?.Close();
        // フックスレッドが直前に積んだ BeginInvoke が Close 済みの窓を触らないように
        _popup = null;
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
