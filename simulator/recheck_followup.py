"""3枚制限デッキ再検証の追加確認。 python3 recheck_followup.py [試合数]"""
from recheck_3copy import DECKS, h2h, swap
from sim import Card

D30 = DECKS["3枚制限・30枚"]
D20 = DECKS["3枚制限・20枚"]

if __name__ == "__main__":
    print("## 2枚引くスペルを、同じコストの通常ユニットと比べる（2枚引く入りデッキの勝率）")
    print("| 2枚引くのコスト | 比較相手 | 30枚デッキ | 20枚デッキ |")
    print("|---|---|---|---|")
    for cost in (1, 2, 3):
        row = []
        for deck in (D30, D20):
            n = sum(1 for c in deck if c.spell == "draw2")
            mine = swap(deck, lambda c: c.spell == "draw2", [Card(cost, 0, 0, spell="draw2")] * n)
            ctl = swap(deck, lambda c: c.spell == "draw2", [Card(cost, cost, cost + 1)] * n)
            row.append(h2h(mine, ctl))
        print(f"| {cost} | {cost}コスト {cost}/{cost + 1} | {row[0]:.1%} | {row[1]:.1%} |")

    print()
    print("## 弓兵と2ダメージスペルの関係（30枚デッキ、弓兵入りの勝率）")
    nb = sum(1 for c in D30 if c.spell == "bolt2")
    no_bolt = swap(D30, lambda c: c.spell == "bolt2", [Card(1, 1, 2)] * nb)
    archers = [c for c in no_bolt if c.archer]
    ctl = swap(no_bolt, lambda c: c.archer, [Card(c.cost, c.cost, c.cost + 1) for c in archers])
    print(f"| 両デッキとも2ダメージなし | {h2h(no_bolt, ctl):.1%} |")
    archers = [c for c in D30 if c.archer]
    ctl = swap(D30, lambda c: c.archer, [Card(c.cost, c.cost, c.cost + 1) for c in archers])
    print(f"| 両デッキとも2ダメージ3枚 | {h2h(D30, ctl):.1%} |")
