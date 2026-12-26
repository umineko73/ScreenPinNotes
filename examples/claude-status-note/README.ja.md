# Status Note for Claude Code：Claude Code の状況を付箋で見る（試作）

[English](README.md)

[Orca 版](../orca-status-note/README.ja.md)と同じ見た目の状況一覧を、Orca なしで作る試作です。Claude Code のフックが、動いている会話の状態を Markdown 1 枚に書き出します。それを ScreenPinNotes で開きます。

```text
🔴🟢
---
🔴 ==**使い方ガイドの更新**==｜返事待ち｜Claude｜14:32
🟢 **my-app/main**｜Claude
```

丸の色は、🔴 返事待ちか停止、🟡 応答終了、🟢 実行中です。「停止」は、API のエラーか中断で止まった状態です。

AI のトークンは使いません。フックは Claude Code が動かす普通のプログラムで、会話には何も足しません。

## 試し方

Node.js が必要です。Claude Code の設定は変えません。

1. このフォルダーを指定して起動する。この起動の間だけ有効になる。

   ```sh
   claude --plugin-dir <このフォルダーの絶対パス>
   ```

2. 何か 1 つ頼むと、ホームフォルダーに `ai-status/claude.md` ができる。
3. ScreenPinNotes のトレイの「外部ファイルを付箋として開く」で、そのファイルを開く。

| 環境変数 | 内容 |
|---|---|
| `CLAUDE_STATUS_NOTE_FILE` | 書き出し先（`.md` の絶対パス） |
| `CLAUDE_STATUS_NOTE_LANGUAGE` | `ja` か `en`。既定は PC の言語 |
| `CLAUDE_STATUS_NOTE_DEBUG` | `1` にすると、失敗の内容をフックのエラー出力に書く |

## 動き

- Orca の中では何もしません。Orca 版と二重に出さないためです。
- 会話を終えると、その行は消えます。
- 自分が書いたもの以外のファイルは上書きしません。
- 会話の状態は `ai-status/.claude-sessions` に置きます。会話の本文は書きません。
- フック 1 回は約 0.06 秒で、ツールを使うたびに動きます。

## 限界

- 許可したあとも、そのツールが終わるまでは 🔴 のままです。許可した瞬間を知らせるフックがないためです。
- 常駐しないので、強制終了した会話の行は、次にどれかの会話が動くまで残ります。
- 会話名は、公開されていない記録の形式から読みます。読めないときは「プロジェクト名/ブランチ名」を出します。
- 「応答終了」では、作業の完了か、文章での質問かは区別できません。

## 開発

テストは Orca 版の表示と比べるので、`examples` フォルダーごと必要です。

```sh
node --test
claude plugin validate .
```
