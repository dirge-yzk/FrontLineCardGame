"""強いデッキを探す。固定の対戦相手一式（ゲントレット）に対する勝率で強さを測り、1〜2枚ずつ入れ替えて上がれば採用する（山登り）。
python3 deck_search.py [1回の山登りの手数] [山登りの回数] [乱数の種]

- カードプールは cards_v2.py（新しい基準にそろえたもの）。入れ替えの候補は card_value.json（card_value.py の結果）の価値を手がかりに選ぶ
  （価値の高いカードほど入れやすく、低いカードほど抜きやすい。ただし確率なので、価値の低いカードも試される）
- 対戦相手一式: ランダムなデッキ12個（固定）、新案スタッツの通常ユニットだけのデッキ（均等・重め・超重）、
  殿堂入りのデッキ（山登りの途中で25手ごとに、そのときのデッキを加える。前の山登りのデッキも残る）
- 強さ = 固定の相手への平均勝率と、殿堂入りへの平均勝率の平均（殿堂入りがいなければ固定の相手だけ）。
  固定の相手はすぐに勝ち切ってしまうので、殿堂入りとの勝負で差がつくようにしている
- 1手ごとに試合の乱数を替え、今のデッキと候補を同じ乱数の試合で比べる（ぶれで偶然よく見えた候補を採りにくくする）
- デッキ枚数も1枚ずつ増減を試す（20〜30枚）
- 最後に、見つかったデッキを対戦相手一式と多めの試合数で戦わせて確かめる。膠着（誰もユニットを出さない試合）の割合も出す
"""
import json
import math
import random
import sys
from collections import Counter
from multiprocessing import Pool

from cards_v2 import NAMES, POOL, VANILLA, can_add, random_deck, to_cards
from new_stats_hp import MIXES, mix_deck
from sim import Game, SearchAI, current_rules
from stat_curve import SHAPES

STEPS = int(sys.argv[1]) if len(sys.argv) > 1 else 150
CLIMBS = int(sys.argv[2]) if len(sys.argv) > 2 else 3
SEED = int(sys.argv[3]) if len(sys.argv) > 3 else 1
GAMES = 8        # 1手で、相手1つあたりの試合数（先手と後手で半分ずつ）
NEIGHBORS = 3    # 1手で試す候補の数
CHECK = 400      # 最後の確認の試合数（相手1つあたり）
AI = SearchAI()
VALUE = json.load(open("card_value.json", encoding="utf-8"))["value"]


def games(args):
    """deck を先手(seat=0)または後手(seat=1)にして n 試合。deck の勝ち数（引き分けは0.5）と膠着の数を返す"""
    deck, opp, seat, seed, n = args
    rng = random.Random(seed)
    a, b = to_cards(deck), to_cards(opp)
    cfg = current_rules(deck=a, deck2=b) if seat == 0 else current_rules(deck=b, deck2=a)
    win = stall = 0.0
    for _ in range(n):
        g = Game(cfg, [AI, AI], rng)
        w = g.run()
        win += 0.5 if w is None else (1.0 if w == seat else 0.0)
        stall += g.stats["placed"] == 0
    return win, stall


def evaluate(decks, gauntlet, seed, n, pool, nfixed=None):
    """decks それぞれの、対戦相手一式への平均勝率（同じ乱数の試合で比べる）。
    nfixed があれば、前の nfixed 個（固定の相手）と残り（殿堂入り）を半分ずつの重みにする"""
    tasks = [(d, o, seat, seed + 7919 * j + seat, n // 2)
             for d in decks for j, o in enumerate(gauntlet) for seat in (0, 1)]
    res = pool.map(games, tasks)
    per = 2 * len(gauntlet)
    out = []
    for i in range(len(decks)):
        chunk = res[i * per:(i + 1) * per]
        wins = [chunk[2 * j][0] + chunk[2 * j + 1][0] for j in range(len(gauntlet))]
        stall = sum(s for _, s in chunk) / (n * len(gauntlet))
        if nfixed is not None and len(gauntlet) > nfixed:
            fit = 0.5 * sum(wins[:nfixed]) / (n * nfixed) + 0.5 * sum(wins[nfixed:]) / (n * (len(gauntlet) - nfixed))
        else:
            fit = sum(wins) / (n * len(gauntlet))
        out.append((fit, stall))
    return out


def mutate(d, rng):
    d = Counter(d)
    size = sum(d.values())
    r = rng.random()
    out_w = lambda n: math.exp(-VALUE.get(n, 0) / 3)  # noqa: E731
    in_w = lambda n: math.exp(VALUE.get(n, 0) / 3)  # noqa: E731

    def remove():
        names = list(d)
        n = rng.choices(names, [out_w(x) * d[x] for x in names])[0]
        d[n] -= 1

    def add():
        names = [x for x in NAMES if can_add(d, x)]
        d[rng.choices(names, [in_w(x) for x in names])[0]] += 1

    if r < 0.15 and size > 20:
        remove()
    elif r < 0.3 and size < 30:
        add()
    else:
        for _ in range(rng.choice((1, 1, 2))):
            remove()
            add()
    return +d


def value_deck():
    """価値の高いカードから3枚ずつ入れた25枚（山登りの出発点の1つ）"""
    d = Counter()
    for n in sorted(NAMES, key=lambda x: -VALUE.get(x, 0)):
        while d[n] < 3 and sum(d.values()) < 25:
            d[n] += 1
    return d


def show(d):
    return ", ".join(f"{n}×{k}" for n, k in sorted(d.items(), key=lambda x: (POOL[x[0]].cost, x[0])))


if __name__ == "__main__":
    rng = random.Random(SEED)
    grng = random.Random(12345)
    gauntlet = [random_deck(grng) for _ in range(12)]
    gauntlet_names = [f"ランダム{i + 1}" for i in range(12)]
    for s in ("均等", "重め", "超重"):
        d = Counter()
        for c in mix_deck(SHAPES[s], MIXES["半々（攻撃型と耐久型を交互）"]):
            d[next(n for n, x in VANILLA.items() if x == c)] += 1
        gauntlet.append(d)
        gauntlet_names.append(f"通常だけ{s}")
    champions = []
    nfixed = len(gauntlet)
    with Pool(4) as pool:
        for climb in range(CLIMBS):
            cur = value_deck() if climb == 0 else random_deck(rng)
            start = "価値の高いカードから" if climb == 0 else "ランダムなデッキから"
            print(f"## 山登り{climb + 1}（{start}、対戦相手 {len(gauntlet)} 個）", flush=True)
            for step in range(1, STEPS + 1):
                cands = [mutate(cur, rng) for _ in range(NEIGHBORS)]
                seed = rng.randrange(1 << 30)
                scores = evaluate([cur] + cands, gauntlet, seed, GAMES, pool, nfixed)
                best = max(range(len(cands)), key=lambda i: scores[i + 1][0])
                if scores[best + 1][0] > scores[0][0]:
                    cur = cands[best]
                if step % 25 == 0:
                    print(f"  {step}手: {sum(cur.values())}枚 強さの目安 {max(scores)[0]:.0%} 膠着 {scores[0][1]:.0%}  {show(cur)}", flush=True)
                    if step < STEPS:
                        gauntlet.append(Counter(cur))
                        gauntlet_names.append(f"途中{climb + 1}-{step}")
            champions.append(cur)
            gauntlet.append(cur)
            gauntlet_names.append(f"殿堂{climb + 1}")
        print()
        print(f"## 見つかったデッキの確認（対戦相手1つあたり {CHECK} 試合）")
        for i, d in enumerate(champions):
            per = []
            for j, o in enumerate(gauntlet):
                if o is d:
                    continue
                (w, s), = evaluate([d], [o], 99 + j, CHECK, pool)
                per.append((gauntlet_names[j], w, s))
            avg = sum(w for _, w, _ in per) / len(per)
            stall = sum(s for _, _, s in per) / len(per)
            print(f"- 殿堂{i + 1}（{sum(d.values())}枚）平均勝率 {avg:.0%}、膠着 {stall:.0%}: {show(d)}")
            print("    " + "  ".join(f"{n} {w:.0%}" for n, w, _ in per))
