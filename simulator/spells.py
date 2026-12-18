"""スペル（2枚引く・2ダメージ）の検証。 python3 spells.py [試合数]
現行ルールのデッキの 1コスト・2コストのユニットを交互に抜いて、スペルを入れる。
"""
from run import N, run
from sim import BOLT2, CURRENT_DECK, Card, GreedyAI, RandomAI, current_rules

DRAW2 = Card(1, 0, 0, spell="draw2")  # この検証では1コスト版を使う（採用は3コスト）

DRAW2_COST2 = Card(2, 0, 0, spell="draw2")

g = GreedyAI()


def spell_deck(n_draw, n_bolt, draw_card=DRAW2):
    deck = list(CURRENT_DECK)
    for i in range(n_draw + n_bolt):
        cost = 1 if i % 2 == 0 else 2
        deck.remove(next(x for x in deck if x.cost == cost and not x.archer and not x.spell))
    return tuple(deck + [draw_card] * n_draw + [BOLT2] * n_bolt)


def h2h(deck, **kw):
    a = run("", current_rules(deck=deck, deck2=CURRENT_DECK, **kw), g, g, quiet=True)
    b = run("", current_rules(deck=CURRENT_DECK, deck2=deck, **kw), g, g, quiet=True)
    return (a["first"] + b["second"]) / 2


if __name__ == "__main__":
    print("## スペル入りデッキ vs 現行デッキ（スペルなし）の直接対決、先後入れ替えて合算")
    print("| 入れたスペル | スペル入りデッキの勝率 |")
    print("|---|---|")
    for nd, nb in [(2, 0), (3, 0), (0, 2), (0, 3), (2, 2), (3, 3)]:
        name = " ".join(x for x in (f"引2×{nd}" if nd else "", f"撃2×{nb}" if nb else "") if x)
        print(f"| {name} | {h2h(spell_deck(nd, nb)):.1%} |")
    print()
    print("## 2枚引くスペルのコストを2にした場合")
    print("| 入れたスペル | スペル入りデッキの勝率 |")
    print("|---|---|")
    for nd, nb in [(2, 0), (3, 0), (2, 2)]:
        name = " ".join(x for x in (f"引2(2コスト)×{nd}" if nd else "", f"撃2×{nb}" if nb else "") if x)
        print(f"| {name} | {h2h(spell_deck(nd, nb, DRAW2_COST2)):.1%} |")
    print()
    print("## 参考: スペルがマナに数えられない場合（場に残らない）")
    print("| 入れたスペル | スペル入りデッキの勝率 |")
    print("|---|---|")
    for nd, nb in [(2, 0), (0, 2), (2, 2)]:
        name = " ".join(x for x in (f"引2×{nd}" if nd else "", f"撃2×{nb}" if nb else "") if x)
        print(f"| {name} | {h2h(spell_deck(nd, nb), spell_mana=False):.1%} |")
    print()
    for label, deck in (("現行デッキ同士（比較用）", CURRENT_DECK), ("引2×2 撃2×2 のデッキ同士", spell_deck(2, 2))):
        o = run(label, current_rules(deck=deck), g, g)
        print(f"1試合あたり 引2 {o['draw2_per_game']:.1f}回 / 撃2 {o['bolt2_per_game']:.1f}回 "
              f"（撃2で倒せた率 {o['bolt2_kill_rate']:.0%}）\n")
    run("確認用: 貪欲AI(先手) vs ランダムAI(後手) / 引2×2 撃2×2", current_rules(deck=spell_deck(2, 2)), g, RandomAI())
