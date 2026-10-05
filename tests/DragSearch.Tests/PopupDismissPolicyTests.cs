using DragSearch.Services;

namespace DragSearch.Tests;

public class PopupDismissPolicyTests
{
    private static readonly DateTime Shown = new(2026, 9, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly PixelRect Bounds = new(100, 100, 40, 40);
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    [Fact]
    public void MouseDown_OutsidePopup_Dismisses()
    {
        var e = new PopupEvent(PopupEventKind.MouseDown, 10, 10);
        Assert.True(PopupDismissPolicy.ShouldDismiss(e, Bounds, Shown, Shown.AddSeconds(1), Lifetime));
    }

    [Fact]
    public void MouseDown_InsidePopup_Keeps()
    {
        var e = new PopupEvent(PopupEventKind.MouseDown, 120, 120);
        Assert.False(PopupDismissPolicy.ShouldDismiss(e, Bounds, Shown, Shown.AddSeconds(1), Lifetime));
    }

    // 押下判定の矩形はツールバーの器全体。右側のコピーボタンやボタン間の隙間を押しても閉じない
    [Theory]
    [InlineData(110, 120)]  // 左の虫眼鏡
    [InlineData(138, 120)]  // ボタン間の隙間
    [InlineData(165, 120)]  // 右のコピー
    public void MouseDown_AnywhereInToolbar_Keeps(int x, int y)
    {
        var toolbar = new PixelRect(100, 100, 76, 40);
        var e = new PopupEvent(PopupEventKind.MouseDown, x, y);

        Assert.False(PopupDismissPolicy.ShouldDismiss(e, toolbar, Shown, Shown.AddSeconds(1), Lifetime));
    }

    [Fact]
    public void Wheel_Dismisses_EvenInsidePopup()
    {
        var e = new PopupEvent(PopupEventKind.Wheel, 120, 120);
        Assert.True(PopupDismissPolicy.ShouldDismiss(e, Bounds, Shown, Shown.AddSeconds(1), Lifetime));
    }

    [Fact]
    public void Tick_BeforeLifetime_Keeps()
    {
        var e = new PopupEvent(PopupEventKind.Tick, 0, 0);
        Assert.False(PopupDismissPolicy.ShouldDismiss(e, Bounds, Shown, Shown.AddSeconds(4.9), Lifetime));
    }

    [Fact]
    public void Tick_AtOrAfterLifetime_Dismisses()
    {
        var e = new PopupEvent(PopupEventKind.Tick, 0, 0);
        Assert.True(PopupDismissPolicy.ShouldDismiss(e, Bounds, Shown, Shown.AddSeconds(5), Lifetime));
    }
}
