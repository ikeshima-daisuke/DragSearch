namespace DragSearch.Services;

/// <summary>マウスフックから受け取るイベントの種類。</summary>
internal enum MouseEventKind
{
    LeftDown,
    Move,
    LeftUp,
    /// <summary>右・中・拡張ボタンの押下。選択にはならず、小窓を消す判定にだけ使う</summary>
    OtherDown,
    Wheel,
}

/// <summary>選択がどの操作で完了したか。</summary>
internal enum SelectionKind
{
    Drag,
    DoubleClick,
    /// <summary>3回目のクリック。多くのアプリで行(段落)選択になる</summary>
    TripleClick,
}

/// <summary>文字の選択が完了した位置(物理ピクセル、画面座標)。</summary>
internal readonly record struct SelectionCompleted(int X, int Y, SelectionKind Kind);

/// <summary>
/// 「I ビーム上で押下 → 一定距離以上移動 → 離す」をドラッグ選択、
/// 「I ビーム上で短時間に近い位置を2回(3回)クリック」をダブル(トリプル)クリック選択と判定する。OS に依存しない。
/// フックスレッドから単一スレッドで呼ぶ前提。
/// </summary>
internal sealed class DragSelectionDetector
{
    private readonly int _dragThresholdSq;
    private readonly TimeSpan _doubleClickTime;
    private readonly int _doubleClickDistanceSq;

    private bool _pressed;
    private bool _moved;
    /// <summary>今回の押下が連続クリックの何回目か(1 始まり)</summary>
    private int _clickCount;
    private int _pressX;
    private int _pressY;
    private DateTime _pressUtc;
    private DateTime? _lastPressUtc;
    private int _lastPressX;
    private int _lastPressY;

    public DragSelectionDetector(int dragThresholdPx, TimeSpan doubleClickTime, int doubleClickDistancePx)
    {
        _dragThresholdSq = dragThresholdPx * dragThresholdPx;
        _doubleClickTime = doubleClickTime;
        _doubleClickDistanceSq = doubleClickDistancePx * doubleClickDistancePx;
    }

    /// <summary>イベントを1件流し、選択が完了したときだけその位置を返す。</summary>
    /// <param name="cursorIsIBeam">押下時点のカーソルが I ビームか(押下以外では無視)</param>
    public SelectionCompleted? Feed(MouseEventKind kind, int x, int y, bool cursorIsIBeam, DateTime nowUtc)
    {
        switch (kind)
        {
            case MouseEventKind.LeftDown:
                if (!cursorIsIBeam)
                {
                    // 文字以外の上での押下。連続クリックの履歴も断ち切る
                    _pressed = false;
                    _lastPressUtc = null;
                    return null;
                }
                bool continuesSeries = _lastPressUtc is { } last
                    && nowUtc - last <= _doubleClickTime
                    && DistanceSq(x, y, _lastPressX, _lastPressY) <= _doubleClickDistanceSq;
                _clickCount = continuesSeries ? _clickCount + 1 : 1;
                _pressed = true;
                _moved = false;
                _pressX = x;
                _pressY = y;
                _pressUtc = nowUtc;
                return null;

            case MouseEventKind.Move:
                if (_pressed && !_moved && DistanceSq(x, y, _pressX, _pressY) >= _dragThresholdSq)
                {
                    _moved = true;
                }
                return null;

            case MouseEventKind.LeftUp:
                if (!_pressed)
                {
                    return null;
                }
                _pressed = false;
                if (_moved)
                {
                    _lastPressUtc = null;
                    return new SelectionCompleted(x, y, SelectionKind.Drag);
                }
                // Windows と同じく、押下から次の押下までの時間で判定する
                _lastPressUtc = _pressUtc;
                _lastPressX = _pressX;
                _lastPressY = _pressY;
                switch (_clickCount)
                {
                    case 2:
                        return new SelectionCompleted(x, y, SelectionKind.DoubleClick);
                    case 3:
                        // Windows と同じく3回で打ち切り。次のクリックは1回目扱い
                        _lastPressUtc = null;
                        return new SelectionCompleted(x, y, SelectionKind.TripleClick);
                    default:
                        return null;
                }

            case MouseEventKind.OtherDown:
            case MouseEventKind.Wheel:
                // 別のボタンやホイールが挟まったら、Windows と同じく連続クリックは仕切り直し
                _lastPressUtc = null;
                return null;

            default:
                return null;
        }
    }

    private static int DistanceSq(int x1, int y1, int x2, int y2)
    {
        int dx = x1 - x2;
        int dy = y1 - y2;
        return dx * dx + dy * dy;
    }
}
