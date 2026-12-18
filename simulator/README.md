# 戦線カードゲーム 簡易シミュレーター

ルールを固めるための検証用。カードは能力なしのユニット、弓兵、盾兵、槍兵、伝令、騎兵、隊長、軍医、補給兵と、スペル（2枚引く・2ダメージ・鼓舞・火矢の雨）。

- `sim.py` … ルールとAI（ルールの仮定は先頭のコメントに記載）
- `run.py` … 基本の比較（前進ルール2種、AIの強さ確認）。`python3 run.py 2000`
- `archers.py` … 弓兵入りデッキの比較（標準スタッツ N/N+1、基本マナ1と3）。`python3 archers.py 2000`
- `archer_rules.py` … 弓兵の先制攻撃と中央寄せの比較、弓兵入りデッキと弓兵なしデッキの直接対決（中央寄せは不採用。記録として残している）。`python3 archer_rules.py 2000`
- `archer_stats.py` … 弓兵のスタッツ比較（N-1/N と N/N、先制あり・なし）。`python3 archer_stats.py 2000`
- `advance_test.py` … 前進ルール（両者 / 手番のみ）とデッキ切れダメージの比較。`python3 advance_test.py 2000`
- `archer_life.py` … 後衛の弓兵が撃てた回数の分布。`python3 archer_life.py 2000`
- `archer_tune.py` … 前進=手番のみでの弓兵スタッツ調整。`python3 archer_tune.py 3000`
- `spells.py` … スペル（2枚引く・2ダメージ）の検証。`python3 spells.py 2000`
- `draw_cost.py` … 2枚引くスペルのコスト（1〜3）比較。`python3 draw_cost.py 4000`
- `recheck_3copy.py` … 同じカード3枚までの制限に合わせたデッキ（30枚・20枚）での再検証。`python3 recheck_3copy.py 3000`
- `recheck_followup.py` … 2枚引くスペルを同コストのユニットと比べ直す、弓兵と2ダメージスペルの関係。`python3 recheck_followup.py 3000`
- `archer_fix.py` … 弓兵と2ダメージの釣り合いを取る案（弓兵 N/N、2ダメージは前衛だけ）の比較。`python3 archer_fix.py 4000`
- `new_cards.py` … 追加カード候補の強さ（同じコストの通常ユニットとの入れ替え）。`python3 new_cards.py 4000 [名前の一部…]`
- `deck_size.py` … 新カード入りデッキ（30・25・20枚）の数値と、枚数の違うデッキの直接対決（中身の比率を同じにした比較も含む）。`python3 deck_size.py 4000`
- `synergy.py` … シナジーを狙ったデッキ（突撃・籠城・補給）の20枚版と30枚版の比較。`python3 synergy.py 4000`
- `search_recheck.py` … 読みのあるAI（SearchAI）同士で、主な測定（AIの強さ、全体の数値、カードの強さ、シナジー、デッキ枚数）をやり直す。4プロセスで並列。`python3 search_recheck.py 4000 [項目の一部…]`
- `draw_value.py` … カードを引く効果の値付け（2枚引く 2〜4コスト、2枚引いて1枚捨てる、伝令の数値案）を SearchAI 同士で測る。`python3 draw_value.py 4000`

現行ルールは `sim.current_rules()` で呼び出せる（既定のデッキは新カード入りの `STANDARD_DECK_30`。引数で一部だけ変えられる。例: `current_rules(life=25)`）。デッキは `sim.deck_from({"v3": 3, "a2": 2, "bolt": 3, "draw": 2, sim.WALL: 2})` のように作れる（`vN` 通常ユニット N/N+1、`aN` 弓兵 N-1/N-1、`anN` 弓兵 N/N と `aoN` 弓兵 N/N-1 は記録用、カードをそのままキーにしてもよい）。

設定は `Config` で変えられる：ライフ、デッキ構成、初期手札、ドロー枚数、
前進ルール（`both` / `active`）、先手1ターン目のドロー、基本マナ、弓兵が本体を撃てるか、
弓兵の先制（`archer_first`）、中央寄せ（`center`）、後手のデッキ（`deck2`）、デッキ切れダメージ（`fatigue`）、スペルをマナに数えるか（`spell_mana`）、2ダメージで後衛を狙えるか（`bolt_rear`）。
スペルは `sim.DRAW2`（4コスト・2枚引く）、`sim.LOOT`（候補: 2コスト・2枚引いて1枚捨てる）、`sim.BOLT2`（1コスト・ユニット1体に2ダメージ）、`sim.BUFF2`（1コスト・鼓舞）、`sim.RAIN1`（1コスト・火矢の雨）。能力つきユニットは `sim.WALL`（盾兵 2コスト 1/5）、`sim.SPEAR`（槍兵 3コスト 3/4 貫通）、`sim.MESSENGER`（伝令 3コスト 1/2 出すと1枚引く）、`sim.CAVALRY`（騎兵 3コスト 3/3 突撃）、`sim.CAPTAIN`（隊長 3コスト 3/4 隣の前衛の攻撃+1）、`sim.MEDIC`（軍医 2コスト 2/3 同じ列の前衛を2回復）、`sim.SUPPLY`（補給兵 1コスト 1/2 自分のマナ+1）。
検証用デッキは `sim.STANDARD_DECK_30` / `_25` / `_20`（新カード入り）。新カードの強さを測る基準は `sim.CURRENT_SPELL_DECK`（新カードなし・弓兵 N-1/N-1）。
カードは `build_deck` で作る（`hp_bonus=1` で N/N+1、`archer_style="low_hp"` で弓兵の耐久だけ1低くする）。

## AIについての注意
- `GreedyAI`：1枚ずつ点数の高い配置を選ぶ簡単なAI。倒せる敵は倒し、本体への攻撃は止める
- `RandomAI`：ランダムに置く
- `SearchAI`：読みのあるAI。手を1つずつ盤面のコピー（`Game.clone`）で試し、自分のバトル -> ターン終了 -> 相手が今の盤面のまま殴ってくるバトルまで進めて評価し、一番よい手を選ぶ。能力の効果はゲームの処理そのもので評価に入る。相手が次に出すカードは読まない。`GreedyAI` に約73%で勝つ（1試合 約10ms）
- 貪欲AIは「頑丈な前衛の後ろに弓兵を置く」ような組み合わせを計画しない。弓兵やカードを引く効果は、SearchAI で測るとずっと強く出る
