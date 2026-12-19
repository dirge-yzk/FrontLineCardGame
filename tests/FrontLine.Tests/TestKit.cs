using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Tests;

/// <summary>
/// 試験が「この試験はこのカードの効果を確かめている」と宣言する印。
/// CardScenarioTests の網羅チェックが、効果つきのカードがすべて覆われているかを確かめるのに使う。
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class CoversAttribute(int cardNo) : Attribute
{
    /// <summary>カードの No</summary>
    public int CardNo { get; } = cardNo;
}

/// <summary>試験で盤面を作るための小さな部品</summary>
internal static class TestKit
{
    /// <summary>空の盤面。Turn=5 なのでプレイヤー0の手番（プレイヤー1の戦闘は g.Turn = 6 にしてから）</summary>
    public static Game NewGame(int turn = 5)
    {
        var g = Game.Empty(Rules.Current, [new RandomAi(), new RandomAi()], new Rng(1));
        g.Turn = turn;
        return g;
    }

    /// <summary>ユニットを置いて、常在効果を計算し直す（プレイではない）</summary>
    public static Unit Put(Game g, int p, Row row, int col, Card card, int played = 0)
    {
        var u = new Unit(card, card.Hp, p, played);
        g.Put(p, row, col, u);
        g.Refresh();
        return u;
    }

    /// <summary>プールにない通常ユニット（相手役や隣の役）</summary>
    public static Card V(int cost, int atk, int hp) => Card.Vanilla(cost, atk, hp);

    /// <summary>No でカードを引く</summary>
    public static Card Get(int no) => CardPool.Get(no);

    /// <summary>手札に加える</summary>
    public static Card Hold(Game g, int p, Card card)
    {
        g.Hand[p].Add(card);
        return card;
    }

    /// <summary>引く用のデッキを積む（どれも同じ通常ユニット）</summary>
    public static void StackDeck(Game g, int p, int n)
    {
        for (int i = 0; i < n; i++) g.Deck[p].Add(V(1, 1, 2));
    }

    /// <summary>すべてのユニットに3ダメージを与える、プールにないスペル（範囲のダメージの試験用。旧 乱射）</summary>
    public static readonly Card AreaThree = Card.SpellCard("全体に3（試験用）", 3, TargetRule.None, "すべてのユニットに3ダメージを与える。", new FrontLine.Core.Cards.Effects.DamageAllUnits(3));

    /// <summary>プールにないスペルを手札に加えて使う</summary>
    public static void CastCard(Game g, int p, Card card, Target target)
    {
        Hold(g, p, card);
        g.Cast(p, card, target);
    }

    /// <summary>手札にスペルを加えて使う（コストの支払いは試験の対象外）</summary>
    public static void Cast(Game g, int p, int spellNo, Target target)
    {
        var card = Hold(g, p, Get(spellNo));
        g.Cast(p, card, target);
    }
}
