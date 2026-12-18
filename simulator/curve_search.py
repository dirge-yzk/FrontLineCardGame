"""強いマナカーブ（各コストの採用枚数）を探す。
python3 curve_search.py [1回の山登りの手数] [乱数の種]

- デッキを「コストごとの枚数」だけで表す。各コストの中身は、card_value.json の価値が高いカードから詰める
  （能力つき・スペルは3枚まで、通常ユニットは何枚でも）。カードの選び方ではなく、コストの配分だけを比べるため
- 山登り: 1手ごとに「あるコストの1枚を別のコストへ移す」「1枚増やす・減らす（20〜30枚）」の候補を試し、
  対戦相手一式への勝率が上がれば採用する。今のカーブと候補は同じ乱数の試合で比べる
- 対戦相手一式: cards_v2.py のランダムなデッキ12個（固定）と、殿堂入り（25手ごとのカーブのデッキ。半分の重み）
- 出発点を「軽め」「均等」「重め」の3つにして、同じところへ行き着くかを見る
"""
import json
import random
import sys
from collections import Counter
from multiprocessing import Pool

from cards_v2 import NAMES, POOL, VANILLA, random_deck
from deck_search import evaluate

STEPS = int(sys.argv[1]) if len(sys.argv) > 1 else 120
SEED = int(sys.argv[2]) if len(sys.argv) > 2 else 1
GAMES = 8
NEIGHBORS = 3
CHECK = 300
VALUE = json.load(open("card_value.json", encoding="utf-8"))["value"]
COSTS = sorted({c.cost for c in POOL.values()})
BY_COST = {c: sorted((n for n in NAMES if POOL[n].cost == c), key=lambda n: -VALUE.get(n, 0)) for c in COSTS}


def cap(c):
    """そのコストに入れられる最大枚数"""
    return 10 ** 6 if any(n in VANILLA for n in BY_COST[c]) else 3 * len(BY_COST[c])


def fill(curve):
    """コストごとの枚数から、価値の高いカードを詰めたデッキを作る"""
    d = Counter()
    for c, k in curve.items():
        for n in BY_COST[c]:
            take = k if n in VANILLA else min(3, k)
            d[n] += take
            k -= take
            if k == 0:
                break
    return +d


def mutate(curve, rng):
    cur = Counter(curve)
    size = sum(cur.values())
    r = rng.random()
    if r < 0.15 and size > 20:
        cur[rng.choice([c for c in COSTS if cur[c] > 0])] -= 1
    elif r < 0.3 and size < 30:
        cur[rng.choice([c for c in COSTS if cur[c] < cap(c)])] += 1
    else:
        for _ in range(rng.choice((1, 1, 2))):
            a = rng.choice([c for c in COSTS if cur[c] > 0])
            b = rng.choice([c for c in COSTS if c != a and cur[c] < cap(c)])
            cur[a] -= 1
            cur[b] += 1
    return +cur


def show(curve):
    return " ".join(f"{c}:{curve.get(c, 0)}" for c in COSTS) + f"（{sum(curve.values())}枚、平均 {avg(curve):.2f}）"


def avg(curve):
    return sum(c * k for c, k in curve.items()) / sum(curve.values())


STARTS = {
    "軽め": {1: 6, 2: 7, 3: 6, 4: 3, 5: 2, 6: 1},
    "均等": {1: 3, 2: 4, 3: 4, 4: 4, 5: 4, 6: 3, 7: 2, 8: 1},
    "重め": {2: 2, 3: 3, 4: 5, 5: 6, 6: 5, 7: 2, 8: 2},
}

if __name__ == "__main__":
    rng = random.Random(SEED)
    grng = random.Random(12345)
    gauntlet = [random_deck(grng) for _ in range(12)]
    names = [f"ランダム{i + 1}" for i in range(12)]
    nfixed = len(gauntlet)
    champions = []
    with Pool(4) as pool:
        for label, start in STARTS.items():
            cur = Counter(start)
            print(f"## 山登り（出発点: {label} {show(cur)}）", flush=True)
            for step in range(1, STEPS + 1):
                cands = [mutate(cur, rng) for _ in range(NEIGHBORS)]
                seed = rng.randrange(1 << 30)
                scores = evaluate([fill(cur)] + [fill(c) for c in cands], gauntlet, seed, GAMES, pool, nfixed)
                best = max(range(len(cands)), key=lambda i: scores[i + 1][0])
                if scores[best + 1][0] > scores[0][0]:
                    cur = cands[best]
                if step % 20 == 0:
                    print(f"  {step}手: 強さの目安 {max(scores)[0]:.0%}  {show(cur)}", flush=True)
                    if step % 40 == 0 and step < STEPS:
                        gauntlet.append(fill(cur))
                        names.append(f"途中{label}{step}")
            champions.append((label, cur))
            gauntlet.append(fill(cur))
            names.append(f"殿堂{label}")
        print()
        print(f"## 見つかったカーブの確認（対戦相手1つあたり {CHECK} 試合）")
        for label, cur in champions:
            d = fill(cur)
            per = []
            for j, o in enumerate(gauntlet):
                if names[j] == f"殿堂{label}":
                    continue
                (w, s), = evaluate([d], [o], 99 + j, CHECK, pool)
                per.append((names[j], w))
            rand = sum(w for n, w in per if n.startswith("ランダム")) / 12
            rest = [(n, w) for n, w in per if not n.startswith("ランダム")]
            print(f"- 出発点 {label}: {show(cur)}  ランダム12個に {rand:.0%}")
            print("    " + "  ".join(f"{n} {w:.0%}" for n, w in rest))
            print("    中身: " + ", ".join(f"{n}×{k}" for n, k in sorted(d.items(), key=lambda x: (POOL[x[0]].cost, -x[1]))))
