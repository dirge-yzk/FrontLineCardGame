"""Python版の状態遷移を書き出す（C#版との突き合わせ用。一時的なもの）
python pydump.py <simulatorのパス> <出力.jsonl> <試合数> <乱数の種> [search]

Python版に2点だけ手を入れて、C#版と同じルールにそろえる:
- 盤面の走査順を「列の小さいほうから」に固定する（元は辞書に入れた順）
- 片付け（refresh_auras）の繰り返しの中で、隊長・将軍の効果も計算し直す（元は最初の1回だけ）
"""
import json
import random
import sys

sys.path.insert(0, sys.argv[1])
import sim  # noqa: E402
from cards_v2 import POOL, random_deck, to_cards  # noqa: E402
from sim import Game, SearchAI, current_rules  # noqa: E402


class SortedZone(dict):
    def __iter__(self):
        return iter(sorted(dict.keys(self)))

    def items(self):
        return [(k, dict.__getitem__(self, k)) for k in sorted(dict.keys(self))]

    def values(self):
        return [dict.__getitem__(self, k) for k in sorted(dict.keys(self))]


_init = Game.__init__
_clone = Game.clone


def init(self, *a, **k):
    _init(self, *a, **k)
    self.front = [SortedZone(z) for z in self.front]
    self.rear = [SortedZone(z) for z in self.rear]


def clone(self):
    g = _clone(self)
    g.front = [SortedZone(z) for z in g.front]
    g.rear = [SortedZone(z) for z in g.rear]
    return g


def legal_slots(self, p):
    out = []
    for col in sorted(self.legal_cols()):
        if col not in self.front[p]:
            out.append(("front", col))
        if col not in self.rear[p]:
            out.append(("rear", col))
    return out


def aura_part(self):
    for pl in (0, 1):
        front = self.front[pl]
        for u in self.rear[pl].values():
            u.aura = 0
        caps = [c for c, u in front.items() if u.card.ability == "captain"]
        gens = [u for u in front.values() if u.card.ability == "general"]
        ng = len(gens)
        for col, u in front.items():
            a = (col - 1 in caps) + (col + 1 in caps)
            a += ng - (u.card.ability == "general")
            u.aura = a


def refresh_auras(self):
    while True:
        aura_part(self)
        self._compute_cond()
        dead = [(pl, row, col) for pl in (0, 1) for row, zone in (("front", self.front[pl]), ("rear", self.rear[pl]))
                for col, u in zone.items() if u.hp <= 0]
        if not dead:
            return
        for pl, row, col in dead:
            zone = (self.front if row == "front" else self.rear)[pl]
            if col in zone and zone[col].hp <= 0:
                self.kill(pl, row, col)


Game.__init__ = init
Game.clone = clone
Game.legal_slots = legal_slots
Game.refresh_auras = refresh_auras

NAME = {c: n for n, c in POOL.items()}
NAME[sim.TOKEN] = "残骸トークン 1/1"
NAME[sim.EGG_BEAST] = "怪物トークン 3/3"
NAME[sim.SOLDIER] = "兵士トークン 2/3"
assert len(NAME) == len(POOL) + 3


def ser(g):
    units = []
    loc = {}
    for p in (0, 1):
        for r, zone in ((0, g.front[p]), (1, g.rear[p])):
            for col, u in zone.items():
                units.append([p, r, col, NAME[u.card], u.hp, u.owner, u.played, u.bonus, u.grow, u.aura + u.cond, u.cond_hp])
                loc[id(u)] = (p, r, col)
    buffs = sorted([*loc[id(u)], a, t] for u, a, t in g.buffs if id(u) in loc)
    return {
        "turn": g.turn, "winner": -1 if g.winner is None else g.winner, "life": list(g.life), "fatigue": list(g.fatigue),
        "deck": [[NAME[c] for c in d] for d in g.deck], "hand": [[NAME[c] for c in h] for h in g.hand],
        "grave": [[NAME[c] for c in x] for x in g.grave], "spells": [[o, t, NAME[c]] for o, t, c in g.spells],
        "units": units, "buffs": buffs,
    }


def enc(card, target):
    if target is None:
        return [NAME[card], "none", 0, 0]
    if isinstance(target, int):
        return [NAME[card], "col", 0, target]
    row, col = target[0], target[1]
    return [NAME[card], "slot", 0 if row == "front" else 1, col]


def start_turn(g):
    """play_turn のうち、AIに手番を渡す前まで（sim.Game.play_turn と同じ処理）"""
    g.turn += 1
    p = (g.turn - 1) % 2
    mana = g.cfg.base_mana + g.unit_count() + (len(g.spells) if g.cfg.spell_mana else 0)
    mana += sum(1 for zone in (g.front[p], g.rear[p]) for u in zone.values() if u.card.ability == "supply")
    if g.turn == 1 and g.cfg.first_turn_mana is not None:
        mana = g.cfg.first_turn_mana
    for _ in range(g.cfg.draw):
        if not g.draw_card(p):
            return -1
    return mana


def play_game(rng, search):
    a, b = random_deck(rng), random_deck(rng)
    g = Game(current_rules(deck=to_cards(a), deck2=to_cards(b)), [None, None], random.Random(rng.random()))
    ai = SearchAI()
    states, ops, decisions = [ser(g)], [], []

    def step(op, f):
        f()
        ops.append(op)
        states.append(ser(g))

    while g.winner is None and g.turn < g.cfg.turn_cap:
        box = {}
        step(["start"], lambda: box.update(m=start_turn(g)))
        mana = box["m"]
        ops[-1].append(mana)
        if mana < 0:
            break
        p = (g.turn - 1) % 2
        while g.winner is None:
            acts = list(ai.actions(g, p, mana))
            evals = []
            for card, t in acts:
                c = g.clone()
                ai.apply(c, p, card, t)
                evals.append(ai.evaluate(c, p))
            base = ai.evaluate(g.clone(), p)
            decisions.append({"i": len(states) - 1, "p": p, "mana": mana, "actions": [enc(c, t) for c, t in acts],
                              "evals": evals, "base": base})
            if not acts:
                break
            if search:
                k = max(range(len(acts)), key=lambda i: evals[i] + rng.random() * 0.01)
                if evals[k] <= base + 0.05:
                    break
            else:
                if rng.random() < 0.15:
                    break
                k = rng.randrange(len(acts))
            card, t = acts[k]
            cost = g.cost_of(p, card)
            step(["play", *enc(card, t)], lambda: ai.apply(g, p, card, t))
            mana -= cost
        if g.winner is not None:
            break
        step(["battle"], lambda: g.battle(p))
        if g.winner is not None:
            break
        step(["end"], lambda: g.end_turn(p))
    return {"states": states, "ops": ops, "decisions": decisions}


def chunk(args):
    seed, n, search = args
    rng = random.Random(seed)
    return [json.dumps(play_game(rng, search), ensure_ascii=False) for _ in range(n)]


if __name__ == "__main__":
    from multiprocessing import Pool
    out, n, seed = sys.argv[2], int(sys.argv[3]), int(sys.argv[4])
    search = len(sys.argv) > 5 and sys.argv[5] == "search"
    k = 32
    with Pool(14) as pool, open(out, "w", encoding="utf-8") as f:
        for part in pool.imap(chunk, [(seed * 1000 + i, n // k, search) for i in range(k)]):
            for line in part:
                f.write(line + "\n")
