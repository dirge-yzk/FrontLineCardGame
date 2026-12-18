"""新しいスタッツのルール案で、耐久型（4コスト以上）をどこまで強くすれば攻撃型（4/4・5/4・6/4）と釣り合うかを測る。
(1) 同じ形のデッキ（均等・重め）で、攻撃型だけ 対 耐久型だけ、攻撃型だけ 対 半々（攻撃型と耐久型を交互）
(2) 釣り合いそうな案で、5デッキの総当たり（半々で組む）
目安: (1) がどちらも50%前後なら、攻撃型と耐久型のどちらを入れるかが選択になる
python3 new_stats_hp.py [1組あたりの試合数] [案の名前の一部…]（「総当たり」だけを指定すると (2) だけ）
"""
import sys
from itertools import combinations
from multiprocessing import Pool

from new_stats import ATK, LOW
from search_recheck import N, play
from sim import Card
from stat_curve import SHAPES

ONLY = sys.argv[2:]
HP_PLANS = {
    "今の案 3/5・3/6・3/7": {4: (3, 5), 5: (3, 6), 6: (3, 7)},
    "耐久+1 3/6・3/7・3/8": {4: (3, 6), 5: (3, 7), 6: (3, 8)},
    "1コストごとに耐久+2 3/6・3/8・3/10": {4: (3, 6), 5: (3, 8), 6: (3, 10)},
    "1コストごとに耐久+2、基準+1 3/7・3/9・3/11": {4: (3, 7), 5: (3, 9), 6: (3, 11)},
    "1コストごとに耐久+3 3/7・3/10・3/13": {4: (3, 7), 5: (3, 10), 6: (3, 13)},
}


def deck(shape, hp, kind):
    def st(c, i):
        if c <= 3:
            return LOW[c]
        if kind == "攻撃型":
            return ATK[c]
        if kind == "耐久型":
            return hp[c]
        return ATK[c] if i % 2 == 0 else hp[c]
    return tuple(Card(c, *st(c, i)) for c, n in shape.items() for i in range(n))


def h2h(dx, dy, pool):
    a = play(dx, dy, n=N // 2, pool=pool)
    b = play(dy, dx, n=N // 2, pool=pool)
    return (a["w0"] + b["w1"]) / (a["n"] + b["n"])


if __name__ == "__main__" and ONLY != ["総当たり"]:
    with Pool(4) as pool:
        print("(1) 攻撃型だけのデッキの勝率（50%に近いほど釣り合っている）")
        print("| 耐久型の案 | 均等: 対 耐久型だけ | 均等: 対 半々 | 重め: 対 耐久型だけ | 重め: 対 半々 |")
        print("|---|---|---|---|---|")
        for name, hp in HP_PLANS.items():
            if ONLY and not any(k in name for k in ONLY):
                continue
            row = []
            for shape in ("均等", "重め"):
                atk = deck(SHAPES[shape], hp, "攻撃型")
                for kind in ("耐久型", "半々"):
                    row.append(f"{h2h(atk, deck(SHAPES[shape], hp, kind), pool):.0%}")
            print(f"| {name} | " + " | ".join(row) + " |", flush=True)


# (2) 「1コストごとに攻撃+1か耐久+2」の決まりで、5デッキの総当たり
# 半々: 攻撃に全部振った型と耐久に全部振った型を交互に入れる
# 中間: 振り分けを混ぜた型（4コスト 4/4・3/6 を交互、5コスト 4/6、6コスト 5/6・4/8 を交互）
MIXES = {
    "半々（攻撃型と耐久型を交互）": {4: [(4, 4), (3, 6)], 5: [(5, 4), (3, 8)], 6: [(6, 4), (3, 10)]},
    "中間（4/4・3/6、4/6、5/6・4/8）": {4: [(4, 4), (3, 6)], 5: [(4, 6)], 6: [(5, 6), (4, 8)]},
}


def mix_deck(shape, mix):
    return tuple(Card(c, *(LOW[c] if c <= 3 else mix[c][i % len(mix[c])])) for c, n in shape.items() for i in range(n))


def round_robin(pool):
    names = list(SHAPES)
    print()
    print("(2) 1コストごとに攻撃+1か耐久+2: 5デッキの総当たり（平均勝率）")
    print("| 組み方 | " + " | ".join(names) + " | 均等同士の先手勝率 |")
    print("|---|" + "---|" * (len(names) + 1))
    for mname, mix in MIXES.items():
        decks = {s: mix_deck(SHAPES[s], mix) for s in names}
        wins = {s: [] for s in names}
        pair = {}
        for x, y in combinations(names, 2):
            wx = h2h(decks[x], decks[y], pool)
            wins[x].append(wx)
            wins[y].append(1 - wx)
            pair[(x, y)] = wx
        m = play(decks["均等"], decks["均等"], n=N, pool=pool)
        print(f"| {mname} | " + " | ".join(f"{sum(v) / len(v):.0%}" for v in wins.values())
              + f" | {m['w0'] / m['n']:.0%} |", flush=True)
        print("    " + "  ".join(f"{x}対{y} {w:.0%}" for (x, y), w in pair.items()), flush=True)


if __name__ == "__main__" and (not ONLY or "総当たり" in ONLY):
    with Pool(4) as pool:
        round_robin(pool)
