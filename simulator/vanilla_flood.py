"""効果のない標準スタッツ（N/N+1）のカードを何枚でも入れてよいルールの確認。
通常ユニットだけのデッキ（枚数制限なし）が、基準デッキや新カード入りデッキより強すぎないかを SearchAI 同士で測る。
python3 vanilla_flood.py [試合数]
"""
from multiprocessing import Pool

from search_recheck import N, play
from sim import CURRENT_SPELL_DECK, STANDARD_DECK_20, STANDARD_DECK_30, deck_from

DECKS = {
    "通常のみ30（1〜6コストを均等に5枚ずつ）": deck_from({f"v{c}": 5 for c in range(1, 7)}),
    "通常のみ30（軽め 1:6 2:8 3:8 4:5 5:3）": deck_from({"v1": 6, "v2": 8, "v3": 8, "v4": 5, "v5": 3}),
    "通常のみ20（軽め 1:4 2:6 3:5 4:3 5:2）": deck_from({"v1": 4, "v2": 6, "v3": 5, "v4": 3, "v5": 2}),
    "通常のみ20（速攻 1:8 2:8 3:4）": deck_from({"v1": 8, "v2": 8, "v3": 4}),
    "通常のみ30（重め 2:4 3:5 4:6 5:7 6:8）": deck_from({"v2": 4, "v3": 5, "v4": 6, "v5": 7, "v6": 8}),
    "通常のみ30（4〜6コストを10枚ずつ）": deck_from({"v4": 10, "v5": 10, "v6": 10}),
    "通常のみ30（6コストだけ 30枚）": deck_from({"v6": 30}),
    "通常のみ20（1〜6コストを均等 3〜4枚）": deck_from({"v1": 3, "v2": 3, "v3": 4, "v4": 4, "v5": 3, "v6": 3}),
    "通常のみ20（重め 2:3 3:3 4:4 5:5 6:5）": deck_from({"v2": 3, "v3": 3, "v4": 4, "v5": 5, "v6": 5}),
}
OPPONENTS = {"基準デッキ（新カードなし30）": CURRENT_SPELL_DECK, "新カード入り30": STANDARD_DECK_30, "新カード入り20": STANDARD_DECK_20}

if __name__ == "__main__":
    with Pool(4) as pool:
        print("| デッキ | " + " | ".join(OPPONENTS) + " |")
        print("|---|" + "---|" * len(OPPONENTS))
        for name, d in DECKS.items():
            row = []
            for od in OPPONENTS.values():
                a = play(d, od, n=N // 2, pool=pool)
                b = play(od, d, n=N // 2, pool=pool)
                row.append(f"{(a['w0'] / a['n'] + b['w1'] / b['n']) / 2:.1%}")
            print(f"| {name} | " + " | ".join(row) + " |", flush=True)
