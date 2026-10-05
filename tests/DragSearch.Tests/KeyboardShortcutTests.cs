using DragSearch.Services;
using static DragSearch.Services.NativeMethods;

namespace DragSearch.Tests;

public class KeyboardShortcutTests
{
    [Fact]
    public void BuildCtrlChord_PressesAndReleasesInOrder()
    {
        INPUT[] chord = KeyboardShortcut.BuildCtrlChord(VK_C);

        Assert.Equal(4, chord.Length);
        Assert.Equal((VK_CONTROL, false), (chord[0].U.ki.wVk, IsKeyUp(chord[0])));
        Assert.Equal((VK_C, false), (chord[1].U.ki.wVk, IsKeyUp(chord[1])));
        Assert.Equal((VK_C, true), (chord[2].U.ki.wVk, IsKeyUp(chord[2])));
        Assert.Equal((VK_CONTROL, true), (chord[3].U.ki.wVk, IsKeyUp(chord[3])));
    }

    [Theory]
    [InlineData(VK_C)]
    [InlineData(VK_V)]
    public void BuildCtrlChord_AlwaysReleasesControlLast(ushort vk)
    {
        INPUT[] chord = KeyboardShortcut.BuildCtrlChord(vk);

        // Ctrl の解放が漏れると、前面アプリが Ctrl 押しっぱなしの状態に取り残される
        INPUT last = chord[^1];
        Assert.Equal(VK_CONTROL, last.U.ki.wVk);
        Assert.True(IsKeyUp(last));
    }

    [Theory]
    [InlineData(VK_C)]
    [InlineData(VK_V)]
    public void BuildCtrlChord_AllEntriesAreKeyboardInput(ushort vk)
    {
        INPUT[] chord = KeyboardShortcut.BuildCtrlChord(vk);

        Assert.All(chord, i => Assert.Equal(INPUT_KEYBOARD, i.type));
    }

    // SendInput は配列の先頭から順に入れた個数を返す。押しっぱなしで残るキーだけを解放し直す
    [Fact]
    public void ReleaseAfterPartialSend_NothingDelivered_SendsNothing()
    {
        // ユーザーが物理的に Ctrl を押している最中かもしれない。1つも入っていないなら触らない
        Assert.Empty(KeyboardShortcut.BuildReleaseAfterPartialSend(VK_V, sent: 0));
    }

    [Fact]
    public void ReleaseAfterPartialSend_OnlyControlDown_ReleasesControl()
    {
        INPUT[] release = KeyboardShortcut.BuildReleaseAfterPartialSend(VK_V, sent: 1);

        INPUT only = Assert.Single(release);
        Assert.Equal(VK_CONTROL, only.U.ki.wVk);
        Assert.True(IsKeyUp(only));
    }

    [Fact]
    public void ReleaseAfterPartialSend_BothKeysDown_ReleasesBothInReverseOrder()
    {
        INPUT[] release = KeyboardShortcut.BuildReleaseAfterPartialSend(VK_V, sent: 2);

        Assert.Equal(2, release.Length);
        Assert.Equal(VK_V, release[0].U.ki.wVk);
        Assert.Equal(VK_CONTROL, release[1].U.ki.wVk);
        Assert.All(release, i => Assert.True(IsKeyUp(i)));
    }

    [Fact]
    public void ReleaseAfterPartialSend_KeyAlreadyReleased_ReleasesControlOnly()
    {
        INPUT[] release = KeyboardShortcut.BuildReleaseAfterPartialSend(VK_V, sent: 3);

        INPUT only = Assert.Single(release);
        Assert.Equal(VK_CONTROL, only.U.ki.wVk);
        Assert.True(IsKeyUp(only));
    }

    // ---- SendCtrl: 送信関数を差し替え、SendInput が入れた個数を台本どおりに返す ----

    [Fact]
    public void SendCtrl_AllDelivered_SendsOnce()
    {
        var sender = new ScriptedSender(4);

        KeyboardShortcut.SendCtrl(VK_V, sender.Send);

        Assert.Single(sender.Calls);
    }

    [Fact]
    public void SendCtrl_NothingDelivered_ThrowsNotSentWithoutSendingRelease()
    {
        var sender = new ScriptedSender(0);

        // 1つも届いていないことを呼び出し側が見分けられる(遅れて届く効果を待たなくてよい)
        Assert.Throws<ShortcutNotSentException>(() => KeyboardShortcut.SendCtrl(VK_V, sender.Send));
        Assert.Single(sender.Calls);
    }

    [Fact]
    public void SendCtrl_ReleaseResendPartiallyFails_ResendsOnlyTheRemainingKeys()
    {
        // 押下2つが入って止まる → 解放 [V上, Ctrl上] を送るが1つしか入らない → 残りの [Ctrl上] だけ送り直す
        var sender = new ScriptedSender(2, 1, 1);

        // 解放しきれたので「押しっぱなし」ではなく、ただの送信失敗として投げる(Throws は型の完全一致)
        Assert.Throws<InvalidOperationException>(() => KeyboardShortcut.SendCtrl(VK_V, sender.Send));

        Assert.Equal(3, sender.Calls.Count);
        Assert.Equal([VK_V, VK_CONTROL], sender.Calls[1].Select(i => i.U.ki.wVk));
        INPUT resent = Assert.Single(sender.Calls[2]);
        Assert.Equal(VK_CONTROL, resent.U.ki.wVk);
        Assert.True(IsKeyUp(resent));
    }

    [Fact]
    public void SendCtrl_ReleaseNeverDelivered_ThrowsStuckKeysAfterThreeAttempts()
    {
        var sender = new ScriptedSender(2, 0, 0, 0);

        Assert.Throws<StuckKeysException>(() => KeyboardShortcut.SendCtrl(VK_V, sender.Send));

        // 最初の送信 + 解放の送り直し3回
        Assert.Equal(4, sender.Calls.Count);
    }

    [Fact]
    public void SendCtrl_BothKeysLeftDown_NamesCtrlAndTheTargetKey()
    {
        // 押下2つが入って止まり、解放は1つも入らない → Ctrl だけでなく V も押されたまま
        var sender = new ScriptedSender(2, 0, 0, 0);

        var ex = Assert.Throws<StuckKeysException>(() => KeyboardShortcut.SendCtrl(VK_V, sender.Send));

        Assert.Equal([VK_CONTROL, VK_V], ex.Keys.Order());
        // Ctrl だけを押し直すよう案内すると、V は押されたまま残る(codex レビュー 2026-09-17)
        Assert.Contains("Ctrl キー", ex.UserMessage);
        Assert.Contains("V キー", ex.UserMessage);
    }

    [Fact]
    public void SendCtrl_OnlyCtrlLeftDown_NamesOnlyCtrl()
    {
        var sender = new ScriptedSender(1, 0, 0, 0);

        var ex = Assert.Throws<StuckKeysException>(() => KeyboardShortcut.SendCtrl(VK_V, sender.Send));

        Assert.Equal([VK_CONTROL], ex.Keys);
        Assert.Contains("Ctrl キー", ex.UserMessage);
        Assert.DoesNotContain("V キー", ex.UserMessage);
    }

    private sealed class ScriptedSender(params uint[] results)
    {
        private readonly Queue<uint> _results = new(results);

        public List<INPUT[]> Calls { get; } = [];

        public uint Send(INPUT[] inputs)
        {
            Calls.Add(inputs);
            return _results.Dequeue();
        }
    }

    private static bool IsKeyUp(INPUT input) => (input.U.ki.dwFlags & KEYEVENTF_KEYUP) != 0;
}
