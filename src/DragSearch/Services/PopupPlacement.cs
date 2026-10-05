namespace DragSearch.Services;

/// <summary>物理ピクセルの矩形。右端・下端は含まない(半開区間)。</summary>
internal readonly record struct PixelRect(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

/// <summary>小窓の表示位置を、カーソルの右下を基本に画面(作業領域)内へ収めて決める。</summary>
internal static class PopupPlacement
{
    /// <summary>
    /// 右下に収まらなければ左・上へ反転し、それでも出るなら作業領域内に押し込む。
    /// </summary>
    public static (int X, int Y) Place(int cursorX, int cursorY, int popupWidth, int popupHeight, PixelRect workArea, int offset)
    {
        int x = cursorX + offset;
        if (x + popupWidth > workArea.Right)
        {
            x = cursorX - offset - popupWidth;
        }

        int y = cursorY + offset;
        if (y + popupHeight > workArea.Bottom)
        {
            y = cursorY - offset - popupHeight;
        }

        x = Math.Clamp(x, workArea.Left, Math.Max(workArea.Left, workArea.Right - popupWidth));
        y = Math.Clamp(y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - popupHeight));
        return (x, y);
    }
}
