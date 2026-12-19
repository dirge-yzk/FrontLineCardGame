using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第五弾「商会・貧民街」（候補25枚）のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番。プレイヤー0のターン開始は NewGame(6) から StartTurn）。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 【疫病】
    // ====================================================================

    // 溝鼠: 相手のユニットへの戦闘ダメージは -1/-1（永続）。プレイヤーにはふつうのダメージ
    [Fact, Covers(160)]
    public void Plague_WeakensInsteadOfDamage()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160)); // 1/3
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal((2, 4, 4), (e.Atk, e.Hp, e.MaxHp));
        Assert.Null(g.At(0, Row.Front, 0)); // 反撃は -1/-1 を受ける前の 3

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160));
        g.Battle(0);
        Assert.Equal(19, g.Life[1]);

        // 攻撃力は0で止まる（その後の強化はそのまま効く）
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160));
        e = Put(g, 1, Row.Front, 0, V(3, 0, 5));
        g.Battle(0);
        Assert.Equal((0, 4), (e.Atk, e.Hp));
        g.GrowUnit(e, 2, 0);
        Assert.Equal(2, e.Atk);
    }

    // 疫医: 【先制攻撃】で先に弱らせるので、反撃は弱ったあとの攻撃力
    [Fact, Covers(165)]
    public void PlagueDoctor_WeakensBeforeCounter()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(165)); // 2/3
        var e = Put(g, 1, Row.Front, 0, V(4, 4, 4));
        g.Battle(0);
        Assert.Equal((2, 2), (e.Atk, e.Hp));
        Assert.Equal(1, u.Hp);
    }

    // 吹矢使い: 【射撃】【先制攻撃】【疫病】
    [Fact, Covers(168)]
    public void Blowgunner_ShootsPlague()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(168)); // 2/3
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal((1, 3, 3), (e.Atk, e.Hp, e.MaxHp));
    }

    // 狂人: 【疫病】。ライフで負けている間【二段攻撃】
    [Fact, Covers(170)]
    public void Madman_DoubleStrikesWhenBehind()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(170)); // 1/4
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 6));
        g.Battle(0);
        Assert.Equal(5, e.Hp);

        g = NewGame();
        g.Life[0] = 10;
        Put(g, 0, Row.Front, 0, Get(170));
        e = Put(g, 1, Row.Front, 0, V(3, 0, 6));
        g.Battle(0);
        Assert.Equal(4, e.Hp);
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
        Put(g, 0, Row.Front, 0, Get(152)); // 4/4 維持1
        Assert.Equal(3 + 1 - 1, g.StartTurn());

        g = NewGame(6);
        StackDeck(g, 0, 3);
        var head = Put(g, 0, Row.Front, 0, Get(159)); // 8/8【先制攻撃】維持2
        Assert.True(head.Has(Keyword.FirstStrike));
        Assert.Equal(3 + 1 - 2, g.StartTurn());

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

    // 金庫番: 自分のターン開始時のマナ +1
    [Fact, Covers(155)]
    public void Treasurer_AddsMana()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(155));
        Assert.Equal(3 + 1 + 1, g.StartTurn());
    }

    // 闇市: 自分のターン開始時、自分に2ダメージ、1枚多く引き、マナ +1
    [Fact, Covers(166)]
    public void BlackMarket_TradesLifeForCardAndMana()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 5);
        FieldSpell(g, 0, 166);
        Assert.Equal(3 + 1 + 1, g.StartTurn());
        Assert.Equal(18, g.Life[0]);
        Assert.Equal(2, g.Hand[0].Count);
    }

    // 金貨袋: このターンのマナ +2（手番の側が受け取る）
    [Fact, Covers(148)]
    public void GoldPouch_GainsManaThisTurn()
    {
        var g = NewGame();
        Cast(g, 0, 148, Target.None);
        Assert.Equal(2, g.TakeManaGain(0));
        Assert.Equal(0, g.TakeManaGain(0));
    }

    // 質入れ: 自分のユニットを手札に戻し、そのカードのコストだけマナ。強化はなくなる。トークンは消えてマナなし
    [Fact, Covers(149)]
    public void Pawn_ReturnsUnitForMana()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(158)); // 大商人 5コスト
        g.GrowUnit(u, 2, 2);
        Cast(g, 0, 149, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(Get(158), g.Hand[0]);
        Assert.Equal(5, g.TakeManaGain(0));

        g = NewGame();
        Put(g, 0, Row.Front, 0, CardPool.Hound);
        Cast(g, 0, 149, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Empty(g.Hand[0]);
        Assert.Equal(0, g.TakeManaGain(0));
    }

    // ====================================================================
    // コスト軽減：手付金・大市場・問屋
    // ====================================================================

    // 「コスト○以上」はカードのコストで判定。重なる。1より下がらない（0のものは0のまま）。スペルは下がらない
    [Fact, Covers(150), Covers(153), Covers(157)]
    public void Discounts_StackDownToOne()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(157)); // 問屋：ユニット -1
        Assert.Equal(4, g.CostOf(0, Get(158))); // 大商人 5
        Assert.Equal(5, g.CostOf(1, Get(158))); // 相手には効かない
        Cast(g, 0, 150, Target.None); // 手付金：5以上 -2、1枚引く
        Assert.Single(g.Hand[0]);
        Assert.Equal(2, g.CostOf(0, Get(158)));
        Assert.Equal(1, g.CostOf(0, Get(152))); // 剣客 2：5未満なので問屋の -1 だけ
        Cast(g, 0, 153, Target.None); // 大市場：6以上 -2
        Assert.Equal(7 - 2 - 2 - 1, g.CostOf(0, Get(172))); // 疫病神 7
        Assert.Equal(2, g.CostOf(0, Get(158))); // 5 は大市場の対象外
        Assert.Equal(0, g.CostOf(0, Get(148))); // スペルは下がらない
        Assert.NotNull(g.InstallationOf(0));
    }

    // ====================================================================
    // 引く
    // ====================================================================

    // 行商人: プレイした時1枚引く
    [Fact, Covers(151)]
    public void Peddler_Draws()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        PlaceUnit(g, 0, Get(151), Row.Front, 0);
        Assert.Single(g.Hand[0]);
    }

    // 商取引: 相手は1枚、自分は3枚引く
    [Fact, Covers(154)]
    public void Trade_BothDraw()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Cast(g, 0, 154, Target.None);
        Assert.Equal((3, 1), (g.Hand[0].Count, g.Hand[1].Count));
    }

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

    // 汚染水: 相手のユニットを -3/-1（永続。攻撃力は0で止まる）。1枚引く
    [Fact, Covers(161)]
    public void TaintedWater_Weakens()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var e = Put(g, 1, Row.Front, 0, V(3, 4, 5));
        var f = Put(g, 1, Row.Front, 1, V(3, 2, 5));
        Cast(g, 0, 161, Target.Slot(Row.Front, 0));
        Cast(g, 0, 161, Target.Slot(Row.Front, 1));
        Assert.Equal((1, 4, 4), (e.Atk, e.Hp, e.MaxHp));
        Assert.Equal((0, 4), (f.Atk, f.Hp));
        Assert.Equal(2, g.Hand[0].Count);
    }

    // 飢饉: 自分に4、相手に2。1枚引き、その後ライフで負けていればさらに1枚
    [Fact, Covers(162)]
    public void Famine_HurtsBothAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Cast(g, 0, 162, Target.None);
        Assert.Equal((16, 18), (g.Life[0], g.Life[1]));
        Assert.Equal(2, g.Hand[0].Count);

        g = NewGame();
        StackDeck(g, 0, 5);
        g.Life[1] = 10;
        Cast(g, 0, 162, Target.None);
        Assert.Equal((16, 8), (g.Life[0], g.Life[1]));
        Assert.Single(g.Hand[0]);
    }

    // 浮浪者: ライフで負けている間 +2/+2（同じライフでは満たさない）
    [Fact, Covers(163)]
    public void Vagrant_GrowsWhenBehind()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(163)); // 2/3
        Assert.Equal((2, 3), (u.Atk, u.Hp));
        g.Life[0] = 15;
        g.Refresh();
        Assert.Equal((4, 5), (u.Atk, u.Hp));
    }

    // 掏摸: プレイした時、ライフで負けていれば2枚引く
    [Fact, Covers(164)]
    public void Pickpocket_DrawsWhenBehind()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        PlaceUnit(g, 0, Get(164), Row.Front, 0);
        Assert.Empty(g.Hand[0]);
        g.Life[0] = 15;
        PlaceUnit(g, 0, Get(164), Row.Front, 1);
        Assert.Equal(2, g.Hand[0].Count);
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
        Assert.Equal(17, g.Life[0]);
        g.Battle(0);
        Assert.Equal(14, g.Life[1]);
    }

    // 顔役: 自分のターン終了時、ライフで負けていれば1枚引く
    [Fact, Covers(171)]
    public void Boss_DrawsAtTurnEndWhenBehind()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(171));
        g.EndTurn(0);
        Assert.Empty(g.Hand[0]);

        g = NewGame();
        StackDeck(g, 0, 3);
        g.Life[0] = 12;
        Put(g, 0, Row.Front, 0, Get(171));
        g.EndTurn(0);
        Assert.Single(g.Hand[0]);
    }

    // 疫病神: 自分のライフ1点につき -1/-1。ライフ20なら 0/0 で破壊。回復すれば縮む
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
        Assert.True(u.Has(Keyword.Trample));
        g.HealFace(0, 3);
        g.Refresh();
        Assert.Equal((5, 5), (u.Atk, u.Hp));
    }
}
