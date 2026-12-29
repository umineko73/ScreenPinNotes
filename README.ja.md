# ScreenPinNotes

[English](README.md) | 日本語

[![license](https://img.shields.io/github/license/umineko73/ScreenPinNotes)](LICENSE)
[![platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)](#はじめに)
[![.NET](https://img.shields.io/badge/.NET-8-512BD4)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![version](https://img.shields.io/github/v/release/umineko73/ScreenPinNotes?label=version&color=2ea043)](https://github.com/umineko73/ScreenPinNotes/releases/latest)

予定、チェックリスト、写真をデスクトップに。ScreenPinNotesは、Markdownと画像を使えるWindows用の付箋アプリです。付箋はローカルファイルに自動保存されます。

[ダウンロード](https://github.com/umineko73/ScreenPinNotes/releases) · [操作ガイド](docs/guide.ja.md) · [使用例](#外部ファイルの使用例) · [変更履歴（英語）](CHANGELOG.md)

## デスクトップに合わせた付箋

色やアイコンでメモを見分け、必要な付箋を手前に固定。タイトルバーを隠したり、1行に折りたたんだり、半透明にしたりして、作業スペースに合わせて置けます。

### ライトモード

Markdown、ファイルを添付したチェックリスト、写真、draw.ioの図、自動更新されるログを並べた日本語の表示例。付箋の色はテーマに関係なくライト11色・ダーク11色から選べ、アプリのライト/ダークを切り替えると、付箋はパレットの同じ列の対の色に切り替わります（カスタム色はそのまま）。背景色とアクセント色を自由に決めるカスタム配色も使えます。

![ライトモードの日本語表示。Markdown、ファイルを添付したチェックリスト、写真、draw.ioの図、折りたたんだ付箋、半透明の付箋、自動更新されるログ](docs/note_light_ja.png)

### ダークモード

暗いデスクトップに合わせた配色。画像だけを表示する付箋も使えます。付箋は対のダーク色に切り替わります。背景を透明にした draw.io の図は、暗い付箋では明るい台紙に載せて表示します。テーマと言語は設定から変更できます。

![ダークモードの日本語表示。同じ付箋を暗い色と明るい文字で表示し、draw.ioの図は明るい台紙に載せて表示](docs/note_dark_ja.png)

## 主な機能

| 機能 | できること |
| --- | --- |
| Markdown | 見出し、太字、斜体、取り消し線、リスト、引用、コード、表、リンクを表示 |
| チェックリスト | 閲覧中でもクリックで完了・未完了を切り替え |
| 画像 | 画像の貼り付けや画像ファイルのドロップで保存・表示。拡大縮小、画像に合わせた付箋サイズの調整、絵・ファイルとしてのコピー |
| draw.io | 図面を埋め込んだ PNG や `.drawio` を右クリックして draw.io で編集。保存すると付箋の絵も自動で入れ替わります |
| ファイル | 画像以外のファイルをドロップすると、エクスプローラーと同じアイコンの札として並び、クリックで開けます。Shift 付きならコピーせず元の場所を指します |
| プログラムの実行確認 | リンクや札からプログラム、スクリプト、ショートカットを開く前に、ファイル名とフルパスを示して確認 |
| 表のやり取り | Excelから表を貼り付け、Markdownの表をExcel向けにコピー |
| 見た目の調整 | 色、フォント、アイコン、透明度、角丸、枠、タイトルバーの表示を変更 |
| よく使うアイコン | アイコン選択欄を開くと、よく使うアイコン（初期は10個）が1列に並びます。右端の「∨」で全カテゴリーの一覧を広げ、タブで分類へ移動できます。一覧の「よく使うを編集」でアイコンを押すと登録・解除できます |
| 配置 | 最前面へのピン止め、折りたたみ、画面端や付箋へのスナップ、重なり順の保存 |
| マルチモニタ | 解像度の変更やモニタの取り外しで画面外に出る付箋を、今映せるモニタへ一時的に寄せる。構成が戻れば元の位置へ戻る |
| リマインダー | 一度だけ・毎日・毎週（第n週の指定も可）・毎月（最終日も可）の通知。次の日時を付箋に表示。時間が来たら、付箋を目立たせる・Windows の通知（付箋の本文つき）・サウンド・スヌーズ付きの通知ウィンドウで知らせる。非表示の付箋も知らせるか選べる |
| 付箋一覧 | 検索、表示・非表示の切り替え、重なり順やリマインダーの管理 |
| 外部ファイル | `.md` / `.txt` / `.log` を読み取り専用の付箋として開き、ファイルの変更を反映（開いたまま追記され続けるログにも追従。最短更新間隔を設定可能。変更通知が届かないネットワーク共有も定期確認で追従）。`.log` は既定で tail モードになり、末尾N行だけをプレーンテキストで表示して常に最新行へ自動スクロール |
| ローカル保存 | 本文はMarkdown、設定はJSON。zipバックアップの書き出し・取り込み |

## 外部ファイルの使用例

`.md` / `.txt` / `.log` ファイルを付箋として開くと、ファイルが変わるたびに付箋の表示も変わります。これを使った例を紹介します。

### 付箋をちいさな表示板にする

スクリプトに `.md` を書き出させると、今の状態を付箋に出しておけます。たとえば、AI が返事を待っているかが、色の丸で分かります。

![AI の状態を出した付箋。折りたたむと色の丸だけの1行、開くと会話ごとに1行](examples/ai-status-note/status-note.png)

| 例 | 出せるもの |
| --- | --- |
| [AI Status Note](examples/ai-status-note/README.ja.md)（試作） | Claude Code、Codex、GitHub Copilot CLI、OpenCode の状態 |
| [Orca Status Note](examples/orca-status-note/README.ja.md) | Orca で動いている全 AI の状態 |

ビルドやバックアップの結果なども、`.md` に書き出せば同じように出せます。

### ログを見張る

`.log` ファイルを開くと、末尾の行を文字のまま表示し、いつも最新の行まで自動でスクロールします。`INFO`、`WARN`、`ERROR` などのレベルは色分けされます。新しい行に `ERROR` か `FATAL` があると、付箋が赤く光って知らせます。

![バックアップのログを追う付箋。INFO は緑、WARN は橙、ERROR は赤](docs/log-note.png)

`.txt` など、ほかの拡張子のログは、付箋の右クリックメニューで tail モードに切り替えます。詳しくは[操作ガイド](docs/guide.ja.md#トレイ設定外部ファイル)にあります。

## はじめに

Windows 10以降・x64対応。インストールは不要です。

1. [Releases](https://github.com/umineko73/ScreenPinNotes/releases)からzipをダウンロードし、展開します。
2. `ScreenPinNotes.exe` を起動します。
3. `Ctrl+Alt+N`、またはトレイアイコンの右クリックメニューから付箋を作成し、そのまま入力します。`Ctrl+Alt+Shift+N` でクリップボードの文字・画像から付箋を作れます。

| 配布ファイル | 実行環境 |
| --- | --- |
| `ScreenPinNotes-x.y.z-win-x64.zip` | ランタイム同梱。通常はこちら |
| `ScreenPinNotes-x.y.z-win-x64-runtime.zip` | .NET 8 Desktop Runtimeが必要 |

## 基本操作

| 操作 | 動作 |
| --- | --- |
| 本文をダブルクリック | Markdownソースを編集 |
| `Ctrl+Enter` / `Esc` / `✓` | 変更を保存して編集を終了 |
| タイトルバーや左の帯をドラッグ | 付箋を移動 |
| タイトルバーをダブルクリック、または山形（上 / 下）のボタン | 折りたたみ・展開 |
| ピン | 最前面への固定を切り替え |
| タイトル・本文・画像を右クリック | 場所に応じたメニューを開く |
| `Ctrl` + ホイール | 本文・タイトルの文字サイズ、または画像サイズを変更 |
| チェックボックスをクリック | タスクの完了・未完了を切り替え |
| トレイかタイトルの右クリックから「付箋の検索・一覧」を開く | 付箋の検索や表示状態を管理 |

本文とタイトルは編集中も自動保存されます。`Esc` は編集の取り消しではありません。「非表示」は付箋を残し、「削除」は付箋を削除します。

詳しいショートカット、表示モード、リマインダー、設定は[操作ガイド](docs/guide.ja.md)をご覧ください。リマインダーを受け取るには、アプリを起動しておく必要があります。

## 保存とバックアップ

既定の保存先は `%AppData%\ScreenPinNotes` です。

```text
ScreenPinNotes/
├─ settings.json
└─ notes/<note-id>/
   ├─ meta.json     # 位置、配色、リマインダーなど
   ├─ content.md    # 本文
   ├─ assets/       # 画像と置いたファイル
   └─ history/      # 編集する前の本文（右クリックで戻せる）
```

設定から保存先を変更し、zip形式のバックアップを書き出し・取り込みできます。同名の付箋フォルダーがある場合は、添付ファイルを含めて上書きする・フォルダー名を自動で変えて両方を残す・取り込まない、の3つから選べます。`SCREENPINNOTES_DATA` 環境変数で別のデータフォルダーを指定することもできます。

## 開発

Windowsと.NET 8 SDKを使用します。

```powershell
git clone https://github.com/umineko73/ScreenPinNotes.git
cd ScreenPinNotes
dotnet build
dotnet run --project src
dotnet test
```

配布用zipは `powershell -ExecutionPolicy Bypass -File scripts/publish.ps1` で作成できます（出力先: `artifacts/`）。翻訳の追加は[ローカライズ手順](docs/localization.md)をご覧ください。

## ライセンス

[GNU General Public License v3.0](LICENSE) · Copyright (C) 2026 umineko73
