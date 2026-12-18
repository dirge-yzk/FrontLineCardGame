"""新しいスタッツのルールの検証。
1〜3コストは N/N+1（1/2・2/3・3/4）。4コスト以上は 3/4 から1コストごとに攻撃か耐久のどちらかを+1する。
4コスト以上の通常ユニットは「攻撃型」（4/4・5/4・6/4）と「耐久型」（3/5・3/6・3/7）の2種類。
(1) stat_curve.py と同じ5デッキ（速攻・軽め・均等・重め・超重）の総当たりを、攻撃型だけ・耐久型だけ・半々で測る
(2) 同じ形のデッキで、攻撃型・耐久型・半々を直接対決させる
python3 new_stats.py [1組あたりの試合数]
"""
from itertools import combinations
from multiprocessing import Pool

from search_recheck import N, play
from sim import Card
from stat_curve import SHAPES

LOW = {1: (1, 2), 2: (2, 3), 3: (3, 4)}
ATK = {c: (c, 4) for c in (4, 5, 6)}       # 攻撃型
HP = {c: (3, c + 1) for c in (4, 5, 6)}    # 耐久型


def stats(c, kind, i):
    if c <= 3:
        return LOW[c]
    if kind == "攻撃型":
        return ATK[c]
    if kind == "耐久型":
        return HP[c]
    return ATK[c] if i % 2 == 0 else HP[c]  # 半々（交互）


def deck(shape, kind):
    return tuple(Card(c, *stats(c, kind, i)) for c, n in shape.items() for i in range(n))


KINDS = ["攻撃型", "耐久型", "半々"]

if __name__ == "__main__":
    names = list(SHAPES)
    with Pool(4) as pool:
        print("(1) 5デッキの総当たり（平均勝率）")
        print("| 4コスト以上 | " + " | ".join(names) + " | 均等同士の先手勝率 |")
        print("|---|" + "---|" * (len(names) + 1))
        for kind in KINDS:
            decks = {s: deck(SHAPES[s], kind) for s in names}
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
            print(f"| {kind} | " + " | ".join(f"{sum(v) / len(v):.0%}" for v in wins.values())
                  + f" | {m['w0'] / m['n']:.0%} |", flush=True)
            print("    " + "  ".join(f"{x}対{y} {w:.0%}" for (x, y), w in pair.items()), flush=True)
        print()
        print("(2) 同じ形のデッキで、4コスト以上の型を比べる（左の型の勝率）")
        for shape in ("均等", "重め", "超重"):
            for x, y in combinations(KINDS, 2):
                dx, dy = deck(SHAPES[shape], x), deck(SHAPES[shape], y)
                a = play(dx, dy, n=N // 2, pool=pool)
                b = play(dy, dx, n=N // 2, pool=pool)
                print(f"  {shape}: {x} 対 {y} {(a['w0'] + b['w1']) / (a['n'] + b['n']):.0%}", flush=True)
