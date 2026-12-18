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

# 絞り込み（第4弾）: 同じ効果でコスト違いは強いほうだけ、同じコストのスタッツ違いは強い2〜3種、
# 1コストのユニットは2種まで、代わりに1コストのスペルを増やす。外したカードは下のコメントに残す
VANILLA = {}
for c, stats in {1: [(2, 2)], 2: [(3, 3), (2, 4)], 3: [(3, 4)], 4: [(4, 4), (3, 6)],
                 5: [(4, 6), (3, 8)], 6: [(4, 8), (3, 10), (5, 6)]}.items():
    for a, h in stats:
        VANILLA[f"通常{c} {a}/{h}"] = Card(c, a, h)
# 外した通常: 1コスト 1/2・1/3、2コスト 2/3、5コスト 5/4、6コスト 6/4（同じコストの中で弱い）
OTHERS = {
    # 1コストのユニット（2種まで）: 撤退と通常1 2/2
    "撤退1 1/2": Card(1, 1, 2, ability="retreat"),
    # 2コスト
    "速攻直接2 2/3": Card(2, 2, 3, ability="charge_direct"), "猛毒2 2/3": Card(2, 2, 3, ability="poison"),
    "ドロー2 2/2": Card(2, 2, 2, ability="messenger"), "先制兵2 2/3": Card(2, 2, 3, ability="first"),
    "攻撃時+2 2/3": Card(2, 2, 3, ability="assault2"), "置き土産2 2/3": Card(2, 2, 3, ability="deathface1"),
    "軍医2 2/3": MEDIC, "見習い魔術師2 2/2": Card(2, 2, 2, ability="spellgrow"),
    # 3コスト以上
    "騎兵3 3/3": CAVALRY, "隊長3 3/4": CAPTAIN, "粘体3 3/4": SLIME, "抜け殻3 3/3": Card(3, 3, 3, ability="deathtoken"),
    "弓兵4 3/3": Card(4, 3, 3, True), "狂獣4 5/6": Card(4, 5, 6, ability="discard1"), "伏兵5 4/6": Card(5, 4, 6, ability="ambush"),
    "将軍6 5/6": Card(6, 5, 6, ability="general"), "巨人7 6/6": Card(7, 6, 6, ability="trample"),
    "竜8 7/6": Card(8, 7, 6, ability="first_trample"),
    # スペル（これまでのもの）
    "2ダメージ1": BOLT2, "火炎1": FIREBALL, "火矢の雨1": RAIN1, "鼓舞1": BUFF2, "守りの結界1": SHIELD,
    "生贄0": SACRIFICE, "業火2": Card(2, 0, 0, spell="wipe2"), "魔弾2": GRAVEBOLT,
    "2枚引く4": DRAW2, "死者蘇生4": REANIMATE, "抹消5": Card(5, 0, 0, spell="destroy"), "魅了6": STEAL,
    # 新しい1コストスペルの案（強さを測るため、似たものも入れてある）
    "火花1": Card(1, 0, 0, spell="dmg1d"),   # 相手のユニット1体に1ダメージ、1枚引く
    "火花強1": Card(1, 0, 0, spell="dmg2d"),  # 相手のユニット1体に2ダメージ、1枚引く
    "雷撃1": Card(1, 0, 0, spell="dmg3"),    # 相手のユニット1体に3ダメージ
    "鍛錬1": Card(1, 0, 0, spell="train2"),  # 自分のユニット1体をずっと +2/+2
    "奇襲の矢1": Card(1, 0, 0, spell="face3"),  # 相手の本体に3ダメージ
}
# 追加カード案（第1稿）の採用候補16種（強さを測るため）
OTHERS.update({
    "後詰兵2 2/3": Card(2, 2, 3, ability="reinforce"),      # 前進したとき +2/+2
    "密集歩兵2 2/3": Card(2, 2, 3, ability="phalanx"),      # 隣の列の自分の前衛1体につき +1/+2
    "巨人殺し2 2/3": Card(2, 2, 3, ability="giantslayer"),  # 正面の相手前衛の元の攻撃が4以上なら攻撃+3
    "不滅の卵2 0/3": Card(2, 0, 3, ability="egg"),          # 破壊されたとき、その場所に4/4の怪物を出す
    "投槍兵3 2/3": Card(3, 2, 3, ability="javelin"),        # 出したとき、隣の列の相手前衛1体に3ダメージ
    "一匹狼3 2/4": Card(3, 2, 4, ability="lonewolf"),       # 隣の列に自分の前衛がいなければ攻撃+3
    "破城槌3 1/5": Card(3, 1, 5, ability="ram"),            # 正面に相手の前衛がいる間、攻撃+4
    "狂戦士3 2/5": Card(3, 2, 5, ability="berserk"),        # 受けているダメージ1点につき攻撃+1
    "包囲兵3 2/4": Card(3, 2, 4, ability="siege"),          # 正面の相手前衛の攻撃-2
    "反逆3": Card(3, 0, 0, spell="treason"),                # 相手のユニット1体に、その元の攻撃力分のダメージ
    "戦場指揮官4 3/5": Card(4, 3, 5, ability="commander"),  # 後衛にいる間、同じ列の自分の前衛の攻撃+3
    "軍勢4": Card(4, 0, 0, spell="legion3"),                # 自分の空いた前衛に 2/3 の兵士を3体まで出す
    "鏡像4": Card(4, 0, 0, spell="mirror"),                 # 自分のユニット1体のコピーを場に出す
    "処刑獣4 4/4": Card(4, 4, 4, ability="executioner"),    # 戦闘で相手のユニットを破壊するたび +2/+2
    "災厄の獣5 5/5": Card(5, 5, 5, ability="calamity"),     # 破壊されたとき、すべてのユニットに3ダメージ
    "孤高の騎士6 5/6": Card(6, 5, 6, ability="lone"),       # 自分のユニットがいなければコスト-3
})
# 外したカード（理由）
#  同じ効果で弱いほう: 速攻兵1・2（騎兵3が強い）、先制兵1・剣士2（先制兵2）、置き土産1、猛毒1 1/1・1/2・猛毒2 1/2、
#   速攻直接1 1/1・1/2・2/2、直接攻撃1、ドロー1 1/1・ドロー2 1/2・伝令3（ドロー2 2/2）、攻撃時+1 1/2・2/3・攻撃時+2 1/2、
#   弓兵2・3（弓兵4）、貫通兵2・槍兵3（巨人7）、抹消3・4（抹消5。差は誤差の範囲）、閃き1（2枚引く4）
#  似たカードを減らす: 直接攻撃2（速攻直接2に含まれる）、号令2（鼓舞1と同じ攻撃アップ）、落石2（ほかの単体ダメージと重なる）
#  1コストのユニットを減らす: 補給兵1、そのほか上の1コスト
#  スタッツ違い: 盾兵2 1/5（2コストの通常は 3/3・2/4 だけ）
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
