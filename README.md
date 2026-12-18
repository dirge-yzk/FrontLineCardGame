# FrontLineCardGame

戦線システムを持つ、デッキ構築型の1対1カードゲーム（開発中）。

- **戦線システム**：ユニットは横に伸びる戦線に並び、向かい合ったユニット同士だけが戦う。正面が空いている列からは相手の本体を攻撃できる
- **盤面から決まるマナ**：マナはターン開始時の盤面（両プレイヤーのユニットとスペルの数）から計算する。展開すると相手のマナが増え、倒すと相手のマナが減る

## フォルダ構成

| パス | 中身 |
| --- | --- |
| `docs/rules.md` | ルール草案（決定事項、カードリスト、暫定の数値、検証結果、未決定事項） |
| `src/FrontLine.Core/` | ルールエンジン、カード、AI（C#、net8.0）。Godot に依存しないので、Godot の .NET 版からそのまま参照できる |
| `src/FrontLine.Sim/` | 測定ツール（カードの価値、強いデッキ・マナカーブの探索、対戦） |
| `tests/FrontLine.Tests/` | 試験（カードごとの効果、エンジン全体の性質） |
| `results/` | 測定結果（`card_value.json` は deck-search と curve-search が使う） |
| `scripts/` | 測定結果を加工する小さな道具 |

## 使い方

.NET SDK 10 が要る。コマンドはリポジトリの一番上で実行する。

```bash
dotnet test                                                     # 試験
dotnet run -c Release --project src/FrontLine.Sim               # コマンドの一覧
dotnet run -c Release --project src/FrontLine.Sim -- card-value 40000
dotnet run -c Release --project src/FrontLine.Sim -- deck-search 150 3
dotnet run -c Release --project src/FrontLine.Sim -- curve-search 120
dotnet run -c Release --project src/FrontLine.Sim -- meta 24 150     # 強いデッキを探して、環境を分析する（約40分）
dotnet run -c Release --project src/FrontLine.Sim -- match デッキA.txt デッキB.txt 2000
dotnet run -c Release --project src/FrontLine.Sim -- bench
```

- 速さの目安（16スレッド）：読みのあるAI同士で約2000〜3000試合/秒（第7弾までのプール）。card-value の20万試合は約1分半
- 同じ乱数の種なら、スレッド数によらず同じ結果になる（試合ごとに種から乱数を作る）
- デッキのファイルは、1行に「枚数 カード名」（`#` から後ろはコメント）。カード名は `CardPool.cs` の名前

```text
# 例
3 騎兵4 3/3
2 通常1 2/2
```

## カードを足す・直す

カードの定義は `src/FrontLine.Core/Cards/CardPool.cs` に1行ずつ並んでいる。

1. `CardPool.All` に1行足す。今ある能力（`Abilities.cs`）とスペルの効果（`Effects.cs`）を組み合わせて書く
2. 新しい効果が要るときだけ、`Abilities.cs` に能力を、`Effects.cs` にスペルの効果を1クラス足す
   - 能力は、ゲームの決まった時点で呼ばれるフック（プレイした時、破壊された時、常在効果、ターン終了時など）のうち、必要なものだけを上書きする。フックの一覧は `Ability.cs`
   - 戦闘そのものにかかわる能力（射撃・先制攻撃・貫通・速攻・直接攻撃・猛毒・撤退）は `Keyword` で表す
3. 効果つきのカードには、`tests/FrontLine.Tests/CardScenarioTests.cs` に試験を足す。試験のないカードがあると、網羅チェックの試験が失敗する
4. `dotnet test` を通し、`card-value` で強さを測る

同時に起きることの処理順（同時に倒れたユニットの順番など）は、`Game.cs` の先頭のコメントにまとめてある。
