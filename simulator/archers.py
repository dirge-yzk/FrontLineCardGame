"""弓兵入りデッキの比較（貪欲AI同士）。 python3 archers.py [試合数]"""
from run import run
from sim import Config, GreedyAI, RandomAI, build_deck

g, r = GreedyAI(), RandomAI()
HP = 1  # 標準スタッツ N/N+1
OLD = build_deck({c: 5 for c in range(1, 7)}, hp_bonus=HP)
NEW = build_deck({1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}, archers={2: 2, 3: 2, 4: 2}, hp_bonus=HP)
# 比較用: 弓兵の代わりに同じコストの通常ユニットを入れたデッキ
NEW_NO_ARCHER = build_deck({1: 5, 2: 7, 3: 7, 4: 7, 5: 2, 6: 2}, hp_bonus=HP)

for base in (1, 3):
    run(f"基本マナ{base} / 旧デッキ（弓兵なし）", Config(deck=OLD, base_mana=base), g, g)
    run(f"基本マナ{base} / 新デッキの弓兵を通常ユニットに置換", Config(deck=NEW_NO_ARCHER, base_mana=base), g, g)
    run(f"基本マナ{base} / 新デッキ・弓兵は本体を撃てない", Config(deck=NEW, base_mana=base), g, g)
    run(f"基本マナ{base} / 新デッキ・弓兵も本体を撃てる", Config(deck=NEW, base_mana=base, archer_face=True), g, g)
    run(f"基本マナ{base} / 新デッキ・弓兵は本体を撃てない / 前進=手番のみ",
        Config(deck=NEW, base_mana=base, advance="active"), g, g)

run("確認用: 貪欲AI(先手) vs ランダムAI(後手) / 基本マナ3 新デッキ", Config(deck=NEW, base_mana=3), g, r)
run("確認用: ランダムAI(先手) vs 貪欲AI(後手) / 基本マナ3 新デッキ", Config(deck=NEW, base_mana=3), r, g)
