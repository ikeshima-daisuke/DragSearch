# DragSearch

![メモ帳で「セレンディピティ」を選ぶと、すぐ右下に虫眼鏡・コピー・貼り付けの3つのボタンが並んだツールバーが出ている](docs/images/toolbar.png)

Windows で文字をドラッグして選ぶと、カーソルのそばに小さなツールバーが出る。ボタンは4つで、虫眼鏡は Chrome で Google 検索、動画のアイコンは YouTube 検索、コピーはクリップボードへ、貼り付けは選択範囲をクリップボードの中身で置き換える。特定のアプリ専用ではなく、Windows 全体のマウス操作を見て動く。

Mac の [PopClip](https://www.popclip.app/) に近いものを Windows でも使いたくて作った。PopClip ほど多機能ではなく、選んだ文字をすぐ検索することに絞ってある。

常駐アプリなのでメイン画面は無い。起動するとタスクトレイに虫眼鏡のアイコンが出るだけ。

## 動作環境

Windows 11 で動かしている。Windows 10 は試していない(ボタンのアイコンに Windows 11 標準のフォント Segoe Fluent Icons を使っているので、10 では表示が崩れるかもしれない)。

## 入れ方

[Releases](https://github.com/ikeshima-daisuke/DragSearch/releases) から `DragSearch-v0.1.0-win-x64.zip` をダウンロードして、好きな場所に展開する。中の `DragSearch.exe` を起動すればトレイに常駐する。インストーラーは無く、.NET を別に入れる必要もない。

電子署名をしていないので、初回の起動で「Windows によって PC が保護されました」という青い画面が出ることがある。「詳細情報」を押すと「実行」ボタンが出るので、それで起動できる。

PC 起動時に立ち上げたいときは、トレイアイコンの右クリックメニューで「Windows 起動時に自動起動」を入れる。そのとき動いている exe の場所が `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` に登録されるので、置き場所を決めてから入れること。

やめるときは、トレイメニューで自動起動を外してから「終了」し、展開したフォルダーを消す。エラーが起きたときだけ `%LOCALAPPDATA%\DragSearch\error.log` に記録が残る。また、起動時に部品の一部(8MB ほど)が `%TEMP%\.net\DragSearch` に展開される。気になるならこの2つも消す。

### ソースからビルドする

.NET 10 SDK が要る。

```powershell
git clone https://github.com/ikeshima-daisuke/DragSearch.git
cd DragSearch
dotnet publish src/DragSearch/DragSearch.csproj -c Release -r win-x64 --self-contained false -o "$env:LOCALAPPDATA\Programs\DragSearch"
```

この形で作った exe は、動かす PC に [.NET 10 デスクトップ ランタイム](https://dotnet.microsoft.com/download/dotnet/10.0) が要る。

## 使い方

文字をドラッグして選ぶか、単語をダブルクリック(行ならトリプルクリック)すると、カーソルの右下にツールバーが出る。出るのはマウスカーソルが文字入力用の I 字型になっている場所で操作したときだけで、ウィンドウの移動や範囲選択のドラッグでは出ない。

虫眼鏡を押すと、選んだ文字で Google 検索する。選んだ文字が `http://` か `https://` で始まっていれば、検索せずにそのページを開く。Chrome が見つからなければ既定のブラウザを使う。

動画のアイコン(虫眼鏡の右隣)を押すと、選んだ文字で YouTube 検索する。こちらは URL を選んでいても開かず、検索語として扱う。

コピーは選んだ文字をそのままクリップボードへ入れる。完了の通知は出ない。

貼り付けは Ctrl+V を送るのと同じで、選んでいた範囲がクリップボードの中身に置き換わる。やり直したければ、貼り付け先のアプリで Ctrl+Z。

ツールバーは、ほかの場所をクリックするか、ホイールを回すか、5 秒たつと消える。トレイメニューには一時停止と終了もある。

## 仕組みと、知っておいてほしいこと

選んだ文字は、ボタンを押した瞬間に前面のアプリへ Ctrl+C を送って取ってくる。検索のときはクリップボードの元の中身を退避しておき、文字を読んだあとで書き戻す。ただ、Windows のクリップボード履歴(Win+V)には、このとき前面アプリがコピーした文字が残る。他のアプリが書いたものを後から履歴から消す方法が無いため。

ボタンを押しても何も起きなかった場合(何も選ばれていなかった、そのアプリが Ctrl+C に反応しない、など)は、約 3 秒間ボタンが反応しない。遅いアプリのコピーが後から届くのを待っている。待たずに次の操作を受け付けると、遅れて届いたコピーと取り違えて、クリップボードの中身を消してしまうおそれがある。ツールバーは消えずに残るので、少し待ってから押し直してほしい。

コマンドプロンプトや Windows Terminal では、Ctrl+C は「選択があればコピー、無ければ実行中の処理の中断」として働く。ボタンを押すまでに選択が外れていると中断になってしまうので、ターミナルの上では使わないほうが安全。

貼り付けは、送った Ctrl+V が実際に効いたかどうかをアプリ側から確かめる手段が無い。何も起きなくてもエラーは出ない。

## 開発

```powershell
dotnet test      # テスト(xUnit)
dotnet format    # 整形
```

C# / WPF / .NET 10。マウスの監視は低レベルマウスフック(`WH_MOUSE_LL`)、キー送信は `SendInput`。OS に触れる部分は薄いクラスに分け、判定ロジックはテストで固めてある。構成と設計の判断は [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) にまとめた。うまくいかなかった方法とその理由も書いてある。

ビルドの直前に、同じ名前で動いている `DragSearch.exe` を自動で終了させている(起動中の exe がロックされてビルドが失敗するのを防ぐため)。常駐させている exe もビルドのたびに落ちるので注意。

このアプリは [Claude Code](https://claude.com/claude-code) と一緒に作った。`CLAUDE.md`、`BACKLOG.md`、`docs/meta/`、`.claude/` は、そのときの AI への指示や作業メモをそのまま残したもの。作者の手元にある設定(`~/.claude/` のスキルやスクリプト)を前提にしているので、別の環境ではその部分は動かない。

## ライセンス

[MIT](LICENSE)

トレイアイコンに [Hardcodet.NotifyIcon.Wpf](https://github.com/hardcodet/wpf-notifyicon)(MIT)を使っている。
