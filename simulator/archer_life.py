"""後衛に置いた弓兵が撃てた回数の分布。 python3 archer_life.py [試合数]"""
import random
import sys
from collections import Counter

from advance_test import COMMON, DECK, NOA
from run import run
from sim import Config, Game, GreedyAI, build_deck

N = int(sys.argv[1]) if len(sys.argv) > 1 else 2000
g = GreedyAI()


def dist(cfg):
    rng = random.Random(1)
    c = Counter()
    for _ in range(N):
        game = Game(cfg, [g, g], rng)
        game.run()
        c.update(min(a.shots, 6) for a in game.rear_archers)
    tot = sum(c.values())
    return " ".join(f"{k if k < 6 else '6+'}回:{c[k] / tot:.0%}" for k in range(7))


for adv, label in (("both", "前進=両者"), ("active", "前進=手番のみ")):
    print(f"{label}: {dist(Config(deck=DECK, advance=adv, **COMMON))}")

# 手番のみ + 弓兵を前回の N-1/N に戻した場合
WEAK = build_deck({1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}, {2: 2, 3: 2, 4: 2}, hp_bonus=1, archer_style="low_cost")
for name, deck in (("弓兵 N/N", DECK), ("弓兵 N-1/N", WEAK)):
    a = run("", Config(deck=deck, deck2=NOA, advance="active", **COMMON), g, g, quiet=True)
    b = run("", Config(deck=NOA, deck2=deck, advance="active", **COMMON), g, g, quiet=True)
    o = run("", Config(deck=deck, advance="active", **COMMON), g, g, quiet=True)
    print(f"前進=手番のみ / {name}: 弓兵なしデッキとの直接対決での勝率 {(a['first'] + b['second']) / 2:.1%} "
          f"/ 同じデッキ同士の先手勝率 {o['first']:.1%}")
