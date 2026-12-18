"""新カード入りデッキの全体の数値と、デッキ枚数による有利不利。 python3 deck_size.py [試合数]
共通: 現行ルール（current_rules）・貪欲AI同士
"""
import random

from run import N, run
from sim import (MESSENGER, SPEAR, STANDARD_DECK_20, STANDARD_DECK_25, STANDARD_DECK_30, WALL, Game, GreedyAI,
                 current_rules, deck_from)

g = GreedyAI()
DECKS = {"30枚": STANDARD_DECK_30, "25枚": STANDARD_DECK_25, "20枚": STANDARD_DECK_20}


# 中身の比率がまったく同じ20枚と30枚（各カード2枚ずつ / 3枚ずつ）
FAIR_SETS = {
    "ユニット中心": ["v1", "v2", "v3", "v4", "v5", "a2", "a3", "a4", "bolt", SPEAR],
    "カードを引く効果が多い": ["v2", "v3", "v4", "a2", "a3", WALL, SPEAR, MESSENGER, "bolt", "draw"],
}


def fair_size_test(keys, seed=1):
    """20枚側の勝率を、20枚側の山札が残っていた試合と尽きた試合に分けて返す"""
    d20, d30 = deck_from({k: 2 for k in keys}), deck_from({k: 3 for k in keys})
    rng, g_ = random.Random(seed), GreedyAI()
    win, n = [0, 0], [0, 0]
    for i in range(N):
        seat = i % 2  # 20枚デッキの席（先後を交互に）
        cfg = current_rules(deck=d20 if seat == 0 else d30, deck2=d30 if seat == 0 else d20)
        game = Game(cfg, [g_, g_], rng)
        w = game.run()
        k = 0 if game.deck[seat] else 1
        n[k] += 1
        win[k] += w == seat
    return sum(win) / N, n[0] / N, win[0] / max(1, n[0]), win[1] / max(1, n[1])


def h2h(deck, other):
    a = run("", current_rules(deck=deck, deck2=other), g, g, quiet=True)
    b = run("", current_rules(deck=other, deck2=deck), g, g, quiet=True)
    return (a["first"] + b["second"]) / 2


if __name__ == "__main__":
    print("## 同じデッキ同士")
    print("| デッキ | 先手勝率 | 決着ターン（両者通算・中央値） | デッキ切れ | 引き分け | 12ターン目のマナ |")
    print("|---|---|---|---|---|---|")
    for name, deck in DECKS.items():
        o = run("", current_rules(deck=deck), g, g, quiet=True)
        print(f"| {name} | {o['first']:.1%} | {o['median']} | {o['deck_out']:.1%} | {o['draw']:.1%} | {o['mana12']:.1f} |", flush=True)
    print()
    print("## 枚数の違うデッキの直接対決（左のデッキの勝率、先後入れ替えて合算）")
    print("| 対戦 | 勝率 |")
    print("|---|---|")
    for a, b in (("20枚", "30枚"), ("25枚", "30枚"), ("20枚", "25枚")):
        print(f"| {a} 対 {b} | {h2h(DECKS[a], DECKS[b]):.1%} |", flush=True)
    print("（上の3つのデッキは中身の比率も少し違うので、枚数だけの差ではない）")
    print()
    print("## 中身の比率を同じにした20枚と30枚の直接対決（20枚側の勝率）")
    print("| デッキ | 全体 | 20枚側の山札が残っていた試合の割合 | その勝率 | 山札が尽きた試合の勝率 |")
    print("|---|---|---|---|---|")
    for name, keys in FAIR_SETS.items():
        tot, share, w_left, w_out = fair_size_test(keys)
        print(f"| {name} | {tot:.1%} | {share:.0%} | {w_left:.1%} | {w_out:.1%} |", flush=True)
