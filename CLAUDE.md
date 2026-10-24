# DragSearch

文字をマウスでドラッグして選択すると Windows 11 風デザインの小さなツールバーがカーソル付近に現れ、虫眼鏡をクリックすると選択した文字を Google Chrome で Google 検索し、動画アイコンをクリックすると YouTube 検索し、コピーをクリックするとクリップボードへ入れ、貼り付けをクリックすると選択範囲をクリップボードの内容で置き換える Windows 常駐アプリ。

## 開発フロー(必須)

新機能・修正・バグ修正は必ず `/dev` スキル経由で進めること:
**要件確認 → テスト先行 → 実装 → 動作確認 → コミット** を基本線に、変更の規模・リスクに応じて設計(ARCHITECTURE.md更新)・コードレビュー・codexレビューが加わる。分類基準(S/M/L)は `/dev` スキルの定義に従う。

- テストのないコードをコミットしない(ビルド/テスト失敗中の `git commit` はhookがブロックする)
- 構造(クラス追加・責務変更)を変えたら docs/ARCHITECTURE.md を同じコミットで更新する
- 一区切りついたら `/daily` で整備チェックを実行する

## コマンド

| 操作 | コマンド |
|---|---|
| 依存復元 | `dotnet restore` |
| 実行 | `dotnet run --project src/DragSearch/DragSearch.csproj` |
| テスト | `dotnet test` |
| カバレッジ | `dotnet test --collect:"XPlat Code Coverage"` |
| 整形 | `dotnet format` |

## 構成

- `DragSearch.slnx` — ソリューション(`src/` と `tests/` の2プロジェクト)
- `src/DragSearch/` — 本体(WPF)。`App.xaml.cs` は起動処理のみ、Window の code-behind は表示のみでロジックを持たない
- `tests/DragSearch.Tests/` — xUnit。テストクラスは対象クラスと1:1対応(`Foo.cs` ↔ `FooTests.cs`)
- `docs/ARCHITECTURE.md` — 構成図(mermaid)と設計判断の記録

## 環境修正の二重反映ルール(重要)

この開発環境はテンプレート `~/.claude/templates/windows-app/` から生成されている。hook・CLAUDE.md 等テンプレート由来の環境を修正するときは、`/dev` スキルの「環境修正の二重反映ルール」に従い、テンプレート側への反映要否を判断して完了報告に明記すること。

## ルール

- Nullable 参照型は有効。警告を放置しない。公開メンバーには XML ドキュメントコメント(`/// <summary>`)
- ロジックは Window / XAML から切り離したクラスに置き、xUnit でテストする。Win32 API(P/Invoke)・レジストリ・クリップボード・プロセス起動などの OS 境界は薄いラッパークラスに隔離し、ロジック側はインターフェース越しに使ってテストでは差し替える
- `internal` の型もテストから参照できる(`AssemblyInfo.cs` の `InternalsVisibleTo`)。テストのためだけに `public` にしない
- **ビルドの直前に、実行中の同名 exe は自動で終了される**(csproj の `KillRunningApp`。起動中の exe がロックされてビルドが失敗するのを防ぐため)。コミット前 hook の `dotnet test` もビルドを伴うので、手元で起動中のアプリ(同名なら配布版も)が落ちる
- `.cs` は Edit / Write のたびに hook が `dotnet format whitespace` で整形する。改行コードは `.editorconfig` で CRLF に統一している(未指定だと書き換えた行だけ CRLF になり混在する)
- 設定値・APIキーはコードに埋め込まず環境変数または `.env`(gitignore済み)に置く

## このマシンでの制約

- Bash ツールから PowerShell を呼ぶと拒否される。`tasklist` / `taskkill` / `reg` / `dotnet` などを直接使う(`reg` の `/ve` 等のスラッシュ引数は Git Bash がパスに変換するので `MSYS_NO_PATHCONV=1` を付ける)
- 自作 exe はスタートメニューに未登録のため computer-use で操作許可を付与できない。GUI の検証はログ・保存データなど副作用で間接的に行うか、ユーザーに操作してもらう
- ただしフックはグローバルなので、許可済みのメモ帳で文字をドラッグすれば虫眼鏡は出せる(自分で発火できる)。小窓自体はクリックできないが、クリックが「Dragsearch に着地する」と拒否されるかどうかで、その座標に小窓があるか(ヒットテストが通るか)を判定できる。小窓のクリック→検索の確認だけユーザーに頼む(2026-09-14、位置ずれと WM_NCHITTEST の実機検証に使用)
  - **判定クリックはドラッグと同じ `computer_batch` に入れる**。小窓の寿命は 5 秒で、ツール呼び出しを分けると往復の間に消えて「当たらなかった」と誤読する(2026-09-16)
  - ドラッグは `mouse_move` → `wait`(0.5〜1秒)→ `left_click_drag` の順で行い、2回目以降は先に本文の空き部分をクリックして前の選択を外す。直前の操作の状態が残っていると小窓が出ないことがある(2026-09-16 に出たり出なかったりし、2026-10-06 にこの順で3回とも出た)
- computer-use の `type` はクリップボード経由で入力し、ユーザーのクリップボードを上書きする(2026-10-06 実害)。メモ帳に文字を用意するときは、テキストファイルを書いて `cmd //c start "" notepad.exe <パス>` で開く
- computer-use の撮影では DragSearch の小窓が黒く塗られる(許可外のアプリとして隠される)。小窓入りの画像が要るときは、DPI 対応にした Python(`ctypes.windll.shcore.SetProcessDpiAwareness(2)` と Pillow の `ImageGrab.grab()`)を `run_in_background` で起動して1秒おきに数枚撮らせ、その間にドラッグする。物理ピクセル(3840×2160)で撮れるので、computer-use の座標(1456×819 の枠)からは約2.64倍で換算して切り出す(2026-10-06、README の画像をこれで撮った)
- 上記 `KillRunningApp` はプロセス名だけで対象を探すので、自動起動用に別の場所へ置いた配布版も同名なら落とす。`dotnet build` / `dotnet run` の後は配布版が落ちていないか確認する。自動起動の登録先は `dotnet run` の Debug 出力ではなく配布版の exe にする(`Environment.ProcessPath` をそのまま登録すると開発中の一時パスが入り、次のビルドで消える)
- 配布版は `%LOCALAPPDATA%\Programs\DragSearch` に置き、README の `dotnet publish` で上書き更新する。落ちたら `cmd /c start "" "%LOCALAPPDATA%\Programs\DragSearch\DragSearch.exe"` で起動し直す
- このマシンの自動起動は2経路ある(2026-09-16)。レジストリ `HKCU\...\Run` の `DragSearch`(トレイメニューで切替)と、スタートアップ フォルダーの `DragSearch.lnk`(レジストリだけでは再起動後に立ち上がらないことがあったため追加)。トレイメニューをオフにしてもショートカット側は残るので、止めるときは両方外す。二重に起動しても2つ目は二重起動防止で即終了する

## Win32 の落とし穴(ClipFlow で実害確認済み)

- 低レベルフック(`WH_MOUSE_LL` / `WH_KEYBOARD_LL`)は UI スレッドではなく専用スレッドに置き、コールバック内で重い処理をせず非同期に回す。UI スレッドに置くと処理が `LowLevelHooksTimeout`(約300ms)を超えた時点で Windows に黙って外される
- `SendInput` の `INPUT` 構造体の共用体は MOUSEINPUT を含めて x64 で 40 バイトにする。KEYBDINPUT だけだと 32 バイトになり、SendInput が無言で失敗する。構造体サイズはテストで固定する
- 自分がクリップボードに書き込んだ変化を見分けるときは、bool フラグではなく `GetClipboardSequenceNumber` で識別する(「次の通知を1回無視」方式は、通知が来ないとフラグが立ちっぱなしになり本物のコピーを取りこぼす)
