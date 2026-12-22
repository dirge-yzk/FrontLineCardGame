# FrontLineCardGame

戦線システムを持つ、デッキ構築型の1対1カードゲーム（開発中）。

- **戦線システム**：ユニットは横に伸びる戦線に並び、向かい合ったユニット同士だけが戦う。正面が空いている列からは相手の本体を攻撃できる
- **盤面から決まるマナ**：マナはターン開始時の盤面（両プレイヤーのユニットとスペルの数）から計算する。展開すると相手のマナが増え、倒すと相手のマナが減る

## フォルダ構成

| パス | 中身 |
| --- | --- |
| `docs/design-guide.md` | カードデザインの基準（数字の目安、棄却したパターン、基準から外れているカード） |
| `docs/rules.md` | ルール草案（決定事項、カードリスト、暫定の数値、検証結果、未決定事項） |
| `src/FrontLine.Core/` | ルールエンジン、カード、AI（C#、net8.0）。Godot に依存しないので、Godot の .NET 版からそのまま参照できる |
| `src/FrontLine.Sim/` | 測定ツール（カードの価値、強いデッキ・マナカーブの探索、対戦） |
| `tests/FrontLine.Tests/` | 試験（カードごとの効果、エンジン全体の性質） |
| `tools/` | まとめて行う台本（確認の `check.cmd`、測定の `balance.cmd`） |
| `game/` | Godot の画面（起動と確認の仕方は `game/README.md`） |
| `results/` | 測定結果（`balance-日付/card_lens_N.md` が N 回目のカードの測定。`card_value.json` は deck-search と curve-search が使う） |

## 使い方

.NET SDK 10 が要る。コマンドはリポジトリの一番上で実行する。

```bash
tools\check.cmd            # コミットの前の確認：試験、画面のビルド、画面の自動確認（core を付けると試験だけ）
tools\balance.cmd          # カードの強さの測定（約5分）。results/balance-*/card_lens_N.md に続きの番号で書く

dotnet test tests/FrontLine.Tests                               # 試験
dotnet run -c Release --project src/FrontLine.Sim               # コマンドの一覧
dotnet run -c Release --project src/FrontLine.Sim -- card-value 40000   # balance の中で使う、カードの価値の推定だけ
dotnet run -c Release --project src/FrontLine.Sim -- card-lens 種1.json 種2.json   # 価値 − 目標で、強すぎ・弱すぎを判定する
dotnet run -c Release --project src/FrontLine.Sim -- play-rate 56   # そのカードをプレイした側・しなかった側の勝率と、ユニットの行方
dotnet run -c Release --project src/FrontLine.Sim -- ai-duel all   # AI の改善案（AiDuel.cs）を今の AI と対戦させる
dotnet run -c Release --project src/FrontLine.Sim -- deck-search 150 3
dotnet run -c Release --project src/FrontLine.Sim -- curve-search 120
dotnet run -c Release --project src/FrontLine.Sim -- meta 24 150     # 強いデッキを探して、環境を分析する（約40分）
dotnet run -c Release --project src/FrontLine.Sim -- match デッキA.txt デッキB.txt 2000
dotnet run -c Release --project src/FrontLine.Sim -- bench        # 速さ
dotnet run -c Release --project src/FrontLine.Sim -- fingerprint 6000   # 動きの指紋。整理の前と後で同じなら、動きは変わっていない
dotnet run -c Release --project src/FrontLine.Sim -- cards     # 今のカードの一覧
dotnet run -c Release --project src/FrontLine.Sim -- theme-check   # 手で組んだ極端なデッキ（results/theme-decks）をサンプルデッキと戦わせる（約3分）。表は results/theme-decks/README.md
```

- 速さの目安（16スレッド）：読みのあるAI同士で約2000〜3000試合/秒（拡張6までのプール）。card-value の20万試合は約1分半
- `balance` の報告には、カードのテキスト・差（価値 − 目標）・判定・プレイ率が並ぶ。前回と比べて、直したカードと大きく動いたカードも出る。プレイ率がとても低いカードは、AI が使えていないだけで、値がカードの強さを表していないことがある
- 同じ乱数の種なら、スレッド数によらず同じ結果になる（試合ごとに種から乱数を作る）
- カードの識別子は No（`CardPool.cs` の各行の最初の引数、`cards` で一覧が出る）。名前はいつ変えてもよく、削除したカードの No は欠番にする（`CardPool.RetiredNos` に足す。使い回すと、カードの一覧を作る時点で例外になり、試験が失敗する）
- デッキのファイルは、1行に「枚数 No 名前」（`#` から後ろはコメント）。名前は人が読むためのもので、読み込みでは No だけを見る。測定結果の json のキーも「No 名前」

```text
# 例
3 32 騎兵
2 3 山猫
```

## カードを足す・直す

カードの定義は `src/FrontLine.Core/Cards/CardPool.cs` に1行ずつ並んでいる。

1. `CardPool.cs` の一覧に1行足す。No は今までで一番大きい No の次にする。今ある能力（`Abilities.cs`）とスペルの効果（`Effects.cs`）を組み合わせて書く
2. 新しい効果が要るときだけ、`Abilities.cs` に能力を、`Effects.cs` にスペルの効果を1クラス足す
   - 能力は、ゲームの決まった時点で呼ばれるフック（プレイした時、破壊された時、常在効果、ターン終了時など）のうち、必要なものだけを上書きする。フックの一覧は `Ability.cs`
   - 戦闘そのものにかかわる能力（射撃・先制攻撃・貫通・速攻・道連れ・撤退など）は `Keyword` で表す
   - 新しいキーワードは、`Card.cs` の `Keyword` と `KeywordHelp.cs`（説明欄の文）に足す
   - AI は手札を枚数でしか見ず、2ターン先より後を読まない。そこにしか得が出ないスペルは、`SpellEffect.AiValue` で価値を足す（足さないと、AI がほとんど使わず、測定の値も低く出る）
   - ユニットの耐久を変えるときは、`Unit.Hp` を直接書き換えず、`Game.Hurt`（ダメージ）・`Game.Heal`（回復）・`Game.GrowUnit`（ずっと +N/+N）を使う。UI 向けのイベントの記録がここを通るため
3. 効果つきのカードには、`tests/FrontLine.Tests/CardScenarioTests.*.cs` に試験を足す。試験のないカードがあると、網羅チェックの試験が失敗する。テキストの【】と定義の食い違いは `CardPoolTests.cs` が見つける
4. `tools\check.cmd` を通し、`tools\balance.cmd` で強さを測る

同時に起きることの処理順（同時に倒れたユニットの順番など）は、`Game.cs` の先頭のコメントにまとめてある。`Game` の処理は `Engine/Game.*.cs` に分かれている：Board（盤面と置ける場所）、Play（コスト・対象・プレイ）、Effects（効果から使う処理）、Auras（常在効果と片付け）、Turn（ターンの進行）、Battle（戦闘）。

## UI から使う（Godot）

`src/FrontLine.Core/Engine/GameSession.cs` が、人とCPUの対戦を1手ずつ進める窓口。ルールの処理はすべて `Game` が行う。

```csharp
var game = new Game(Rules.Current, myDeck, cpuDeck, [new SearchAi(), new SearchAi()], new Rng(seed));
var s = new GameSession(game, human: 0);
s.Advance();                       // CPU の手番を進め、人のプレイフェイズで止まる
s.CanPlay(i); s.TargetsFor(i);     // 手札の i 番目（0から）がプレイできるか、合法な対象
s.Play(i, target, discards);       // プレイ（喰札鬼は捨てる手札の位置も渡す）。不正なら Ok=false で何も起きない
s.EndPlay();                       // 戦闘 → ターン終了 → CPU の手番 → 次の人のプレイフェイズ
foreach (var e in s.TakeEvents()) { /* アニメーション */ }
var view = s.View();               // 人から見える盤面（相手の手札の中身と山札の並びは入らない）
```

- イベント（`Engine/Events.cs`）は起きた順に並ぶ。ユニットは個体ID（`Unit.Id`）で指す。IDは前進・小悪魔・魅了で場所が変わっても変わらない
- 戦闘のダメージには、同時に起きるまとまりの番号（`Group`：1が射撃・先制攻撃、2が前衛同士の戦闘と本体への攻撃）が付く。本体へのダメージは、Group 1（先制攻撃の貫通）の分も戦闘の最後にまとめて並ぶので、同時かどうかは並び順ではなく `Group` で見る
- 耐久の変化はすべて、ダメージ・回復・成長・常在効果の増減のどれかのイベントになる。攻撃力は、各操作の終わりに `UnitStats` で今の値が出る
- 相手が引いたカード（`CardDrawn`）の中身は、表示側で隠す（対人戦では、送る前にプレイヤーごとに伏せる）
- 最初の手札はイベントに出ない。`View()` から取る
- 記録は `GameSession` を作ったときだけ動く（測定では記録しないので、速さは変わらない）
- 画面に出す名前は `Card.Name`。カードの識別子は `Card.No`（名前はいつ変えてもよい）

