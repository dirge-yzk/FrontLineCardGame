"""シナジーを狙ったデッキと、デッキ枚数の関係。 python3 synergy.py [試合数]
各デッキを検証用デッキ（STANDARD_DECK_30）と直接対決させる。20枚版は軸のカードを3枚ずつ入れ、
30枚版は同じ20枚に通常ユニットなど10枚を足したもの（軸のカードの密度が下がる）。
共通: 現行ルール（current_rules）・貪欲AI同士。勝率は先手と後手を入れ替えて合算
"""
from run import run
from sim import (BUFF2, CAPTAIN, CAVALRY, MEDIC, STANDARD_DECK_30, SUPPLY, WALL, GreedyAI, current_rules,
                 deck_from)

g = GreedyAI()
FILLER = {"v3": 3, "v4": 3, "v5": 2, "a3": 2}  # 30枚版に足す10枚

CORES = {
    "突撃（騎兵・隊長・鼓舞）": {"v1": 3, "v2": 3, CAVALRY: 3, CAPTAIN: 3, BUFF2: 3, "bolt": 3, "a2": 2},
    "籠城（盾兵・軍医・弓兵）": {WALL: 3, MEDIC: 3, "a2": 3, "a3": 3, "a4": 3, "bolt": 3, "v1": 2},
    "補給（補給兵で早く重いカードへ）": {SUPPLY: 3, "v1": 3, "v2": 2, "v4": 3, "v5": 3, "v6": 3, "bolt": 3},
}


def h2h(deck, other):
    a = run("", current_rules(deck=deck, deck2=other), g, g, quiet=True)
    b = run("", current_rules(deck=other, deck2=deck), g, g, quiet=True)
    return (a["first"] + b["second"]) / 2


if __name__ == "__main__":
    print("| デッキ | 20枚版 対 検証用30枚 | 30枚版 対 検証用30枚 | 20枚版 対 30枚版 |")
    print("|---|---|---|---|")
    for name, core in CORES.items():
        d20 = deck_from(core)
        d30 = deck_from({**core, **{k: v + core.get(k, 0) for k, v in FILLER.items()}})
        assert len(d20) == 20 and len(d30) == 30, (len(d20), len(d30))
        print(f"| {name} | {h2h(d20, STANDARD_DECK_30):.1%} | {h2h(d30, STANDARD_DECK_30):.1%} | {h2h(d20, d30):.1%} |",
              flush=True)
