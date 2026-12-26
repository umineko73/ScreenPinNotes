# AI Status Note：AI の状況を1枚の付箋で見る（試作）

[English](README.md)

[Orca 版](../orca-status-note/README.ja.md)と同じ見た目の状況一覧を、Orca なしで作る試作です。Claude Code、Codex、GitHub Copilot CLI のフックと OpenCode のプラグインが、動いている会話の状態を Markdown 1 枚に書き出します。それを ScreenPinNotes で開きます。

![ScreenPinNotes に出した状態の付箋。折りたたむと色の丸だけの1行、開くと会話ごとに1行](status-note.png)

上が折りたたんだとき、下が開いたときです。ファイルの中身はこうなっています。

```text
🔴🟡🟢
---
🔴 ==**使い方ガイドの更新**==｜返事待ち｜Claude｜14:32
🟡 **書き出しのテストの修正**｜Codex｜14:20
🟢 **my-app/main**｜Copilot
```

丸の色は、🔴 返事待ちか停止、🟡 応答終了、🟢 実行中です。「停止」は、エラーか中断で止まった状態です。色が出るのは、ScreenPinNotes の v0.2.20 以降です。それより前の版では白黒になります。

AI のトークンは使いません。フックは AI ツールが動かす普通のプログラムで、会話には何も足しません。

## 入れ方

Node.js が必要です。使う AI の分だけ、普通の端末で実行します。`<フォルダー>` は、このフォルダーの絶対パスです。どれも、このあと始めた会話から有効になります。

### Claude Code

```sh
claude plugin marketplace add <フォルダー>
claude plugin install status-note@screenpinnotes
```

入れずに試すだけなら、`claude --plugin-dir <フォルダー>` で起動します。

### Codex

```sh
codex plugin marketplace add <フォルダー>
codex plugin add status-note@screenpinnotes
```

そのあと Codex を起動し、`/hooks` でこのフックを確認して信頼します。信頼するまでは動きません。

### GitHub Copilot CLI

[`hooks/copilot.example.json`](hooks/copilot.example.json) を、ホームフォルダーの `.copilot/hooks/status-note.json` へコピーします。中の `<FOLDER>` を、すべてこのフォルダーの絶対パスに置き換えます。区切りは `/` で書きます。

### OpenCode

ホームフォルダーの `.config/opencode/plugins` に `status-note.js` を作り、次の 1 行を書きます。区切りは `/` で書きます。

```js
export { AiStatusNote } from 'file:///<フォルダー>/opencode.mjs'
```

開いている OpenCode は起動し直します。

### 付箋で開く

AI に何か 1 つ頼むと、ホームフォルダーに `ai-status/ai-status.md` ができます。ScreenPinNotes のトレイの「外部ファイルを付箋として開く」で開きます。

## やめ方

```sh
claude plugin uninstall status-note@screenpinnotes
claude plugin marketplace remove screenpinnotes
codex plugin remove status-note@screenpinnotes
codex plugin marketplace remove screenpinnotes
```

Copilot はコピーした `status-note.json` を、OpenCode は作った `status-note.js` を消します。

## 設定

| 環境変数 | 内容 |
|---|---|
| `AI_STATUS_NOTE_FILE` | 書き出し先（`.md` の絶対パス） |
| `AI_STATUS_NOTE_LANGUAGE` | `ja` か `en`。既定は PC の言語 |
| `AI_STATUS_NOTE_DEBUG` | `1` にすると、失敗の内容をフックのエラー出力に書く |

## 動き

- Orca の中では何もしません。Orca 版と二重に出さないためです。
- 会話を終えると、その行は消えます。
- 自分が書いたもの以外のファイルは上書きしません。
- 会話の状態は `ai-status/.sessions` に置きます。会話の本文は書きません。
- Claude Code、Copilot、OpenCode は、このフォルダーを直接使います。移動や削除をすると動かなくなります。Codex は写しを使うので、更新したときは入れ直して、`/hooks` でもう一度信頼します。

## 限界

- 許可したあとも、そのツールが終わるまでは 🔴 のままです。OpenCode では、答えるとすぐ 🟢 に戻ります。
- Copilot は、中断を知らせるフックがないので、止めても 🟢 のまま残ることがあります。
- 常駐しないので、強制終了した会話の行は、次にどれかの会話が動くまで残ります。Codex では最長で 1 日残ります。
- OpenCode 以外の会話名は、公開されていない記録の形式から読みます。読めないときは「プロジェクト名/ブランチ名」を出します。
- 「応答終了」では、作業の完了か、文章での質問かは区別できません。

## 開発

テストは Orca 版の表示と比べるので、`examples` フォルダーごと必要です。

```sh
node --test
claude plugin validate .
```
