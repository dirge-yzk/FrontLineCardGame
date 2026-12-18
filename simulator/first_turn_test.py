"""先攻1ターン目の戦闘フェイズをなくすと、先攻の勝率がどう変わるか。
python3 first_turn_test.py [試合数] [乱数の種]
同じ乱数の種で、同じランダムなデッキの組を両方のルールで戦わせて比べる（第7弾のカードは除く）"""
import random
import sys
from multiprocessing import Pool

import cards_v2
from sim import Game, SearchAI, current_rules

GAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 10000
SEED = int(sys.argv[2]) if len(sys.argv) > 2 else 1
WAVE7 = ("地割れの巨獣", "不可侵の巨像", "英雄王", "終焉の竜", "天変地異", "補給兵", "魔力炉")
cards_v2.NAMES[:] = [n for n in cards_v2.NAMES if not n.startswith(WAVE7)]
AI = SearchAI()


def chunk(args):
    seed, n, battle = args
    rng = random.Random(seed)
    out = [0, 0, 0, 0]  # 先攻の勝ち, 試合数, 先攻1ターン目に本体へダメージが入った試合, 先攻1ターン目に置いたユニットの数
    for _ in range(n):
        a, b = cards_v2.random_deck(rng), cards_v2.random_deck(rng)
        g = Game(current_rules(deck=cards_v2.to_cards(a), deck2=cards_v2.to_cards(b), first_turn_battle=battle), [AI, AI], rng)
        g.play_turn()
        out[2] += g.life[1] < g.cfg.life
        out[3] += g.stats["placed"]
        w = g.run()
        out[0] += w == 0
        out[1] += 1
    return out


if __name__ == "__main__":
    k = 32
    for battle in (True, False):
        with Pool(4) as pool:
            parts = pool.map(chunk, [(SEED * 1000 + i, GAMES // k, battle) for i in range(k)])
        w, n, face, placed = (sum(p[i] for p in parts) for i in range(4))
        se = (0.25 / n) ** 0.5
        print(f"先攻1ターン目の戦闘 {'あり' if battle else 'なし'}: 先攻の勝率 {w / n:.1%}（±{2 * se:.1%}）、"
              f"1ターン目に先攻が本体へダメージを与えた試合 {face / n:.1%}、1ターン目に置いたユニット 平均{placed / n:.2f}体")
