using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 拡張4「商会・貧民街」（候補25枚）のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番。プレイヤー0のターン開始は NewGame(6) から StartTurn）。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 【衰弱】
    // ====================================================================

    // 溝鼠: 相手のユニットへの戦闘ダメージは -1/-1（永続）。プレイヤーにはふつうのダメージ
    [Fact, Covers(160)]
    public void Plague_WeakensInsteadOfDamage()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160)); // 1/3
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal((1, 3, 3), (e.Atk, e.Hp, e.MaxHp));
        Assert.Null(g.At(0, Row.Front, 0)); // 相手の攻撃は -2/-2 を受ける前の 3

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);

        // 攻撃力は0で止まるが、下回った分も残る（後から強化しても、プラス→マイナスの順に足したのと同じ：1+2-2）
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160));
        e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        g.Battle(0);
        Assert.Equal((0, 3), (e.Atk, e.Hp));
        g.GrowUnit(e, 2, 0);
        Assert.Equal(1, e.Atk);
    }

    // 【衰弱】はダメージではないので、補強で得た【装甲】の軽減を受けない
    [Fact, Covers(160)]
    public void Plague_IgnoresGrantedArmor()
    {
        var g = NewGame();
        StackDeck(g, 1, 3);
        Put(g, 0, Row.Front, 0, Get(160)); // 2/3
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        Cast(g, 1, 133, Target.Slot(Row.Front, 0)); // 補強：【装甲:1】
        g.Battle(0);
        Assert.Equal((1, 3), (e.Atk, e.Hp));
    }

    // トークンは戦場を離れたら消滅する。【撤退】を持っていても手札に戻らない
    [Fact]
    public void Token_WithRetreat_Vanishes()
    {
        var g = NewGame();
        var t = Put(g, 0, Row.Front, 0, CardPool.Bodyguard);
        g.GrantKeyword(t, Keyword.Retreat);
        int hand = g.Hand[0].Count;
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal(hand, g.Hand[0].Count);
        Assert.DoesNotContain(CardPool.Bodyguard, g.Grave[0]);
    }

    // 疫医: 【先制攻撃】で先に弱らせるので、相手の攻撃は弱ったあとの攻撃力
    [Fact, Covers(165)]
    public void PlagueDoctor_WeakensBeforeCounter()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(165)); // 2/2
        var e = Put(g, 1, Row.Front, 0, V(4, 4, 4));
        g.Battle(0);
        Assert.Equal((2, 2), (e.Atk, e.Hp));
        Assert.Null(g.At(0, Row.Front, 0)); // 2/2 は弱ったあとの相手の攻撃 2 で倒れる
    }

    // 吹矢使い: プレイした時、正面のユニットを -1/-1。【衰弱】
    [Fact, Covers(168)]
    public void Blowgunner_WeakensFacingOnPlay()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        var u = PlaceUnit(g, 0, Get(168), Row.Front, 0);
        Assert.Equal((2, 4, 4), (e.Atk, e.Hp, e.MaxHp));
        Assert.True(u.Has(Keyword.Plague));
        Assert.False(u.Has(Keyword.Shooter));

        g = NewGame();
        e = Put(g, 1, Row.Front, 0, V(3, 3, 1));
        PlaceUnit(g, 0, Get(168), Row.Front, 0);
        Assert.Null(g.At(1, Row.Front, 0)); // 耐久が0になれば倒れる

        g = NewGame();
        e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        PlaceUnit(g, 0, Get(168), Row.Rear, 0);
        Assert.Equal(4, e.Hp); // 後衛に出しても働く
    }

    // 狂人: 【衰弱】【二段攻撃】
    [Fact, Covers(170)]
    public void Madman_DoubleStrikesPlague()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(170)); // 2/4
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 6));
        g.Battle(0);
        Assert.Equal(2, e.Hp);
    }

    // ====================================================================
    // マナ：維持コスト・傭兵団・金庫番・闇市・金貨袋・質入れ
    // ====================================================================

    // 剣客・傭兵頭: 【維持コスト】は自分のターン開始時のマナを減らす。0より下がらない
    [Fact, Covers(152), Covers(159)]
    public void Upkeep_ReducesTurnMana()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(152)); // 4/4 維持3
        Assert.Equal(3 + 1 - 3, g.StartTurn());

        g = NewGame(6);
        StackDeck(g, 0, 3);
        var head = Put(g, 0, Row.Front, 0, Get(159)); // 7/7 維持3
        Assert.False(head.Has(Keyword.FirstStrike));
        Assert.Equal(3 + 1 - 3, g.StartTurn());

        g = NewGame(6);
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(159));
        g.NextTurnMana[0] = -10;
        Assert.Equal(0, g.StartTurn());
    }

    // 傭兵団: 次の自分のターン開始時のマナ -2
    [Fact, Covers(156)]
    public void Mercenaries_BorrowNextTurnMana()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(156), Row.Front, 0);
        Assert.Equal(-2, g.NextTurnMana[0]);
        g.Turn = 6;
        StackDeck(g, 0, 3);
        Assert.Equal(3 + 1 - 2, g.StartTurn());
    }

    // 金庫番（4コスト 1/6）: そのターンのプレイヤーの残りのマナ1につき +1/+0。プレイ時のマナ +2 はない
    [Fact, Covers(155)]
    public void Treasurer_AtkFollowsRemainingMana()
    {
        var g = NewGame(4);
        StackDeck(g, 0, 5);
        Assert.Equal((4, 1, 6), (Get(155).Cost, Get(155).Atk, Get(155).Hp));
        var t = PlaceUnit(g, 0, Get(155), Row.Front, 0);
        Assert.Equal(0, g.TakeManaGain(0)); // プレイ時のマナ +2 はない
        Assert.Equal(0, g.NextTurnMana[0]);
        Assert.Equal(0, g.ActiveMana);
        Assert.Equal(1, t.Atk); // ターン外は残りのマナ0

        int mana = g.StartTurn(); // ターン5：基本3 + 場のユニット1
        Assert.Equal(4, mana);
        Assert.Equal(4, g.ActiveMana);
        Assert.Equal(5, t.Atk); // 1 + 残り4

        // コスト2のユニットを出すと、残りが2になる
        var c = Hold(g, 0, V(2, 1, 2));
        g.Play(0, c, Target.Slot(Row.Front, 1));
        Assert.Equal(2, g.ActiveMana);
        Assert.Equal(3, t.Atk);

        // 金貨袋をマナチャージに使う（+2）と、残りが 2+2 になる
        var pouch = Hold(g, 0, Get(148));
        g.Charge(0, pouch);
        Assert.Equal(4, g.ActiveMana);
        Assert.Equal(5, t.Atk);

        // ターン終了で0に戻る
        g.EndTurn(0);
        Assert.Equal(0, g.ActiveMana);
        Assert.Equal(1, t.Atk);
    }

    // 金庫番: 相手のターンでは、相手の残りのマナを数える
    [Fact, Covers(155)]
    public void Treasurer_CountsOpponentsRemainingManaOnTheirTurn()
    {
        var g = NewGame(5);
        StackDeck(g, 1, 5);
        var t = PlaceUnit(g, 0, Get(155), Row.Front, 0);
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        int mana = g.StartTurn(); // ターン6はプレイヤー1：基本3 + 場のユニット2
        Assert.Equal(1, g.CurrentPlayer);
        Assert.Equal(5, mana);
        Assert.Equal(5, g.ActiveMana);
        Assert.Equal(6, t.Atk); // 1 + 相手の残り5
        var c = Hold(g, 1, V(3, 1, 3));
        g.Play(1, c, Target.Slot(Row.Front, 1));
        Assert.Equal(2, g.ActiveMana);
        Assert.Equal(3, t.Atk);
        g.EndTurn(1);
        Assert.Equal(1, t.Atk);
    }

    // 闇市: 自分のターン開始時、自分に2ダメージ、1枚多く引き、マナ +1
    [Fact, Covers(166)]
    public void BlackMarket_TradesLifeForCardAndMana()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 5);
        FieldSpell(g, 0, 166);
        Assert.Equal(1, Get(166).Cost);
        Assert.Equal(3 + 1 + 1, g.StartTurn());
        Assert.Equal(18, g.Life[0]);
        Assert.Equal(2, g.Hand[0].Count);
    }

    // 蛮族: 場にいる間、相手のスペルだけコスト +1。2体なら重なる。自分のスペルと、相手のユニットは変わらない
    [Fact, Covers(4)]
    public void Barbarian_RaisesEnemySpellCostWhileOnField()
    {
        var g = NewGame();
        Assert.Equal(1, g.CostOf(1, Get(58)));
        var pos = new Pos(0, Row.Rear, 0);
        PlaceUnit(g, 0, Get(4), Row.Rear, 0);
        Assert.Equal(2, g.CostOf(1, Get(58)));
        Assert.Equal(1, g.CostOf(0, Get(58)));
        Assert.Equal(3, g.CostOf(1, Get(3)));
        Assert.Equal(3 + 1, g.CostOf(1, Get(203))); // 設置もスペル
        PlaceUnit(g, 0, Get(4), Row.Front, 0);
        Assert.Equal(3, g.CostOf(1, Get(58)));

        // プレイした時のイベントには、払ったコストが入る
        g.Events = new();
        Cast(g, 1, 58, Target.Slot(Row.Front, 0));
        Assert.Equal(3, g.Events.OfType<CardPlayed>().Single().Cost);

        g.Kill(pos);
        Assert.Equal(2, g.CostOf(1, Get(58)));
    }

    // 金貨袋: プレイできない。マナチャージに使うと +2（戦場には残らず、墓地へ行く。1ターンに1回）
    [Fact, Covers(148)]
    public void GoldPouch_IsUnplayableAndChargesForTwo()
    {
        var g = NewGame();
        var pouch = Hold(g, 0, Get(148));
        Hold(g, 0, Get(148));
        Assert.Empty(g.Targets(0, pouch));
        g.Charge(0, pouch);
        Assert.Equal(2, g.TakeManaGain(0));
        Assert.Equal(0, g.TakeManaGain(0));
        Assert.Empty(g.Spells);
        Assert.Same(pouch, g.Grave[0].Single());
        Assert.False(g.CanCharge(0));
    }

    // 金貨袋: AI は、2マナ足りないカードを出すために使う（ほかの手札の +1 では届かない）
    [Fact, Covers(148)]
    public void GoldPouch_AiChargesToReachBigUnit()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Hold(g, 0, Get(148));
        Hold(g, 0, V(9, 9, 9));
        Hold(g, 0, V(4, 6, 6));
        new Core.Ai.SearchAi().Play(g, 0, 2);
        Assert.Equal(1, g.CountUnits(0));
        Assert.Equal(148, g.Grave[0].Single().No);
    }

    // ====================================================================
    // コスト軽減：大市場
    // ====================================================================

    // ====================================================================
    // 引く
    // ====================================================================

    // 大商人: プレイした時、手札が4枚になるまで引く
    [Fact, Covers(158)]
    public void GrandMerchant_DrawsUpToFour()
    {
        var g = NewGame();
        StackDeck(g, 0, 8);
        Hold(g, 0, V(1, 1, 1));
        PlaceUnit(g, 0, Get(158), Row.Front, 0);
        Assert.Equal(4, g.Hand[0].Count);
    }

    // ====================================================================
    // 貧民街：ライフの条件と、自分へのダメージ
    // ====================================================================

    // 汚染水（1コスト）: 相手のユニット1体を -3/-0（永続。攻撃力は0で止まる）。衰弱もドローもない
    [Fact, Covers(161)]
    public void TaintedWater_Weakens()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var e = Put(g, 1, Row.Front, 0, V(4, 5, 5));
        var f = Put(g, 1, Row.Front, 1, V(3, 1, 5));
        Cast(g, 0, 161, Target.Slot(Row.Front, 0));
        Cast(g, 0, 161, Target.Slot(Row.Front, 1));
        Assert.Equal((2, 5, 5), (e.Atk, e.Hp, e.MaxHp));
        Assert.Equal((0, 5), (f.Atk, f.Hp));
        Assert.Empty(g.Hand[0]); // 引かない
        Assert.Equal(3, g.Deck[0].Count);
        Assert.False(e.Has(Keyword.Plague)); // 【衰弱】は与えない
        g.EndTurn(0);
        Assert.Equal(2, e.Atk); // 永続
    }

    // 一揆: ライフで負けていれば、その差のダメージ（相手を自分と同じライフにする）
    [Fact, Covers(167)]
    public void Uprising_EvensLife()
    {
        var g = NewGame();
        g.Life[0] = 8;
        g.Life[1] = 15;
        Cast(g, 0, 167, Target.None);
        Assert.Equal(8, g.Life[1]);
        Cast(g, 0, 167, Target.None);
        Assert.Equal(8, g.Life[1]);
    }

    // 暴徒: 【速攻】。プレイした時、自分に3ダメージ
    [Fact, Covers(169)]
    public void Mob_HurtsSelf()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(169), Row.Front, 0);
        Assert.Equal(14, g.Life[0]);
        g.Battle(0);
        Assert.Equal(14, g.Life[1]);
    }

    // 黒死: 自分のライフ1点につき -1/-1。ライフ20なら 0/0 で破壊。回復すれば縮む
    [Fact, Covers(172)]
    public void PlagueGod_ShrinksWithLife()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(172), Row.Front, 0);
        Assert.Null(g.At(0, Row.Front, 0));

        g = NewGame();
        g.Life[0] = 12;
        var u = PlaceUnit(g, 0, Get(172), Row.Front, 0);
        Assert.Equal((8, 8), (u.Atk, u.Hp));
        Assert.True(u.Has(Keyword.FirstStrike) && u.Has(Keyword.Plague) && !u.Has(Keyword.Trample));
        // AI の評価も 8/8 として数える（UnitValue はオーラの攻撃を見ないので、能力の AiValue で引く）
        var w = FrontLine.Core.Ai.AiWeights.Default;
        Assert.Equal(8 * w.Atk + 8 * w.Hp + 0.0, FrontLine.Core.Ai.SearchAi.UnitValue(g, new Pos(0, Row.Front, 0), u), 6);
        g.HealFace(0, 3);
        g.Refresh();
        Assert.Equal((5, 5), (u.Atk, u.Hp));
    }
}
