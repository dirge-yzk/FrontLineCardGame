"""追加カード第4弾（墓地を使うカード、号令など）の強さと、後攻向けかどうかを、読みのあるAI（SearchAI）同士で測る。
python3 new_cards4.py [試合数] [名前の一部…]
測り方は new_cards3.py と同じ（直接対決 / 先手で / 後手で / 両者が入れたときの先手勝率）。
「セット」は複数のカードをまとめて入れたもの（狂獣＋死者蘇生、魔術師セットなど）。
入れ替えるのは同じコストの通常ユニット。同じコストが足りなければ近いコストから。
墓地（仮）: 破壊されたユニット、場を離れたスペル、捨てたカードは持ち主の墓地へ。トークンは墓地に行かない。
"""
import sys
from multiprocessing import Pool

from search_recheck import N, play
from sim import CURRENT_SPELL_DECK, Card

BASE = CURRENT_SPELL_DECK
ONLY = sys.argv[2:]


def is_vanilla(x):
    return not x.archer and not x.spell and not x.ability and x.atk == x.cost and x.hp == x.cost + 1


def with_cards(cards):
    """cards: [(カード, 枚数)]。1枚ごとに通常ユニットと入れ替える"""
    deck = list(BASE)
    for card, n in cards:
        want = max(1, min(card.cost, 6))
        for _ in range(n):
            pool = [x for x in deck if is_vanilla(x)]
            v = min(pool, key=lambda x: (abs(x.cost - want), -x.cost))
            deck.remove(v)
            deck.append(card)
    return tuple(deck)


U = lambda c, a, h, ab: Card(c, a, h, ability=ab)  # noqa: E731
S = lambda c, sp: Card(c, 0, 0, spell=sp)  # noqa: E731
CANDIDATES = [
    # 魔術師・錬金術
    ("閃き 1コスト 1枚引く", [(S(1, "draw1"), 3)]),
    ("見習い魔術師 2コスト 1/2 スペルのたびに+1/+1", [(U(2, 1, 2, "spellgrow"), 3)]),
    ("見習い魔術師 2コスト 2/2 スペルのたびに+1/+1", [(U(2, 2, 2, "spellgrow"), 3)]),
    ("見習い魔術師 3コスト 2/3 スペルのたびに+1/+1", [(U(3, 2, 3, "spellgrow"), 3)]),
    ("業火 2コスト 全体に2（自分も）", [(S(2, "wipe2"), 3)]),
    ("業火 3コスト 全体に2（自分も）", [(S(3, "wipe2"), 3)]),
    ("業火 4コスト 全体に3（自分も）", [(S(4, "wipe3"), 3)]),
    ("魔弾 1コスト 0＋墓地のスペル数", [(S(1, "gb0"), 3)]),
    ("魔弾 2コスト 1＋墓地のスペル数", [(S(2, "gb1"), 3)]),
    ("守りの結界 1コスト 本体へのダメージ1回ごとに-1", [(S(1, "shield1"), 3)]),
    ("守りの結界 2コスト 本体へのダメージ1回ごとに-1", [(S(2, "shield1"), 3)]),
    # モンスター
    ("魅了 5コスト 正面ががら空きの前衛を奪う", [(S(5, "steal"), 2)]),
    ("魅了 6コスト 正面ががら空きの前衛を奪う", [(S(6, "steal"), 2)]),
    ("魅了 7コスト 正面ががら空きの前衛を奪う", [(S(7, "steal"), 2)]),
    ("死者蘇生 3コスト", [(S(3, "reanimate"), 2)]),
    ("死者蘇生 4コスト", [(S(4, "reanimate"), 2)]),
    ("死者蘇生 5コスト", [(S(5, "reanimate"), 2)]),
    ("狂獣 3コスト 5/6 手札を1枚捨てる", [(U(3, 5, 6, "discard1"), 3)]),
    ("狂獣 4コスト 6/7 手札を1枚捨てる", [(U(4, 6, 7, "discard1"), 3)]),
    ("狂獣 4コスト 5/6 手札を1枚捨てる", [(U(4, 5, 6, "discard1"), 3)]),
    ("抜け殻 2コスト 2/2 破壊で1/1を残す", [(U(2, 2, 2, "deathtoken"), 3)]),
    ("抜け殻 3コスト 3/3 破壊で1/1を残す", [(U(3, 3, 3, "deathtoken"), 3)]),
    ("抜け殻 3コスト 3/4 破壊で1/1を残す", [(U(3, 3, 4, "deathtoken"), 3)]),
    # 戦士・軍隊
    ("号令 1コスト 前衛すべての攻撃+1", [(S(1, "rally1"), 3)]),
    ("号令 2コスト 前衛すべての攻撃+1", [(S(2, "rally1"), 3)]),
    ("号令 3コスト 前衛すべての攻撃+2", [(S(3, "rally2"), 3)]),
    # セット
    ("セット 狂獣4c6/7×3＋死者蘇生4c×2", [(U(4, 6, 7, "discard1"), 3), (S(4, "reanimate"), 2)]),
    ("セット 魔術師 閃き×3＋見習い2c1/2×3＋魔弾2c×3", [(S(1, "draw1"), 3), (U(2, 1, 2, "spellgrow"), 3), (S(2, "gb1"), 3)]),
    ("セット 号令2c×3＋1コスト通常を増やす", [(S(2, "rally1"), 3)]),
]

if __name__ == "__main__":
    with Pool(4) as pool:
        o = play(BASE, BASE, pool=pool)
        print(f"基準デッキ同士の先手勝率: {o['w0'] / o['n']:.1%}")
        print()
        print("| 候補 | 直接対決 | 先手で | 後手で | 両者が入れたときの先手勝率 |")
        print("|---|---|---|---|---|")
        for name, cards in CANDIDATES:
            if ONLY and not any(k in name for k in ONLY):
                continue
            mine = with_cards(cards)
            if name.startswith("セット 号令"):
                # 小型を並べる: 4〜6コストの通常ユニット3枚を1〜2コストの通常ユニットに替える
                d = list(mine)
                for big, small in ((6, 1), (5, 2), (4, 1)):
                    d.remove(next(x for x in d if is_vanilla(x) and x.cost == big))
                    d.append(Card(small, small, small + 1))
                mine = tuple(d)
            a = play(mine, BASE, n=N // 2, pool=pool)
            b = play(BASE, mine, n=N // 2, pool=pool)
            first, second = a["w0"] / a["n"], b["w1"] / b["n"]
            m = play(mine, mine, pool=pool)
            print(f"| {name} | {(first + second) / 2:.1%} | {first:.1%} | {second:.1%} | {m['w0'] / m['n']:.1%} |", flush=True)
