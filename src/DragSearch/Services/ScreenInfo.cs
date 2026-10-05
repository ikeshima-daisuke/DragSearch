using System.Runtime.InteropServices;
using static DragSearch.Services.NativeMethods;

namespace DragSearch.Services;

/// <summary>座標が属するモニターの作業領域と DPI 倍率を返す。</summary>
internal static class ScreenInfo
{
    /// <summary>作業領域は物理ピクセル。倍率は 96dpi を 1.0 とする。</summary>
    public static (PixelRect WorkArea, double Scale) At(int x, int y)
    {
        IntPtr monitor = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);

        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        PixelRect work = GetMonitorInfoW(monitor, ref info)
            ? new PixelRect(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right - info.rcWork.Left, info.rcWork.Bottom - info.rcWork.Top)
            : new PixelRect(0, 0, 1920, 1080);

        double scale = GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 && dpiX > 0
            ? dpiX / 96.0
            : 1.0;
        return (work, scale);
    }
}
