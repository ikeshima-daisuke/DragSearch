using System.Runtime.InteropServices;
using static DragSearch.Services.NativeMethods;

namespace DragSearch.Services;

/// <summary>フックが拾ったマウスイベント。座標は物理ピクセルの画面座標。</summary>
internal readonly record struct MouseHookEvent(MouseEventKind Kind, int X, int Y, bool CursorIsIBeam);

/// <summary>
/// 低レベルマウスフック(WH_MOUSE_LL)を専用スレッドに張る。
/// コールバックは軽く保ち(LowLevelHooksTimeout 約300ms を超えると Windows に黙って外される)、
/// 受け取った処理をフックスレッド上でそのまま呼ぶ。重い処理は呼び出し側で UI スレッドへ投げること。
/// </summary>
internal sealed class MouseHook : IDisposable
{
    private readonly Action<MouseHookEvent> _onEvent;
    // GC に回収されないようデリゲートをフィールドで保持する
    private readonly LowLevelMouseProc _proc;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private IntPtr _hook;
    private IntPtr _ibeamCursor;
    private uint _threadId;
    private bool _disposed;

    /// <param name="onEvent">フックスレッド上で呼ばれる</param>
    public MouseHook(Action<MouseHookEvent> onEvent)
    {
        _onEvent = onEvent;
        _proc = Callback;
        _thread = new Thread(ThreadMain) { IsBackground = true, Name = "DragSearch.MouseHook" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(5));
    }

    /// <summary>フックが張れたか。</summary>
    public bool IsInstalled => _hook != IntPtr.Zero;

    private void ThreadMain()
    {
        // メッセージキューを先に作っておく(Dispose の PostThreadMessage が失敗しないように)
        PeekMessageW(out _, IntPtr.Zero, 0, 0, PM_NOREMOVE);
        _threadId = GetCurrentThreadId();
        _ibeamCursor = LoadCursorW(IntPtr.Zero, (IntPtr)IDC_IBEAM);
        _hook = SetWindowsHookExW(WH_MOUSE_LL, _proc, GetModuleHandleW(null), 0);
        _ready.Set();

        while (GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }

        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                MouseEventKind? kind = (int)wParam switch
                {
                    WM_LBUTTONDOWN => MouseEventKind.LeftDown,
                    WM_LBUTTONUP => MouseEventKind.LeftUp,
                    WM_MOUSEMOVE => MouseEventKind.Move,
                    WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN => MouseEventKind.OtherDown,
                    WM_MOUSEWHEEL or WM_MOUSEHWHEEL => MouseEventKind.Wheel,
                    _ => null,
                };
                if (kind is { } k)
                {
                    var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    bool ibeam = k == MouseEventKind.LeftDown && CursorIsIBeam();
                    _onEvent(new MouseHookEvent(k, data.pt.X, data.pt.Y, ibeam));
                }
            }
            catch
            {
                // フック内で落とすと Windows がフックを外すため、次のフックへ回すことだけ保証する
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private bool CursorIsIBeam()
    {
        var info = new CURSORINFO { cbSize = (uint)Marshal.SizeOf<CURSORINFO>() };
        return GetCursorInfo(ref info) && info.hCursor == _ibeamCursor;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(TimeSpan.FromSeconds(2));
        }
        _ready.Dispose();
    }
}
