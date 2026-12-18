"""戦線カードゲーム 簡易シミュレーター（能力つきユニット8種とスペル4種）

ルール（仮）
- 盤面: 各プレイヤーに前衛行・後衛行。横幅無限。1列につき前衛1・後衛1
- 配置: いずれかのユニットがいる列、またはその隣の列（盤面が空なら列0）。前衛・後衛どちらも可
- ユニット: カードごとに コスト / 攻撃力 / 耐久力。ダメージは回復しない
- マナ: ターン開始時に 基本マナ + 盤面の全ユニット数（両者・前衛後衛すべて）。持ち越しなし
- ターン: 開始(ドロー) -> プレイ -> バトル(自動) -> 終了(前進)
- バトル: 手番プレイヤーのユニットについて、すべて同時に解決
    - 前衛: 正面に敵の前衛がいれば相互にダメージ。正面が空いていて、このターンに出したユニットでなければ本体を攻撃
    - 後衛の弓兵: 同じ列の敵の前衛を攻撃（反撃なし）。
      敵の前衛がいない場合、archer_face=True かつ召喚酔いでなければ本体を攻撃
    - 前衛にいる弓兵は普通のユニットとして戦う
- 終了時: 前衛が空いている列の後衛が前進（advance="both": 両者 / "active": 手番のみ）
- 勝利: 相手のライフを0以下にする。ターン上限で引き分け
"""
from __future__ import annotations

import random
from collections import defaultdict
from dataclasses import dataclass


@dataclass(frozen=True)
class Card:
    cost: int
    atk: int
    hp: int
    archer: bool = False
    # None=ユニット / "draw2"=2枚引く / "bolt2"=ユニット1体に2ダメージ / "loot"=2枚引いて1枚捨てる
    # "buff2"=味方1体の攻撃+2（相手のターン終了時まで） / "rain1"=相手のユニットすべてに1ダメージ
    # "volley2"=相手の後衛すべてに2ダメージ
    # "columnN"=選んだ列の相手の前衛と後衛にNダメージ / "burnN"=Nダメージを相手のユニット1体と本体に振り分ける
    # "sacN"=自分のユニット1体を破壊して、カードをN枚引く
    # "draw1"=1枚引く / "wipeN"=すべてのユニット（自分のも）にNダメージ
    # "gbN"=相手のユニット1体に「N＋自分の墓地のスペルの数」ダメージ / "shieldN"=場にある間、自分の本体が受けるダメージを1回ごとにN減らす
    # "steal"=正面に自分の前衛がいない相手の前衛1体を奪い、自分の同じ列の前衛に置く
    # "reanimate"=自分の墓地のユニット1体を場に出す / "rallyN"=自分の前衛すべての攻撃+N（相手のターン終了時まで）
    # "destroy"=相手のユニット1体を破壊する（確定除去）
    spell: str = None
    # ユニットの能力: None / "pierce"=手番の前衛戦で、正面の敵の後ろ（同じ列の後衛）にも同じダメージ
    #                 / "messenger"=出したときに1枚引く
    #                 / "charge"=出したターンでも本体を攻撃できる
    #                 / "captain"=前衛にいる間、隣の列の自分の前衛の攻撃+1
    #                 / "medic"=後衛にいる間、自分のターン終了時に同じ列の自分の前衛を2回復
    #                 / "supply"=場にいる間、自分のターン開始時のマナ+1（自分だけ）
    #                 / "first"=先制攻撃（前衛でも弓兵と同じタイミングで攻撃する。両者のターンで働く）
    #                 / "trample"=貫通（手番の前衛戦で、余ったダメージを同じ列の後衛に、いなければ本体に）
    #                 / "first_trample"=先制攻撃と貫通の両方
    #                 / "regen_each1"=毎ターン終了時（両者）に1回復 / "regen_own2"=自分のターン終了時に2回復
    #                 / "regen_startfull"=自分のターン開始時に全回復
    #                 / "general"=前衛にいる間、ほかの自分の前衛すべての攻撃+1
    #                 / "ambush"=相手のユニットが自分より多いとき、コスト-2
    #                 / "spellgrow"=自分がスペルを使うたびに+1/+1（ずっと）
    #                 / "discard1"=出すとき、ほかの手札を1枚捨てる（捨てられないと出せない）
    #                 / "deathtoken"=破壊されたら、その場所に1/1のトークンを残す / "token"=トークン（墓地に行かない）
    #                 / "deathface1"=破壊されたとき、相手の本体に1ダメージ
    #                 / "poison"=猛毒（戦闘で破壊されたら、それにダメージを与えたユニットも破壊する）
    #                 / "retreat"=撤退（破壊されたら墓地ではなく持ち主の手札に戻る）
    #                 / "direct"=直接攻撃（自分のバトルでは正面のユニットをすり抜けて本体を攻撃する。召喚酔いはある）
    #                 / "charge_direct"=速攻＋直接攻撃（出したターンから、正面をすり抜けて本体を攻撃する）
    #                 / "assaultN"=自分のバトルの間だけ攻撃+N
    ability: str = None

    def __str__(self):
        if self.spell:
            base = self.spell.removesuffix("_d")
            names = {"draw2": "引2", "loot": "引捨", "bolt2": "撃2", "buff2": "鼓舞", "rain1": "火矢", "volley2": "斉射",
                     "draw1": "引1", "steal": "奪取", "reanimate": "蘇生", "destroy": "抹消",
                     "treason": "反逆", "legion3": "軍勢", "mirror": "鏡像", "arc": "魔弾", "fire2": "火炎", "annihilate": "天変"}
            for k, v in (("dmg", "撃"), ("train", "鍛"), ("face", "顔"), ("drill", "特")):
                if base.startswith(k):
                    names[base] = v + base[len(k):]
            prefix = {"rain": "火矢", "draw": "引", "column": "落石", "burn": "火炎", "sac": "生贄", "wipe": "全火", "gb": "墓火", "shield": "守り", "rally": "号令"}
            name = names.get(base) or next(v for k, v in prefix.items() if base.startswith(k)) + base[-1]
            if base != self.spell:
                name += "+引"  # 末尾 _d: 効果のあと1枚引く
            return name + f"({self.cost})"
        marks = {"pierce": "槍", "messenger": "伝", "charge": "騎", "captain": "隊", "medic": "医", "supply": "補",
                 "first": "剣", "trample": "貫", "first_trample": "剣貫", "general": "将", "ambush": "伏",
                 "spellgrow": "成", "discard1": "捨", "deathtoken": "残", "token": "T",
                 "deathface1": "土", "poison": "毒", "retreat": "退", "direct": "直", "charge_direct": "速直",
                 "assault1": "攻", "assault2": "攻", "reinforce": "詰", "phalanx": "密", "giantslayer": "殺",
                 "egg": "卵", "javelin": "投", "lonewolf": "狼", "ram": "槌", "berserk": "狂", "siege": "囲",
                 "commander": "指", "executioner": "処", "calamity": "災", "lone": "孤",
                 "breach": "突", "scout": "先", "crossbow": "弩", "mortar": "曲", "plunder": "略",
                 "armorbreak": "破", "warbeast": "化", "breaker": "陣", "symbiote": "共",
                 "quake": "震", "spellproof": "耐", "heroking": "王", "doom": "終", "supply2": "補"}
        mark = "弓" if self.archer else ("再" if (self.ability or "").startswith("regen") else marks.get(self.ability, ""))
        return f"{mark}{self.cost}({self.atk}/{self.hp})"


DRAW2 = Card(4, 0, 0, spell="draw2")  # 採用: 4コスト・2枚引く（カード1枚＝2コスト相当。読みのあるAIで同コストのユニットと釣り合う）
LOOT = Card(2, 0, 0, spell="loot")    # 候補: 2コスト・2枚引いて1枚捨てる
BOLT2 = Card(1, 0, 0, spell="bolt2")  # 採用: 1コスト・相手のユニット1体（前衛・後衛）に2ダメージ
# 追加カード（数値は new_cards.py で調整）
BUFF2 = Card(1, 0, 0, spell="buff2")  # 鼓舞: 味方1体の攻撃+2。スペルが場に残る間（相手のターン終了時まで）続く
RAIN1 = Card(1, 0, 0, spell="rain1")  # 火矢の雨: 相手のユニットすべてに1ダメージ
WALL = Card(2, 1, 5)                  # 盾兵: 攻撃を低く、耐久を高く
SPEAR = Card(3, 3, 4, ability="trample")  # 槍兵: 貫通（余ったダメージを後衛へ、いなければ本体へ）
OLD_SPEAR = Card(3, 3, 4, ability="pierce")  # 旧槍兵（記録用）: 正面の敵の後ろにも同じダメージ
MESSENGER = Card(3, 1, 2, ability="messenger")  # 伝令: 出したときに1枚引く（1コスト分の体＋1枚＝2コスト）
CAVALRY = Card(3, 3, 3, ability="charge")   # 騎兵: 出したターンでも本体を攻撃できる
CAPTAIN = Card(3, 3, 4, ability="captain")  # 隊長: 前衛にいる間、隣の列の自分の前衛の攻撃+1
MEDIC = Card(2, 2, 3, ability="medic")      # 軍医: 後衛にいる間、自分のターン終了時に同じ列の前衛を2回復
SUPPLY = Card(1, 1, 2, ability="supply")    # 補給兵: 場にいる間、自分のターン開始時のマナ+1（自分だけ）
# 第3弾（数値は new_cards3.py で調整）
SWORDSMAN = Card(2, 2, 2, ability="first")            # 剣士: 先制攻撃
SLIME = Card(3, 3, 4, ability="regen_each1")          # 粘体: 再生（毎ターン終了時に1回復）
GIANT = Card(7, 7, 8, ability="trample")              # 巨人: 貫通
DRAGON = Card(8, 8, 9, ability="first_trample")       # 竜: 先制攻撃＋貫通
GENERAL = Card(6, 6, 7, ability="general")            # 将軍: ほかの自分の前衛すべての攻撃+1
AMBUSH = Card(5, 5, 6, ability="ambush")              # 伏兵: 相手のユニットが自分より多いとコスト-2
ROCKFALL = Card(2, 0, 0, spell="column2")             # 落石: 選んだ列の相手の前衛と後衛に2ダメージ
FIREBALL = Card(1, 0, 0, spell="burn2")               # 火炎: 2ダメージを相手のユニット1体と本体に振り分ける
SACRIFICE = Card(0, 0, 0, spell="sac2")               # 生贄: 自分のユニット1体を破壊して2枚引く
TOKEN = Card(0, 1, 1, ability="token")                # 残骸などが残すトークン 1/1
EGG_BEAST = Card(0, 3, 3, ability="token")            # 不滅の卵が残す怪物 3/3（能力なし。案は4/4。強すぎたので調整）
SOLDIER = Card(0, 2, 3, ability="token")              # 軍勢が出す兵士 2/3
ARCHER_TOKEN = Card(0, 2, 2, True, ability="token")   # 弩兵隊が出す【射撃】を持つ 2/2 の弓兵トークン
# 第4弾（墓地を使うカードなど。コストとスタッツは測定で決める）
DRAW1 = Card(1, 0, 0, spell="draw1")                  # 閃き: 1枚引く
APPRENTICE = Card(2, 1, 2, ability="spellgrow")       # 見習い魔術師: 自分がスペルを使うたびに+1/+1
WIPE2 = Card(3, 0, 0, spell="wipe2")                  # 業火: すべてのユニットに2ダメージ（自分のも）
GRAVEBOLT = Card(2, 0, 0, spell="gb1")                # 魔弾: ユニット1体に 1＋墓地のスペル数 ダメージ
SHIELD = Card(1, 0, 0, spell="shield1")               # 守りの結界: 本体が受けるダメージを1回ごとに-1
STEAL = Card(6, 0, 0, spell="steal")                  # 魅了: 正面ががら空きの相手の前衛を奪う
REANIMATE = Card(4, 0, 0, spell="reanimate")          # 死者蘇生: 墓地のユニットを場に出す
HULK = Card(4, 6, 7, ability="discard1")              # 狂獣: 出すとき手札を1枚捨てる
HUSK = Card(3, 3, 3, ability="deathtoken")            # 抜け殻: 破壊されると1/1を残す
RALLY = Card(2, 0, 0, spell="rally1")                 # 号令: 自分の前衛すべての攻撃+1（相手のターン終了時まで）


def vanilla(cost, hp_bonus=0):
    return Card(cost, cost, cost + hp_bonus)


def archer(cost, hp_bonus=0, style="low_cost"):
    """弓兵のスタッツ
    low_cost: 1コスト下の標準スタッツ（N-1 / N-1+hp_bonus）
    low_hp  : 攻撃はコストどおり、耐久だけ1低い（N / N-1+hp_bonus）
    """
    if style == "low_hp":
        return Card(cost, cost, cost - 1 + hp_bonus, True)
    return Card(cost, cost - 1, cost - 1 + hp_bonus, True)


def build_deck(counts: dict, archers: dict = None, hp_bonus=0, archer_style="low_cost"):
    deck = [vanilla(c, hp_bonus) for c, n in counts.items() for _ in range(n)]
    deck += [archer(c, hp_bonus, archer_style) for c, n in (archers or {}).items() for _ in range(n)]
    return tuple(deck)


@dataclass
class Config:
    life: int = 20
    deck: tuple = build_deck({c: 5 for c in range(1, 7)})
    hand: int = 5
    draw: int = 1
    advance: str = "both"  # "both" | "active"
    first_player_draws: bool = True
    first_turn_mana: int = None  # 先攻1ターン目のマナを上書き（None なら通常どおり）
    turn_cap: int = 200
    base_mana: int = 1
    archer_face: bool = False
    # 弓兵の先制: バトルの最初に弓兵だけが撃ち、倒れた前衛は前衛同士の戦闘に参加しない。
    # 同じ列に相手も後衛の弓兵がいれば、相手の弓兵もこちらの前衛を同時に撃ち返す
    archer_first: bool = False
    # 中央寄せ: ターン終了時、前進の前に両者の前衛を列0へ向かって詰める（後衛は動かない）
    center: bool = False
    deck2: tuple = None  # 後手のデッキ（None なら deck と同じ）
    # デッキ切れで引けないときのダメージ: 0=なし / 正の数=毎回その点数 / "escalate"=1,2,3...と増える
    fatigue: object = 0
    # スペルを出したターンから相手のターン終了時まで場に残し、マナ計算で1体分として数えるか
    spell_mana: bool = True
    # 2ダメージで相手の後衛も狙えるか（False なら前衛だけ）
    bolt_rear: bool = True
    # 先攻の1ターン目に戦闘フェイズを行うか（False なら先攻1ターン目は戦闘なし）
    first_turn_battle: bool = True


SUPPLY_MANA = {"supply": 1, "supply2": 2}  # 場にいる間、自分のターン開始時のマナ+N


@dataclass
class Unit:
    card: Card
    hp: int
    owner: int
    played: int  # 出したターン番号（召喚酔い判定用）
    shots: int = 0  # 後衛から撃った回数（弓兵）
    bonus: int = 0  # 鼓舞などによる一時的な攻撃の増加
    aura: int = 0   # 隊長による攻撃の増加（refresh_auras で計算し直す）
    grow: int = 0   # 見習い魔術師などのずっと続く +N/+N
    cond: int = 0   # 条件つきの攻撃の増減（一匹狼・破城槌・巨人殺し・戦場指揮官・包囲兵・密集歩兵。refresh_auras で計算し直す）
    cond_hp: int = 0  # 条件つきの耐久の増加（密集歩兵）
    copy: bool = False  # 鏡像で出したコピー（カードではないので、墓地にも手札にも行かない）

    @property
    def atk(self):
        a = self.card.atk + self.bonus + self.aura + self.grow + self.cond
        if self.card.ability == "berserk":
            a += max(0, self.max_hp - self.hp)  # 狂戦士: 受けているダメージ1点につき攻撃+1
        return max(0, a)

    @property
    def max_hp(self):
        return self.card.hp + self.grow + self.cond_hp

    @property
    def cost(self):
        return self.card.cost

    def __str__(self):
        return f"{'弓' if self.card.archer else ''}{self.atk}/{self.hp}"


class Game:
    def __init__(self, cfg: Config, ais, rng: random.Random, log: bool = False):
        self.cfg, self.ais, self.rng = cfg, ais, rng
        self.life = [cfg.life, cfg.life]
        self.deck = [list(cfg.deck), list(cfg.deck2 or cfg.deck)]
        for d in self.deck:
            rng.shuffle(d)
        self.hand = [[self.deck[p].pop() for _ in range(cfg.hand)] for p in (0, 1)]
        self.front = [{}, {}]
        self.rear = [{}, {}]
        self.turn = 0
        self.winner = None
        self.logging = log
        self.lines: list[str] = []
        self.fatigue = [0, 0]
        self.rear_archers: list[Unit] = []
        self.spells: list[tuple] = []  # 場に残っているスペル (持ち主, 出したターン, カード)
        self.grave = [[], []]  # 墓地（公開）。破壊されたユニット、場を離れたスペル、捨てたカード
        self.buffs: list[tuple[Unit, int, int]] = []  # (対象, 攻撃の増加, 出したターン)
        self.stats = defaultdict(int)
        self.stats.update({"mana": [], "board": [], "dmg_face": [0, 0], "dmg_archer": 0, "dmg_all": 0,
                      "archer_rear": 0, "archer_front": 0, "rear_placed": 0, "placed": 0,
                      "archer_shots": 0, "archer_kills": 0,
                      "draw2": 0, "loot": 0, "bolt2": 0, "bolt2_kills": 0, "buff2": 0, "rain1": 0, "rain1_kills": 0, "volley2": 0, "volley2_kills": 0,
                      "pierce_dmg": 0, "messenger": 0, "healed": 0})

    # ---------- 補助 ----------
    def clone(self):
        """AIの読み用に盤面を複製する（ログと集計は持ち越さない。乱数は共有）"""
        g = Game.__new__(Game)
        g.cfg, g.ais, g.rng = self.cfg, self.ais, self.rng
        g.life = list(self.life)
        g.deck = [list(d) for d in self.deck]
        g.hand = [list(h) for h in self.hand]
        m = {}

        def cp(u):
            v = Unit(u.card, u.hp, u.owner, u.played, u.shots, u.bonus, u.aura, u.grow, u.cond, u.cond_hp, u.copy)
            m[id(u)] = v
            return v

        g.front = [{c: cp(u) for c, u in z.items()} for z in self.front]
        g.rear = [{c: cp(u) for c, u in z.items()} for z in self.rear]
        g.turn, g.winner = self.turn, self.winner
        g.logging, g.lines = False, []
        g.fatigue = list(self.fatigue)
        g.rear_archers = []
        g.spells = list(self.spells)
        g.grave = [list(x) for x in self.grave]
        g.buffs = [(m[id(u)], a, t) for u, a, t in self.buffs if id(u) in m]
        st = defaultdict(int)
        st.update({"mana": [], "board": [], "dmg_face": [0, 0]})
        g.stats = st
        return g

    def log(self, s):
        if self.logging:
            self.lines.append(s)

    def refresh_auras(self):
        """隊長・将軍の効果と、条件つきの増減を計算し直す。倒れたユニットが残っていれば取り除く"""
        for pl in (0, 1):
            front = self.front[pl]
            for u in self.rear[pl].values():
                u.aura = 0
            caps = [c for c, u in front.items() if u.card.ability == "captain"]
            gens = [u for u in front.values() if u.card.ability == "general"]
            if not caps and not gens:
                for u in front.values():
                    u.aura = 0
                continue
            ng = len(gens)
            for col, u in front.items():
                a = (col - 1 in caps) + (col + 1 in caps)  # 隊長: 隣の列の自分の前衛に攻撃+1
                a += ng - (u.card.ability == "general")      # 将軍: ほかの自分の前衛すべてに攻撃+1
                u.aura = a
        self._refresh_cond()

    COND = frozenset(("lonewolf", "ram", "giantslayer", "commander", "siege", "phalanx", "breaker"))

    def _refresh_cond(self):
        """条件つきの増減を計算し直す。密集歩兵の耐久が下がって倒れたユニットを取り除き、計算し直す"""
        cond_ab = self.COND
        while True:
            need = dead = False
            for zones in (self.front, self.rear):
                for zone in zones:
                    for u in zone.values():
                        if u.cond or u.cond_hp or u.card.ability in cond_ab:
                            need = True
                        if u.hp <= 0:
                            dead = True
            if need:
                self._compute_cond()
                dead = any(u.hp <= 0 for zones in (self.front, self.rear) for zone in zones for u in zone.values())
            if not dead:
                break
            for pl, row, col in [(pl, row, col) for pl in (0, 1) for row, zone in (("front", self.front[pl]), ("rear", self.rear[pl]))
                                 for col, u in zone.items() if u.hp <= 0]:
                zone = (self.front if row == "front" else self.rear)[pl]
                if col in zone and zone[col].hp <= 0:
                    self.kill(pl, row, col)

    def _compute_cond(self):
        """条件つきの攻撃・耐久の増減を、今の盤面から計算する"""
        new = {}
        for pl in (0, 1):
            q = 1 - pl
            for row, zone in (("front", self.front[pl]), ("rear", self.rear[pl])):
                for col, u in zone.items():
                    new.setdefault(id(u), [u, 0, 0])
                    ab = u.card.ability
                    e = self.front[q].get(col)
                    if ab == "lonewolf" and not any(col + d in self.front[pl] for d in (-1, 1)):
                        new[id(u)][1] += 3  # 一匹狼: 隣の列に自分の前衛がいなければ攻撃+3
                    elif ab == "ram" and row == "front" and e is not None:
                        new[id(u)][1] += 3  # 破城槌: 正面に相手の前衛がいる間、攻撃+3（案は+4。強すぎたので調整）
                    elif ab == "breaker" and row == "front" and e is None:
                        new[id(u)][1] += 3  # 破陣騎士: 正面に相手の前衛がいなければ攻撃+3
                    elif ab == "giantslayer" and row == "front" and e is not None and e.card.atk >= 4:
                        new[id(u)][1] += 3  # 巨人殺し: 正面の相手前衛の元の攻撃が4以上なら攻撃+3
                    elif ab == "phalanx":
                        k = sum(1 for d in (-1, 1) if col + d in self.front[pl])
                        new[id(u)][1] += k        # 密集歩兵: 隣の列の自分の前衛1体につき +1/+2
                        new[id(u)][2] += 2 * k
                    elif ab == "commander" and row == "rear" and (f := self.front[pl].get(col)) is not None:
                        new.setdefault(id(f), [f, 0, 0])[1] += 3  # 戦場指揮官: 後衛にいる間、同じ列の自分の前衛の攻撃+3
                    elif ab == "siege" and row == "front" and e is not None:
                        new.setdefault(id(e), [e, 0, 0])[1] -= 2  # 包囲兵: 正面の相手前衛の攻撃-2
        for u, a, h in new.values():
            u.cond = a
            if h != u.cond_hp:
                u.hp += h - u.cond_hp
                u.cond_hp = h

    def cost_of(self, p, card):
        """実際に払うコスト（伏兵の割引を含む）"""
        if card.ability == "ambush":
            mine = len(self.front[p]) + len(self.rear[p])
            theirs = len(self.front[1 - p]) + len(self.rear[1 - p])
            if theirs > mine:
                return max(0, card.cost - 2)
        if card.ability == "doom":
            theirs = len(self.front[1 - p]) + len(self.rear[1 - p])
            return max(0, card.cost - theirs)  # 終焉の竜: 相手のユニット1体につきコスト-1
        if card.ability == "heroking":
            return max(0, card.cost - len(self.front[p]) - len(self.rear[p]))  # 英雄王: 自分のユニット1体につきコスト-1
        if card.spell == "annihilate":
            return max(0, card.cost - self.unit_count())  # 天変地異: 戦場のユニット1体につきコスト-1（両者）
        if card.ability == "lone" and not self.front[p] and not self.rear[p]:
            return max(0, card.cost - 2)  # 孤高の騎士: 自分のユニットがいなければコスト-2（案は-3。強すぎたので調整）
        return card.cost

    def can_play(self, p, card):
        """コスト以外で出せるか（捨てる手札、対象の有無など）"""
        if card.ability == "discard1":
            return len(self.hand[p]) >= 2
        return True

    def shields(self, pl):
        return sum(int(c.spell.removesuffix("_d")[6:]) for o, _, c in self.spells if o == pl and c.spell.startswith("shield"))

    def face_dmg(self, pl, amt):
        """本体への1回分のダメージ（守りの結界で減る）"""
        if amt <= 0:
            return 0
        return max(0, amt - self.shields(pl))

    def hurt_face(self, pl, d):
        """pl の本体に d ダメージ（守りの結界は呼び出し元で計算ずみ）。共生獣は同じダメージを受ける"""
        if d <= 0:
            return
        self.life[pl] -= d
        hit = False
        for zone in (self.front[pl], self.rear[pl]):
            for u in zone.values():
                if u.card.ability == "symbiote":
                    u.hp -= d  # 共生獣: 自分の本体がダメージを受けるたび、同じダメージを受ける
                    hit = True
        if hit:
            self.stats["symbiote"] += d
            self._refresh_cond()

    def kill(self, pl, row, col):
        """pl の (row, col) のユニットを場から除く。墓地へ送り、抜け殻ならトークンを残す"""
        zone = (self.front if row == "front" else self.rear)[pl]
        u = zone.pop(col)
        if u.copy:
            pass  # 鏡像のコピーは消えるだけ
        elif u.card.ability == "retreat":
            self.hand[u.owner].append(u.card)  # 撤退: 墓地ではなく持ち主の手札に戻る
            self.stats["retreats"] += 1
        elif u.card.ability != "token":
            self.grave[u.owner].append(u.card)
        if u.card.ability == "deathtoken":
            zone[col] = Unit(TOKEN, 1, pl, self.turn)
            self.stats["tokens"] += 1
        if u.card.ability == "egg":
            zone[col] = Unit(EGG_BEAST, EGG_BEAST.hp, pl, self.turn)  # 不滅の卵: その場所に怪物を出す
            self.stats["eggs"] += 1
        if u.card.ability == "calamity":
            # 災厄の獣: すべてのユニットに3ダメージ。倒れたユニットは、呼び出し元の後片付け（apply_hits / refresh_auras）で取り除く
            for p2 in (0, 1):
                for z in (self.front[p2], self.rear[p2]):
                    for x in z.values():
                        x.hp -= 3
            self.stats["calamity"] += 1
        if u.card.ability == "deathface1":
            # 置き土産: 破壊されたとき、相手の本体に1ダメージ（守りの結界で減る）
            q = 1 - pl
            d = self.face_dmg(q, 1)
            self.hurt_face(q, d)
            self.stats["dmg_face"][pl] += d
            if self.life[q] <= 0 and self.winner is None:
                self.winner = pl
        return u

    def discard(self, p, card):
        self.hand[p].remove(card)
        self.grave[p].append(card)

    OWN_TARGET = ("buff2", "sac", "train", "drill", "mirror")

    def targets(self, p, card):
        """カードの対象の候補。不可侵の巨像（スペルの対象にならない）を除く"""
        ts = self._targets(p, card)
        if not card.spell:
            return ts
        sp = card.spell.removesuffix("_d")
        side = p if sp.startswith(self.OWN_TARGET) else 1 - p

        def proof(t):
            if isinstance(t, tuple) and len(t) >= 2 and t[0] in ("front", "rear"):
                u = (self.front if t[0] == "front" else self.rear)[side].get(t[1])
                return u is not None and u.card.ability == "spellproof"
            if sp == "steal" and isinstance(t, int):
                u = self.front[side].get(t)
                return u is not None and u.card.ability == "spellproof"
            return False
        return [t for t in ts if not proof(t)]

    def _targets(self, p, card):
        """カードの対象の候補（ユニットなら置ける場所）。対象のいらないスペルは [None]"""
        q = 1 - p
        if not self.can_play(p, card):
            return []
        sp = card.spell and card.spell.removesuffix("_d")
        if sp is None:
            return list(self.legal_slots(p))
        if sp in ("treason", "fire2"):
            return [(row, col) for row, zone in (("front", self.front[q]), ("rear", self.rear[q])) for col in zone]
        if sp == "arc":
            return [(row, col) for row, zone in (("front", self.front[q]), ("rear", self.rear[q])) for col in zone] + ["face"]
        if sp == "mirror":
            # 鏡像: 対象は、同じ列のもう一方（前衛なら後衛、後衛なら前衛）が空いている自分のユニット
            return [(row, col) for row, zone, other in (("front", self.front[p], self.rear[p]), ("rear", self.rear[p], self.front[p]))
                    for col in zone if col not in other]
        if sp == "legion3":
            return sorted(self.legal_cols())  # 軍勢: 対象は列1つ
        if sp.startswith("column"):
            return sorted(set(self.front[q]) | set(self.rear[q]))
        if sp.startswith("burn"):
            dmg = int(sp[4:])
            out = [None]
            for row, zone in (("front", self.front[q]), ("rear", self.rear[q])):
                for col, u in zone.items():
                    for k in range(1, dmg + 1):
                        out.append((row, col, k))
                        if k >= u.hp:
                            break  # 倒せる分より多く振っても意味がない
            return out
        if sp == "destroy":
            return [(row, col) for row, zone in (("front", self.front[q]), ("rear", self.rear[q])) for col in zone]
        if sp == "bolt2" or sp.startswith("gb"):
            zones = (("front", self.front[q]), ("rear", self.rear[q])) if (self.cfg.bolt_rear or sp.startswith("gb")) else (("front", self.front[q]),)
            return [(row, col) for row, zone in zones for col in zone]
        if sp == "buff2" or sp.startswith("sac"):
            return [(row, col) for row, zone in (("front", self.front[p]), ("rear", self.rear[p])) for col in zone]
        if sp.startswith("dmg"):
            return [(row, col) for row, zone in (("front", self.front[q]), ("rear", self.rear[q])) for col in zone]
        if sp.startswith("train") or sp == "drill":
            return [(row, col) for row, zone in (("front", self.front[p]), ("rear", self.rear[p])) for col in zone]
        if sp == "steal":
            return [col for col in self.front[q] if col not in self.front[p]]
        if sp == "reanimate":
            units = sorted({c for c in self.grave[p] if not c.spell}, key=lambda c: -c.cost)[:3]
            return [(c, row, col) for c in units for row, col in self.legal_slots(p)]
        return [None]

    def unit_count(self):
        return sum(len(self.front[p]) + len(self.rear[p]) for p in (0, 1))

    def legal_cols(self):
        occ = set()
        for p in (0, 1):
            occ |= self.front[p].keys() | self.rear[p].keys()
        if not occ:
            return {0}
        return {c + d for c in occ for d in (-1, 0, 1)}

    def legal_slots(self, p):
        out = []
        for col in self.legal_cols():
            if col not in self.front[p]:
                out.append(("front", col))
            if col not in self.rear[p]:
                out.append(("rear", col))
        return out

    def incoming(self, p):
        """次の相手バトルで自分の本体に入るおおよそのダメージ"""
        q = 1 - p
        return sum(
            e.atk for col, e in self.front[q].items()
            if col not in self.front[p] and col not in self.rear[p]
        )

    def draw_card(self, p):
        """1枚引く。デッキ切れダメージで負けたら False"""
        if self.deck[p]:
            self.hand[p].append(self.deck[p].pop())
        elif self.cfg.fatigue:
            self.fatigue[p] += 1
            d = self.fatigue[p] if self.cfg.fatigue == "escalate" else self.cfg.fatigue
            self.hurt_face(p, d)
            self.log(f"  デッキ切れ P{p} に {d} 点 -> ライフ {self.life[p]}")
            if self.life[p] <= 0:
                self.winner = 1 - p
                return False
        return True

    def cast(self, p, card, target=None):
        """スペルを使う。target は bolt2 の対象 (row, col)（相手のユニット）、buff2 の対象（自分のユニット）"""
        self.hand[p].remove(card)
        self.spells.append((p, self.turn, card))
        self.stats[card.spell] += 1
        for zone in (self.front[p], self.rear[p]):
            for u in zone.values():
                if u.card.ability == "spellgrow":
                    u.grow += 1
                    u.hp += 1
        self._cast(p, card, card.spell.removesuffix("_d"), target)
        if card.spell.endswith("_d") and self.winner is None:
            self.draw_card(p)  # 末尾 _d のスペル: 効果のあと1枚引く

    def _cast(self, p, card, base, target):
        if base == "draw3":
            for _ in range(3):
                if not self.draw_card(p):
                    return
        elif base == "draw2":
            self.log(f"  P{p} が 引2 を使用")
            for _ in range(2):
                if not self.draw_card(p):
                    return
        elif base == "loot":
            for _ in range(2):
                if not self.draw_card(p):
                    return
            if self.hand[p]:
                d = self.choose_discard(p)
                self.discard(p, d)
                self.log(f"  P{p} が 引捨 を使用（{d} を捨てる）")
        elif base == "bolt2":
            q = 1 - p
            row, col = target
            zone = (self.front if row == "front" else self.rear)[q]
            u = zone[col]
            u.hp -= 2
            self.log(f"  P{p} が 撃2 を P{q} の{'前衛' if row == 'front' else '後衛'} 列{col} {u.atk}/{u.hp + 2} に使用")
            if u.hp <= 0:
                self.kill(q, row, col)
                self.stats["bolt2_kills"] += 1
                self.refresh_auras()
        elif base == "buff2":
            row, col = target
            u = (self.front if row == "front" else self.rear)[p][col]
            u.bonus += 2
            self.buffs.append((u, 2, self.turn))
            self.log(f"  P{p} が 鼓舞 を 列{col} {u} に使用")
        elif base.startswith("rain"):
            q = 1 - p
            amt = int(base[4:])  # 火矢の雨: 相手のユニットすべてに amt ダメージ
            self.log(f"  P{p} が 火矢の雨 を使用")
            for row, zone in (("front", self.front[q]), ("rear", self.rear[q])):
                for col in list(zone):
                    zone[col].hp -= amt
                    if zone[col].hp <= 0:
                        self.kill(q, row, col)
                        self.stats["rain1_kills"] += 1
            self.refresh_auras()
        elif base.startswith("sac"):
            row, col = target
            u = self.kill(p, row, col)
            self.refresh_auras()
            self.log(f"  P{p} が 生贄 で自分の {u} を破壊")
            for _ in range(int(base[3:])):
                if not self.draw_card(p):
                    return
        elif base.startswith("column"):
            q = 1 - p
            dmg = int(base[6:])
            col = target
            self.log(f"  P{p} が 落石{dmg} を 列{col} に使用")
            for row, zone in (("front", self.front[q]), ("rear", self.rear[q])):
                u = zone.get(col)
                if u is not None:
                    u.hp -= dmg
                    if u.hp <= 0:
                        self.kill(q, row, col)
            self.refresh_auras()
        elif base.startswith("burn"):
            q = 1 - p
            dmg = int(base[4:])
            k = 0
            if target is not None:
                row, col, k = target
                zone = (self.front if row == "front" else self.rear)[q]
                zone[col].hp -= k
                if zone[col].hp <= 0:
                    self.kill(q, row, col)
                self.refresh_auras()
            fd = self.face_dmg(q, dmg - k)
            self.hurt_face(q, fd)
            self.stats["dmg_face"][p] += fd
            self.log(f"  P{p} が 火炎{dmg} を使用（ユニットに{k}、本体に{fd}） -> ライフ {self.life[q]}")
            if self.life[q] <= 0:
                self.winner = p
        elif base == "volley2":
            q = 1 - p
            self.log(f"  P{p} が 一斉射撃 を使用")
            for col in list(self.rear[q]):
                self.rear[q][col].hp -= 2
                if self.rear[q][col].hp <= 0:
                    self.kill(q, "rear", col)
                    self.stats["volley2_kills"] += 1
        elif base == "draw1":
            self.log(f"  P{p} が 引1 を使用")
            self.draw_card(p)
        elif base.startswith("wipe"):
            dmg = int(base[4:])
            self.log(f"  P{p} が 業火{dmg} を使用")
            for pl in (0, 1):
                for row, zone in (("front", self.front[pl]), ("rear", self.rear[pl])):
                    for col in list(zone):
                        zone[col].hp -= dmg
                        if zone[col].hp <= 0:
                            self.kill(pl, row, col)
            self.refresh_auras()
        elif base.startswith("gb"):
            q = 1 - p
            dmg = int(base[2:]) + sum(1 for c in self.grave[p] if c.spell)
            row, col = target
            zone = (self.front if row == "front" else self.rear)[q]
            zone[col].hp -= dmg
            self.log(f"  P{p} が 魔弾{dmg} を P{q} 列{col} に使用")
            if zone[col].hp <= 0:
                self.kill(q, row, col)
                self.refresh_auras()
        elif base.startswith("shield"):
            self.log(f"  P{p} が 守りの結界 を使用")
        elif base == "steal":
            q = 1 - p
            col = target
            u = self.front[q].pop(col)
            u.played = self.turn
            self.front[p][col] = u
            self.stats["steal_cost"] += u.cost
            self.refresh_auras()
            self.log(f"  P{p} が 魅了 で P{q} 列{col} の {u} を奪う")
        elif base == "reanimate":
            c, row, col = target
            self.grave[p].remove(c)
            u = Unit(c, c.hp, p, self.turn)
            (self.front if row == "front" else self.rear)[p][col] = u
            if c.archer and row == "rear":
                self.rear_archers.append(u)
            self.stats["reanimate_cost"] += c.cost
            self.refresh_auras()
            self.log(f"  P{p} が 死者蘇生 で {c} を {row} 列{col} に出す")
        elif base == "destroy":
            q = 1 - p
            row, col = target
            u = self.kill(q, row, col)
            self.refresh_auras()
            self.stats["destroy_cost"] += u.cost
            self.log(f"  P{p} が 抹消 で P{q} 列{col} の {u} を破壊")
        elif base == "treason":
            # 反逆: 相手のユニット1体に、そのユニットの元の攻撃力分のダメージ
            q = 1 - p
            row, col = target
            zone = (self.front if row == "front" else self.rear)[q]
            u = zone[col]
            u.hp -= u.card.atk
            self.log(f"  P{p} が 反逆 を P{q} 列{col} {u} に使用")
            if u.hp <= 0:
                self.kill(q, row, col)
            self.refresh_auras()
        elif base == "legion3":
            # 軍勢: 選んだ列と、その両隣の列の、自分の前衛が空いているところに 2/3 の兵士を出す（選んだ列から順に）
            col = target
            for c in (col, col - 1, col + 1):
                if c not in self.front[p] and c in self.legal_cols():
                    self.front[p][c] = Unit(SOLDIER, SOLDIER.hp, p, self.turn)
            self.log(f"  P{p} が 軍勢 を 列{col} に使用")
            self.refresh_auras()
        elif base == "mirror":
            # 鏡像: 自分のユニット1体のコピーを、同じ列のもう一方（前衛なら後衛、後衛なら前衛）に出す
            # （元のカードの体と能力。ダメージや一時的な効果は写さない。出したときの効果は起きない）
            r0, col = target
            src = (self.front if r0 == "front" else self.rear)[p][col]
            row = "rear" if r0 == "front" else "front"
            u = Unit(src.card, src.card.hp, p, self.turn, copy=True)
            (self.front if row == "front" else self.rear)[p][col] = u
            if src.card.archer and row == "rear":
                self.rear_archers.append(u)
            self.log(f"  P{p} が 鏡像 で {src.card} のコピーを {row} 列{col} に出す")
            self.refresh_auras()
        elif base in ("arc", "fire2"):
            # 魔弾: 相手のユニット1体か相手の本体に、場に残っているスペルの数（両者。魔弾自身も数える）のダメージ
            # 火炎: 相手のユニット1体に2ダメージ、相手の本体に2ダメージ
            q = 1 - p
            if base == "arc":
                dmg = len(self.spells)  # 両者のスペルを数える（相手の前のターンのスペルも、自分のターンには場に残っている）
                unit_dmg, face = (0, dmg) if target == "face" else (dmg, 0)
            else:
                unit_dmg, face = 2, 2
            if target != "face":
                row, col = target
                zone = (self.front if row == "front" else self.rear)[q]
                zone[col].hp -= unit_dmg
                if zone[col].hp <= 0:
                    self.kill(q, row, col)
                self.refresh_auras()
            if face:
                fd = self.face_dmg(q, face)
                self.hurt_face(q, fd)
                self.stats["dmg_face"][p] += fd
                if self.life[q] <= 0:
                    self.winner = p
            self.log(f"  P{p} が {card} を使用 -> ライフ {self.life[q]}")
        elif base.startswith("dmg"):
            # 1コストスペル案: dmgN = 相手のユニット1体にNダメージ。末尾が d なら、さらに1枚引く
            q = 1 - p
            sp = base
            dmg = int(sp[3:].rstrip("d"))
            row, col = target
            zone = (self.front if row == "front" else self.rear)[q]
            zone[col].hp -= dmg
            if zone[col].hp <= 0:
                self.kill(q, row, col)
                self.refresh_auras()
            self.log(f"  P{p} が {card} を P{q} 列{col} に使用")
            if sp.endswith("d"):
                self.draw_card(p)
        elif base == "annihilate":
            # 天変地異: すべてのユニットを破壊する
            # 同時に破壊する。破壊された時に出るもの（不滅の卵の怪物など）は残る
            doomed = [(pl, row, col, u) for pl in (0, 1) for row, zone in (("front", self.front[pl]), ("rear", self.rear[pl]))
                      for col, u in zone.items()]
            for pl, row, col, u in doomed:
                zone = (self.front if row == "front" else self.rear)[pl]
                if zone.get(col) is u:
                    self.kill(pl, row, col)
            self.refresh_auras()
            self.stats["annihilate"] += 1
        elif base == "drill":
            # 特訓: 自分のユニット1体をずっと +2/+2。それがコスト2以下のユニットなら1枚引く
            row, col = target
            u = (self.front if row == "front" else self.rear)[p][col]
            u.grow += 2
            u.hp += 2
            self.log(f"  P{p} が {card} を 列{col} {u} に使用")
            if u.card.cost <= 2:
                self.draw_card(p)
        elif base.startswith("train"):
            # 1コストスペル案: 自分のユニット1体をずっと +N/+N
            amt = int(base[5:])
            row, col = target
            u = (self.front if row == "front" else self.rear)[p][col]
            u.grow += amt
            u.hp += amt
            self.log(f"  P{p} が {card} を 列{col} {u} に使用")
        elif base.startswith("face"):
            # 1コストスペル案: 相手の本体にNダメージ（守りの結界で減る）
            q = 1 - p
            fd = self.face_dmg(q, int(base[4:]))
            self.hurt_face(q, fd)
            self.stats["dmg_face"][p] += fd
            self.log(f"  P{p} が {card} を使用 -> ライフ {self.life[q]}")
            if self.life[q] <= 0:
                self.winner = p
        elif base.startswith("rally"):
            amt = int(base[5:])
            for u in self.front[p].values():
                u.bonus += amt
                self.buffs.append((u, amt, self.turn))
            self.log(f"  P{p} が 号令 を使用（前衛 {len(self.front[p])} 体の攻撃+{amt}）")

    def choose_discard(self, p):
        """捨てるカードを選ぶ（簡易）: 次のターンのマナの見込みから一番遠いコストのカード。同じなら重いほう"""
        if any(c.spell == "reanimate" for c in self.hand[p] + self.deck[p]):
            units = [c for c in self.hand[p] if not c.spell and c.ability != "discard1"]
            if units:
                return max(units, key=lambda c: c.cost)  # 死者蘇生で踏み倒す
        expect = self.cfg.base_mana + self.unit_count() + 1
        return max(self.hand[p], key=lambda c: (abs(c.cost - expect), c.cost))

    def place(self, p, card, row, col, extra=None):
        assert (row, col) in self.legal_slots(p)
        self.hand[p].remove(card)
        if card.ability == "discard1":
            d = self.choose_discard(p)
            self.discard(p, d)
            self.log(f"  P{p} が {d} を捨てる")
        u = Unit(card, card.hp, p, self.turn)
        (self.front if row == "front" else self.rear)[p][col] = u
        st = self.stats
        st["placed"] += 1
        if row == "rear":
            st["rear_placed"] += 1
        if card.archer:
            st["archer_rear" if row == "rear" else "archer_front"] += 1
            if row == "rear":
                self.rear_archers.append(u)
        self.log(f"  P{p} が {card} を {'前衛' if row == 'front' else '後衛'} 列{col} に配置")
        if card.ability == "messenger":
            st["messenger"] += 1
            self.draw_card(p)
        q = 1 - p
        if card.ability == "scout" and row == "front" and col not in self.front[q]:
            st["scout"] += 1
            self.draw_card(p)  # 先遣隊: 正面が空いている前衛に出した時、1枚引く
        if card.ability == "breach" and (col in self.front[q] or col in self.rear[q]):
            # 突入兵: プレイした時、正面の相手の前衛と後衛を入れ替える（片方だけなら、もう一方の場所へ動かす）
            f, b = self.front[q].pop(col, None), self.rear[q].pop(col, None)
            if b is not None:
                self.front[q][col] = b
            if f is not None:
                self.rear[q][col] = f
            st["breach"] += 1
        if card.ability == "crossbow" and row == "front" and col not in self.rear[p]:
            # 弩兵隊: 前衛に出した時、同じ列の空いた後衛に【射撃】を持つ 2/2 の弓兵トークンを出す
            self.rear[p][col] = Unit(ARCHER_TOKEN, ARCHER_TOKEN.hp, p, self.turn)
            st["crossbow"] += 1
        if card.ability == "armorbreak" and (e := self.front[q].get(col)) is not None:
            e.hp = (e.hp + 1) // 2  # 破甲兵: 正面の相手の前衛の残りの耐久を半分に（端数切り上げ）
            st["armorbreak"] += 1
        if card.ability == "quake":
            # 地割れの巨獣: プレイした時、ほかのすべてのユニットに3ダメージ（自分のも）
            for pl in (0, 1):
                for z in (self.front[pl], self.rear[pl]):
                    for x in z.values():
                        if x is not u:
                            x.hp -= 3
        if card.ability == "doom":
            # 終焉の竜: プレイした時、相手のユニットすべてに2ダメージ（3は強すぎた）
            for z in (self.front[q], self.rear[q]):
                for x in z.values():
                    x.hp -= 2
        if card.ability == "heroking":
            # 英雄王: プレイした時、ほかの自分のユニットすべてをずっと +2/+2
            for z in (self.front[p], self.rear[p]):
                for x in z.values():
                    if x is not u:
                        x.grow += 2
                        x.hp += 2
        if card.ability == "javelin":
            # 投槍兵: プレイした時、隣の列（両方）の相手の前衛すべてに2ダメージ
            # （案は「隣の列の相手前衛1体に3ダメージ」。片側を選ぶ効果はやめ、3は強すぎたので2に）
            q = 1 - p
            for c in (col - 1, col + 1):
                e = self.front[q].get(c)
                if e is not None:
                    e.hp -= 2
                    self.log(f"  投槍 P{q} 列{c} {e}")
        self.refresh_auras()

    # ---------- 進行 ----------
    def play_turn(self):
        self.turn += 1
        p = (self.turn - 1) % 2
        q = 1 - p
        mana = self.cfg.base_mana + self.unit_count() + (len(self.spells) if self.cfg.spell_mana else 0)
        mana += sum(SUPPLY_MANA.get(u.card.ability, 0) for zone in (self.front[p], self.rear[p]) for u in zone.values())
        for zone in (self.front[p], self.rear[p]):
            for u in zone.values():
                if u.card.ability == "regen_startfull":
                    u.hp = u.max_hp
        if self.turn == 1 and self.cfg.first_turn_mana is not None:
            mana = self.cfg.first_turn_mana
        self.stats["mana"].append(mana)
        draws = self.cfg.draw
        if self.turn == 1 and not self.cfg.first_player_draws:
            draws = 0
        for _ in range(draws):
            if not self.draw_card(p):
                return
        self.log(f"T{self.turn} P{p}  マナ{mana}  手札[{' '.join(map(str, sorted(self.hand[p], key=lambda c: c.cost)))}]  ライフ {self.life}")
        self.ais[p].play(self, p, mana)
        if self.winner is not None:
            return

        if self.turn == 1 and not self.cfg.first_turn_battle:
            self.end_turn(p)  # 先攻1ターン目は戦闘フェイズなし
            return
        self.battle(p)
        if self.winner is not None:
            return
        self.end_turn(p)

    def battle(self, p):
        """手番プレイヤー p のバトル。攻撃時だけ攻撃が上がるユニット（assaultN）は、このバトルの間だけ+N"""
        boosted = []
        for zone in (self.front[p], self.rear[p]):
            for u in zone.values():
                if (u.card.ability or "").startswith("assault"):
                    n = int(u.card.ability[7:])
                    u.bonus += n
                    boosted.append((u, n))
        try:
            self._battle(p)
        finally:
            for u, n in boosted:
                u.bonus -= n

    def _battle(self, p):
        """手番プレイヤー p のバトル（弓兵の先制 -> 前衛戦・本体攻撃）"""
        q = 1 - p
        hits = []  # (target_unit, dmg, is_archer_shot, source_unit)
        face = 0
        struck = set()  # 先制攻撃で攻撃を済ませた前衛
        plunder = 0  # 略奪者が本体にダメージを与えた回数
        if self.cfg.archer_first:
            # 弓兵フェーズ
            for col, a in self.rear[p].items():
                if not a.card.archer:
                    continue
                self.stats["archer_shots"] += 1
                a.shots += 1
                e = self.front[q].get(col)
                if e:
                    hits.append((e, a.atk, True, a))
                    self.log(f"  弓(先制) 列{col}: P{p} {a} -> P{q} {e}")
                elif self.cfg.archer_face and a.played != self.turn:
                    face += self.face_dmg(q, a.atk)
                    self.stats["dmg_archer"] += a.atk
                b = self.rear[q].get(col)
                f = self.front[p].get(col)
                if b and b.card.archer and f:
                    hits.append((f, b.atk, True, b))
                    self.log(f"  弓(撃ち返し) 列{col}: P{q} {b} -> P{p} {f}")
        # 曲射兵: 後衛にいる間、自分の戦闘フェイズの初めに、隣の列の相手の前衛すべてに2ダメージ（弓兵と同時。戦闘ダメージではない）
        for col, a in self.rear[p].items():
            if a.card.ability == "mortar":
                for c in (col - 1, col + 1):
                    if (e := self.front[q].get(c)) is not None:
                        hits.append((e, 2, False))
                        self.stats["mortar"] += 1
        # 先制攻撃の前衛: 弓兵と同じタイミングで、正面の前衛を攻撃する（両者とも）
        for col, u in self.front[p].items():
            e = self.front[q].get(col)
            if e is None or u.card.ability in ("direct", "charge_direct"):
                continue
            if u.card.ability in ("first", "first_trample"):
                hits.append((e, u.atk, False, u))
                struck.add(id(u))
                face += self._trample(q, col, u, e, hits)
                self.log(f"  先制 列{col}: P{p} {u} -> P{q} {e}")
            if e.card.ability in ("first", "first_trample"):
                hits.append((u, e.atk, False, e))
                struck.add(id(e))
                self.log(f"  先制 列{col}: P{q} {e} -> P{p} {u}")
        if hits:
            self.apply_hits(hits, count_kills=True)
            hits = []

        # バトル（同時解決）
        for col, u in self.front[p].items():
            e = self.front[q].get(col)
            if u.card.ability in ("direct", "charge_direct"):
                # 直接攻撃: 正面のユニットをすり抜けて本体を攻撃する（自分のバトルでは正面と戦わない）
                # charge_direct は速攻もあり、出したターンから攻撃できる
                if u.played != self.turn or u.card.ability == "charge_direct":
                    fd = self.face_dmg(q, u.atk)
                    face += fd
                    if fd and u.card.ability == "plunder":
                        plunder += 1
                continue
            if e:
                if id(u) not in struck:
                    hits.append((e, u.atk, False, u))
                    face += self._trample(q, col, u, e, hits)
                    b = self.rear[q].get(col)
                    if b and u.card.ability == "pierce":
                        hits.append((b, u.atk, False, u))
                        self.stats["pierce_dmg"] += u.atk
                        self.log(f"  貫通(旧) 列{col}: P{p} {u} -> P{q} 後衛 {b}")
                if id(e) not in struck:
                    hits.append((u, e.atk, False, e))
                self.log(f"  戦闘 列{col}: P{p} {u} vs P{q} {e}")
            elif id(u) not in struck and (u.played != self.turn or u.card.ability == "charge"):
                fd = self.face_dmg(q, u.atk)
                face += fd
                if fd and u.card.ability == "plunder":
                    plunder += 1  # 略奪者: 相手の本体にダメージを与えるたび、1枚引く
        for col, a in self.rear[p].items():
            if self.cfg.archer_first or not a.card.archer:
                continue
            self.stats["archer_shots"] += 1
            e = self.front[q].get(col)
            if e:
                hits.append((e, a.atk, True, a))
                self.log(f"  弓 列{col}: P{p} {a} -> P{q} {e}")
            elif self.cfg.archer_face and a.played != self.turn:
                face += self.face_dmg(q, a.atk)
                self.stats["dmg_archer"] += a.atk
        self.apply_hits(hits, count_kills=False)
        if face:
            self.hurt_face(q, face)
            self.stats["dmg_face"][p] += face
            self.stats["dmg_all"] += face
            self.log(f"  本体攻撃 P{q} に {face} 点 -> ライフ {self.life[q]}")
        if self.life[q] <= 0:
            self.winner = p
            return
        for _ in range(plunder):
            self.stats["plunder"] += 1
            if not self.draw_card(p):
                return

    def _trample(self, q, col, u, e, hits):
        """貫通: 余ったダメージを同じ列の後衛へ（いなければ本体へ）。本体に入る分を返す"""
        if u.card.ability not in ("trample", "first_trample"):
            return 0
        excess = u.atk - max(0, e.hp)
        if excess <= 0:
            return 0
        self.stats["trample_dmg"] += excess
        b = self.rear[q].get(col)
        if b is not None:
            hits.append((b, excess, False, u))
            self.log(f"  貫通 列{col}: 余り{excess} -> 後衛 {b}")
            return 0
        self.log(f"  貫通 列{col}: 余り{excess} -> 本体")
        return self.face_dmg(q, excess)

    def end_turn(self, p):
        """ターン終了時の処理（軍医の回復、前進、スペルと鼓舞の期限切れ）"""
        # 中央寄せ（前衛だけ、列0に近いユニットから順に詰める）
        if self.cfg.center:
            for pl in (0, 1):
                for c in sorted(self.front[pl], key=lambda c: (abs(c), c)):
                    u = self.front[pl].pop(c)
                    step = -1 if c > 0 else 1
                    nc = c
                    while nc != 0 and (nc + step) not in self.front[pl]:
                        nc += step
                    self.front[pl][nc] = u
                    if nc != c:
                        self.log(f"  寄せ P{pl} {u} 列{c} -> 列{nc}")

        # 軍医: 同じ列の前衛を2回復（前進の前）
        for col, m in self.rear[p].items():
            f = self.front[p].get(col)
            if m.card.ability == "medic" and f is not None and f.hp < f.max_hp:
                self.stats["healed"] += min(2, f.max_hp - f.hp)
                f.hp = min(f.max_hp, f.hp + 2)

        # 再生
        for pl in (0, 1):
            for zone in (self.front[pl], self.rear[pl]):
                for u in zone.values():
                    ab = u.card.ability
                    if ab == "regen_each1" or (ab == "regen_own2" and pl == p):
                        amt = 1 if ab == "regen_each1" else 2
                        self.stats["regen"] += min(amt, u.max_hp - u.hp)
                        u.hp = min(u.max_hp, u.hp + amt)

        # 前進
        for pl in ((0, 1) if self.cfg.advance == "both" else (p,)):
            for col in list(self.rear[pl]):
                if col not in self.front[pl]:
                    u = self.front[pl][col] = self.rear[pl].pop(col)
                    if u.card.ability == "reinforce":
                        u.grow += 1  # 後詰兵: 前進したとき +1/+1（案は+2/+2。強すぎたので調整）
                        u.hp += 1
        self.refresh_auras()
        for o, t, c in self.spells:
            if t != self.turn:
                self.grave[o].append(c)
        self.spells = [s for s in self.spells if s[1] == self.turn]
        for u, amt, t in self.buffs:
            if t != self.turn:
                u.bonus -= amt
        self.buffs = [b for b in self.buffs if b[2] == self.turn]
        self.stats["board"].append(self.unit_count())

    def apply_hits(self, hits, count_kills):
        wb = 2 * sum(1 for pl in (0, 1) for zone in (self.front[pl], self.rear[pl]) for u in zone.values()
                     if u.card.ability == "warbeast")
        if wb:
            # 戦争の化身: すべての前衛が受ける戦闘ダメージ+2（体数だけ重なる。0ダメージには足さない）
            fronts = {id(u) for pl in (0, 1) for u in self.front[pl].values()}
            hits = [(t, d + wb, shot, *src) if src and d > 0 and id(t) in fronts else (t, d, shot, *src)
                    for t, d, shot, *src in hits]
        for tgt, d, shot, *_ in hits:
            tgt.hp -= d
            self.stats["dmg_all"] += d
            if shot:
                self.stats["dmg_archer"] += d
        # 猛毒: 戦闘で破壊されたら、それにダメージを与えたユニットも破壊する
        for tgt, d, shot, *src in hits:
            if src and d > 0 and tgt.hp <= 0 and tgt.card.ability == "poison" and src[0].hp > 0:
                src[0].hp = 0
                self.stats["poison_kills"] += 1
        # 処刑獣: 戦闘で相手のユニットを破壊するたび +2/+2（自分も倒れたら育たない）
        done = set()
        for tgt, d, shot, *src in hits:
            if src and d > 0 and tgt.hp <= 0 and src[0].card.ability == "executioner" and src[0].hp > 0 \
                    and (id(src[0]), id(tgt)) not in done:
                done.add((id(src[0]), id(tgt)))
                src[0].grow += 2
                src[0].hp += 2
        for pl in (0, 1):
            for col in [c for c, u in self.front[pl].items() if u.hp <= 0]:
                if col not in self.front[pl] or self.front[pl][col].hp > 0:
                    continue
                if count_kills:
                    self.stats["archer_kills"] += 1
                self.kill(pl, "front", col)
            for col in [c for c, u in self.rear[pl].items() if u.hp <= 0]:
                if col not in self.rear[pl] or self.rear[pl][col].hp > 0:
                    continue
                self.kill(pl, "rear", col)
        self.refresh_auras()

    def run(self):
        while self.winner is None and self.turn < self.cfg.turn_cap:
            self.play_turn()
        return self.winner


# ---------- AI ----------
class RandomAI:
    def play(self, g: Game, p, mana):
        while g.winner is None:
            opts = []
            for c in dict.fromkeys(g.hand[p]):  # 手札の並び順（実行ごとに変わらない）
                if g.cost_of(p, c) > mana:
                    continue
                opts += [(c, t) for t in g.targets(p, c)]
            if not opts or g.rng.random() < 0.15:
                return
            c, t = g.rng.choice(opts)
            cost = g.cost_of(p, c)
            SearchAI.apply(g, p, c, t)
            mana -= cost


class GreedyAI:
    """1枚ずつ最も点数の高い配置を選ぶ。点数が0以下なら止める"""

    def score(self, g: Game, p, card: Card, row, col):
        q = 1 - p
        c, a, h = card.cost, card.atk, card.hp
        e = g.front[q].get(col)
        my_front = g.front[p].get(col)
        danger = 3.0 if g.incoming(p) >= g.life[p] else 1.0
        s = -0.6  # 相手にマナ+1を渡す・カードを使うコスト
        # 弓兵の先制: この列に自分の後衛弓兵がいれば、前衛戦の前に敵前衛の耐久が削れる
        pre = 0
        ra = g.rear[p].get(col)
        if g.cfg.archer_first and ra is not None and ra.card.archer:
            pre = ra.atk
        if row == "front" and ra is not None and ra.card.archer:
            s += ra.atk * 1.0  # 弓兵を守る（前進させずに撃たせ続ける）
        if row == "front" and e is not None and pre >= e.hp:
            e = None  # 先制で倒れるので、前衛戦は起きない
        if g.cfg.archer_first and card.archer and row == "rear" and my_front is not None and e is not None:
            # 前衛に守られた弓兵が先制で倒せば、前衛は無傷になり、本体を殴れる
            if a >= e.hp:
                return s + e.cost * 1.5 + 1.0 + my_front.cost * 0.8 + (my_front.atk * 0.8 if my_front.played != g.turn else 0) + h * 0.3
            if a + my_front.atk >= e.hp:
                return s + e.cost * 1.5 + a * 0.5 + h * 0.3
        if card.ability == "messenger":
            s += 1.5  # 1枚引ける
        if card.ability == "discard1":
            s -= 1.5  # 手札を1枚捨てる
        if card.ability == "supply":
            s += 1.5 + (0.5 if row == "rear" and my_front is not None else 0)  # 毎ターンのマナ+1
        if row == "front":
            a += sum(1 for d in (-1, 1) if (x := g.front[p].get(col + d)) is not None and x.card.ability == "captain")
            if card.ability == "captain":
                s += 0.8 * sum(1 for d in (-1, 1) if col + d in g.front[p])  # 隣の前衛の攻撃+1
        if row == "rear" and card.ability == "medic" and my_front is not None:
            s += min(2, my_front.max_hp - my_front.hp) * 0.6 + 0.8
        if e is not None:
            kill, die = a >= e.hp - (pre if row == "front" else 0), e.atk >= h
        if row == "front" and e is not None and card.ability == "pierce":
            b = g.rear[q].get(col)
            if b is not None:
                s += (b.cost * 1.5 + 1.0) if a >= b.hp else a * 0.5
                if b.card.archer:
                    s += b.atk * 1.0
        if row == "front":
            if e is not None:
                s += (e.cost * 1.5 + 1.0) if kill else a * 0.5
                s += -c * 1.5 if die and not kill else (-c * 0.8 if die else h * 0.3)
                if col not in g.rear[p]:
                    s += e.atk * danger  # 本体への攻撃を止める
            else:
                s += a * 0.8  # 横に伸ばして次ターンに本体を狙う
                if card.ability == "charge":
                    s += a * 1.0  # このターンに本体を殴れる
                    face = sum(x.atk for cc, x in g.front[p].items() if cc not in g.front[q] and x.played != g.turn)
                    if face + a >= g.life[q]:
                        s += 50  # とどめ
        elif card.archer and my_front is not None:
            # 前衛に守られた弓兵: 毎ターン反撃なしで撃てる
            if e is not None:
                s += a * 1.0 + (e.cost * 1.5 if kill else 0) + h * 0.3
            else:
                s += a * 0.6 if g.cfg.archer_face else 0.2
        elif my_front is not None:
            s += c * 0.3  # 予備
        elif e is not None:
            # 後衛に置いても終了時に前進して壁になる（戦闘は相手ターン）
            s += e.atk * danger - 0.5
            if card.archer:
                s += e.cost * 1.5 if kill else a * 0.5  # 置いたターンに1回撃てる
            elif kill:
                s += e.cost * 1.5
            if die:
                s -= c * 1.5
        else:
            s += a * 0.6
        return s

    def bolt_score(self, g: Game, p, row, col):
        q = 1 - p
        u = (g.front if row == "front" else g.rear)[q][col]
        danger = 3.0 if g.incoming(p) >= g.life[p] else 1.0
        s = -1.0  # 相手にマナ+1を渡す・カードを使うコスト
        if u.hp > 2:
            return s + 0.3  # 倒せないなら削るだけ
        s += u.cost * 1.5 + 1.0
        if row == "rear" and u.card.archer:
            s += u.atk * 1.5  # 後ろから撃ち続ける弓兵を除去
        if row == "front":
            if col not in g.front[p] and col not in g.rear[p]:
                s += u.atk * danger  # 本体への攻撃を止める
            mf = g.front[p].get(col)
            if mf is not None and mf.played != g.turn:
                s += mf.atk * 0.8  # 正面が空き、自分の前衛が本体を殴れる
        return s

    def buff_score(self, g: Game, p, row, col):
        """鼓舞（攻撃+2）を自分のユニットに使う点数"""
        q = 1 - p
        u = (g.front if row == "front" else g.rear)[p][col]
        e = g.front[q].get(col)
        s = -1.0
        if row == "rear":
            if not u.card.archer or e is None:
                return s
            if u.atk < e.hp <= u.atk + 2:
                return s + e.cost * 1.5 + 1.0
            return s + 0.3
        pre = 0
        ra = g.rear[p].get(col)
        if g.cfg.archer_first and ra is not None and ra.card.archer:
            pre = ra.atk
        if e is not None and e.hp > pre:
            if u.atk < e.hp - pre <= u.atk + 2:
                s += e.cost * 1.5 + 1.0
            else:
                s += 0.3
        elif u.played != g.turn:
            face = sum(x.atk for c, x in g.front[p].items() if c not in g.front[q] and x.played != g.turn)
            s += 2 * 0.8
            if face < g.life[q] <= face + 2:
                s += 50  # とどめ
        return s

    def rain_score(self, g: Game, p):
        """火矢の雨（相手のユニットすべてに1ダメージ）の点数"""
        q = 1 - p
        s = -1.5
        for row, zone in (("front", g.front[q]), ("rear", g.rear[q])):
            for col, u in zone.items():
                if u.hp <= 1:
                    s += u.cost * 1.5 + 1.0
                    if row == "rear" and u.card.archer:
                        s += u.atk * 1.5
                else:
                    s += 0.3
        return s

    def volley_score(self, g: Game, p):
        """一斉射撃（相手の後衛すべてに2ダメージ）の点数"""
        q = 1 - p
        s = -1.5
        for col, u in g.rear[q].items():
            if u.hp <= 2:
                s += u.cost * 1.5 + 1.0 + (u.atk * 1.5 if u.card.archer else 0)
            else:
                s += 0.5
        return s

    def play(self, g: Game, p, mana):
        q = 1 - p
        # 2枚引くスペルは、手札が少なめでデッキに余裕があれば先に使う
        while len(g.hand[p]) <= 5 and len(g.deck[p]) >= 3:
            d = next((c for c in g.hand[p] if c.spell in ("draw2", "loot", "draw1") and c.cost <= mana), None)
            if d is None:
                break
            g.cast(p, d)
            mana -= d.cost
            if g.winner is not None:
                return
        while True:
            best = None
            for card in dict.fromkeys(g.hand[p]):  # 手札の並び順（実行ごとに変わらない）
                if g.cost_of(p, card) > mana or card.spell in ("draw2", "loot", "draw1") or not g.can_play(p, card):
                    continue
                if card.spell == "bolt2":
                    zones = (("front", g.front[q]), ("rear", g.rear[q])) if g.cfg.bolt_rear else (("front", g.front[q]),)
                    for row, zone in zones:
                        for col in zone:
                            sc = self.bolt_score(g, p, row, col) + g.rng.random() * 0.01
                            if best is None or sc > best[0]:
                                best = (sc, card, row, col)
                    continue
                if card.spell == "buff2":
                    for row, zone in (("front", g.front[p]), ("rear", g.rear[p])):
                        for col in zone:
                            sc = self.buff_score(g, p, row, col) + g.rng.random() * 0.01
                            if best is None or sc > best[0]:
                                best = (sc, card, row, col)
                    continue
                if card.spell in ("rain1", "volley2"):
                    f = self.rain_score if card.spell == "rain1" else self.volley_score
                    sc = f(g, p) + g.rng.random() * 0.01
                    if best is None or sc > best[0]:
                        best = (sc, card, None, None)
                    continue
                if card.spell:
                    continue  # 落石・火炎などは貪欲AIでは使わない
                for row, col in g.legal_slots(p):
                    sc = self.score(g, p, card, row, col) + g.rng.random() * 0.01
                    if best is None or sc > best[0]:
                        best = (sc, card, row, col)
            if best is None or best[0] <= 0:
                return
            _, card, row, col = best
            cost = g.cost_of(p, card)
            if card.spell:
                g.cast(p, card, None if row is None else (row, col))
            else:
                g.place(p, card, row, col)
            mana -= cost


class SearchAI:
    """読みのあるAI。手を1つずつ盤面のコピーで試し、
    「自分のバトル -> ターン終了 -> 相手が今の盤面のまま殴ってきたバトル -> 相手のターン終了」まで進めて評価する。
    評価が一番上がる手を選び、上がらなくなったら止める。能力の効果はゲームの処理そのもので評価に入る。
    相手が次のターンに出すカードは読まない（1手半の読み）"""

    CARD = 1.2  # 手札1枚の価値

    def actions(self, g: Game, p, mana):
        for card in dict.fromkeys(g.hand[p]):
            if g.cost_of(p, card) > mana:
                continue
            for t in g.targets(p, card):
                yield card, t

    @staticmethod
    def apply(g: Game, p, card, target):
        if card.spell:
            g.cast(p, card, target)
        else:
            g.place(p, card, *target)

    def unit_value(self, g: Game, pl, row, col, u: Unit):
        v = (u.card.atk + u.grow) * 1.0 + u.hp * 0.6
        ab = u.card.ability
        if ab in SUPPLY_MANA:
            v += SUPPLY_MANA[ab]
        if row == "rear":
            if u.card.archer and col in g.front[pl]:
                v += u.card.atk * 0.5  # 守られた弓兵は次も撃てる
            if ab == "medic" and col in g.front[pl]:
                v += 0.8
        elif ab == "captain":
            v += 0.5 * sum(1 for d in (-1, 1) if col + d in g.front[pl])
        return v

    def static_eval(self, g: Game, p):
        q = 1 - p

        def life(x):
            return x + min(0, x - 8) * 0.5  # ライフが少ないほど1点が重い

        v = life(g.life[p]) - life(g.life[q])
        for pl, sign in ((p, 1), (q, -1)):
            for row, zone in (("front", g.front[pl]), ("rear", g.rear[pl])):
                for col, u in zone.items():
                    v += sign * self.unit_value(g, pl, row, col, u)
            v += sign * self.CARD * len(g.hand[pl])
            if not g.deck[pl]:
                v -= sign * (g.fatigue[pl] + 1) * 1.0  # デッキ切れが近い
        return v

    def evaluate(self, g: Game, p):
        """g は使い捨てのコピー。手番 p の残りのターンと、相手の次のバトルまで進めて評価する"""
        q = 1 - p
        if g.winner is not None:
            return 1e6 if g.winner == p else -1e6
        if not (g.turn == 1 and not g.cfg.first_turn_battle):
            g.battle(p)
        if g.winner == p:
            return 1e6
        g.end_turn(p)
        g.turn += 1
        g.battle(q)
        if g.winner == q:
            return -1e5 + g.life[q]
        g.end_turn(q)
        return self.static_eval(g, p)

    def play(self, g: Game, p, mana):
        while g.winner is None:
            base = self.evaluate(g.clone(), p)
            best = None
            for card, target in self.actions(g, p, mana):
                c = g.clone()
                self.apply(c, p, card, target)
                sc = self.evaluate(c, p) + g.rng.random() * 0.01
                if best is None or sc > best[0]:
                    best = (sc, card, target)
            if best is None or best[0] <= base + 0.05:
                return
            _, card, target = best
            cost = g.cost_of(p, card)
            self.apply(g, p, card, target)
            mana -= cost


# ---------- 現行ルール（採用済み） ----------
# 標準スタッツ N/N+1、弓兵は 攻撃N・耐久N-1（2c2/1 3c3/2 4c4/3）
CURRENT_DECK = tuple(
    [Card(c, c, c + 1) for c, n in {1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}.items() for _ in range(n)]
    + [Card(c, c, c - 1, True) for c in (2, 3, 4) for _ in range(2)]
)


def deck_from(spec: dict) -> tuple:
    """{"v3": 3, "a2": 2, "bolt": 3, "draw": 2} のような指定からデッキを作る（現行スタッツ）
    vN: 通常ユニット N/N+1 / aN: 弓兵 N-1/N-1（採用） / anN: 弓兵 N/N（記録用） / aoN: 弓兵 N/N-1（記録用）
    bolt: 2ダメージ / draw: 2枚引く
    Card をそのままキーにしてもよい"""
    deck = []
    for key, n in spec.items():
        if isinstance(key, Card):
            deck += [key] * n
            continue
        if key == "bolt":
            card = BOLT2
        elif key == "draw":
            card = DRAW2
        elif key[0] == "v":
            c = int(key[1:])
            card = Card(c, c, c + 1)
        elif key.startswith("ao"):
            c = int(key[2:])
            card = Card(c, c, c - 1, True)
        elif key.startswith("an"):
            c = int(key[2:])
            card = Card(c, c, c, True)
        elif key[0] == "a":
            c = int(key[1:])
            card = Card(c, c - 1, c - 1, True)
        else:
            raise ValueError(key)
        deck += [card] * n
    return tuple(deck)


# 旧検証用デッキ（同じカードが5枚入っていて、3枚制限を満たさない。記録用）
def _old_spell_deck():
    deck = list(CURRENT_DECK)
    for cost in (1, 2, 1, 2):
        deck.remove(next(x for x in deck if x.cost == cost and not x.archer and not x.spell))
    return tuple(deck + [DRAW2, DRAW2, BOLT2, BOLT2])


OLD_SPELL_DECK = _old_spell_deck()

# 3枚制限の検証用デッキ（弓兵が旧スタッツ N/N-1 のころのもの。記録用）
OLD_ARCHER_SPELL_DECK = deck_from({"v1": 3, "v2": 3, "v3": 3, "v4": 3, "v5": 2, "v6": 2,
                                   "ao2": 3, "ao3": 3, "ao4": 3, "bolt": 3, "draw": 2})

# 新カードを入れる前の検証用デッキ（30枚、同じカード3枚まで、弓兵 N-1/N-1）。新カードの強さを測る基準
CURRENT_SPELL_DECK = deck_from({"v1": 3, "v2": 3, "v3": 3, "v4": 3, "v5": 2, "v6": 2,
                                "a2": 3, "a3": 3, "a4": 3, "bolt": 3, "draw": 2})


def current_rules(**overrides) -> Config:
    """採用済みのルール。ライフ20、最初の手札5、ドロー1、先攻1ターン目はマナ2。デッキ枚数は20〜30枚で自由（検証の既定は30枚）"""
    base = dict(
        deck=STANDARD_DECK_30,
        base_mana=3,
        archer_first=True,   # 弓兵は前衛戦の前に撃つ。相手も同じ列に弓兵がいれば撃ち合い
        archer_face=False,   # 弓兵は本体を撃てない
        advance="active",    # ターン終了時の前進は手番プレイヤーのみ
        center=False,        # 中央寄せなし
        fatigue="escalate",  # デッキ切れで引けないとき 1,2,3…点
        first_player_draws=True,  # 先攻も1ターン目にドローする
        first_turn_mana=2,  # 先攻の1ターン目だけマナ2
    )
    base.update(overrides)
    return Config(**base)


# 新カード入りの検証用デッキ（同じカード3枚まで）。デッキ枚数は20〜30枚で自由
STANDARD_DECK_30 = deck_from({"v1": 2, "v2": 2, "v3": 2, "v4": 3, "v5": 2, "v6": 2,
                              "a2": 2, "a3": 2, "a4": 2, WALL: 2, SPEAR: 2, MESSENGER: 2,
                              "bolt": 2, "draw": 1, BUFF2: 1, RAIN1: 1})
STANDARD_DECK_25 = deck_from({"v1": 2, "v2": 2, "v3": 1, "v4": 2, "v5": 2, "v6": 1,
                              "a2": 2, "a3": 2, "a4": 1, WALL: 2, SPEAR: 1, MESSENGER: 2,
                              "bolt": 2, "draw": 1, BUFF2: 1, RAIN1: 1})
STANDARD_DECK_20 = deck_from({"v1": 2, "v2": 1, "v3": 1, "v4": 2, "v5": 1, "v6": 1,
                              "a2": 1, "a3": 1, "a4": 1, WALL: 1, SPEAR: 1, MESSENGER: 2,
                              "bolt": 2, "draw": 1, BUFF2: 1, RAIN1: 1})
assert (len(STANDARD_DECK_30), len(STANDARD_DECK_25), len(STANDARD_DECK_20)) == (30, 25, 20)
