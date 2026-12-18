# 戦線カードゲーム 簡易シミュレーター

ルールを固めるための検証用。カードは能力なしのユニット、能力つきユニット（戦士・魔術師・モンスターの3モチーフ）、スペル。墓地（仮）もある。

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
- `new_cards3.py` … 追加カード第3弾（先制攻撃、貫通、再生、大型、落石、火炎、伏兵、生贄など）の強さと、後攻向けかどうか（先手で / 後手で / 両者が入れたときの先手勝率）。`python3 new_cards3.py 4000 [名前の一部…]`
- `new_cards4.py` … 追加カード第4弾（閃き、見習い魔術師、業火、魔弾、守りの結界、魅了、死者蘇生、狂獣、抜け殻、号令）と組み合わせのセット。測り方は第3弾と同じ。`python3 new_cards4.py 4000 [名前の一部…]`
- `vanilla_flood.py` … 効果のない通常ユニット（N/N+1）を何枚でも入れられるルールの確認。通常ユニットだけのデッキ（軽め・重め・20枚・30枚）を基準デッキや新カード入りデッキと戦わせる。`python3 vanilla_flood.py 2000`
- `stat_curve.py` … 通常ユニットのステータスのカーブ（コストごとの攻撃/耐久）を変えたときの、軽いデッキと重いデッキの釣り合い。通常ユニットだけの5デッキを総当たり。`python3 stat_curve.py 1000 [カーブ名の一部…]`
- `new_stats.py` … 新しいスタッツのルール案（4コスト以上は 3/4 から1コストごとに攻撃か耐久を+1、攻撃型と耐久型の2種）の検証。`python3 new_stats.py 1000`
- `new_stats_hp.py` … 耐久型をどこまで強くすれば攻撃型と釣り合うか（耐久+1〜+3の案）と、「1コストごとに攻撃+1か耐久+2」での総当たり。`python3 new_stats_hp.py 1000`
- `evolve.py` … ランダムなデッキ同士を戦わせ、勝った側にしか入っていなかったカードを記録し、負けた側をそのカードに入れ替えていく（最初のやり方。全デッキが4コスト以上だけになり、誰も何も出さない膠着に行き着いた）。`python3 evolve.py 1000 8 32 1`
- `evolve_check.py` … evolve.py の上位デッキを、通常ユニットだけのデッキと戦わせて確かめる。`python3 evolve_check.py 結果ファイル`
- `cards_v2.py` … 新しい基準（1〜3コストは 1/2・2/3・3/4、4コスト以上は1コストごとに攻撃+1か耐久+2）にそろえたカードプール。第4弾で絞り込んだ（同じ効果でコスト違いは強いほうだけ、同じコストのスタッツ違いは2〜3種、1コストのユニットは2種）。1コストスペルの案（火花・火花強・雷撃・鍛錬・奇襲の矢）と、追加カード案（第1稿）の採用候補16種も入っている（第5弾で強すぎ・弱すぎを調整済み）。外したカードはファイル内のコメントに残してある。`card_value.py`・`deck_search.py`・`curve_search.py` が使う
- `card_value.py` … ランダムなデッキ（cards_v2.py のプール）同士の大量の試合から、ロジスティック回帰でカード1枚あたりの価値（ほかのカードの影響を差し引いたもの）と、先手・デッキ枚数の効果を推定する。結果は `card_value.json`。`python3 card_value.py 40000`
- `curve_search.py` … 強いマナカーブ（コストごとの採用枚数）を探す。各コストの中身は価値の高いカードから詰め、コストの配分だけを山登りで動かす。出発点は軽め・均等・重めの3つ。`python3 curve_search.py 120`。結果の例は `curve_search_result.txt`
- `test_wave5.py` … 追加カード案（第1稿）の採用候補16種の効果が、小さな盤面で想定どおりに動くかを確かめる。`python3 test_wave5.py`（全部 OK なら正常）
- `test_wave6.py` … 追加カード案（第2稿）のA候補10種の効果を確かめる。`python3 test_wave6.py`（全部 OK なら正常）
- `test_wave7.py` … 第7弾（8コスト以上の派手なカードとマナ加速）の効果を確かめる。`python3 test_wave7.py`
- `first_turn_test.py` … 先攻1ターン目の戦闘フェイズをなくすと先攻の勝率がどう変わるかを、同じデッキの組で比べる。`python3 first_turn_test.py [試合数] [乱数の種]`
- `deck_search.py` … 対戦相手一式（ランダムなデッキ、通常ユニットだけのデッキ、途中で見つかった強いデッキ）への勝率で強さを測り、カードの価値を手がかりに1〜2枚ずつ入れ替える山登りで、強いデッキを探す。`python3 deck_search.py 150 3`

現行ルールは `sim.current_rules()` で呼び出せる（既定のデッキは新カード入りの `STANDARD_DECK_30`。引数で一部だけ変えられる。例: `current_rules(life=25)`）。デッキは `sim.deck_from({"v3": 3, "a2": 2, "bolt": 3, "draw": 2, sim.WALL: 2})` のように作れる（`vN` 通常ユニット N/N+1、`aN` 弓兵 N-1/N-1、`anN` 弓兵 N/N と `aoN` 弓兵 N/N-1 は記録用、カードをそのままキーにしてもよい）。

設定は `Config` で変えられる：ライフ、デッキ構成、初期手札、ドロー枚数、
前進ルール（`both` / `active`）、先手1ターン目のドロー、基本マナ、弓兵が本体を撃てるか、
弓兵の先制（`archer_first`）、中央寄せ（`center`）、後手のデッキ（`deck2`）、デッキ切れダメージ（`fatigue`）、スペルをマナに数えるか（`spell_mana`）、2ダメージで後衛を狙えるか（`bolt_rear`）。
スペルは `sim.DRAW2`（4コスト・2枚引く）、`sim.LOOT`（候補: 2コスト・2枚引いて1枚捨てる）、`sim.BOLT2`（1コスト・ユニット1体に2ダメージ）、`sim.BUFF2`（1コスト・鼓舞）、`sim.RAIN1`（1コスト・火矢の雨）。能力つきユニットは `sim.WALL`（盾兵 2コスト 1/5）、`sim.SPEAR`（槍兵 3コスト 3/4 貫通）、`sim.MESSENGER`（伝令 3コスト 1/2 出すと1枚引く）、`sim.CAVALRY`（騎兵 3コスト 3/3 突撃）、`sim.CAPTAIN`（隊長 3コスト 3/4 隣の前衛の攻撃+1）、`sim.MEDIC`（軍医 2コスト 2/3 同じ列の前衛を2回復）、`sim.SUPPLY`（補給兵 1コスト 1/2 自分のマナ+1）。
第3弾: `sim.SWORDSMAN`（剣士 2コスト 2/2 先制攻撃）、`sim.SLIME`（粘体 3コスト 3/4 毎ターン終了時に1回復）、`sim.GIANT`（巨人 7コスト 7/8 貫通）、`sim.DRAGON`（竜 8コスト 8/9 先制攻撃＋貫通）、`sim.GENERAL`（将軍 6コスト 6/7）、`sim.AMBUSH`（伏兵 5コスト 5/6）、`sim.ROCKFALL`（落石 2コスト）、`sim.FIREBALL`（火炎 1コスト）、`sim.SACRIFICE`（生贄 0コスト）。
第4弾（コストは測定前の仮）: `sim.DRAW1`（閃き）、`sim.APPRENTICE`（見習い魔術師）、`sim.WIPE2`（業火）、`sim.GRAVEBOLT`（魔弾）、`sim.SHIELD`（守りの結界）、`sim.STEAL`（魅了）、`sim.REANIMATE`（死者蘇生）、`sim.HULK`（狂獣）、`sim.HUSK`（抜け殻）、`sim.RALLY`（号令）。
墓地（仮）: 破壊されたユニット、場を離れたスペル、捨てたカードは持ち主の墓地（`Game.grave`）へ。トークンは行かない。ユニットを場から除くときは `Game.kill` を通す（墓地と抜け殻のトークンを処理する）。カードの対象の候補は `Game.targets` にまとめてあり、RandomAI と SearchAI が使う。
検証用デッキは `sim.STANDARD_DECK_30` / `_25` / `_20`（新カード入り）。新カードの強さを測る基準は `sim.CURRENT_SPELL_DECK`（新カードなし・弓兵 N-1/N-1）。
カードは `build_deck` で作る（`hp_bonus=1` で N/N+1、`archer_style="low_hp"` で弓兵の耐久だけ1低くする）。

## AIについての注意
- `GreedyAI`：1枚ずつ点数の高い配置を選ぶ簡単なAI。倒せる敵は倒し、本体への攻撃は止める
- `RandomAI`：ランダムに置く
- `SearchAI`：読みのあるAI。手を1つずつ盤面のコピー（`Game.clone`）で試し、自分のバトル -> ターン終了 -> 相手が今の盤面のまま殴ってくるバトルまで進めて評価し、一番よい手を選ぶ。能力の効果はゲームの処理そのもので評価に入る。相手が次に出すカードは読まない。`GreedyAI` に約73%で勝つ（1試合 約10ms）
- 貪欲AIは「頑丈な前衛の後ろに弓兵を置く」ような組み合わせを計画しない。弓兵やカードを引く効果は、SearchAI で測るとずっと強く出る
