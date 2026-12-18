"""シミュレーションを回して集計する。 python3 run.py [試合数]"""
import random
import statistics
import sys

from sim import Config, Game, GreedyAI, RandomAI, build_deck

N = int(sys.argv[1]) if len(sys.argv) > 1 else 2000


def run(name, cfg, ai0, ai1, seed=1, quiet=False):
    rng = random.Random(seed)
    res = {0: 0, 1: 0, None: 0}
    turns, mana_by_turn, deck_out = [], {}, 0
    tot = {"dmg_archer": 0, "dmg_all": 0, "archer_rear": 0, "archer_front": 0, "rear_placed": 0, "placed": 0,
           "archer_shots": 0, "draw2": 0, "bolt2": 0, "bolt2_kills": 0}
    for _ in range(N):
        g = Game(cfg, [ai0, ai1], rng)
        w = g.run()
        res[w] += 1
        turns.append(g.turn)
        for i, m in enumerate(g.stats["mana"][:12]):
            mana_by_turn.setdefault(i + 1, []).append(m)
        if not g.deck[0] and not g.deck[1]:
            deck_out += 1
        for k in tot:
            tot[k] += g.stats[k]
    out = {
        "first": res[0] / N, "second": res[1] / N, "draw": res[None] / N,
        "median": statistics.median(turns), "mean": statistics.mean(turns),
        "mana12": statistics.mean(mana_by_turn[12]) if 12 in mana_by_turn else float("nan"),
        "deck_out": deck_out / N,
        "rear_share": tot["rear_placed"] / max(1, tot["placed"]),
        "archer_rear_share": tot["archer_rear"] / max(1, tot["archer_rear"] + tot["archer_front"]),
        "archer_dmg_share": tot["dmg_archer"] / max(1, tot["dmg_all"]),
        "shots_per_archer": tot["archer_shots"] / max(1, tot["archer_rear"]),
        "draw2_per_game": tot["draw2"] / N, "bolt2_per_game": tot["bolt2"] / N,
        "bolt2_kill_rate": tot["bolt2_kills"] / max(1, tot["bolt2"]),
    }
    if not quiet:
        print(f"## {name}")
        print(f"先手勝率 {out['first']:.1%} / 後手勝率 {out['second']:.1%} / 引き分け {out['draw']:.1%}")
        print(f"決着ターン(両者通算): 平均 {out['mean']:.1f} / 中央値 {out['median']}")
        print(f"両者のデッキが尽きた試合: {out['deck_out']:.1%}")
        print("ターン別 平均マナ :", " ".join(f"{statistics.mean(v):.1f}" for v in mana_by_turn.values()))
        print(f"後衛への配置率 {out['rear_share']:.1%} / 弓兵を後衛に置いた率 {out['archer_rear_share']:.1%} "
              f"/ 全ダメージに占める弓兵の割合 {out['archer_dmg_share']:.1%} "
              f"/ 後衛弓兵1体あたりの射撃回数 {out['shots_per_archer']:.2f}")
        print()
    return out


if __name__ == "__main__":
    g, r = GreedyAI(), RandomAI()
    run("貪欲AI 同士 / 前進=両者", Config(advance="both"), g, g)
    run("貪欲AI 同士 / 前進=手番のみ", Config(advance="active"), g, g)
    run("確認用: 貪欲AI(先手) vs ランダムAI(後手)", Config(), g, r)
    run("確認用: ランダムAI(先手) vs 貪欲AI(後手)", Config(), r, g)
