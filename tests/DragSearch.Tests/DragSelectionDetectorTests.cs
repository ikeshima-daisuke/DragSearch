using DragSearch.Services;

namespace DragSearch.Tests;

public class DragSelectionDetectorTests
{
    private static readonly DateTime T0 = new(2026, 9, 14, 12, 0, 0, DateTimeKind.Utc);

    private static DragSelectionDetector Create() =>
        new(dragThresholdPx: 6, doubleClickTime: TimeSpan.FromMilliseconds(500), doubleClickDistancePx: 4);

    [Fact]
    public void Drag_OnIBeam_BeyondThreshold_CompletesAtReleasePoint()
    {
        var d = Create();
        Assert.Null(d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0));
        Assert.Null(d.Feed(MouseEventKind.Move, 103, 100, cursorIsIBeam: true, T0.AddMilliseconds(10)));
        Assert.Null(d.Feed(MouseEventKind.Move, 140, 102, cursorIsIBeam: true, T0.AddMilliseconds(50)));
        var result = d.Feed(MouseEventKind.LeftUp, 160, 104, cursorIsIBeam: true, T0.AddMilliseconds(200));

        Assert.Equal(new SelectionCompleted(160, 104, SelectionKind.Drag), result);
    }

    [Fact]
    public void Drag_WithoutIBeamAtPress_IsIgnored()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: false, T0);
        d.Feed(MouseEventKind.Move, 200, 100, cursorIsIBeam: true, T0.AddMilliseconds(50));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 200, 100, cursorIsIBeam: true, T0.AddMilliseconds(100)));
    }

    [Fact]
    public void Drag_BelowThreshold_IsNotSelection()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.Move, 104, 103, cursorIsIBeam: true, T0.AddMilliseconds(50));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 104, 103, cursorIsIBeam: true, T0.AddMilliseconds(100)));
    }

    [Fact]
    public void Drag_ThresholdIsEuclidean_DiagonalMoveCounts()
    {
        // 5,5 の移動は各軸では閾値 6 未満だが、直線距離は約 7.07 で閾値を超える
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 0, 0, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.Move, 5, 5, cursorIsIBeam: true, T0.AddMilliseconds(50));

        Assert.NotNull(d.Feed(MouseEventKind.LeftUp, 5, 5, cursorIsIBeam: true, T0.AddMilliseconds(100)));
    }

    [Fact]
    public void Release_WithoutPress_IsIgnored()
    {
        var d = Create();
        Assert.Null(d.Feed(MouseEventKind.LeftUp, 50, 50, cursorIsIBeam: true, T0));
    }

    [Fact]
    public void DoubleClick_OnIBeam_CompletesAtSecondRelease()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80)));
        d.Feed(MouseEventKind.LeftDown, 101, 100, cursorIsIBeam: true, T0.AddMilliseconds(300));
        var result = d.Feed(MouseEventKind.LeftUp, 101, 101, cursorIsIBeam: true, T0.AddMilliseconds(380));

        Assert.Equal(new SelectionCompleted(101, 101, SelectionKind.DoubleClick), result);
    }

    [Fact]
    public void DoubleClick_TooSlow_IsNotSelection()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(700));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(780)));
    }

    [Fact]
    public void DoubleClick_IsMeasuredFromPressToPress_NotFromRelease()
    {
        // 1回目を長押し(押下 T0、離す T0+450)した場合、2回目の押下 T0+600 は押下間隔 600ms で時間切れ。
        // 離した時刻を起点にすると 150ms で誤ってダブルクリック扱いになる
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(450));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(600));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(680)));
    }

    [Fact]
    public void DoubleClick_TooFar_IsNotSelection()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(MouseEventKind.LeftDown, 110, 100, cursorIsIBeam: true, T0.AddMilliseconds(300));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 110, 100, cursorIsIBeam: true, T0.AddMilliseconds(380)));
    }

    [Fact]
    public void DoubleClick_SecondPressNotOnIBeam_IsNotSelection()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: false, T0.AddMilliseconds(300));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: false, T0.AddMilliseconds(380)));
    }

    [Fact]
    public void TripleClick_CompletesAgain_AsTripleClick()
    {
        // 多くのアプリで3回目のクリックは行選択になるので、ここでも発火させる
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(300));
        Assert.Equal(SelectionKind.DoubleClick, d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(380))!.Value.Kind);
        d.Feed(MouseEventKind.LeftDown, 101, 100, cursorIsIBeam: true, T0.AddMilliseconds(600));

        var result = d.Feed(MouseEventKind.LeftUp, 101, 100, cursorIsIBeam: true, T0.AddMilliseconds(680));

        Assert.Equal(new SelectionCompleted(101, 100, SelectionKind.TripleClick), result);
    }

    [Fact]
    public void FourthClick_StartsOver_AndDoesNotFire()
    {
        // Windows と同じく3回で打ち切り。4回目は1回目扱い
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(300));
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(380));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(600));
        Assert.NotNull(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(680)));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(900));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(980)));
    }

    [Fact]
    public void ThirdClick_TooSlowAfterDoubleClick_IsNotSelection()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(300));
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(380));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(1000));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(1080)));
    }

    [Fact]
    public void Drag_ClearsClickHistory_SoFollowingClickIsNotDoubleClick()
    {
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.Move, 150, 100, cursorIsIBeam: true, T0.AddMilliseconds(50));
        Assert.NotNull(d.Feed(MouseEventKind.LeftUp, 150, 100, cursorIsIBeam: true, T0.AddMilliseconds(100)));
        d.Feed(MouseEventKind.LeftDown, 150, 100, cursorIsIBeam: true, T0.AddMilliseconds(200));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 150, 100, cursorIsIBeam: true, T0.AddMilliseconds(280)));
    }

    [Theory]
    [InlineData(MouseEventKind.OtherDown)]
    [InlineData(MouseEventKind.Wheel)]
    internal void OtherButtonOrWheel_BetweenClicks_BreaksTheSeries(MouseEventKind interrupt)
    {
        // 左クリック → 右クリック(メニュー) → 左クリック はダブルクリックではない
        var d = Create();
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0);
        d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(80));
        d.Feed(interrupt, 100, 100, cursorIsIBeam: false, T0.AddMilliseconds(150));
        d.Feed(MouseEventKind.LeftDown, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(300));

        Assert.Null(d.Feed(MouseEventKind.LeftUp, 100, 100, cursorIsIBeam: true, T0.AddMilliseconds(380)));
    }

    [Fact]
    public void Move_WithoutPress_DoesNothing()
    {
        var d = Create();
        Assert.Null(d.Feed(MouseEventKind.Move, 10, 10, cursorIsIBeam: true, T0));
        Assert.Null(d.Feed(MouseEventKind.Move, 500, 500, cursorIsIBeam: true, T0.AddMilliseconds(10)));
    }
}
