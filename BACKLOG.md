# BACKLOG

スコープ外だが拾う価値のある項目。消化は `/backlog`。

## 運用

- [ ] 配布 zip の作成を自動化する。v0.1.0 は手作業(自己完結の単一 exe を publish → zip → `gh release create`)。タグの push で GitHub Actions が zip を作って Releases に載せる形にすれば `/release` だけで済む。README の zip 名(`DragSearch-v0.1.0-win-x64.zip`)も版ごとに直さずに済む書き方にする (2026-10-06, /wrap F9)
- [ ] 新しい版を出す(`/release`)。配布中の v0.1.0 には YouTube ボタン(b90b584)が入っていないのに、README はボタン4つと説明している (2026-12-22, claude-config の /soudan 試運転で発見)

## 機能

- [ ] 翻訳ボタン: 虫眼鏡の隣に翻訳ボタンを並べ、選択文字を Google 翻訳のページで開く(2026-09-14 の要件確認で見送り)
- [ ] `example.com` のようなスキーム無しのドメインを URL として開くか(現状は検索扱い。誤判定とのトレードオフ)
- [ ] Esc キーで小窓を消す(キーボードフックがもう1本必要。現状は寿命 5 秒とクリックで代替)
- [ ] 選択文字の取得を UI Automation(`TextPattern.GetSelection`)に切り替え、クリップボードを触らずに済ませる。Chrome 138 以降でネイティブ UIA 対応。任意の選択文字が取れるかは未確認。取れないアプリでは Ctrl+C にフォールバック

## 改善候補(`/code-review high` 2026-09-14 で検出、上位 10 件から漏れた分)

- [ ] クリップボードの全形式退避が UI スレッドで同期実行される。大きな画像・ファイル一覧をコピー済みだと検索のたびに UI が止まりうる。サイズ上限を設けるかバックグラウンドで写す
- [ ] `KillRunningApp`(csproj)の `taskkill /F` は `TrayIcon.Dispose` を通らないため、開発中の再ビルドで通知領域に残骸アイコンが溜まる。`taskkill /F` の前に通常終了を試みる等
- [ ] コンソール系アプリ(conhost / Windows Terminal)への Ctrl+C 送信は「選択があればコピー」の挙動に依存している。前面のプロセス名で除外するか、UI Automation 化で回避
- [ ] CLAUDE.md「`App.xaml.cs` は起動処理のみ」と、実装の「起動処理と部品の配線(実行時ハンドラ含む)」の文言差。中継を `SearchCoordinator` へ切り出すか CLAUDE.md の文言を直す
- [ ] 小窓まわりの `Chip` 命名が残っている(`ChipHost` / `ChipBackground` / `MeasureChipSizeDip`)。ボタン1つ時代の名前で、今はツールバー。一部だけ直すと余計にちぐはぐになるので、直すならまとめて(2026-09-16 のレビュー指摘、機能への影響なしで見送り)

## 観測(再現条件不明)

- [ ] ダブルクリックで虫眼鏡がまれに出ない(2026-09-14 ユーザー報告)。同日、許容距離を固定 4px から `SM_CXDOUBLECLK`(150% で 6px)に変更。改善したか要観察。他の候補: 1回目の押下時点でカーソルがまだ I ビームに変わっていない(`GetCursorInfo` の更新タイミング)
