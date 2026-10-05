using System.Runtime.InteropServices;
using static DragSearch.Services.NativeMethods;

namespace DragSearch.Services;

/// <summary>
/// Ctrl + キー のショートカットを前面アプリへ送る。小窓はフォーカスを奪わないので、送り先は選択操作をしたアプリになる。
/// </summary>
internal static class KeyboardShortcut
{
    /// <summary>
    /// Ctrl + <paramref name="vk"/> を送る。
    /// </summary>
    /// <exception cref="ShortcutNotSentException">1つも送れなかった(管理者権限のアプリが前面など)。前面アプリには何も届いていない</exception>
    /// <exception cref="InvalidOperationException">送信が途中で止まった。押したキーは解放済みだが、途中まで届いた効果は起きうる</exception>
    /// <exception cref="StuckKeysException">送信が途中で止まり、押したキーの解放も送りきれなかった</exception>
    public static void SendCtrl(ushort vk) =>
        SendCtrl(vk, inputs => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()));

    /// <summary><see cref="SendCtrl(ushort)"/> の本体。<paramref name="send"/> は入れた個数を返す(テストで差し替える)。</summary>
    /// <exception cref="StuckKeysException">途中で止まり、押したキーの解放も送りきれなかった</exception>
    internal static void SendCtrl(ushort vk, Func<INPUT[], uint> send)
    {
        INPUT[] inputs = BuildCtrlChord(vk);
        uint sent = send(inputs);
        if (sent == inputs.Length)
        {
            return;
        }
        if (sent == 0)
        {
            // 前面アプリには何も届いていない。解放も要らず、呼び出し側は遅れて届く効果を待たなくてよい
            throw new ShortcutNotSentException($"Ctrl+{(char)vk} を1つも送れませんでした(SendInput。管理者権限のアプリが前面など)");
        }

        // 解放の送り直しも途中で止まりうる。SendInput は先頭から順に入れるので、入った分を除いて送り直す。
        // 間は空けない(UIPI などの恒常的な拒否は待っても変わらず、一時的な失敗ならすぐ入る)
        INPUT[] release = BuildReleaseAfterPartialSend(vk, sent);
        for (int attempt = 0; attempt < ReleaseAttempts && release.Length > 0; attempt++)
        {
            release = release[(int)Math.Min(send(release), (uint)release.Length)..];
        }
        if (release.Length > 0)
        {
            throw new StuckKeysException(
                [.. release.Select(i => i.U.ki.wVk)],
                $"Ctrl+{(char)vk} の送信(SendInput)が途中で止まり、キーの解放も送りきれませんでした(残り {release.Length} 個)");
        }
        throw new InvalidOperationException($"Ctrl+{(char)vk} の送信(SendInput)に失敗しました");
    }

    /// <summary>解放を送り直す回数の上限。</summary>
    private const int ReleaseAttempts = 3;

    /// <summary>
    /// 押下・解放の <see cref="INPUT"/> 列を組み立てる。Ctrl は最初に押して最後に解放する
    /// (解放が漏れると前面アプリが Ctrl を押しっぱなしの状態に取り残される)。
    /// </summary>
    internal static INPUT[] BuildCtrlChord(ushort vk) =>
    [
        Key(VK_CONTROL, up: false),
        Key(vk, up: false),
        Key(vk, up: true),
        Key(VK_CONTROL, up: true),
    ];

    /// <summary>
    /// 途中までしか送れなかったときに、押しっぱなしで残るキーの解放列を組み立てる。
    /// <paramref name="sent"/> は <see cref="BuildCtrlChord"/> の並びの先頭から入った個数。
    /// 1つも入っていないなら空を返す — 戻すものが無いうえ、ユーザーが物理的に Ctrl を押している
    /// 最中だと、余分な解放が進行中の操作(エクスプローラーの Ctrl+ドラッグなど)を横から終わらせるため。
    /// </summary>
    internal static INPUT[] BuildReleaseAfterPartialSend(ushort vk, uint sent) => sent switch
    {
        0 => [],
        // Ctrl下 と vk下 まで入り、vk上 が入らなかった
        2 => [Key(vk, up: true), Key(VK_CONTROL, up: true)],
        // 1 なら Ctrl下 だけ、3 なら vk は解放済み。どちらも残るのは Ctrl
        _ => [Key(VK_CONTROL, up: true)],
    };

    private static INPUT Key(ushort vk, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = up ? KEYEVENTF_KEYUP : 0 } },
    };
}

/// <summary>
/// ショートカットを1つも送れなかった。前面アプリには何も届いていないので、遅れて届く効果(コピー等)は起こりえない。
/// </summary>
internal sealed class ShortcutNotSentException(string message) : InvalidOperationException(message);

/// <summary>
/// ショートカットの送信が途中で止まり、押したキーの解放も送りきれなかった。
/// 前面アプリから見て Ctrl などが押されたままになっている可能性がある。
/// </summary>
internal sealed class StuckKeysException(IReadOnlyList<ushort> keys, string message) : InvalidOperationException(message)
{
    /// <summary>押されたままの可能性があるキー(仮想キーコード)。</summary>
    public IReadOnlyList<ushort> Keys { get; } = keys;

    /// <summary>
    /// トレイの通知に出す案内。押されたままのキーを全部名指しする — Ctrl だけを案内すると、
    /// 一緒に残った C や V は押し直されず、次に別のショートカットを送っても解けない(2026-09-17 codex レビュー)。
    /// </summary>
    public string UserMessage
    {
        get
        {
            // Ctrl を先に並べる(「Ctrl キーと V キー」)
            var names = Keys.OrderBy(k => k == NativeMethods.VK_CONTROL ? 0 : 1)
                .Select(k => k == NativeMethods.VK_CONTROL ? "Ctrl キー" : $"{(char)k} キー");
            string press = Keys.Count > 1 ? "それぞれ一度押して離してください" : "一度押して離してください";
            return $"キーボードの {string.Join("と ", names)}が押されたままになっている可能性があります。{press}";
        }
    }
}
