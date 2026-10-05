using DragSearch.Services;

namespace DragSearch.Tests;

public class SelectedTextGrabberTests
{
    [Fact]
    public async Task GrabAsync_ReturnsSelection_AndRestoresOriginal()
    {
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "hello";

        Assert.Equal("hello", await grabber.GrabAsync());
        Assert.Equal("original", clipboard.ContentEventually());
    }

    [Fact]
    public async Task GrabAsync_NothingSelected_ReturnsNull_AndLeavesClipboardUntouched()
    {
        var (grabber, clipboard, _) = Create();

        Assert.Null(await grabber.GrabAsync());
        Assert.Equal(0, clipboard.RestoreCount);
        Assert.Equal("original", clipboard.ContentEventually());
    }

    [Fact]
    public async Task GrabAsync_ReadFails_StillRestoresOriginal()
    {
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "hello";
        clipboard.FailRead = true;

        await Assert.ThrowsAsync<InvalidOperationException>(grabber.GrabAsync);
        Assert.Equal("original", clipboard.ContentEventually());
    }

    [Fact]
    public async Task CopyAsync_LeavesSelectionOnClipboard()
    {
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "copied";

        await grabber.CopyAsync();

        Assert.Equal(0, clipboard.RestoreCount);
        Assert.Equal("copied", clipboard.ContentEventually());
    }

    [Fact]
    public async Task CopyAsync_NothingSelected_GivesUpAtSettleTimeout_WithoutTouchingClipboard()
    {
        var (grabber, clipboard, time) = Create();
        DateTime started = time.UtcNow;

        await grabber.CopyAsync();

        TimeSpan waited = time.UtcNow - started;
        Assert.InRange(waited, SelectedTextGrabber.SettleTimeout, SelectedTextGrabber.SettleTimeout + TimeSpan.FromSeconds(1));
        Assert.Equal("original", clipboard.ContentEventually());
    }

    // ---- 遅れて届く Ctrl+C(2026-09-16 codex の敵対的レビュー)----
    // 時間切れや送信の失敗は、送った Ctrl+C の取り消しにならない。結果が出る前に戻ると、
    // App の在荷フラグが外れて次の操作が始まり、遅れて届いたコピーと競合する。

    [Fact]
    public async Task CopyAsync_SlowerThanHalfSecond_IsNotClobberedByFollowingSearch()
    {
        // コピーが 0.8 秒かかる。コピーの直後に虫眼鏡を押し、検索の Ctrl+C は 0.4 秒で届く
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "copied";
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(800);
        await grabber.CopyAsync();

        clipboard.Selection = "searched";
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(400);
        string? searched = await grabber.GrabAsync();

        Assert.Equal("searched", searched);
        Assert.Equal("copied", clipboard.ContentEventually());
    }

    [Fact]
    public async Task CopyAsync_OverOneSecond_IsNotClobberedByFollowingSearch()
    {
        // リモートデスクトップ越しなど、同じアプリで Ctrl+C がどれも 1.5 秒かかる
        var (grabber, clipboard, _) = Create();
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(1500);
        clipboard.Selection = "copied";
        await grabber.CopyAsync();

        clipboard.Selection = "searched";
        string? searched = await grabber.GrabAsync();

        Assert.Equal("searched", searched);
        Assert.Equal("copied", clipboard.ContentEventually());
    }

    [Fact]
    public async Task GrabAsync_SlowerThanHalfSecond_StillSearchesAndRestoresOriginal()
    {
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "slow";
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(800);

        Assert.Equal("slow", await grabber.GrabAsync());
        Assert.Equal("original", clipboard.ContentEventually());
    }

    [Fact]
    public async Task GrabAsync_SendFailsAfterPartialDelivery_RestoresAfterTheLateCopy()
    {
        // 送信は例外で終わったが、途中まで届いた Ctrl+C で 0.3 秒後にコピーが起きる
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "partial";
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(300);
        clipboard.FailSendAfterDelivering = true;

        await Assert.ThrowsAsync<InvalidOperationException>(grabber.GrabAsync);

        Assert.Equal("original", clipboard.ContentEventually());
    }

    [Fact]
    public async Task CopyAsync_SendFailsAfterPartialDelivery_IsNotClobberedByFollowingSearch()
    {
        var (grabber, clipboard, _) = Create();
        clipboard.Selection = "copied";
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(300);
        clipboard.FailSendAfterDelivering = true;
        await Assert.ThrowsAsync<InvalidOperationException>(grabber.CopyAsync);

        clipboard.FailSendAfterDelivering = false;
        clipboard.Selection = "searched";
        clipboard.CopyLatency = TimeSpan.FromMilliseconds(400);
        string? searched = await grabber.GrabAsync();

        Assert.Equal("searched", searched);
        Assert.Equal("copied", clipboard.ContentEventually());
    }

    // 1つも送れなかった(管理者権限のアプリが前面など)なら遅れて届くコピーは起こりえない。
    // 待つと、そのたびに3秒間ツールバーが効かなくなるだけなので、すぐ戻る

    [Fact]
    public async Task GrabAsync_NothingSent_FailsImmediately_WithoutTouchingClipboard()
    {
        var (grabber, clipboard, time) = Create();
        clipboard.Selection = "hello";
        clipboard.FailSendWithoutDelivering = true;
        DateTime started = time.UtcNow;

        await Assert.ThrowsAsync<ShortcutNotSentException>(grabber.GrabAsync);

        Assert.Equal(TimeSpan.Zero, time.UtcNow - started);
        Assert.Equal(0, clipboard.RestoreCount);
    }

    [Fact]
    public async Task CopyAsync_NothingSent_FailsImmediately()
    {
        var (grabber, clipboard, time) = Create();
        clipboard.Selection = "copied";
        clipboard.FailSendWithoutDelivering = true;
        DateTime started = time.UtcNow;

        await Assert.ThrowsAsync<ShortcutNotSentException>(grabber.CopyAsync);

        Assert.Equal(TimeSpan.Zero, time.UtcNow - started);
    }

    // ---- 偽の時計と、偽の前面アプリ + クリップボード ----

    private static (SelectedTextGrabber Grabber, FakeClipboard Clipboard, FakeTime Time) Create()
    {
        var time = new FakeTime();
        var clipboard = new FakeClipboard(time, "original");
        return (new SelectedTextGrabber(clipboard, () => time.UtcNow, time.Delay), clipboard, time);
    }

    /// <summary>待機すると、その分だけ時刻が進む(実時間は待たない)。</summary>
    private sealed class FakeTime
    {
        public DateTime UtcNow { get; private set; } = new(2026, 9, 16, 12, 0, 0, DateTimeKind.Utc);

        public Task Delay(TimeSpan span)
        {
            UtcNow += span;
            return Task.CompletedTask;
        }

        public void Advance(TimeSpan span) => UtcNow += span;
    }

    /// <summary>
    /// Ctrl+C を受けると、そのときの <see cref="Selection"/> を <see cref="CopyLatency"/> 後にクリップボードへ書く前面アプリと、
    /// シーケンス番号つきのクリップボード。Selection が null なら選択が無い(何も書かない)。
    /// </summary>
    private sealed class FakeClipboard(FakeTime time, string? initial) : IClipboardPort
    {
        private readonly List<(DateTime At, string Text)> _landings = [];
        private string? _content = initial;
        private uint _sequence = 100;

        public string? Selection { get; set; }
        public TimeSpan CopyLatency { get; set; } = TimeSpan.FromMilliseconds(50);
        public bool FailSendAfterDelivering { get; set; }
        public bool FailSendWithoutDelivering { get; set; }
        public bool FailRead { get; set; }
        public int RestoreCount { get; private set; }

        public uint SequenceNumber
        {
            get
            {
                Land();
                return _sequence;
            }
        }

        public void SendCtrlC()
        {
            if (FailSendWithoutDelivering)
            {
                throw new ShortcutNotSentException("1つも送れなかった");
            }
            if (Selection is not null)
            {
                _landings.Add((time.UtcNow + CopyLatency, Selection));
            }
            if (FailSendAfterDelivering)
            {
                throw new InvalidOperationException("途中まで届いて送信に失敗");
            }
        }

        public object? Snapshot()
        {
            Land();
            return _content;
        }

        public string? ReadText()
        {
            Land();
            return FailRead ? throw new InvalidOperationException("読み取りに失敗") : _content;
        }

        public void Restore(object snapshot)
        {
            Land();
            _content = (string)snapshot;
            _sequence++;
            RestoreCount++;
        }

        /// <summary>届くはずのコピーをすべて届けたあとの内容。テストの最後に見る。</summary>
        public string? ContentEventually()
        {
            time.Advance(TimeSpan.FromMinutes(1));
            Land();
            return _content;
        }

        private void Land()
        {
            foreach (var landing in _landings.Where(l => l.At <= time.UtcNow).OrderBy(l => l.At).ToList())
            {
                _content = landing.Text;
                _sequence++;
                _landings.Remove(landing);
            }
        }
    }
}
