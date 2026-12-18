# 戦線カードゲーム 簡易シミュレーター

ルールを固めるための検証用。カードは能力なしのユニット、弓兵、スペル（2枚引く・2ダメージ）。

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

現行ルールは `sim.current_rules()` で呼び出せる。デッキは `sim.deck_from({"v3": 3, "a2": 2, "bolt": 3, "draw": 2})` のように作れる（引数で一部だけ変えられる。例: `current_rules(life=25)`）。

設定は `Config` で変えられる：ライフ、デッキ構成、初期手札、ドロー枚数、
前進ルール（`both` / `active`）、先手1ターン目のドロー、基本マナ、弓兵が本体を撃てるか、
弓兵の先制（`archer_first`）、中央寄せ（`center`）、後手のデッキ（`deck2`）、デッキ切れダメージ（`fatigue`）、スペルをマナに数えるか（`spell_mana`）。
スペルは `sim.DRAW2`（3コスト・2枚引く）と `sim.BOLT2`（1コスト・ユニット1体に2ダメージ）。
スペル入りの検証用デッキは `sim.CURRENT_SPELL_DECK`（`current_rules(deck=CURRENT_SPELL_DECK)`）。
カードは `build_deck` で作る（`hp_bonus=1` で N/N+1、`archer_style="low_hp"` で弓兵の耐久だけ1低くする）。

## AIについての注意
- `GreedyAI`：1枚ずつ点数の高い配置を選ぶ簡単なAI。倒せる敵は倒し、本体への攻撃は止める
- `RandomAI`：ランダムに置く
- 貪欲AIは「頑丈な前衛の後ろに弓兵を置く」ような組み合わせを計画しない
