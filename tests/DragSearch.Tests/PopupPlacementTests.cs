using DragSearch.Services;

namespace DragSearch.Tests;

public class PopupPlacementTests
{
    private static readonly PixelRect WorkArea = new(0, 0, 1920, 1040);

    [Fact]
    public void Default_PlacesBelowRightOfCursor()
    {
        var p = PopupPlacement.Place(500, 300, popupWidth: 40, popupHeight: 40, WorkArea, offset: 12);

        Assert.Equal((512, 312), p);
    }

    [Fact]
    public void NearRightEdge_FlipsToLeftOfCursor()
    {
        var p = PopupPlacement.Place(1900, 300, popupWidth: 40, popupHeight: 40, WorkArea, offset: 12);

        Assert.Equal((1900 - 12 - 40, 312), p);
    }

    [Fact]
    public void NearBottomEdge_FlipsAboveCursor()
    {
        var p = PopupPlacement.Place(500, 1030, popupWidth: 40, popupHeight: 40, WorkArea, offset: 12);

        Assert.Equal((512, 1030 - 12 - 40), p);
    }

    [Fact]
    public void SecondaryMonitorWithNegativeOrigin_ClampsInsideThatMonitor()
    {
        var left = new PixelRect(-1920, 0, 1920, 1040);
        var p = PopupPlacement.Place(-10, 1035, popupWidth: 40, popupHeight: 40, left, offset: 12);

        Assert.True(p.X >= left.Left && p.X + 40 <= left.Right, $"X={p.X}");
        Assert.True(p.Y >= left.Top && p.Y + 40 <= left.Bottom, $"Y={p.Y}");
    }

    // ボタンが2つ(虫眼鏡 + コピー)になり、小窓は正方形ではなく横長になった
    [Theory]
    [InlineData(1900, 300)]   // 右端
    [InlineData(500, 1030)]   // 下端
    [InlineData(1915, 1035)]  // 右下の隅
    public void WideToolbar_NearEdges_StaysInsideWorkArea(int cursorX, int cursorY)
    {
        const int width = 76;
        const int height = 40;

        var p = PopupPlacement.Place(cursorX, cursorY, width, height, WorkArea, offset: 6);

        Assert.True(p.X >= WorkArea.Left && p.X + width <= WorkArea.Right, $"X={p.X}");
        Assert.True(p.Y >= WorkArea.Top && p.Y + height <= WorkArea.Bottom, $"Y={p.Y}");
    }

    [Fact]
    public void PixelRect_Contains_IsHalfOpen()
    {
        var r = new PixelRect(10, 20, 30, 40);

        Assert.True(r.Contains(10, 20));
        Assert.True(r.Contains(39, 59));
        Assert.False(r.Contains(40, 59));
        Assert.False(r.Contains(39, 60));
        Assert.False(r.Contains(9, 20));
    }
}
