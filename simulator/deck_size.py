"""新カード入りデッキの全体の数値と、デッキ枚数による有利不利。 python3 deck_size.py [試合数]
共通: 現行ルール（current_rules）・貪欲AI同士
"""
from run import run
from sim import STANDARD_DECK_20, STANDARD_DECK_25, STANDARD_DECK_30, GreedyAI, current_rules

g = GreedyAI()
DECKS = {"30枚": STANDARD_DECK_30, "25枚": STANDARD_DECK_25, "20枚": STANDARD_DECK_20}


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
