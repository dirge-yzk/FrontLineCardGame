"""弓兵と2ダメージの釣り合いを調整する案の比較。 python3 archer_fix.py [試合数]
弓兵入りデッキと、弓兵を同じコストの通常ユニットにしたデッキの直接対決（両デッキとも2ダメージ3枚入り）。
"""
from run import run
from sim import GreedyAI, Card, current_rules, deck_from

g = GreedyAI()


def h2h(deck, control, **rules):
    a = run("", current_rules(deck=deck, deck2=control, **rules), g, g, quiet=True)
    b = run("", current_rules(deck=control, deck2=deck, **rules), g, g, quiet=True)
    return (a["first"] + b["second"]) / 2


def decks(archer_hp_bonus):
    rest = {"v1": 3, "v2": 3, "v3": 3, "v4": 3, "v5": 2, "v6": 2, "bolt": 3, "draw": 2}
    mine = deck_from(rest) + tuple(Card(c, c, c - 1 + archer_hp_bonus, True) for c in (2, 3, 4) for _ in range(3))
    ctl = deck_from(rest) + tuple(Card(c, c, c + 1) for c in (2, 3, 4) for _ in range(3))
    return mine, ctl


if __name__ == "__main__":
    print("| 案 | 弓兵入りの勝率 | 先手勝率（弓兵入り同士） |")
    print("|---|---|---|")
    for name, bonus, rules in [
        ("今のまま（弓兵 N/N-1、2ダメージは後衛も狙える）", 0, {}),
        ("弓兵を N/N にする", 1, {}),
        ("2ダメージは前衛だけ", 0, {"bolt_rear": False}),
        ("弓兵 N/N ＋ 2ダメージは前衛だけ", 1, {"bolt_rear": False}),
    ]:
        mine, ctl = decks(bonus)
        same = run("", current_rules(deck=mine, **rules), g, g, quiet=True)
        print(f"| {name} | {h2h(mine, ctl, **rules):.1%} | {same['first']:.1%} |", flush=True)
