"""新しい基準（新案スタッツ）にそろえたカードプール。card_value.py と deck_search.py が使う。

標準スタッツ: 1〜3コストは 1/2・2/3・3/4。4コスト以上は 3/4 から1コストごとに攻撃+1か耐久+2。
通常ユニット（効果なし）は何枚でも、ほかは3枚まで。

- 4コスト以上の能力つきユニットを新しい基準に直した（3コスト以下は基準が変わらないので、そのまま）
  狂獣 4コスト 6/7 -> 5/6（手札1枚を捨てる分、6コストの体）/ 伏兵 5/6 -> 4/6 / 将軍 6/7 -> 5/6
  巨人 7コスト 7/8 -> 6/6 / 竜 8コスト 8/9 -> 7/6 / 弓兵4コスト 3/3 は N-1/N-1 のまま
- 確定除去: 抹消（相手のユニット1体を破壊）。3・4・5コストの案
- 1〜2コストを基準より強くする案（どれが釣り合うかを測るため、全部プールに入れる）
  体を大きくする: 1コスト 2/2・1/3、2コスト 3/3・2/4（効果なしなので何枚でも）
  基準の体に小さな効果: 速攻（突撃）、先制攻撃、置き土産（破壊されたとき相手の本体に1ダメージ）、2コストは貫通も
  第2弾: 猛毒（戦闘で破壊されたら、それにダメージを与えたユニットも破壊）、撤退（破壊されたら手札に戻る）、
  直接攻撃（自分のバトルでは正面をすり抜けて本体を攻撃）、出すと1枚引く、攻撃時のみ攻撃+1/+2
  第3弾: 速攻＋直接攻撃。撤退は1コストだけ残す
"""
import random
from collections import Counter

from sim import (BOLT2, BUFF2, CAPTAIN, CAVALRY, DRAW1, DRAW2, FIREBALL, GRAVEBOLT, MEDIC, MESSENGER, RAIN1, RALLY,
                 REANIMATE, ROCKFALL, SACRIFICE, SHIELD, SLIME, SPEAR, STEAL, SUPPLY, SWORDSMAN, WALL, Card)

VANILLA = {}
for c, stats in {1: [(1, 2), (2, 2), (1, 3)], 2: [(2, 3), (3, 3), (2, 4)], 3: [(3, 4)], 4: [(4, 4), (3, 6)],
                 5: [(5, 4), (4, 6), (3, 8)], 6: [(6, 4), (5, 6), (4, 8), (3, 10)]}.items():
    for a, h in stats:
        VANILLA[f"通常{c} {a}/{h}"] = Card(c, a, h)
OTHERS = {
    # 1〜2コストの小さな効果つき（基準の体）
    "速攻兵1 1/2": Card(1, 1, 2, ability="charge"), "先制兵1 1/2": Card(1, 1, 2, ability="first"),
    "置き土産1 1/2": Card(1, 1, 2, ability="deathface1"),
    "速攻兵2 2/3": Card(2, 2, 3, ability="charge"), "先制兵2 2/3": Card(2, 2, 3, ability="first"),
    "置き土産2 2/3": Card(2, 2, 3, ability="deathface1"), "貫通兵2 2/3": Card(2, 2, 3, ability="trample"),
    # 1〜2コストの案（第2弾）
    "猛毒1 1/1": Card(1, 1, 1, ability="poison"), "猛毒1 1/2": Card(1, 1, 2, ability="poison"),
    "猛毒2 1/2": Card(2, 1, 2, ability="poison"), "猛毒2 2/3": Card(2, 2, 3, ability="poison"),
    "撤退1 1/2": Card(1, 1, 2, ability="retreat"),  # 撤退は1コストだけ採用（2コスト 2/3 は強すぎた）
    "直接攻撃1 1/2": Card(1, 1, 2, ability="direct"), "直接攻撃2 2/3": Card(2, 2, 3, ability="direct"),
    # 速攻＋直接攻撃
    "速攻直接1 1/1": Card(1, 1, 1, ability="charge_direct"), "速攻直接1 1/2": Card(1, 1, 2, ability="charge_direct"),
    "速攻直接2 2/2": Card(2, 2, 2, ability="charge_direct"), "速攻直接2 2/3": Card(2, 2, 3, ability="charge_direct"),
    "ドロー1 1/1": Card(1, 1, 1, ability="messenger"), "ドロー2 1/2": Card(2, 1, 2, ability="messenger"),
    "ドロー2 2/2": Card(2, 2, 2, ability="messenger"),
    "攻撃時+1 1/2": Card(1, 1, 2, ability="assault1"), "攻撃時+2 1/2": Card(1, 1, 2, ability="assault2"),
    "攻撃時+1 2/3": Card(2, 2, 3, ability="assault1"), "攻撃時+2 2/3": Card(2, 2, 3, ability="assault2"),
    # これまでのカード（3コスト以下はそのまま）
    "弓兵2 1/1": Card(2, 1, 1, True), "弓兵3 2/2": Card(3, 2, 2, True), "弓兵4 3/3": Card(4, 3, 3, True),
    "盾兵2 1/5": WALL, "槍兵3 3/4": SPEAR, "伝令3 1/2": MESSENGER, "騎兵3 3/3": CAVALRY, "隊長3 3/4": CAPTAIN,
    "軍医2 2/3": MEDIC, "補給兵1 1/2": SUPPLY, "剣士2 2/2": SWORDSMAN, "粘体3 3/4": SLIME,
    "見習い魔術師2 2/2": Card(2, 2, 2, ability="spellgrow"), "抜け殻3 3/3": Card(3, 3, 3, ability="deathtoken"),
    # 4コスト以上は新しい基準に直した
    "狂獣4 5/6": Card(4, 5, 6, ability="discard1"), "伏兵5 4/6": Card(5, 4, 6, ability="ambush"),
    "将軍6 5/6": Card(6, 5, 6, ability="general"), "巨人7 6/6": Card(7, 6, 6, ability="trample"),
    "竜8 7/6": Card(8, 7, 6, ability="first_trample"),
    # スペル
    "2ダメージ1": BOLT2, "2枚引く4": DRAW2, "鼓舞1": BUFF2, "火矢の雨1": RAIN1, "落石2": ROCKFALL, "火炎1": FIREBALL,
    "生贄0": SACRIFICE, "閃き1": DRAW1, "業火2": Card(2, 0, 0, spell="wipe2"), "魔弾2": GRAVEBOLT, "守りの結界1": SHIELD,
    "魅了6": STEAL, "死者蘇生4": REANIMATE, "号令2": RALLY,
    "抹消3": Card(3, 0, 0, spell="destroy"), "抹消4": Card(4, 0, 0, spell="destroy"), "抹消5": Card(5, 0, 0, spell="destroy"),
}
POOL = {**VANILLA, **OTHERS}
NAMES = list(POOL)


def limit(name):
    return 10 ** 6 if name in VANILLA else 3


def can_add(deck, name):
    return deck[name] < limit(name)


def random_deck(rng: random.Random):
    size = rng.randint(20, 30)
    d = Counter()
    while sum(d.values()) < size:
        n = rng.choice(NAMES)
        if can_add(d, n):
            d[n] += 1
    return d


def to_cards(d):
    return tuple(POOL[n] for n, k in sorted(d.items()) for _ in range(k))
