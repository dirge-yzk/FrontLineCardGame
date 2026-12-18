"""evolve.py の結果（出力したテキスト）から上位のデッキを読み取り、基準のデッキと戦わせて本当に強いかを確かめる。
python3 evolve_check.py 結果ファイル… [--n 試合数]
基準: 新案スタッツの通常ユニットだけのデッキ（均等・重め。4コスト以上は攻撃型と耐久型を交互）
"""
import re
import sys
from collections import Counter
from multiprocessing import Pool

import search_recheck
from evolve import POOL, to_cards
from new_stats_hp import MIXES, mix_deck
from stat_curve import SHAPES

args = sys.argv[1:]
n = 1000
if "--n" in args:
    i = args.index("--n")
    n = int(args[i + 1])
    args = args[:i] + args[i + 2:]


def read_decks(path, top=3):
    out = []
    for line in open(path, encoding="utf-8"):
        m = re.match(r"- (デッキ\d+)（(\d+)枚、直近 (\d+)勝(\d+)敗）: (.*)", line.strip())
        if m:
            d = Counter()
            for part in m.group(5).split(", "):
                name, k = part.rsplit("×", 1)
                d[name] = int(k)
            out.append((f"{path.split('/')[-1]} {m.group(1)}", d))
    return out[:top]


def h2h(x, y, pool):
    a = search_recheck.play(x, y, n=n // 2, pool=pool)
    b = search_recheck.play(y, x, n=n // 2, pool=pool)
    return (a["w0"] + b["w1"]) / (a["n"] + b["n"]), a["w0"] / a["n"], b["w1"] / b["n"]


if __name__ == "__main__":
    bench = {s: mix_deck(SHAPES[s], MIXES["半々（攻撃型と耐久型を交互）"]) for s in ("均等", "重め")}
    decks = [d for path in args for d in read_decks(path)]
    with Pool(4) as pool:
        print("| デッキ | 対 通常だけ均等 | 対 通常だけ重め | ミラーの先手勝率 |")
        print("|---|---|---|---|")
        for name, d in decks:
            cards = to_cards(d)
            row = [f"{h2h(cards, b, pool)[0]:.0%}" for b in bench.values()]
            m = search_recheck.play(cards, cards, n=n, pool=pool)
            print(f"| {name} | " + " | ".join(row) + f" | {m['w0'] / m['n']:.0%} |", flush=True)
        if len(decks) > 1:
            print()
            print("上位デッキ同士（行のデッキの勝率）")
            for i, (nx, dx) in enumerate(decks):
                for ny, dy in decks[i + 1:]:
                    w, _, _ = h2h(to_cards(dx), to_cards(dy), pool)
                    print(f"  {nx} 対 {ny}: {w:.0%}", flush=True)
