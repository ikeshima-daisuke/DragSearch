namespace DragSearch.Services;

/// <summary>小窓を消すかの判定に使うイベントの種類。</summary>
internal enum PopupEventKind
{
    /// <summary>左右中いずれかのボタン押下。座標つき</summary>
    MouseDown,
    Wheel,
    /// <summary>寿命タイマーの刻み</summary>
    Tick,
}

/// <summary>小窓向けのイベント。座標は物理ピクセルの画面座標。</summary>
internal readonly record struct PopupEvent(PopupEventKind Kind, int X, int Y);

/// <summary>小窓の外での押下・ホイール・寿命切れでアイコンを消す。OS に依存しない。</summary>
internal static class PopupDismissPolicy
{
    public static bool ShouldDismiss(PopupEvent e, PixelRect popupBounds, DateTime shownAtUtc, DateTime nowUtc, TimeSpan lifetime)
    {
        return e.Kind switch
        {
            PopupEventKind.MouseDown => !popupBounds.Contains(e.X, e.Y),
            PopupEventKind.Wheel => true,
            PopupEventKind.Tick => nowUtc - shownAtUtc >= lifetime,
            _ => false,
        };
    }
}
