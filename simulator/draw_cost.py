"""2枚引くスペルのコスト調整。 python3 draw_cost.py [試合数]"""
from run import run
from sim import BOLT2, Card, CURRENT_DECK, GreedyAI, current_rules
from spells import h2h, spell_deck

g = GreedyAI()
print("| 2枚引くのコスト | 構成 | スペル入りデッキの勝率（現行デッキとの直接対決） |")
print("|---|---|---|")
for cost in (1, 2, 3):
    d = Card(cost, 0, 0, spell="draw2")
    for nd, nb in [(2, 0), (2, 2)]:
        name = f"引2×{nd}" + (f" 撃2×{nb}" if nb else "")
        print(f"| {cost} | {name} | {h2h(spell_deck(nd, nb, d)):.1%} |")
print()
D2 = Card(2, 0, 0, spell="draw2")
o = run("同じデッキ同士: 引2(2コスト)×2 撃2×2", current_rules(deck=spell_deck(2, 2, D2)), g, g)
print(f"1試合あたり 引2 {o['draw2_per_game']:.1f}回 / 撃2 {o['bolt2_per_game']:.1f}回")
