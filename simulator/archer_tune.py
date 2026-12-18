"""前進=手番のみでの弓兵スタッツ調整。 python3 archer_tune.py [試合数]
共通: 標準 N/N+1、弓兵の先制あり、弓兵は正面が空いていれば本体を撃てる、基本マナ3、デッキ切れダメージ 1,2,3…
弓兵は 2・3・4コスト各2枚。比較相手は弓兵の枠を同コストの通常ユニットにしたデッキ。
"""
from run import run
from sim import Card, Config, GreedyAI, build_deck

g = GreedyAI()
BASE = [Card(c, c, c + 1) for c, n in {1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}.items() for _ in range(n)]
NOA = build_deck({1: 5, 2: 7, 3: 7, 4: 7, 5: 2, 6: 2}, hp_bonus=1)
COMMON = dict(base_mana=3, archer_first=True, archer_face=True, advance="active", fatigue="escalate")


def archer_deck(da, dh):
    return tuple(BASE + [Card(c, c + da, c + dh, True) for c in (2, 3, 4) for _ in range(2)])


if __name__ == "__main__":
    print("| 弓兵スタッツ | 2/3/4コストの弓兵 | 弓兵なしデッキとの直接対決 | 同デッキ同士の先手勝率 | 射撃回数 |")
    print("|---|---|---|---|---|")
    for da, dh in [(0, 1), (0, 0), (0, -1), (-1, 1), (-1, 0), (-1, -1)]:
        deck = archer_deck(da, dh)
        a = run("", Config(deck=deck, deck2=NOA, **COMMON), g, g, quiet=True)
        b = run("", Config(deck=NOA, deck2=deck, **COMMON), g, g, quiet=True)
        o = run("", Config(deck=deck, **COMMON), g, g, quiet=True)
        name = f"N{da:+d}/N{dh:+d}".replace("+0", "")
        ex = " ".join(f"{c + da}/{c + dh}" for c in (2, 3, 4))
        print(f"| {name} | {ex} | {(a['first'] + b['second']) / 2:.1%} | {o['first']:.1%} | {o['shots_per_archer']:.2f} |")

    # 本体を撃てない弓兵（攻撃力はコストどおり）
    c = dict(COMMON, archer_face=False)
    for da, dh in [(0, 0), (0, -1)]:
        deck = archer_deck(da, dh)
        a = run("", Config(deck=deck, deck2=NOA, **c), g, g, quiet=True)
        b = run("", Config(deck=NOA, deck2=deck, **c), g, g, quiet=True)
        o = run("", Config(deck=deck, **c), g, g, quiet=True)
        name = f"N{da:+d}/N{dh:+d}".replace("+0", "")
        print(f"| {name}・本体は撃てない | {' '.join(f'{x + da}/{x + dh}' for x in (2, 3, 4))} "
              f"| {(a['first'] + b['second']) / 2:.1%} | {o['first']:.1%} | {o['shots_per_archer']:.2f} |")
