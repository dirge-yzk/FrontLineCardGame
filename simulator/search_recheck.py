"""読みのあるAI（SearchAI）同士で、主な測定をやり直す。 python3 search_recheck.py [試合数] [項目の一部…]
試合数は1条件あたり（先後を入れ替えて半分ずつ）。4プロセスで並列に回す。
"""
import random
import statistics
import sys
from multiprocessing import Pool

from deck_size import FAIR_SETS
from new_cards import with_card
from sim import (BUFF2, CAPTAIN, CAVALRY, CURRENT_SPELL_DECK, DRAW2, MEDIC, MESSENGER, RAIN1, SPEAR,
                 STANDARD_DECK_20, STANDARD_DECK_25, STANDARD_DECK_30, SUPPLY, WALL, Card, Game, GreedyAI, SearchAI,
                 current_rules, deck_from)
from synergy import CORES, FILLER

N = int(sys.argv[1]) if len(sys.argv) > 1 else 2000
ONLY = sys.argv[2:]
AIS = {"search": SearchAI(), "greedy": GreedyAI()}


def _chunk(args):
    """deck0 が先手、deck1 が後手で n 試合。結果を集計して返す"""
    deck0, deck1, ai0, ai1, seed, n, rules = args
    rng = random.Random(seed)
    cfg = current_rules(deck=deck0, deck2=deck1, **rules)
    out = {"w0": 0, "w1": 0, "draw": 0, "turns": [], "empty0": 0, "w0_empty": 0, "w0_left": 0}
    for _ in range(n):
        g = Game(cfg, [AIS[ai0], AIS[ai1]], rng)
        w = g.run()
        out["w0" if w == 0 else "w1" if w == 1 else "draw"] += 1
        out["turns"].append(g.turn)
        empty = not g.deck[0]
        out["empty0"] += empty
        out["w0_empty" if empty else "w0_left"] += w == 0
    return out


def play(deck0, deck1, ai0="search", ai1="search", n=N, rules=None, pool=None):
    k = 4
    tasks = [(deck0, deck1, ai0, ai1, 1000 + i, n // k, rules or {}) for i in range(k)]
    parts = pool.map(_chunk, tasks)
    tot = {key: sum(p[key] for p in parts) if key != "turns" else sum((p[key] for p in parts), [])
           for key in parts[0]}
    tot["n"] = n // k * k
    return tot


def h2h(deck, other, pool, ai="search", ai_other="search", rules=None):
    """deck の勝率（先後入れ替えて合算）"""
    a = play(deck, other, ai, ai_other, N // 2, rules, pool)
    b = play(other, deck, ai_other, ai, N // 2, rules, pool)
    return (a["w0"] + b["w1"]) / (a["n"] + b["n"])


def want(name):
    return not ONLY or any(k in name for k in ONLY)


if __name__ == "__main__":
    with Pool(4) as pool:
        if want("強さ"):
            print("## AIの強さ（SearchAI の勝率、検証用30枚デッキ同士）")
            print(f"SearchAI 対 GreedyAI: {h2h(STANDARD_DECK_30, STANDARD_DECK_30, pool, 'search', 'greedy'):.1%}")
            print()
        if want("全体"):
            print("## 同じデッキ同士（SearchAI 同士）")
            print("| デッキ | 先手勝率 | 決着ターン（両者通算・中央値） | 先手の山札が尽きた試合 | 引き分け |")
            print("|---|---|---|---|---|")
            for name, deck in (("30枚", STANDARD_DECK_30), ("25枚", STANDARD_DECK_25), ("20枚", STANDARD_DECK_20)):
                o = play(deck, deck, pool=pool)
                print(f"| {name} | {o['w0'] / o['n']:.1%} | {statistics.median(o['turns'])} | {o['empty0'] / o['n']:.1%} "
                      f"| {o['draw'] / o['n']:.1%} |", flush=True)
            print()
        if want("カード"):
            print("## カードの強さ（同じコストの通常ユニットと入れ替えた直接対決。基準は新カードなしのデッキ）")
            print("| カード | SearchAI | （参考）GreedyAI |")
            print("|---|---|---|")
            base = CURRENT_SPELL_DECK
            rest = {"v1": 3, "v2": 3, "v3": 3, "v4": 3, "v5": 2, "v6": 2, "bolt": 3, "draw": 2}
            arch = deck_from({**rest, "a2": 3, "a3": 3, "a4": 3})
            no_arch = deck_from({**rest, "v2": 6, "v3": 6, "v4": 6})
            no_bolt = deck_from({k: v for k, v in rest.items() if k != "bolt"} | {"a2": 3, "a3": 3, "a4": 3, "v1": 6})
            no_draw = deck_from({k: v for k, v in rest.items() if k != "draw"} | {"a2": 3, "a3": 3, "a4": 3, "v4": 5})
            rows = [("弓兵 N-1/N-1", arch, no_arch), ("2ダメージ", base, no_bolt), ("2枚引く（4コスト）", base, no_draw)]
            for name, card in (("盾兵 2コスト 1/5", WALL), ("槍兵 3コスト 3/4", SPEAR), ("伝令 3コスト 1/2", MESSENGER),
                               ("鼓舞 1コスト", BUFF2), ("火矢の雨 1コスト", RAIN1), ("騎兵 3コスト 3/3", CAVALRY),
                               ("隊長 3コスト 3/4", CAPTAIN), ("軍医 2コスト 2/3", MEDIC), ("補給兵 1コスト 1/2", SUPPLY)):
                rows.append((name, with_card(card), base))
            for name, mine, ctl in rows:
                print(f"| {name} | {h2h(mine, ctl, pool):.1%} | {h2h(mine, ctl, pool, 'greedy', 'greedy'):.1%} |", flush=True)
            print()
        if want("シナジー"):
            print("## シナジーを狙ったデッキ（SearchAI 同士）")
            print("| デッキ | 20枚版 対 検証用30枚 | 30枚版 対 検証用30枚 | 20枚版 対 30枚版 |")
            print("|---|---|---|---|")
            for name, core in CORES.items():
                d20 = deck_from(core)
                d30 = deck_from({**core, **{k: v + core.get(k, 0) for k, v in FILLER.items()}})
                print(f"| {name} | {h2h(d20, STANDARD_DECK_30, pool):.1%} | {h2h(d30, STANDARD_DECK_30, pool):.1%} "
                      f"| {h2h(d20, d30, pool):.1%} |", flush=True)
            print()
        if want("枚数"):
            print("## 中身の比率を同じにした20枚と30枚（SearchAI 同士、20枚側の勝率）")
            print("| デッキ | 全体 | 20枚側の山札が残っていた試合の割合 | その勝率 | 山札が尽きた試合の勝率 |")
            print("|---|---|---|---|---|")
            for name, keys in FAIR_SETS.items():
                d20, d30 = deck_from({k: 2 for k in keys}), deck_from({k: 3 for k in keys})
                a = play(d20, d30, n=N // 2, pool=pool)
                b = play(d30, d20, n=N // 2, pool=pool)
                # b では20枚側が後手。後手の山札の状態は _chunk では数えていないので、先手側の a だけで内訳を出す
                tot = (a["w0"] + b["w1"]) / (a["n"] + b["n"])
                left = a["n"] - a["empty0"]
                print(f"| {name} | {tot:.1%} | {left / a['n']:.0%}（20枚側が先手の試合） | {a['w0_left'] / max(1, left):.1%} "
                      f"| {a['w0_empty'] / max(1, a['empty0']):.1%} |", flush=True)
