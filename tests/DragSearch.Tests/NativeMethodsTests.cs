using System.Runtime.InteropServices;
using DragSearch.Services;

namespace DragSearch.Tests;

public class NativeMethodsTests
{
    [Fact]
    public void INPUT_SizeMatchesWin32()
    {
        // 共用体が MOUSEINPUT を含まないと 32 バイトになり SendInput が無言で失敗する(ClipFlow で実害あり)
        int expected = Environment.Is64BitProcess ? 40 : 28;

        Assert.Equal(expected, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    [Fact]
    public void MSLLHOOKSTRUCT_SizeMatchesWin32()
    {
        int expected = Environment.Is64BitProcess ? 32 : 24;

        Assert.Equal(expected, Marshal.SizeOf<NativeMethods.MSLLHOOKSTRUCT>());
    }

    [Fact]
    public void CURSORINFO_SizeMatchesWin32()
    {
        // cbSize に渡すサイズが違うと GetCursorInfo は false を返すだけで、
        // I ビーム判定が常に外れて虫眼鏡が一切出なくなる(原因が表に出ない)
        int expected = Environment.Is64BitProcess ? 24 : 20;

        Assert.Equal(expected, Marshal.SizeOf<NativeMethods.CURSORINFO>());
    }

    [Fact]
    public void MONITORINFO_SizeMatchesWin32()
    {
        // 同様に GetMonitorInfoW が false を返し、作業領域が既定値に化けて小窓の位置がずれる
        Assert.Equal(40, Marshal.SizeOf<NativeMethods.MONITORINFO>());
    }
}
