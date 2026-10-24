# アーキテクチャ — DragSearch

## 概要

文字をマウスでドラッグして選択すると Windows 11 風デザインの小さなツールバーがカーソル付近に現れる Windows 常駐アプリ。虫眼鏡をクリックすると選択した文字を Google Chrome で Google 検索し、動画アイコンをクリックすると YouTube 検索し、コピーをクリックすると選択した文字をクリップボードへ残し、貼り付けをクリックすると選択範囲をクリップボードの内容で置き換える。

## 構成図

```mermaid
graph TD
    App[App.xaml.cs<br/>起動・二重起動防止・部品の配線] --> Hook
    App --> Tray[TrayIcon<br/>一時停止 / 自動起動 / 終了]
    Tray --> Startup[StartupRegistration<br/>Run キーへの登録]
    Hook[MouseHook<br/>低レベルマウスフック・専用スレッド] -->|押下 / 移動 / 離す| Detector[DragSelectionDetector<br/>ドラッグ / ダブル・トリプルクリック選択の判定]
    Detector -->|選択が終わった位置| Placement[PopupPlacement<br/>画面内に収まる表示位置]
    Placement --> Popup[SearchPopupWindow<br/>Win11 風ツールバー<br/>虫眼鏡 / YouTube / コピー / 貼り付け]
    Dismiss[PopupDismissPolicy<br/>ツールバーを消す条件] --> Popup
    Theme[ThemeDetector<br/>ライト / ダーク] --> Popup
    Popup -->|虫眼鏡クリック| Grabber[SelectedTextGrabber.GrabAsync<br/>Ctrl+C で選択文字を取得し元に戻す]
    Popup -->|YouTube クリック| Grabber
    Popup -->|コピークリック| Copy[SelectedTextGrabber.CopyAsync<br/>Ctrl+C を送るだけ・書き戻さない]
    Popup -->|貼り付けクリック| Paste[KeyboardShortcut.SendCtrl<br/>Ctrl+V を送る]
    Grabber --> Port[ClipboardPort<br/>Ctrl+C の送信・クリップボードの読み書き]
    Copy --> Port
    Port --> Key[KeyboardShortcut<br/>Ctrl+キー の INPUT 列を組み立てて送る]
    Grabber --> Resolver[SearchTargetResolver<br/>URL ならそのまま / それ以外は Google 検索 URL<br/>ResolveYouTube は常に YouTube 検索 URL]
    Resolver --> Launcher[BrowserLauncher<br/>Chrome を App Paths で解決、無ければ既定ブラウザ]
    Locator[ChromeLocator<br/>レジストリから chrome.exe を探す] --> Launcher
```

## モジュール一覧

「純粋」= OS に触れず、xUnit で直接テストする。「境界」= Win32 API / レジストリ / クリップボード / プロセス起動を薄く包む層で、ロジックを持たない。

| モジュール | 種別 | 責務 |
|---|---|---|
| `App.xaml(.cs)` | 配線 | 名前付き Mutex で二重起動を防ぎ、`ShutdownMode.OnExplicitShutdown` で常駐。フック・検出器・小窓・トレイを組み立てる。メイン画面は持たない |
| `AppInfo.cs` | 定数 | アプリ名。トレイの名前・自動起動のレジストリ値名・ログの保存先に使う |
| `Services/NativeMethods.cs` | 境界 | P/Invoke 宣言の集約。構造体のサイズ(`INPUT` / `MSLLHOOKSTRUCT` / `CURSORINFO` / `MONITORINFO`)はテストで固定する。ずれても例外は出ず、API が false を返して機能だけが静かに死ぬため |
| `Services/MouseHook.cs` | 境界 | `WH_MOUSE_LL` を専用スレッドに張り、メッセージループを回す。コールバックでは座標と「押下時のカーソルが I ビームか」だけを取り、渡された処理を呼ぶ。終了時は `WM_QUIT` を投げてスレッド側で外す |
| `Services/DragSelectionDetector.cs` | 純粋 | 「I ビーム上で押下 → 一定距離以上移動 → 離す」をドラッグ選択、「I ビーム上で短時間に同じ場所を2回(3回)クリック」をダブル(トリプル)クリック選択と判定し、選択が終わった座標を返す。しきい値は `SM_CXDRAG` / `SM_CXDOUBLECLK` / `GetDoubleClickTime` から注入 |
| `Services/PopupPlacement.cs` | 純粋 | カーソル座標・小窓の大きさ・モニターの作業領域から、画面外にはみ出さない表示位置を計算する |
| `Services/PopupDismissPolicy.cs` | 純粋 | 小窓の外での押下・ホイール・表示からの経過時間でアイコンを消すかを判定する |
| `Services/ThemeDetector.cs` | 境界 | レジストリ `Personalize\AppsUseLightTheme` からライト / ダークを読む |
| `Services/ScreenInfo.cs` | 境界 | 座標が属するモニターの作業領域と DPI を返す |
| `Views/PopupAction.cs` | 定数 | ツールバーのどのボタンが押されたか(`Search` / `YouTube` / `Copy` / `Paste`)。小窓が投げ、`App` が振り分ける |
| `Services/KeyboardShortcut.cs` | 純粋 + 境界 | Ctrl+キー のショートカットを前面アプリへ送る。押下・解放の `INPUT` 列を組み立てる `BuildCtrlChord` は純粋でテストする(Ctrl の解放漏れは他アプリを壊すため)。`SendCtrl` が `SendInput` を呼び、途中までしか入らなければ押したキーだけを逆順に解放し直す(入った分を除いて最大3回)。解放しきれたら `InvalidOperationException`、しきれなければ `StuckKeysException` を投げ、`App` がトレイから、押されたままの可能性があるキーを名指しして押し直すよう知らせる。送信関数を差し替えられるので、送り直しの流れもテストする |
| `Views/SearchPopupWindow.xaml(.cs)` | 表示 | 虫眼鏡・YouTube・コピー・貼り付けを横に並べた小窓。`WS_EX_NOACTIVATE` + `WM_MOUSEACTIVATE` → `MA_NOACTIVATE` でクリックしてもフォーカスを奪わない。角丸・影・ライト/ダーク配色。窓は OS の最小幅で横に伸びるためツールバーは左上固定、押下判定はツールバー本体の実測矩形だけで、本体の外は `WM_NCHITTEST` → `HTTRANSPARENT` でクリックを下へ通す |
| `Services/ClipboardPort.cs` | 境界 | `IClipboardPort` とその実装。Ctrl+C の送信(`KeyboardShortcut`)・`GetClipboardSequenceNumber`・WPF の `Clipboard` での全形式の退避・テキストの読み取り・履歴除外印付きの書き戻しを薄く包む。順序や待ち方の判断は持たない |
| `Services/SelectedTextGrabber.cs` | 純粋(境界と時計は注入) | 送った Ctrl+C の結果が出るまで待つ(`SettleTimeout` = 3 秒。変化を見たらすぐ進む)。時間切れや送信の失敗は送った Ctrl+C の取り消しにならないので、待ちきるまで戻らない — 戻ると `App` の在荷フラグが外れ、次の操作が遅れて届くコピーと競合する。`ClipboardPort` で Ctrl+C を送り、`GetClipboardSequenceNumber` の変化を待つ。検索用の `GrabAsync` はテキストを読んだうえで退避しておいた元の内容(全形式)を履歴除外印付きで書き戻す。コピー用の `CopyAsync` は退避も書き戻しもせず、前面アプリが書いた内容をそのまま残す |
| `Services/SearchTargetResolver.cs` | 純粋 | 空白除去・改行の空白化・長さ制限。`http(s)://` の URL ならそのまま、それ以外は `https://www.google.com/search?q=` を組み立てる |
| `Services/ChromeLocator.cs` | 純粋(読取は注入) | App Paths(HKLM → HKCU)の既定値から chrome.exe のパスを解決する |
| `Services/BrowserLauncher.cs` | 境界 | chrome.exe があれば URL を単一引数で渡して起動、無ければ `UseShellExecute` で既定ブラウザに渡す |
| `Services/StartupRegistration.cs` | 純粋(キー操作は注入) | `HKCU\...\CurrentVersion\Run` の値の有無で自動起動を判定・切替する |
| `Services/TrayIcon.cs` | 表示 | Hardcodet.NotifyIcon.Wpf の `TaskbarIcon`。アイコンは Segoe Fluent Icons の検索グリフを実行時に描画する。メニュー: 一時停止 / 自動起動 / 終了 |

## 主要な流れ

1. フックスレッドで `MouseHook` がマウスイベントを受け、その場で `DragSelectionDetector.Feed` を呼ぶ(純粋ロジックなので軽い)。選択完了・小窓外の押下・ホイールだけを UI スレッドへ `BeginInvoke` する
2. UI スレッドで `PopupPlacement` が位置を決め、`SearchPopupWindow` を表示。`PopupDismissPolicy` が消す条件を判定し、寿命タイマーで自動的に閉じる
3. 虫眼鏡クリック → 小窓を隠す → `SelectedTextGrabber.GrabAsync` が Ctrl+C を送って選択文字を取り、元のクリップボードを書き戻す → `SearchTargetResolver` で URL 化 → `BrowserLauncher` が Chrome(または既定ブラウザ)を起動
4. コピークリック → 小窓を隠す → `SelectedTextGrabber.CopyAsync` が Ctrl+C を送り、クリップボードが変わるのを待って終わる(書き戻さないので選択文字が残る)
5. 貼り付けクリック → 小窓を隠す → `KeyboardShortcut.SendCtrl` が Ctrl+V を送る。待つものが無いのでそのまま終わる
6. 3経路とも `App` の同じ在荷フラグで直列化する。クリップボードの退避と書き戻しが重ならないようにするためと、Ctrl の押下・解放が入れ子にならないようにするため

## 設計判断の記録

- 2026-09-14: プロジェクト作成。C# / WPF / .NET 10 + xUnit + dotnet format を採用(windows-app テンプレート)
- 2026-09-14: 初期設計
  - 選択文字は、アイコンを出す時点ではなく**アイコンをクリックした時点**で取得する。ドラッグのたびにクリップボードを触ると、元の内容を上書きし、クリップボード履歴ツールにも毎回記録されるため
  - アイコンの小窓はフォーカスを奪わない(`WS_EX_NOACTIVATE`)。奪うと Ctrl+C の送り先が自分の小窓になり、前面アプリの選択文字を取れない。`WS_EX_NOACTIVATE` だけではクリック起因のアクティブ化を防げない(複数の二次情報で一致)ため、`WM_MOUSEACTIVATE` に `MA_NOACTIVATE` を返す処理も入れる
  - ウィンドウ移動・範囲選択・お絵描きなど文字選択以外のドラッグでアイコンが出ないよう、押下時のマウスカーソルが I ビームかどうかで絞る。`GetCursorInfo().hCursor` と `LoadCursor(NULL, IDC_IBEAM)` の比較がプロセスをまたいで成り立つことは Microsoft の一次資料には明記されていない(経験的に広く使われる手法)。Chromium は I ビームにシステム標準カーソルを使う(2018年頃のソースで確認)。実機で検証する
  - Win11 風の見た目は、`AllowsTransparency` の透明ウィンドウに角丸の `Border` と影を描いて作る(`DWMWA_WINDOW_CORNER_PREFERENCE` は Win10 非対応で、透明ウィンドウとの相性報告もあるため使わない)。アイコンは Segoe Fluent Icons の検索グリフ(U+E721)
  - Chrome はこの PC ではレジストリ `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe` に `C:\Program Files\Google\Chrome\Application\chrome.exe` として登録済み(2026-09-14 確認)
- 2026-09-14: 実装時の判断
  - 検出ロジックはフックスレッドで直接実行する。マウス移動は毎秒数百回来るため、全部を UI スレッドへ投げると無駄が多い。`LowLevelHooksTimeout`(約300ms)を超えないよう、コールバックでは純粋ロジック以外を呼ばない
  - ダブルクリックは低レベルフックに `WM_LBUTTONDBLCLK` が来ないため、`GetDoubleClickTime()` 以内に近い位置で2回目の押下が来たことで判定する。3回目(行選択)も発火し、Windows と同じく3回で打ち切る(2026-09-14 追加)
  - URL の判定は `http://` / `https://` で始まる絶対 URL のみ。`example.com` のようなスキーム無しは検索扱い(誤判定を避けるため)
  - 検索語は 500 文字で切り詰める。Google 側の公式な上限は見つからなかった(実装者の裁量)
  - Chrome へは完成した URL 1本を `ArgumentList` の単一要素で渡す。選択文字は `Uri.EscapeDataString` で全てパーセントエンコードされるため、`--switch` として解釈される余地はない
  - クリップボードの書き戻しには `ExcludeClipboardContentFromMonitorProcessing` 形式を同梱し、Win+V 履歴に重複が残らないようにする。ただし Ctrl+C で前面アプリが書いた内容自体が履歴に残るのは避けられない(他プロセスの書き込みを事後に除外する API は無い)
  - 自動起動は `Environment.ProcessPath` を登録する。`dotnet run` 中に有効化すると開発用の出力パスが入るので、配布版を置いてから切り替える(CLAUDE.md の注意)
  - トレイアイコンは Hardcodet.NotifyIcon.Wpf 2.0.1(ClipFlow で実績あり。承認済み)。.ico ファイルを持たず、グリフを実行時に描画する
  - 選択文字の取得は初版では Ctrl+C 方式のみ。UI Automation 方式は Chrome 138 以降でネイティブ対応になったが、任意の選択文字が `TextPattern.GetSelection()` で取れるかは未確認のため BACKLOG へ
  - クリップボードの退避は形式ごとに自前の `DataObject` へ写す(画像・ファイル一覧も戻せるように)。クリップボードの変化を待つ基準のシーケンス番号は退避の**後**に取る(退避の読み取り自体が遅延レンダリングで番号を進めうる。codex レビュー指摘)
- 2026-09-14: 小窓の幅の問題(実機で実害確認、`/dev` 工程5)
  - WPF の `Window` は生成時に届く `WM_GETMINMAXINFO` の OS 既定値(`SM_CXMINTRACK`、150% で 198px = 132 DIP)を内部フィールドにキャッシュし、以後 `Math.Max(MinWidth, キャッシュ)` を強制する(dotnet/wpf `Window.WmGetMinMaxInfo` / `GetWindowMinMax`)。`MinWidth`、`AddHook` での `WM_GETMINMAXINFO` 書き換え、`WS_POPUP` への変更、表示後の `SetWindowPos` はいずれも効かなかった(3方針失敗 → 一次資料で根本原因を確認)
  - 対処: 窓が横に伸びるのは許容し、虫眼鏡を窓の左上に固定配置、押下判定の `Bounds` は虫眼鏡本体の実測位置(`Chip.PointToScreen`)だけにする。伸びた透明部分は `WM_NCHITTEST` で `HTTRANSPARENT` を返してクリックを下のアプリへ通す(`AllowsTransparency` だけでは Win32 のヒットテストは窓の矩形全体に当たる。`/code-review` 指摘)。これで「本体の外の押下 = 閉じる」と辻褄が合う。`Popup` への置き換えは NOACTIVATE と DPI の扱いが未確認で見送り
  - ドラッグ開始距離とダブルクリックの許容距離は固定値でなく `SM_CXDRAG` / `SM_CXDOUBLECLK` を使う(DPI 込みの物理ピクセルで返る。固定 4px は 150% でダブルクリックを取りこぼした)

- 2026-09-16: コピーボタンの追加(`/dev` L判定 — クリップボードの上書きに触るため)
  - 小窓を「1つの角丸ボタン」から「角丸の器に2つのボタンを並べたツールバー」に変える。虫眼鏡は左のまま位置を変えず、コピーを右に足す。BACKLOG の翻訳ボタンも同じ器に並べられる形にしておく
  - コピーはクリップボードの退避も書き戻しもしない。書き戻すとコピーした意味が消えるため。履歴除外印(`ExcludeClipboardContentFromMonitorProcessing`)も付けない — ユーザーが明示的にコピーした内容は Win+V の履歴に残るのが正しい
  - コピーでも `GetClipboardSequenceNumber` の変化を待ってから終わる。待たずに戻すと、直後の検索クリックがコピー完了前のクリップボードを退避し、書き戻しでコピー内容を消しうる
  - コピーする文字は整形しない(検索側の空白除去・改行の空白化・500文字切り詰めは通さない)。ユーザーが選んだものがそのまま貼れることを優先する
  - 押下判定の矩形はツールバーの器全体。ボタン間の隙間を押しても小窓は閉じないが、何も起きない(器の中は「小窓の中」として扱うほうが `PopupDismissPolicy` と辻褄が合う)
  - コピー完了の通知は出さない(要件確認でユーザーが選択)。Windows 自身の選択ツールバーも無言のため
- 2026-09-16: 貼り付けボタンの追加(`/dev` L判定 — ユーザーの文書の選択範囲を上書きするため)
  - 貼り付けは Ctrl+V を送るだけにする。クリップボードを読んで自前で流し込むと、書式付きテキスト・画像・ファイルなど非テキストの貼り付けができなくなり、アプリごとの貼り付け挙動(エディタの整形など)も再現できない
  - ツールバーが出るのは文字を選択したときだけなので、貼り付けは常に選択範囲の置き換えになる。これは Ctrl+V 本来の挙動で、取り消しは各アプリの Undo に任せる
  - クリップボードが空でもボタンは灰色にしない。判定のために選択のたびにクリップボードを開くことになり、他アプリと競合しうる。空なら Ctrl+V が何もしないので実害が無い
  - Ctrl+C の送信部分を `KeyboardShortcut` へ切り出し、Ctrl+V と共通化する。`INPUT` 列の組み立てだけを純粋関数にしてテストで固定する。Ctrl の解放が漏れると前面アプリが Ctrl 押しっぱなしの状態に取り残されるため、順序と解放をテストで保証する
  - `SendInput` が途中までしか入らなかったときは、実際に押したキーだけを逆順に解放する。1つも入っていないときは**何も送らない** — 戻すものが無いうえ、ユーザーが物理的に Ctrl を押している最中だと、余分な解放が進行中の操作(エクスプローラーの Ctrl+ドラッグなど)を横から終わらせてしまうため(レビュー指摘)
  - **貼り付けは成否を自分で確かめられない**(割り切り)。検索とコピーは `GetClipboardSequenceNumber` の変化という外からの合図で「起きたか」を判定できるが、Ctrl+V にはそれが無い。送れたことと、送り先が期待どおりに解釈したことは別で、何も起きなかった場合と意図しない文脈で起きた場合が同じ経路(無例外・ログ無し)になる。小窓が出るのは押下時のカーソルが I ビームのときだけなので送り先は文字入力欄に限られやすいが、保証ではない。取り消しは貼り付け先アプリの Ctrl+Z に委ねる(レビュー指摘)

- 2026-09-16: キー解放の送り直しの失敗(codex の敵対的レビューで指摘、`/dev` L判定 — 修飾キーが押しっぱなしで残ると、以後の入力が意図しないショートカットになり前面アプリのデータを壊しうる)
  - 解放の送り直しも `SendInput` の戻り値を見て、入らなかった分だけを最大3回送り直す。間を空けない(UIPI などの恒常的な拒否は待っても変わらず、一時的な失敗ならすぐ入る)
  - それでも解放しきれなければ `StuckKeysException` を投げ、トレイの通知で、押されたままの可能性があるキーを**全部名指しして**押して離すよう伝える。物理キーを押して離せば OS 側の押下状態は戻る。当初は Ctrl だけを案内していたが、押下が2つ入って止まると C や V も残り、Ctrl だけを押し直しても解けない(2026-09-17 codex の後追いレビューで指摘)
  - 後続の操作は止めない。次のショートカット送信は最後に Ctrl と、そのとき送ったキーの解放を送るので、Ctrl の押しっぱなしは解ける。前回残った C/V が解けるのは次も同じキーを送ったときだけなので、そちらは通知の案内に頼る。止めても解ける機会を奪うだけで、いつ解除してよいかを知る確かな手段も無い

- 2026-09-16: 遅れて届く Ctrl+C との競合(codex の敵対的レビューで指摘、`/dev` L判定 — ユーザーのクリップボードの内容が失われる)
  - 指摘: コピーが 500ms の待ちを過ぎると `CopyAsync` が戻って在荷フラグが外れ、直後の検索が古い内容を退避する。その後にコピーが届くと、検索はそれを自分の Ctrl+C の結果と取り違えて読み、退避した古い内容を書き戻す。明示的にコピーした内容が消え、検索語も取り違える
  - 同じ原因の穴が他に2つあった。検索自身の Ctrl+C が 500ms を過ぎて届くと書き戻しが行われず、元のクリップボードが失われる。送信が例外で終わったときの書き戻しは、途中まで届いたコピーより先に走ると上書きされて無効になる。どれも「時間切れや失敗は、送った Ctrl+C の取り消しにはならない」ので、1つの規則で直す: **送った Ctrl+C の結果が出るまで(変化を見るか、3 秒過ぎるまで)取得処理から戻らない**。在荷フラグが立ったままなので、次の操作はその間始まらない
  - 3 秒にした理由: 大きな範囲のコピーやリモートデスクトップ越しの Ctrl+C は 1 秒を超えうる。代わりに、選択が無いときや Ctrl+C に反応しないアプリでは、操作が空振りしたまま 3 秒間ツールバーのクリックを受け付けない(小窓は消えずに残るので押し直せる)。どちらとも見分ける手段は無く、待つ以外の正しい方法が無い。3 秒を過ぎて届くコピーとは今でも競合しうる
  - 待っている間に、ユーザーが別のアプリで手動コピーすると、それを結果と取り違える。以前から 500ms の範囲ではあったことで、待ちが長くなった分だけ起きやすくなるが、ツールバーを押した直後の数秒に手でコピーする場面はまれとして許容する
  - テストで再現できるよう、OS に触れる部分を `ClipboardPort` に切り出し、時計(現在時刻と待機)も注入した。テストでは偽の時計を進めながら、指定した遅れで届く偽のクリップボードで競合を再現する
  - 待っている間にトレイから終了すると、続き(検索の書き戻し)が走らないままプロセスが終わり、遅れて届いたコピーで元の内容が失われうる(境界値・失敗系のレビューで指摘)。待ちが 3 秒に伸びて起きうる時間は長くなったが、許容する。失われるのは Ctrl+C が遅れて届く場合だけで、旧実装はその場合に終了しなくても毎回元の内容を失っていたため、全体として失う場面は減っている。取得中の終了を処理の後まで遅らせる手もあるが、テストできない配線が増える割に、遅いコピーの数秒の間に終了を選ぶ場面はまれなので見送る

## 未決事項

- I ビーム判定が、Chrome など独自描画のアプリでも期待どおり取れるか(要実機検証)
- Ctrl+C で取得した選択文字が ClipFlow などのクリップボード履歴に記録される問題(ClipFlow は除外印を見ていない。UI Automation 方式で根本解決するか、ClipFlow 側で除外印を尊重するか)
- Esc キーでアイコンを消すにはキーボードフックがもう1本要る(初版では寿命タイマーとクリックで代替)
- ダブルクリックで虫眼鏡がまれに出ない(再現条件不明。BACKLOG に観測記録)
- 2026-10-24: YouTube 検索ボタンを追加。虫眼鏡の右隣(動画 U+E714)。取得は虫眼鏡と同じ `GrabAsync`、URL 化だけ `SearchTargetResolver.ResolveYouTube` で分ける。URL を選んでも YouTube の検索語として扱う(YouTube 上で開きたい場面は虫眼鏡側で足りる)。検索先は `youtube.com/results?search_query=`
