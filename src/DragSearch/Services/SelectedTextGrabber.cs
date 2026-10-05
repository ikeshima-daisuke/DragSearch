using System.Runtime.InteropServices;

namespace DragSearch.Services;

/// <summary>
/// 前面アプリに Ctrl+C を送って選択文字を得る。検索用の <see cref="GrabAsync"/> は取得後に元の内容を書き戻し、
/// コピー用の <see cref="CopyAsync"/> は書き戻さずクリップボードへ残す。
/// OS に触れる部分は <see cref="IClipboardPort"/>、時計は注入するので、順序と待ち方をテストできる。
/// 本物の境界は WPF の Clipboard を使うため UI スレッド(STA)から呼ぶ。同時に1回だけ動かす(呼び出し側で直列化する)。
/// </summary>
internal sealed class SelectedTextGrabber
{
    /// <summary>
    /// 送った Ctrl+C の結果(クリップボードの変化)を待つ上限。変化を見たらすぐ進むので、長くしても普段は待たない。
    /// 時間切れや送信の失敗は送った Ctrl+C の取り消しにならないため、結果が出るまで戻らない — 戻ると呼び出し側の
    /// 在荷フラグが外れ、次の操作が遅れて届くコピーと競合する(2026-09-16 codex レビュー。旧 500ms で競合した)。
    /// 大きな範囲やリモートデスクトップ越しのコピーは 1 秒を超えうるので 3 秒。選択が無い場合はこの間空振りする。
    /// </summary>
    internal static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(30);

    private readonly IClipboardPort _clipboard;
    private readonly Func<DateTime> _utcNow;
    private readonly Func<TimeSpan, Task> _delay;

    /// <summary>本物のクリップボードと時計で動かす。</summary>
    public SelectedTextGrabber()
        : this(new ClipboardPort(), () => DateTime.UtcNow, Task.Delay)
    {
    }

    internal SelectedTextGrabber(IClipboardPort clipboard, Func<DateTime> utcNow, Func<TimeSpan, Task> delay)
    {
        _clipboard = clipboard;
        _utcNow = utcNow;
        _delay = delay;
    }

    /// <summary>選択文字を返す。コピーが起きなかった(選択が無い・アプリが応答しない)場合は null。</summary>
    /// <exception cref="ShortcutNotSentException">Ctrl+C を1つも送れなかった(管理者権限のアプリが前面など)。待たずに投げる</exception>
    /// <exception cref="StuckKeysException">送信が途中で止まり、押したキーの解放も送りきれなかった。結果を待ってから投げる</exception>
    /// <exception cref="InvalidOperationException">送信が途中で止まった。結果を待ち、必要なら書き戻してから投げる</exception>
    public async Task<string?> GrabAsync()
    {
        object? original = await WithRetryAsync(_clipboard.Snapshot);
        // 退避の読み取り自体が遅延レンダリングで番号を進めうるので、基準は退避の後に取る
        uint before = _clipboard.SequenceNumber;

        // 送信が例外で終わっても、途中まで届いて前面アプリがコピーを済ませていることがある。
        // 書き戻しを飛ばすと、ユーザーの元の内容が失われたまま選択文字だけがクリップボードに残る
        bool mayHaveChanged = true;
        try
        {
            try
            {
                _clipboard.SendCtrlC();
            }
            catch (ShortcutNotSentException)
            {
                // 何も届いていないのでクリップボードは元のまま。待つ必要も書き戻す必要もない
                mayHaveChanged = false;
                throw;
            }
            catch
            {
                // 途中まで届いていれば、遅れてコピーが起きる。先に書き戻すと後から上書きされて無効になるので、
                // 結果が出てから(finally で)書き戻す
                mayHaveChanged = await WaitForClipboardChangeAsync(before);
                throw;
            }

            if (!await WaitForClipboardChangeAsync(before))
            {
                // 待ちきっても番号が変わらない = クリップボードは元のまま。書き戻す必要はない
                mayHaveChanged = false;
                return null;
            }

            return await WithRetryAsync(_clipboard.ReadText);
        }
        finally
        {
            if (mayHaveChanged && original is not null)
            {
                _clipboard.Restore(original);
            }
        }
    }

    /// <summary>
    /// 選択文字をクリップボードへ残す。退避も書き戻しもせず、前面アプリが書いた内容をそのままにする
    /// (ユーザーが明示的にコピーした内容なので、Win+V の履歴から除外もしない)。
    /// 選択が無い・アプリが応答しない場合はクリップボードが変わらないまま時間切れで戻る。
    /// </summary>
    /// <exception cref="ShortcutNotSentException">Ctrl+C を1つも送れなかった(管理者権限のアプリが前面など)。待たずに投げる</exception>
    /// <exception cref="StuckKeysException">送信が途中で止まり、押したキーの解放も送りきれなかった。結果を待ってから投げる</exception>
    /// <exception cref="InvalidOperationException">送信が途中で止まった。結果を待ってから投げる</exception>
    public async Task CopyAsync()
    {
        uint before = _clipboard.SequenceNumber;

        try
        {
            _clipboard.SendCtrlC();
        }
        catch (Exception ex) when (ex is not ShortcutNotSentException)
        {
            // 途中まで届いていれば、遅れてコピーが起きる。結果が出る前に戻ると在荷フラグが外れ、次の操作と競合する
            await WaitForClipboardChangeAsync(before);
            throw;
        }

        // コピーが終わるまで待ってから戻る。待たずに戻すと、直後の検索クリックが
        // コピー完了前のクリップボードを退避し、書き戻しでコピー内容を消しうる
        await WaitForClipboardChangeAsync(before);
    }

    /// <summary>クリップボードのシーケンス番号が <paramref name="before"/> から変わるまで待つ。時間切れなら false。</summary>
    private async Task<bool> WaitForClipboardChangeAsync(uint before)
    {
        var deadline = _utcNow() + SettleTimeout;
        while (_clipboard.SequenceNumber == before)
        {
            if (_utcNow() >= deadline)
            {
                return false;
            }
            await _delay(PollInterval);
        }
        return true;
    }

    /// <summary>他アプリが開いている最中は失敗するので、UI スレッドを止めずに少し待って数回試す。</summary>
    private async Task<T?> WithRetryAsync<T>(Func<T?> action) where T : class
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                return action();
            }
            catch (COMException)
            {
                await _delay(RetryInterval);
            }
        }
        return null;
    }
}
