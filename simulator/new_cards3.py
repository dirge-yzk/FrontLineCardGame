"""追加カード第3弾の強さと、後攻向けかどうかを、読みのあるAI（SearchAI）同士で測る。
python3 new_cards3.py [試合数] [名前の一部…]
- 直接対決: そのカードを同じコスト（7コスト以上は6コスト）の通常ユニットと入れ替えたデッキ 対 基準デッキ
- 先手で / 後手で: 直接対決のうち、カード入りのデッキが先手・後手だったときの勝率
- 両者が入れたときの先手勝率: カード入りデッキ同士。基準デッキ同士より下がれば後攻向け
基準デッキ: CURRENT_SPELL_DECK（新カードなし、弓兵 N-1/N-1、2ダメージ3枚、2枚引く（4コスト）2枚）
"""
import sys
from multiprocessing import Pool

from search_recheck import N, play
from sim import CURRENT_SPELL_DECK, Card

BASE = CURRENT_SPELL_DECK
ONLY = sys.argv[2:]


def with_card(card, n=3):
    cost = min(card.cost, 6)
    if cost == 0:
        cost = 1
    deck = list(BASE)
    for _ in range(n):
        deck.remove(next(x for x in deck if x.cost == cost and not x.archer and not x.spell and not x.ability
                         and x.atk == x.cost and x.hp == x.cost + 1))
    return tuple(deck + [card] * n)


U = lambda c, a, h, ab: Card(c, a, h, ability=ab)  # noqa: E731
S = lambda c, sp: Card(c, 0, 0, spell=sp)  # noqa: E731
CANDIDATES = [
    ("剣士 3コスト 3/3 先制攻撃", U(3, 3, 3, "first"), 3),
    ("剣士 3コスト 3/4 先制攻撃", U(3, 3, 4, "first"), 3),
    ("剣士 2コスト 2/2 先制攻撃", U(2, 2, 2, "first"), 3),
    ("槍兵 3コスト 3/4 貫通", U(3, 3, 4, "trample"), 3),
    ("槍兵 3コスト 3/3 貫通", U(3, 3, 3, "trample"), 3),
    ("古参兵 3コスト 3/4 再生（毎ターン終了時に1）", U(3, 3, 4, "regen_each1"), 3),
    ("古参兵 3コスト 3/4 再生（自分のターン終了時に2）", U(3, 3, 4, "regen_own2"), 3),
    ("古参兵 3コスト 3/3 再生（自分のターン開始時に全回復）", U(3, 3, 3, "regen_startfull"), 3),
    ("古参兵 3コスト 2/4 再生（自分のターン開始時に全回復）", U(3, 2, 4, "regen_startfull"), 3),
    ("巨兵 7コスト 7/8 貫通", U(7, 7, 8, "trample"), 2),
    ("戦象 8コスト 8/9 先制攻撃＋貫通", U(8, 8, 9, "first_trample"), 2),
    ("将軍 7コスト 6/7 ほかの前衛すべての攻撃+1", U(7, 6, 7, "general"), 2),
    ("将軍 7コスト 5/6 ほかの前衛すべての攻撃+1", U(7, 5, 6, "general"), 2),
    ("落石 2コスト 列に2", S(2, "column2"), 3),
    ("落石 3コスト 列に3", S(3, "column3"), 3),
    ("火炎 2コスト 2を振り分け", S(2, "burn2"), 3),
    ("火炎 3コスト 3を振り分け", S(3, "burn3"), 3),
    ("火炎 4コスト 4を振り分け", S(4, "burn4"), 3),
    ("伏兵 4コスト 4/5 相手のユニットが多いとコスト-2", U(4, 4, 5, "ambush"), 3),
    ("伏兵 5コスト 5/6 相手のユニットが多いとコスト-2", U(5, 5, 6, "ambush"), 2),
    ("生贄 1コスト 自分のユニットを破壊して2枚引く", S(1, "sac2"), 3),
    ("生贄 2コスト 自分のユニットを破壊して2枚引く", S(2, "sac2"), 3),
    ("生贄 1コスト 自分のユニットを破壊して1枚引く", S(1, "sac1"), 3),
    # 2回目
    ("火炎 1コスト 2を振り分け", S(1, "burn2"), 3),
    ("将軍 6コスト 6/7 ほかの前衛すべての攻撃+1", U(6, 6, 7, "general"), 2),
    ("生贄 0コスト 自分のユニットを破壊して2枚引く", S(0, "sac2"), 3),
    ("生贄 0コスト 自分のユニットを破壊して1枚引く", S(0, "sac1"), 3),
]

if __name__ == "__main__":
    with Pool(4) as pool:
        o = play(BASE, BASE, pool=pool)
        print(f"基準デッキ同士の先手勝率: {o['w0'] / o['n']:.1%}")
        print()
        print("| 候補 | 直接対決 | 先手で | 後手で | 両者が入れたときの先手勝率 |")
        print("|---|---|---|---|---|")
        for name, card, n in CANDIDATES:
            if ONLY and not any(k in name for k in ONLY):
                continue
            mine = with_card(card, n)
            a = play(mine, BASE, n=N // 2, pool=pool)
            b = play(BASE, mine, n=N // 2, pool=pool)
            first, second = a["w0"] / a["n"], b["w1"] / b["n"]
            m = play(mine, mine, pool=pool)
            print(f"| {name} | {(first + second) / 2:.1%} | {first:.1%} | {second:.1%} | {m['w0'] / m['n']:.1%} |", flush=True)
