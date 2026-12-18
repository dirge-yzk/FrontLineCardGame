"""ランダムなデッキ同士を戦わせ、勝った側にしか入っていなかったカードを記録する。
負けた側のデッキの一部を、勝った側にしか入っていなかったカードに入れ替える作業を繰り返して、強いカード・強いデッキを探す。
python3 evolve.py [世代数] [1対戦の試合数] [デッキ数] [乱数の種]

- スタッツは新案（1〜3コストは 1/2・2/3・3/4、4コスト以上は 3/4 から1コストごとに攻撃+1か耐久+2）
  通常ユニットは振り分けの違う型を全部入れる（4コスト 4/4・3/6、5コスト 5/4・4/6・3/8、6コスト 6/4・5/6・4/8・3/10）
- 通常ユニットは何枚でも、ほかのカードは3枚まで。デッキは20〜30枚
- 能力つきユニットとスペルは、今の暫定の数値のまま（第4弾は測定で釣り合った案）
- 1世代: デッキを2つずつ組にして対戦（先手と後手を交互に、読みのあるAI同士）。勝ち越した側を勝ちとする（引き分けは何もしない）
- 記録: 勝った側にしか入っていなかったカード（勝ちのみ）と、負けた側にしか入っていなかったカード（負けのみ）を数える
- 入れ替え: 負けた側の「負けのみ」のカードを最大 SWAP 枚抜き、勝った側の「勝ちのみ」のカードを入れる。
  勝ちのみのカードがなければ、勝った側のほうが多く入れていたカードを使う。
  デッキ枚数は勝った側の枚数に1枚ずつ近づける。
  まれに（MUTATE の確率で）1枚をカードプールのランダムなカードに替える（一度消えたカードが戻れるように）
"""
import random
import sys
from collections import Counter
from multiprocessing import Pool

from sim import (BOLT2, BUFF2, CAPTAIN, CAVALRY, DRAGON, DRAW1, DRAW2, FIREBALL, GENERAL, GIANT, GRAVEBOLT, HULK,
                 MEDIC, MESSENGER, RAIN1, RALLY, REANIMATE, ROCKFALL, SACRIFICE, SHIELD, SLIME, SPEAR, STEAL, SUPPLY,
                 SWORDSMAN, WALL, AMBUSH, Card, Game, SearchAI, current_rules)

GENS = int(sys.argv[1]) if len(sys.argv) > 1 else 300
GAMES = int(sys.argv[2]) if len(sys.argv) > 2 else 8
POP = int(sys.argv[3]) if len(sys.argv) > 3 else 32
SEED = int(sys.argv[4]) if len(sys.argv) > 4 else 1
SWAP = 3
MUTATE = 0.2

VANILLA = {}
for c, stats in {1: [(1, 2)], 2: [(2, 3)], 3: [(3, 4)], 4: [(4, 4), (3, 6)], 5: [(5, 4), (4, 6), (3, 8)],
                 6: [(6, 4), (5, 6), (4, 8), (3, 10)]}.items():
    for a, h in stats:
        VANILLA[f"通常{c} {a}/{h}"] = Card(c, a, h)
OTHERS = {
    "弓兵2 1/1": Card(2, 1, 1, True), "弓兵3 2/2": Card(3, 2, 2, True), "弓兵4 3/3": Card(4, 3, 3, True),
    "盾兵2 1/5": WALL, "槍兵3 3/4": SPEAR, "伝令3 1/2": MESSENGER, "騎兵3 3/3": CAVALRY, "隊長3 3/4": CAPTAIN,
    "軍医2 2/3": MEDIC, "補給兵1 1/2": SUPPLY, "剣士2 2/2": SWORDSMAN, "粘体3 3/4": SLIME, "巨人7 7/8": GIANT,
    "竜8 8/9": DRAGON, "将軍6 6/7": GENERAL, "伏兵5 5/6": AMBUSH,
    "見習い魔術師2 2/2": Card(2, 2, 2, ability="spellgrow"), "狂獣4 6/7": HULK,
    "抜け殻3 3/3": Card(3, 3, 3, ability="deathtoken"),
    "2ダメージ1": BOLT2, "2枚引く4": DRAW2, "鼓舞1": BUFF2, "火矢の雨1": RAIN1, "落石2": ROCKFALL, "火炎1": FIREBALL,
    "生贄0": SACRIFICE, "閃き1": DRAW1, "業火2": Card(2, 0, 0, spell="wipe2"), "魔弾2": GRAVEBOLT, "守りの結界1": SHIELD,
    "魅了6": STEAL, "死者蘇生4": REANIMATE, "号令2": RALLY,
}
POOL = {**VANILLA, **OTHERS}
NAMES = list(POOL)


def limit(name):
    return 10 ** 6 if name in VANILLA else 3


def can_add(deck, name):
    return deck[name] < limit(name)


def random_deck(rng):
    size = rng.randint(20, 30)
    d = Counter()
    while sum(d.values()) < size:
        n = rng.choice(NAMES)
        if can_add(d, n):
            d[n] += 1
    return d


def to_cards(d):
    return tuple(POOL[n] for n, k in sorted(d.items()) for _ in range(k))


AI = SearchAI()


def match(args):
    d0, d1, seed, games = args
    rng = random.Random(seed)
    c0, c1 = to_cards(d0), to_cards(d1)
    w = [0, 0]
    for i in range(games):
        first = i % 2  # 先手を交互に
        decks = (c0, c1) if first == 0 else (c1, c0)
        g = Game(current_rules(deck=decks[0], deck2=decks[1]), [AI, AI], rng)
        r = g.run()
        if r is not None:
            w[r if first == 0 else 1 - r] += 1
    return w


def instances(d, names):
    return [n for n in names for _ in range(d[n])]


def update(loser, winner, rng):
    """負けた側のデッキを、勝った側にしか入っていないカードで入れ替える"""
    win_only = [n for n in winner if n not in loser]
    lose_only = [n for n in loser if n not in winner]
    if not win_only:
        win_only = [n for n in winner if winner[n] > loser[n]]
    if not lose_only:
        lose_only = [n for n in loser if loser[n] > winner[n]]
    out_pool = instances(loser, lose_only)
    rng.shuffle(out_pool)
    for n in out_pool[:SWAP]:
        loser[n] -= 1
        adds = [m for m in win_only if can_add(loser, m)]
        if adds:
            loser[rng.choice(adds)] += 1
        else:
            loser[n] += 1  # 入れられるものがなければ戻す
    loser += Counter()  # 0枚を消す
    size, target = sum(loser.values()), sum(winner.values())
    if target < size and size > 20:
        rest = instances(loser, lose_only) or instances(loser, list(loser))
        loser[rng.choice(rest)] -= 1
    elif target > size and size < 30:
        adds = [m for m in win_only if can_add(loser, m)] or [m for m in winner if can_add(loser, m)]
        if adds:
            loser[rng.choice(adds)] += 1
    if rng.random() < MUTATE:
        out = rng.choice(instances(loser, list(loser)))
        loser[out] -= 1
        while True:
            m = rng.choice(NAMES)
            if can_add(loser, m):
                loser[m] += 1
                break
    loser += Counter()
    return loser


def run(gens=GENS, games=GAMES, pop=POP, seed=SEED, pool=None, report_every=50):
    rng = random.Random(seed)
    decks = [random_deck(rng) for _ in range(pop)]
    win_only, lose_only = Counter(), Counter()
    in_win, in_lose = Counter(), Counter()   # 勝った側・負けた側に入っていた回数
    record = [[0, 0] for _ in range(pop)]     # 直近の世代の勝ち負け（デッキの番号ごと）
    for gen in range(1, gens + 1):
        order = list(range(pop))
        rng.shuffle(order)
        pairs = [(order[i], order[i + 1]) for i in range(0, pop, 2)]
        res = pool.map(match, [(decks[a], decks[b], rng.randrange(1 << 30), games) for a, b in pairs])
        for (a, b), (wa, wb) in zip(pairs, res):
            if wa == wb:
                continue
            w, l = (a, b) if wa > wb else (b, a)
            W, L = decks[w], decks[l]
            for n in W:
                in_win[n] += 1
                if n not in L:
                    win_only[n] += 1
            for n in L:
                in_lose[n] += 1
                if n not in W:
                    lose_only[n] += 1
            if gen > gens - 100:
                record[w][0] += 1
                record[l][1] += 1
            decks[l] = update(Counter(L), W, rng)
        if report_every and gen % report_every == 0:
            freq = Counter()
            for d in decks:
                freq.update(d)
            top = ", ".join(f"{n}×{k}" for n, k in freq.most_common(12))
            sizes = sorted(sum(d.values()) for d in decks)
            print(f"[{gen}世代] デッキ枚数 {sizes[0]}〜{sizes[-1]}（中央 {sizes[len(sizes) // 2]}）  よく入っているカード: {top}", flush=True)
    return decks, win_only, lose_only, in_win, in_lose, record


if __name__ == "__main__":
    with Pool(4) as pool:
        decks, win_only, lose_only, in_win, in_lose, record = run(pool=pool)
    print()
    print("## カードの記録（勝ちのみ = 勝った側にしか入っていなかった回数）")
    print("| カード | 勝ちのみ | 負けのみ | 勝ちのみの割合 | 最後の世代で入っているデッキ数 | 合計枚数 |")
    print("|---|---|---|---|---|---|")
    final_in = Counter(n for d in decks for n in d)
    final_n = Counter()
    for d in decks:
        final_n.update(d)
    rows = []
    for n in NAMES:
        wo, lo = win_only[n], lose_only[n]
        rate = wo / (wo + lo) if wo + lo else float("nan")
        rows.append((rate if wo + lo else -1, n, wo, lo, rate))
    for _, n, wo, lo, rate in sorted(rows, reverse=True):
        print(f"| {n} | {wo} | {lo} | {rate:.0%} | {final_in[n]} | {final_n[n]} |")
    print()
    print("## 最後の世代のデッキ（直近100世代の勝ち越し順、上位5つ）")
    ranked = sorted(range(len(decks)), key=lambda i: -(record[i][0] - record[i][1]))
    for i in ranked[:5]:
        d = decks[i]
        body = ", ".join(f"{n}×{k}" for n, k in sorted(d.items(), key=lambda x: (POOL[x[0]].cost, x[0])))
        print(f"- デッキ{i}（{sum(d.values())}枚、直近 {record[i][0]}勝{record[i][1]}敗）: {body}")
