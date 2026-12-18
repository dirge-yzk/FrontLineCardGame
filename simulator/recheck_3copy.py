"""同じカード3枚までの制限に合わせたデッキでの再検証。 python3 recheck_3copy.py [試合数]
共通: 現行ルール（current_rules）・貪欲AI同士。弓兵は当時のスタッツ N/N-1
"""
from run import run
from sim import OLD_SPELL_DECK, GreedyAI, current_rules, deck_from

g = GreedyAI()

DECKS = {
    "旧検証デッキ（制限違反・30枚）": OLD_SPELL_DECK,
    "3枚制限・30枚": deck_from({"v1": 3, "v2": 3, "v3": 3, "v4": 3, "v5": 2, "v6": 2,
                               "ao2": 3, "ao3": 3, "ao4": 3, "bolt": 3, "draw": 2}),
    "3枚制限・20枚": deck_from({"v1": 2, "v2": 3, "v3": 3, "v4": 2, "v5": 1, "v6": 1,
                               "ao2": 1, "ao3": 2, "ao4": 1, "bolt": 2, "draw": 2}),
}


def swap(spec_deck, remove_pred, add_cards):
    """カードの効果を測る対照デッキ: remove_pred に当たるカードを add_cards に置き換える（制限は気にしない）"""
    deck = [c for c in spec_deck if not remove_pred(c)]
    return tuple(deck + list(add_cards))


def h2h(deck, control):
    a = run("", current_rules(deck=deck, deck2=control), g, g, quiet=True)
    b = run("", current_rules(deck=control, deck2=deck), g, g, quiet=True)
    return (a["first"] + b["second"]) / 2


if __name__ == "__main__":
    print("## 同じデッキ同士")
    print("| デッキ | 先手勝率 | 決着ターン（両者通算・中央値） | デッキ切れ | 引き分け | 12ターン目のマナ | 弓兵のダメージ割合 |")
    print("|---|---|---|---|---|---|---|")
    for name, deck in DECKS.items():
        o = run("", current_rules(deck=deck), g, g, quiet=True)
        print(f"| {name} | {o['first']:.1%} | {o['median']} | {o['deck_out']:.1%} | {o['draw']:.1%} | {o['mana12']:.1f} | {o['archer_dmg_share']:.1%} |")

    print()
    print("## カードの強さ（そのカードを同コスト帯の通常ユニットに置き換えたデッキとの直接対決、先後入れ替えて合算）")
    print("| デッキ | 弓兵 | 2ダメージ | 2枚引く |")
    print("|---|---|---|---|")
    from sim import Card
    for name, deck in list(DECKS.items())[1:]:
        archers = [c for c in deck if c.archer]
        bolts = [c for c in deck if c.spell == "bolt2"]
        draws = [c for c in deck if c.spell == "draw2"]
        ctl_a = swap(deck, lambda c: c.archer, [Card(c.cost, c.cost, c.cost + 1) for c in archers])
        ctl_b = swap(deck, lambda c: c.spell == "bolt2", [Card(1, 1, 2)] * len(bolts))
        ctl_d = swap(deck, lambda c: c.spell == "draw2", [Card(3, 3, 4)] * len(draws))
        print(f"| {name} | {h2h(deck, ctl_a):.1%} | {h2h(deck, ctl_b):.1%} | {h2h(deck, ctl_d):.1%} |")
