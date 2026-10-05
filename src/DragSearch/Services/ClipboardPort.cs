using System.IO;
using System.Windows;
using static DragSearch.Services.NativeMethods;

namespace DragSearch.Services;

/// <summary>
/// 選択文字の取得に使う OS の境界。順序や待ち方の判断は <see cref="SelectedTextGrabber"/> が持ち、
/// ここは Win32 とクリップボードを薄く包むだけにする(テストでは偽物に差し替える)。
/// </summary>
internal interface IClipboardPort
{
    /// <summary>クリップボードのシーケンス番号。内容が変わったかの判定だけに使う。</summary>
    uint SequenceNumber { get; }

    /// <summary>前面アプリへ Ctrl+C を送る。</summary>
    /// <exception cref="InvalidOperationException">送信に失敗した(途中まで届いていることがある)</exception>
    void SendCtrlC();

    /// <summary>今の内容を全形式で写し取る。空なら null。他アプリが開いている最中は COMException。</summary>
    object? Snapshot();

    /// <summary>テキストを読む。テキストが無ければ null。他アプリが開いている最中は COMException。</summary>
    string? ReadText();

    /// <summary><see cref="Snapshot"/> で写し取った内容を書き戻す。失敗しても例外は投げない。</summary>
    void Restore(object snapshot);
}

/// <summary>
/// <see cref="IClipboardPort"/> の本物。WPF の Clipboard を使うため UI スレッド(STA)から呼ぶ。
/// </summary>
internal sealed class ClipboardPort : IClipboardPort
{
    // この形式を同梱した書き込みは Win+V の履歴・クラウド同期から除外される(公式 Clipboard Formats)
    private const string ExcludeFromHistoryFormat = "ExcludeClipboardContentFromMonitorProcessing";

    public uint SequenceNumber => GetClipboardSequenceNumber();

    public void SendCtrlC() => KeyboardShortcut.SendCtrl(VK_C);

    /// <summary>
    /// 元の内容を形式ごとに自前の DataObject へ写す(画像・ファイル一覧なども戻せるように)。
    /// 取れない形式は飛ばす。
    /// </summary>
    public object? Snapshot()
    {
        var source = Clipboard.GetDataObject();
        if (source is null)
        {
            return null;
        }
        var copy = new DataObject();
        foreach (string format in source.GetFormats(autoConvert: false))
        {
            try
            {
                if (source.GetData(format, autoConvert: false) is { } data)
                {
                    copy.SetData(format, data, autoConvert: false);
                }
            }
            catch (Exception)
            {
                // アプリ固有の形式などは写せなくてよい
            }
        }
        return copy.GetFormats(autoConvert: false).Length == 0 ? null : copy;
    }

    public string? ReadText() => Clipboard.ContainsText() ? Clipboard.GetText() : null;

    public void Restore(object snapshot)
    {
        try
        {
            var original = (DataObject)snapshot;
            // 既に履歴にある内容の書き戻しなので、Win+V に重複させない
            original.SetData(ExcludeFromHistoryFormat, new MemoryStream(new byte[4]), autoConvert: false);
            Clipboard.SetDataObject(original, copy: true);
        }
        catch (Exception)
        {
            // 元に戻せなくても検索は続ける(クリップボードに選択文字が残るだけ)
        }
    }
}
