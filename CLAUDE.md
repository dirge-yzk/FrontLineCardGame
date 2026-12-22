# FrontLineCardGame の作業の決まり

ルールは `docs/rules.md`、カードの案を出す前・直す前に見る基準は `docs/design-guide.md`、使い方とカードの足し方は `README.md`、画面は `game/README.md`。

## 命令

- `tools\check.cmd`：コミットの前の確認（試験、画面のビルド、画面の自動確認）。`tools\check.cmd core` は試験だけ
- `tools\balance.cmd`：カードの強さの測定（約5分）。写しから測るので、測定中もソースを直せる
- `dotnet run -c Release --project src/FrontLine.Sim -- fingerprint 6000`：動きの指紋

## 決まり

- 動きを変えない整理では、前後で `fingerprint 6000` の値が同じことを確かめる
- 測定用の AI（`AiWeights.Default`）を変えると、カードの測定値がすべて前と比べられなくなる。対戦相手を強くするときは `AiWeights.Npc` だけを変える
- デッキの山登りを含む命令（`deck-search`・`curve-search`・`meta`）は長い。ユーザーの指示があるときだけ回す
- 測定の結果は、カードのテキストと評価（差・判定）を同じ表に並べて報告する。境目も出す
- 1つの弾は16枚まで、基本セットは64枚。削除したカードの No は `CardPool.RetiredNos` に足し、使い回さない
- 正のブランチは `main`（2026-12-23 から）。作業もコミットも `main` で行う。別のブランチで進めたものは、終わったら `main` に合流する。`csharp-port` はもう使わない
- コミットは区切りごとに、直したファイルを名指しで入れる。`game/` や `docs/` には別の作業の途中の変更があることがあるので、まとめて入れない。push は頼まれたときだけ

## 変えるときに一緒に直す所

- カード：`CardPool.cs`、効果の試験（`CardScenarioTests.*.cs`）、`docs/rules.md`
- キーワード：`Card.cs` の `Keyword`、`KeywordHelp.cs`、`docs/rules.md`
- ルール：`Engine/Game.*.cs`、画面のルール説明（`game/RulesView.cs`）と自動確認（`game/PlayChecks.cs`）、`docs/rules.md`
- イベント（`Engine/Events.cs`）：画面の再生（`game/BattlePlayback.cs`）
