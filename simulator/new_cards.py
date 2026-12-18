"""追加カード候補の強さを測る。 python3 new_cards.py [試合数]
各カードを3枚、同じコストの通常ユニット3枚と入れ替えたデッキで、検証用デッキ（CURRENT_SPELL_DECK）と直接対決する。
共通: 現行ルール（current_rules）・貪欲AI同士。勝率は先手と後手を入れ替えて合算
"""
import sys

from recheck_3copy import h2h
from sim import BUFF2, CURRENT_SPELL_DECK, MESSENGER, RAIN1, SPEAR, WALL, Card

BASE = CURRENT_SPELL_DECK


def with_card(card, n=3, base=BASE):
    """同じコストの通常ユニット n 枚を card に入れ替える"""
    deck = list(base)
    for _ in range(n):
        deck.remove(next(x for x in deck if x.cost == card.cost and not x.archer and not x.spell and not x.ability
                         and x.atk == x.cost and x.hp == x.cost + 1))
    return tuple(deck + [card] * n)


CANDIDATES = {
    "盾兵 2コスト 1/5": WALL,
    "盾兵 2コスト 1/4": Card(2, 1, 4),
    "盾兵 2コスト 0/6": Card(2, 0, 6),
    "槍兵 3コスト 3/3 貫通": SPEAR,
    "槍兵 3コスト 2/3 貫通": Card(3, 2, 3, ability="pierce"),
    "槍兵 2コスト 2/2 貫通": Card(2, 2, 2, ability="pierce"),
    "伝令 2コスト 1/2 出すと1枚引く": MESSENGER,
    "伝令 1コスト 0/1 出すと1枚引く": Card(1, 0, 1, ability="messenger"),
    "伝令 3コスト 2/3 出すと1枚引く": Card(3, 2, 3, ability="messenger"),
    "鼓舞 1コスト 攻撃+2": BUFF2,
    "火矢の雨 2コスト 全体1": RAIN1,
    "火矢の雨 3コスト 全体1": Card(3, 0, 0, spell="rain1"),
    # 2回目の候補
    "槍兵 3コスト 3/4 貫通": Card(3, 3, 4, ability="pierce"),
    "槍兵 4コスト 4/4 貫通": Card(4, 4, 4, ability="pierce"),
    "伝令 2コスト 1/1 出すと1枚引く": Card(2, 1, 1, ability="messenger"),
    "火矢の雨 1コスト 全体1": Card(1, 0, 0, spell="rain1"),
    "一斉射撃 2コスト 後衛すべてに2": Card(2, 0, 0, spell="volley2"),
    "一斉射撃 1コスト 後衛すべてに2": Card(1, 0, 0, spell="volley2"),
    # 第2弾
    "騎兵 3コスト 3/3 突撃": Card(3, 3, 3, ability="charge"),
    "騎兵 3コスト 3/2 突撃": Card(3, 3, 2, ability="charge"),
    "騎兵 2コスト 2/2 突撃": Card(2, 2, 2, ability="charge"),
    "騎兵 4コスト 4/4 突撃": Card(4, 4, 4, ability="charge"),
    "隊長 3コスト 2/3 号令": Card(3, 2, 3, ability="captain"),
    "隊長 3コスト 3/3 号令": Card(3, 3, 3, ability="captain"),
    "隊長 2コスト 1/3 号令": Card(2, 1, 3, ability="captain"),
    "隊長 4コスト 3/4 号令": Card(4, 3, 4, ability="captain"),
    "軍医 2コスト 1/3 治療": Card(2, 1, 3, ability="medic"),
    "軍医 2コスト 0/3 治療": Card(2, 0, 3, ability="medic"),
    "軍医 3コスト 1/4 治療": Card(3, 1, 4, ability="medic"),
    "補給兵 2コスト 1/3 補給": Card(2, 1, 3, ability="supply"),
    "補給兵 2コスト 0/2 補給": Card(2, 0, 2, ability="supply"),
    "補給兵 3コスト 1/3 補給": Card(3, 1, 3, ability="supply"),
    "隊長 3コスト 3/4 号令": Card(3, 3, 4, ability="captain"),
    "軍医 2コスト 2/3 治療": Card(2, 2, 3, ability="medic"),
    "軍医 1コスト 1/2 治療": Card(1, 1, 2, ability="medic"),
    "補給兵 1コスト 1/2 補給": Card(1, 1, 2, ability="supply"),
    "補給兵 2コスト 2/3 補給": Card(2, 2, 3, ability="supply"),
}

if __name__ == "__main__":
    only = sys.argv[2:] if len(sys.argv) > 2 else None
    print("| 候補 | 直接対決の勝率 |")
    print("|---|---|")
    for name, card in CANDIDATES.items():
        if only and not any(k in name for k in only):
            continue
        print(f"| {name} | {h2h(with_card(card), BASE):.1%} |", flush=True)
