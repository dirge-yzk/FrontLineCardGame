"""弓兵のスタッツ比較（中央寄せなし・貪欲AI同士・基本マナ3）。 python3 archer_stats.py [試合数]"""
from run import run
from sim import Config, GreedyAI, RandomAI, build_deck

g, r = GreedyAI(), RandomAI()
BASE = {1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}
ARCH = {2: 2, 3: 2, 4: 2}
LOW_COST = build_deck(BASE, ARCH, hp_bonus=1, archer_style="low_cost")  # 弓兵 2c1/2 3c2/3 4c3/4
LOW_HP = build_deck(BASE, ARCH, hp_bonus=1, archer_style="low_hp")      # 弓兵 2c2/2 3c3/3 4c4/4
NOA = build_deck({1: 5, 2: 7, 3: 7, 4: 7, 5: 2, 6: 2}, hp_bonus=1)        # 弓兵の枠を通常ユニットに

cases = [
    ("弓兵 N-1/N（前回）・先制なし", LOW_COST, {}),
    ("弓兵 N-1/N（前回）・先制あり", LOW_COST, {"archer_first": True}),
    ("弓兵 N/N（新案）・先制なし", LOW_HP, {}),
    ("弓兵 N/N（新案）・先制あり", LOW_HP, {"archer_first": True}),
]
results = []
for name, deck, kw in cases:
    o = run(name, Config(deck=deck, base_mana=3, **kw), g, g)
    a = run("", Config(deck=deck, deck2=NOA, base_mana=3, **kw), g, g, quiet=True)
    b = run("", Config(deck=NOA, deck2=deck, base_mana=3, **kw), g, g, quiet=True)
    results.append((name, (a["first"] + b["second"]) / 2, (a["second"] + b["first"]) / 2))

print("## 弓兵入りデッキ vs 弓兵なしデッキ（先後入れ替えて合算）")
for name, w, l in results:
    print(f"{name}: 弓兵入り {w:.1%} / 弓兵なし {l:.1%}")

print()
run("確認用: 貪欲AI(先手) vs ランダムAI(後手) / 弓兵N/N・先制あり",
    Config(deck=LOW_HP, base_mana=3, archer_first=True), g, r)
