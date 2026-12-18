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
    spell: str = None
    # ユニットの能力: None / "pierce"=手番の前衛戦で、正面の敵の後ろ（同じ列の後衛）にも同じダメージ
    #                 / "messenger"=出したときに1枚引く
    #                 / "charge"=出したターンでも本体を攻撃できる
    #                 / "captain"=前衛にいる間、隣の列の自分の前衛の攻撃+1
    #                 / "medic"=後衛にいる間、自分のターン終了時に同じ列の自分の前衛を2回復
    #                 / "supply"=場にいる間、自分のターン開始時のマナ+1（自分だけ）
    ability: str = None

    def __str__(self):
        if self.spell:
            return {"draw2": "引2", "loot": "引捨", "bolt2": "撃2", "buff2": "鼓舞", "rain1": "火矢", "volley2": "斉射"}[self.spell] + f"({self.cost})"
        mark = "弓" if self.archer else {"pierce": "槍", "messenger": "伝", "charge": "騎", "captain": "隊", "medic": "医", "supply": "補"}.get(self.ability, "")
        return f"{mark}{self.cost}({self.atk}/{self.hp})"


DRAW2 = Card(4, 0, 0, spell="draw2")  # 採用: 4コスト・2枚引く（カード1枚＝2コスト相当。読みのあるAIで同コストのユニットと釣り合う）
LOOT = Card(2, 0, 0, spell="loot")    # 候補: 2コスト・2枚引いて1枚捨てる
BOLT2 = Card(1, 0, 0, spell="bolt2")  # 採用: 1コスト・相手のユニット1体（前衛・後衛）に2ダメージ
# 追加カード（数値は new_cards.py で調整）
BUFF2 = Card(1, 0, 0, spell="buff2")  # 鼓舞: 味方1体の攻撃+2。スペルが場に残る間（相手のターン終了時まで）続く
RAIN1 = Card(1, 0, 0, spell="rain1")  # 火矢の雨: 相手のユニットすべてに1ダメージ
WALL = Card(2, 1, 5)                  # 盾兵: 攻撃を低く、耐久を高く
SPEAR = Card(3, 3, 4, ability="pierce")  # 槍兵: 手番の前衛戦で、正面の敵の後ろ（後衛）にも同じダメージ
MESSENGER = Card(3, 1, 2, ability="messenger")  # 伝令: 出したときに1枚引く（1コスト分の体＋1枚＝2コスト）
CAVALRY = Card(3, 3, 3, ability="charge")   # 騎兵: 出したターンでも本体を攻撃できる
CAPTAIN = Card(3, 3, 4, ability="captain")  # 隊長: 前衛にいる間、隣の列の自分の前衛の攻撃+1
MEDIC = Card(2, 2, 3, ability="medic")      # 軍医: 後衛にいる間、自分のターン終了時に同じ列の前衛を2回復
SUPPLY = Card(1, 1, 2, ability="supply")    # 補給兵: 場にいる間、自分のターン開始時のマナ+1（自分だけ）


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


@dataclass
class Unit:
    card: Card
    hp: int
    owner: int
    played: int  # 出したターン番号（召喚酔い判定用）
    shots: int = 0  # 後衛から撃った回数（弓兵）
    bonus: int = 0  # 鼓舞などによる一時的な攻撃の増加
    aura: int = 0   # 隊長による攻撃の増加（refresh_auras で計算し直す）

    @property
    def atk(self):
        return self.card.atk + self.bonus + self.aura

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
        self.spells: list[tuple[int, int]] = []  # 場に残っているスペル (持ち主, 出したターン)
        self.buffs: list[tuple[Unit, int, int]] = []  # (対象, 攻撃の増加, 出したターン)
        self.stats = {"mana": [], "board": [], "dmg_face": [0, 0], "dmg_archer": 0, "dmg_all": 0,
                      "archer_rear": 0, "archer_front": 0, "rear_placed": 0, "placed": 0,
                      "archer_shots": 0, "archer_kills": 0,
                      "draw2": 0, "loot": 0, "bolt2": 0, "bolt2_kills": 0, "buff2": 0, "rain1": 0, "rain1_kills": 0, "volley2": 0, "volley2_kills": 0,
                      "pierce_dmg": 0, "messenger": 0, "healed": 0}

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
            v = Unit(u.card, u.hp, u.owner, u.played, u.shots, u.bonus, u.aura)
            m[id(u)] = v
            return v

        g.front = [{c: cp(u) for c, u in z.items()} for z in self.front]
        g.rear = [{c: cp(u) for c, u in z.items()} for z in self.rear]
        g.turn, g.winner = self.turn, self.winner
        g.logging, g.lines = False, []
        g.fatigue = list(self.fatigue)
        g.rear_archers = []
        g.spells = list(self.spells)
        g.buffs = [(m[id(u)], a, t) for u, a, t in self.buffs if id(u) in m]
        st = defaultdict(int)
        st.update({"mana": [], "board": [], "dmg_face": [0, 0]})
        g.stats = st
        return g

    def log(self, s):
        if self.logging:
            self.lines.append(s)

    def refresh_auras(self):
        """隊長の効果を計算し直す（前衛の隊長 -> 隣の列の自分の前衛に攻撃+1）"""
        for pl in (0, 1):
            for u in self.rear[pl].values():
                u.aura = 0
            for col, u in self.front[pl].items():
                u.aura = sum(1 for d in (-1, 1)
                             if (x := self.front[pl].get(col + d)) is not None and x.card.ability == "captain")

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
            self.life[p] -= d
            self.log(f"  デッキ切れ P{p} に {d} 点 -> ライフ {self.life[p]}")
            if self.life[p] <= 0:
                self.winner = 1 - p
                return False
        return True

    def cast(self, p, card, target=None):
        """スペルを使う。target は bolt2 の対象 (row, col)（相手のユニット）、buff2 の対象（自分のユニット）"""
        self.hand[p].remove(card)
        self.spells.append((p, self.turn))
        self.stats[card.spell] += 1
        if card.spell == "draw2":
            self.log(f"  P{p} が 引2 を使用")
            for _ in range(2):
                if not self.draw_card(p):
                    return
        elif card.spell == "loot":
            for _ in range(2):
                if not self.draw_card(p):
                    return
            if self.hand[p]:
                d = self.choose_discard(p)
                self.hand[p].remove(d)
                self.log(f"  P{p} が 引捨 を使用（{d} を捨てる）")
        elif card.spell == "bolt2":
            q = 1 - p
            row, col = target
            zone = (self.front if row == "front" else self.rear)[q]
            u = zone[col]
            u.hp -= 2
            self.log(f"  P{p} が 撃2 を P{q} の{'前衛' if row == 'front' else '後衛'} 列{col} {u.atk}/{u.hp + 2} に使用")
            if u.hp <= 0:
                del zone[col]
                self.stats["bolt2_kills"] += 1
                self.refresh_auras()
        elif card.spell == "buff2":
            row, col = target
            u = (self.front if row == "front" else self.rear)[p][col]
            u.bonus += 2
            self.buffs.append((u, 2, self.turn))
            self.log(f"  P{p} が 鼓舞 を 列{col} {u} に使用")
        elif card.spell == "rain1":
            q = 1 - p
            self.log(f"  P{p} が 火矢の雨 を使用")
            for zone in (self.front[q], self.rear[q]):
                for col in list(zone):
                    zone[col].hp -= 1
                    if zone[col].hp <= 0:
                        del zone[col]
                        self.stats["rain1_kills"] += 1
            self.refresh_auras()
        elif card.spell == "volley2":
            q = 1 - p
            self.log(f"  P{p} が 一斉射撃 を使用")
            for col in list(self.rear[q]):
                self.rear[q][col].hp -= 2
                if self.rear[q][col].hp <= 0:
                    del self.rear[q][col]
                    self.stats["volley2_kills"] += 1

    def choose_discard(self, p):
        """捨てるカードを選ぶ（簡易）: 次のターンのマナの見込みから一番遠いコストのカード。同じなら重いほう"""
        expect = self.cfg.base_mana + self.unit_count() + 1
        return max(self.hand[p], key=lambda c: (abs(c.cost - expect), c.cost))

    def place(self, p, card, row, col):
        assert (row, col) in self.legal_slots(p)
        self.hand[p].remove(card)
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
        self.refresh_auras()

    # ---------- 進行 ----------
    def play_turn(self):
        self.turn += 1
        p = (self.turn - 1) % 2
        q = 1 - p
        mana = self.cfg.base_mana + self.unit_count() + (len(self.spells) if self.cfg.spell_mana else 0)
        mana += sum(1 for zone in (self.front[p], self.rear[p]) for u in zone.values() if u.card.ability == "supply")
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

        self.battle(p)
        if self.winner is not None:
            return
        self.end_turn(p)

    def battle(self, p):
        """手番プレイヤー p のバトル（弓兵の先制 -> 前衛戦・本体攻撃）"""
        q = 1 - p
        hits = []  # (target_unit, dmg, is_archer_shot)
        face = 0
        if self.cfg.archer_first:
            # 弓兵フェーズ
            for col, a in self.rear[p].items():
                if not a.card.archer:
                    continue
                self.stats["archer_shots"] += 1
                a.shots += 1
                e = self.front[q].get(col)
                if e:
                    hits.append((e, a.atk, True))
                    self.log(f"  弓(先制) 列{col}: P{p} {a} -> P{q} {e}")
                elif self.cfg.archer_face and a.played != self.turn:
                    face += a.atk
                    self.stats["dmg_archer"] += a.atk
                b = self.rear[q].get(col)
                f = self.front[p].get(col)
                if b and b.card.archer and f:
                    hits.append((f, b.atk, True))
                    self.log(f"  弓(撃ち返し) 列{col}: P{q} {b} -> P{p} {f}")
            self.apply_hits(hits, count_kills=True)
            hits = []

        # バトル（同時解決）
        for col, u in self.front[p].items():
            e = self.front[q].get(col)
            if e:
                hits.append((e, u.atk, False))
                hits.append((u, e.atk, False))
                self.log(f"  戦闘 列{col}: P{p} {u} vs P{q} {e}")
                b = self.rear[q].get(col)
                if b and u.card.ability == "pierce":
                    hits.append((b, u.atk, False))
                    self.stats["pierce_dmg"] += u.atk
                    self.log(f"  貫通 列{col}: P{p} {u} -> P{q} 後衛 {b}")
            elif u.played != self.turn or u.card.ability == "charge":
                face += u.atk
        for col, a in self.rear[p].items():
            if self.cfg.archer_first or not a.card.archer:
                continue
            self.stats["archer_shots"] += 1
            e = self.front[q].get(col)
            if e:
                hits.append((e, a.atk, True))
                self.log(f"  弓 列{col}: P{p} {a} -> P{q} {e}")
            elif self.cfg.archer_face and a.played != self.turn:
                face += a.atk
                self.stats["dmg_archer"] += a.atk
        self.apply_hits(hits, count_kills=False)
        if face:
            self.life[q] -= face
            self.stats["dmg_face"][p] += face
            self.stats["dmg_all"] += face
            self.log(f"  本体攻撃 P{q} に {face} 点 -> ライフ {self.life[q]}")
        if self.life[q] <= 0:
            self.winner = p
            return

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
            if m.card.ability == "medic" and f is not None and f.hp < f.card.hp:
                self.stats["healed"] += min(2, f.card.hp - f.hp)
                f.hp = min(f.card.hp, f.hp + 2)

        # 前進
        for pl in ((0, 1) if self.cfg.advance == "both" else (p,)):
            for col in list(self.rear[pl]):
                if col not in self.front[pl]:
                    self.front[pl][col] = self.rear[pl].pop(col)
        self.refresh_auras()
        self.spells = [s for s in self.spells if s[1] == self.turn]
        for u, amt, t in self.buffs:
            if t != self.turn:
                u.bonus -= amt
        self.buffs = [b for b in self.buffs if b[2] == self.turn]
        self.stats["board"].append(self.unit_count())

    def apply_hits(self, hits, count_kills):
        for tgt, d, shot in hits:
            tgt.hp -= d
            self.stats["dmg_all"] += d
            if shot:
                self.stats["dmg_archer"] += d
        for pl in (0, 1):
            for col in [c for c, u in self.front[pl].items() if u.hp <= 0]:
                if count_kills:
                    self.stats["archer_kills"] += 1
                del self.front[pl][col]
            for col in [c for c, u in self.rear[pl].items() if u.hp <= 0]:
                del self.rear[pl][col]
        self.refresh_auras()

    def run(self):
        while self.winner is None and self.turn < self.cfg.turn_cap:
            self.play_turn()
        return self.winner


# ---------- AI ----------
class RandomAI:
    def play(self, g: Game, p, mana):
        q = 1 - p
        while g.winner is None:
            opts = []
            for c in dict.fromkeys(g.hand[p]):  # 手札の並び順（実行ごとに変わらない）
                if c.cost > mana:
                    continue
                if c.spell in ("draw2", "loot"):
                    opts.append((c, None))
                elif c.spell == "bolt2":
                    opts += [(c, ("front", col)) for col in g.front[q]]
                    if g.cfg.bolt_rear:
                        opts += [(c, ("rear", col)) for col in g.rear[q]]
                elif c.spell == "buff2":
                    opts += [(c, ("front", col)) for col in g.front[p]] + [(c, ("rear", col)) for col in g.rear[p]]
                elif c.spell in ("rain1", "volley2"):
                    opts.append((c, None))
                else:
                    opts += [(c, slot) for slot in g.legal_slots(p)]
            if not opts or g.rng.random() < 0.15:
                return
            c, t = g.rng.choice(opts)
            if c.spell:
                g.cast(p, c, t)
            else:
                g.place(p, c, *t)
            mana -= c.cost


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
        if card.ability == "supply":
            s += 1.5 + (0.5 if row == "rear" and my_front is not None else 0)  # 毎ターンのマナ+1
        if row == "front":
            a += sum(1 for d in (-1, 1) if (x := g.front[p].get(col + d)) is not None and x.card.ability == "captain")
            if card.ability == "captain":
                s += 0.8 * sum(1 for d in (-1, 1) if col + d in g.front[p])  # 隣の前衛の攻撃+1
        if row == "rear" and card.ability == "medic" and my_front is not None:
            s += min(2, my_front.card.hp - my_front.hp) * 0.6 + 0.8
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
            d = next((c for c in g.hand[p] if c.spell in ("draw2", "loot") and c.cost <= mana), None)
            if d is None:
                break
            g.cast(p, d)
            mana -= d.cost
            if g.winner is not None:
                return
        while True:
            best = None
            for card in dict.fromkeys(g.hand[p]):  # 手札の並び順（実行ごとに変わらない）
                if card.cost > mana or card.spell in ("draw2", "loot"):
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
                for row, col in g.legal_slots(p):
                    sc = self.score(g, p, card, row, col) + g.rng.random() * 0.01
                    if best is None or sc > best[0]:
                        best = (sc, card, row, col)
            if best is None or best[0] <= 0:
                return
            _, card, row, col = best
            if card.spell:
                g.cast(p, card, None if row is None else (row, col))
            else:
                g.place(p, card, row, col)
            mana -= card.cost


class SearchAI:
    """読みのあるAI。手を1つずつ盤面のコピーで試し、
    「自分のバトル -> ターン終了 -> 相手が今の盤面のまま殴ってきたバトル -> 相手のターン終了」まで進めて評価する。
    評価が一番上がる手を選び、上がらなくなったら止める。能力の効果はゲームの処理そのもので評価に入る。
    相手が次のターンに出すカードは読まない（1手半の読み）"""

    CARD = 1.2  # 手札1枚の価値

    def actions(self, g: Game, p, mana):
        q = 1 - p
        for card in dict.fromkeys(g.hand[p]):
            if card.cost > mana:
                continue
            if card.spell == "bolt2":
                zones = (("front", g.front[q]), ("rear", g.rear[q])) if g.cfg.bolt_rear else (("front", g.front[q]),)
                for row, zone in zones:
                    for col in zone:
                        yield card, (row, col)
            elif card.spell == "buff2":
                for row, zone in (("front", g.front[p]), ("rear", g.rear[p])):
                    for col in zone:
                        yield card, (row, col)
            elif card.spell:
                yield card, None
            else:
                for slot in g.legal_slots(p):
                    yield card, slot

    @staticmethod
    def apply(g: Game, p, card, target):
        if card.spell:
            g.cast(p, card, target)
        else:
            g.place(p, card, *target)

    def unit_value(self, g: Game, pl, row, col, u: Unit):
        v = u.card.atk * 1.0 + u.hp * 0.6
        ab = u.card.ability
        if ab == "supply":
            v += 1.0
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
            self.apply(g, p, card, target)
            mana -= card.cost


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
