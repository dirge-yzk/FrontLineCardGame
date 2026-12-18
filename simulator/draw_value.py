"""カードを引く効果の値付けを、読みのあるAI（SearchAI）同士で測る。 python3 draw_value.py [試合数]
目安「カード1枚＝2コスト相当」を確かめる。比べる相手は同じコストの通常ユニット（N/N+1）。
基準デッキ: CURRENT_SPELL_DECK（新カードなし、弓兵 N-1/N-1、2ダメージ3枚、2枚引く2枚）
"""
import sys
from multiprocessing import Pool

from new_cards import with_card
from search_recheck import h2h
from sim import CURRENT_SPELL_DECK, Card

BASE = CURRENT_SPELL_DECK


def swap_draws(card):
    """基準デッキの「2枚引く」2枚を card に置き換える"""
    deck = [c for c in BASE if c.spell != "draw2"]
    n = len(BASE) - len(deck)
    return tuple(deck + [card] * n)


if __name__ == "__main__":
    with Pool(4) as pool:
        print("| カード | 勝率（同じコストの通常ユニットとの直接対決） |")
        print("|---|---|")
        for cost in (2, 3, 4):
            mine = swap_draws(Card(cost, 0, 0, spell="draw2"))
            ctl = swap_draws(Card(cost, cost, cost + 1))
            print(f"| {cost}コスト 2枚引く | {h2h(mine, ctl, pool):.1%} |", flush=True)
        for cost in (1, 2):
            mine = swap_draws(Card(cost, 0, 0, spell="loot"))
            ctl = swap_draws(Card(cost, cost, cost + 1))
            print(f"| {cost}コスト 2枚引いて1枚捨てる | {h2h(mine, ctl, pool):.1%} |", flush=True)
        for name, card in (("伝令 3コスト 2/3", Card(3, 2, 3, ability="messenger")),
                           ("伝令 3コスト 1/2", Card(3, 1, 2, ability="messenger")),
                           ("伝令 4コスト 2/3", Card(4, 2, 3, ability="messenger")),
                           ("伝令 2コスト 0/1", Card(2, 0, 1, ability="messenger"))):
            print(f"| {name} 出すと1枚引く | {h2h(with_card(card), BASE, pool):.1%} |", flush=True)
