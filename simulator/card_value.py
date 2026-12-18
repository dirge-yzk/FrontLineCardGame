"""カードの強さを、ランダムなデッキ同士の大量の試合から回帰で推定する（evolve.py の「勝った側にしか入っていないカード」の数え方より、ほかのカードの影響を差し引ける）。
python3 card_value.py [試合数] [乱数の種]

- カードプールは cards_v2.py（新しい基準にそろえたもの。通常ユニットは何枚でも、ほかは3枚まで。デッキは20〜30枚）
- 1試合ごとに新しいランダムなデッキを2つ作り、読みのあるAI同士で1試合
- ロジスティック回帰: 勝つ確率 = σ( Σ 価値[カード] × (Aの枚数 − Bの枚数)（25枚あたりに換算） + 先手の効果 + 枚数の効果 )
  基準は「通常3 3/4」。価値は「25枚のデッキで、通常3 3/4 を1枚このカードに替えたときの勝率の変化（50%付近）」に直して表示する
- 誰もユニットを出さないまま終わった試合（膠着）の割合も出す
"""
import random
import sys
from multiprocessing import Pool

import numpy as np

from cards_v2 import NAMES, POOL, random_deck, to_cards
from sim import Game, SearchAI, current_rules

GAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 40000
SEED = int(sys.argv[2]) if len(sys.argv) > 2 else 1
BASE = "通常3 3/4"
AI = SearchAI()


def chunk(args):
    seed, n = args
    rng = random.Random(seed)
    rows = []
    for _ in range(n):
        a, b = random_deck(rng), random_deck(rng)
        g = Game(current_rules(deck=to_cards(a), deck2=to_cards(b)), [AI, AI], rng)
        w = g.run()
        rows.append((dict(a), dict(b), w, g.stats["placed"], g.turn))
    return rows


def features(a, b):
    sa, sb = sum(a.values()), sum(b.values())
    x = [25 * (a.get(n, 0) / sa - b.get(n, 0) / sb) for n in NAMES if n != BASE]
    return x + [1.0, (sa - sb) / 10]  # 先手（a が先手）、枚数の差（10枚あたり）


def fit(X, y, ridge=1.0, iters=50):
    """ロジスティック回帰（ニュートン法、リッジ付き）。係数と標準誤差を返す"""
    w = np.zeros(X.shape[1])
    for _ in range(iters):
        p = 1 / (1 + np.exp(-X @ w))
        grad = X.T @ (y - p) - ridge * w
        H = (X * (p * (1 - p))[:, None]).T @ X + ridge * np.eye(X.shape[1])
        step = np.linalg.solve(H, grad)
        w += step
        if np.abs(step).max() < 1e-8:
            break
    se = np.sqrt(np.diag(np.linalg.inv(H)))
    return w, se


if __name__ == "__main__":
    k = 32
    with Pool(4) as pool:
        parts = pool.map(chunk, [(SEED * 1000 + i, GAMES // k) for i in range(k)])
    rows = [r for p in parts for r in p]
    X, y = [], []
    stalls = 0
    for a, b, w, placed, turn in rows:
        if placed == 0:
            stalls += 1
        if w is None:
            continue
        X.append(features(a, b))
        y.append(1.0 if w == 0 else 0.0)
    X, y = np.array(X), np.array(y)
    w, se = fit(X, y)
    names = [n for n in NAMES if n != BASE]
    print(f"試合数 {len(rows)}（決着 {len(y)}）、先手の勝率 {y.mean():.1%}、膠着（誰もユニットを出さなかった試合）{stalls / len(rows):.1%}")
    print(f"先手の効果: 勝率にして {100 * (1 / (1 + np.exp(-w[-2])) - 0.5):+.1f} ポイント")
    print(f"デッキ枚数の効果: 10枚多いと {100 * w[-1] / 4:+.1f} ポイント（±{100 * 2 * se[-1] / 4:.1f}）")
    print()
    print(f"## カードの価値（25枚のデッキで「{BASE}」1枚をそのカードに替えたときの勝率の変化。± は95%の幅）")
    print("| 順位 | カード | 価値 | ± |")
    print("|---|---|---|---|")
    vals = sorted(zip(names, w[:-2], se[:-2]), key=lambda t: -t[1])
    vals.insert(next(i for i, v in enumerate(vals) if v[1] < 0), (BASE, 0.0, 0.0))
    for i, (n, c, s) in enumerate(vals, 1):
        print(f"| {i} | {n} | {100 * c / 4:+.1f} | {100 * 2 * s / 4:.1f} |")
    import json
    with open("card_value.json", "w", encoding="utf-8") as f:
        json.dump({"base": BASE, "games": len(rows), "value": {n: 100 * c / 4 for n, c, _ in vals},
                   "ci95": {n: 100 * 2 * s / 4 for n, _, s in vals}}, f, ensure_ascii=False, indent=1)
