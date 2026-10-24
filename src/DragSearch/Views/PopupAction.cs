namespace DragSearch.Views;

/// <summary>小窓のツールバーで押されたボタン。</summary>
internal enum PopupAction
{
    /// <summary>選択文字を Google 検索する</summary>
    Search,

    /// <summary>選択文字を YouTube で検索する</summary>
    YouTube,

    /// <summary>選択文字をクリップボードへ残す</summary>
    Copy,

    /// <summary>選択範囲をクリップボードの内容で置き換える</summary>
    Paste,
}
