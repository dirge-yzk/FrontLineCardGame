"""弓兵の先制攻撃と中央寄せの比較（貪欲AI同士・基本マナ3）。 python3 archer_rules.py [試合数]"""
from run import run
from sim import Config, GreedyAI, RandomAI, build_deck

g, r = GreedyAI(), RandomAI()
OLD = build_deck({c: 5 for c in range(1, 7)}, hp_bonus=1)
NEW = build_deck({1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}, archers={2: 2, 3: 2, 4: 2}, hp_bonus=1)

run("前回のまま", Config(deck=NEW, base_mana=3), g, g)
run("弓兵の先制のみ", Config(deck=NEW, base_mana=3, archer_first=True), g, g)
run("中央寄せのみ", Config(deck=NEW, base_mana=3, center=True), g, g)
run("先制＋中央寄せ", Config(deck=NEW, base_mana=3, archer_first=True, center=True), g, g)
run("参考: 弓兵なしデッキ＋中央寄せ", Config(deck=OLD, base_mana=3, center=True), g, g)
run("参考: 先制＋中央寄せ / 基本マナ1", Config(deck=NEW, base_mana=1, archer_first=True, center=True), g, g)
run("確認用: 貪欲AI(先手) vs ランダムAI(後手) / 先制＋中央寄せ",
    Config(deck=NEW, base_mana=3, archer_first=True, center=True), g, r)
run("確認用: ランダムAI(先手) vs 貪欲AI(後手) / 先制＋中央寄せ",
    Config(deck=NEW, base_mana=3, archer_first=True, center=True), r, g)

# 弓兵入りデッキ vs 弓兵の枠を同コストの通常ユニットにしたデッキ（先手・後手を入れ替えて合算）
NOA = build_deck({1: 5, 2: 7, 3: 7, 4: 7, 5: 2, 6: 2}, hp_bonus=1)
print("## 弓兵入りデッキ vs 弓兵なしデッキ（先後入れ替えて合算した、弓兵入りデッキの勝率）")
for name, kw in [("前回のまま", {}), ("先制のみ", {"archer_first": True}), ("中央寄せのみ", {"center": True}),
                 ("先制＋中央寄せ", {"archer_first": True, "center": True})]:
    a = run("", Config(deck=NEW, deck2=NOA, base_mana=3, **kw), g, g, quiet=True)
    b = run("", Config(deck=NOA, deck2=NEW, base_mana=3, **kw), g, g, quiet=True)
    print(f"{name}: 弓兵入り {(a['first'] + b['second']) / 2:.1%} / 弓兵なし {(a['second'] + b['first']) / 2:.1%}")
