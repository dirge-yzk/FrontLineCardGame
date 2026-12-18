"""前進ルール（両者 / 手番のみ）とデッキ切れダメージの比較。 python3 advance_test.py [試合数]
共通: 標準 N/N+1、弓兵 N/N、弓兵の先制あり、弓兵は正面が空いていれば本体を撃てる、基本マナ3、中央寄せなし
"""
from run import run
from sim import Config, GreedyAI, build_deck

g = GreedyAI()
BASE = {1: 5, 2: 5, 3: 5, 4: 5, 5: 2, 6: 2}
DECK = build_deck(BASE, {2: 2, 3: 2, 4: 2}, hp_bonus=1, archer_style="low_hp")
NOA = build_deck({1: 5, 2: 7, 3: 7, 4: 7, 5: 2, 6: 2}, hp_bonus=1)
COMMON = dict(base_mana=3, archer_first=True, archer_face=True)

if __name__ == "__main__":
    h2h = []
    for adv, label in (("both", "前進=両者"), ("active", "前進=手番のみ")):
        for fat, flabel in ((0, "デッキ切れダメージなし"), ("escalate", "デッキ切れダメージ 1,2,3…")):
            run(f"{label} / {flabel}", Config(deck=DECK, advance=adv, fatigue=fat, **COMMON), g, g)
        a = run("", Config(deck=DECK, deck2=NOA, advance=adv, **COMMON), g, g, quiet=True)
        b = run("", Config(deck=NOA, deck2=DECK, advance=adv, **COMMON), g, g, quiet=True)
        h2h.append((label, (a["first"] + b["second"]) / 2, a["shots_per_archer"], b["shots_per_archer"]))

    print("## 弓兵入りデッキ vs 弓兵なしデッキ（先後入れ替えて合算）")
    for label, w, s1, s2 in h2h:
        print(f"{label}: 弓兵入りの勝率 {w:.1%} / 後衛弓兵1体あたりの射撃回数 {(s1 + s2) / 2:.2f}")
