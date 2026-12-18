"""通常ユニットのステータスのカーブ（コストごとの攻撃/耐久）を変えたとき、軽いデッキと重いデッキの釣り合いがどう変わるか。
通常ユニットだけの5つのデッキ（速攻・軽め・均等・重め・超重）を総当たりで戦わせ（先後入れ替え）、SearchAI 同士で測る。
python3 stat_curve.py [1組あたりの試合数] [カーブ名の一部…]
理想は、どのデッキの平均勝率も50%に近く、「重いほど強い」一本道にならないこと。
"""
import sys
from itertools import combinations
from multiprocessing import Pool

from search_recheck import N, play
from sim import Card

ONLY = sys.argv[2:]

CURVES = {
    "現行 N/N+1": {1: (1, 2), 2: (2, 3), 3: (3, 4), 4: (4, 5), 5: (5, 6), 6: (6, 7)},
    "A 重いほど割高 (4:4/4 5:4/5 6:5/6)": {1: (1, 2), 2: (2, 3), 3: (3, 4), 4: (4, 4), 5: (4, 5), 6: (5, 6)},
    "B 軽いほど割安 (1:2/2 2:3/3)": {1: (2, 2), 2: (3, 3), 3: (3, 4), 4: (4, 5), 5: (5, 6), 6: (6, 7)},
    "C 両方 (1:2/2 2:3/3 … 5:4/5 6:5/6)": {1: (2, 2), 2: (3, 3), 3: (3, 4), 4: (4, 4), 5: (4, 5), 6: (5, 6)},
    "D 4以上は N/N (4:4/4 5:5/5 6:6/6)": {1: (1, 2), 2: (2, 3), 3: (3, 4), 4: (4, 4), 5: (5, 5), 6: (6, 6)},
    "E 1〜3は N+1/N+1、4以上は N/N": {1: (2, 2), 2: (3, 3), 3: (4, 4), 4: (4, 4), 5: (5, 5), 6: (6, 6)},
    "F 平ら (1:2/3 2:3/3 3:3/4 4:4/5 5:5/5 6:5/6)": {1: (2, 3), 2: (3, 3), 3: (3, 4), 4: (4, 5), 5: (5, 5), 6: (5, 6)},
}

SHAPES = {
    "速攻": {1: 10, 2: 10, 3: 10},
    "軽め": {1: 6, 2: 8, 3: 8, 4: 5, 5: 3},
    "均等": {c: 5 for c in range(1, 7)},
    "重め": {2: 4, 3: 5, 4: 6, 5: 7, 6: 8},
    "超重": {4: 10, 5: 10, 6: 10},
}


def deck(curve, shape):
    return tuple(Card(c, *curve[c]) for c, n in shape.items() for _ in range(n))


if __name__ == "__main__":
    names = list(SHAPES)
    with Pool(4) as pool:
        print("| カーブ | " + " | ".join(names) + " | 均等同士の先手勝率 |")
        print("|---|" + "---|" * (len(names) + 1))
        for cname, curve in CURVES.items():
            if ONLY and not any(k in cname for k in ONLY):
                continue
            decks = {s: deck(curve, SHAPES[s]) for s in names}
            wins = {s: [] for s in names}
            pair = {}
            for x, y in combinations(names, 2):
                a = play(decks[x], decks[y], n=N // 2, pool=pool)
                b = play(decks[y], decks[x], n=N // 2, pool=pool)
                wx = (a["w0"] + b["w1"]) / (a["n"] + b["n"])
                wins[x].append(wx)
                wins[y].append(1 - wx)
                pair[(x, y)] = wx
            m = play(decks["均等"], decks["均等"], n=N, pool=pool)
            print(f"| {cname} | " + " | ".join(f"{sum(v) / len(v):.0%}" for v in wins.values())
                  + f" | {m['w0'] / m['n']:.0%} |", flush=True)
            print("    " + "  ".join(f"{x}対{y} {w:.0%}" for (x, y), w in pair.items()), flush=True)
