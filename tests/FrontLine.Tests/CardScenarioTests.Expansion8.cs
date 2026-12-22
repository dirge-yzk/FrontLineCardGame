using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

// 第八弾「氷と炎（仮）」：【凍結】【燃焼】と、仮確定のカード
public partial class CardScenarioTests
{
    private static Unit Freeze(Game g, Unit u)
    {
        g.Freeze(u);
        g.Refresh();
        return u;
    }

    // ---------------- 【凍結】 ----------------

    // 凍結した前衛は攻撃も反撃もせず、戦闘ダメージも受けない。正面のユニットの攻撃は、そこで止まる（本体へは通らない）
    [Fact]
    public void Frozen_FrontStopsTheAttack()
    {
        var g = NewGame();
        var e = Freeze(g, Put(g, 1, Row.Front, 0, V(3, 3, 9)));
        var mine = Put(g, 0, Row.Front, 0, V(2, 4, 9));
        g.Battle(0);
        Assert.Equal((9, 9, 20), (e.Hp, mine.Hp, g.Life[1]));
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal((9, 9, 20), (e.Hp, mine.Hp, g.Life[0]));
    }

    // 凍結した後衛の射撃は、撃たず、撃ち返さない。凍結した前衛は、射撃・貫通のダメージも受けない
    [Fact]
    public void Frozen_NoShootingAndNoShotDamage()
    {
        var g = NewGame();
        var shooter = Freeze(g, Put(g, 0, Row.Rear, 0, Get(100))); // 魔術師 5/5【射撃】
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        g.Battle(0);
        Assert.Equal(9, e.Hp);
        shooter.Frozen = false;
        Freeze(g, e);
        g.Battle(0);
        Assert.Equal(9, e.Hp);

        var h = NewGame();
        Put(h, 0, Row.Front, 0, Get(51)); // 巨人 7/8【貫通】
        Put(h, 1, Row.Front, 0, V(1, 1, 2));
        var rear = Freeze(h, Put(h, 1, Row.Rear, 0, V(1, 1, 2)));
        h.Battle(0);
        Assert.Equal(2, rear.Hp); // 余ったダメージは、凍結した後衛で止まる（本体へは通らない）
        Assert.Equal(20, h.Life[1]);
    }

    // 効果は無効：常在効果、キーワード、破壊時、ターン終了時。解けたら戻る
    [Fact]
    public void Frozen_AbilitiesAreOff()
    {
        var g = NewGame();
        StackDeck(g, 1, 3);
        var general = Put(g, 1, Row.Front, 0, Get(48)); // 将軍：自分のユニットすべてを+0/+2
        var ally = Put(g, 1, Row.Front, 1, V(1, 1, 2));
        Assert.Equal((8, 4), (general.Hp, ally.Hp));
        Freeze(g, general);
        Assert.Equal((6, 2), (general.Hp, ally.Hp));

        var spy = Freeze(g, Put(g, 1, Row.Front, 2, Get(86))); // 密使：破壊時、1枚引く
        g.Kill(new Pos(1, Row.Front, 2));
        Assert.Empty(g.Hand[1]);
        Freeze(g, Put(g, 1, Row.Front, 2, Get(14))); // 斥候【撤退】
        g.Kill(new Pos(1, Row.Front, 2));
        Assert.Empty(g.Hand[1]);

        var bear = Freeze(g, Put(g, 1, Row.Front, 2, Get(216))); // 仔熊【成長:+2/+2】
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal((2, 4), (bear.Atk, bear.Hp)); // 解けるのはターン終了時の効果の後なので、成長しない（+0/+2 は、同時に解けた将軍の分）
        Assert.False(bear.Frozen);
        Assert.Equal((8, 4), (general.Hp, ally.Hp));
        g.EndTurn(1);
        Assert.Equal((4, 6), (bear.Atk, bear.Hp));
    }

    // 戦闘以外のダメージは受ける。後衛のユニットは、解けてから前進する。凍結していてもマナには数え、場所もふさぐ
    [Fact]
    public void Frozen_TakesEffectDamageAndAdvancesAfterThaw()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var u = Freeze(g, Put(g, 0, Row.Rear, 0, Get(22))); // 旗持ち：前進時、+1/+1
        g.Hurt(u, 1);
        Assert.Equal(2, u.Hp);
        g.EndTurn(0);
        Assert.Same(u, g.At(0, Row.Front, 0));
        Assert.Equal((3, 3), (u.Atk, u.Hp));
        Freeze(g, u);
        Assert.DoesNotContain(Target.Slot(Row.Front, 0), g.LegalSlots(0));
        StackDeck(g, 1, 1);
        Assert.Equal(4, g.StartTurn());
    }

    // ---------------- カード ----------------

    // 雪女の息吹: 相手のユニット1体に【凍結】、1枚引く。相手のユニットがいなければ使えない
    [Fact, Covers(223)]
    public void SnowBreath_FreezesAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        Assert.Empty(g.Targets(0, Get(223)));
        var e = Put(g, 1, Row.Rear, 0, V(3, 3, 9));
        Cast(g, 0, 223, Target.Slot(Row.Rear, 0));
        Assert.True(e.Frozen);
        Assert.Single(g.Hand[0]);
    }

    // 雪女: 他のユニットすべて（両者。【禁呪】も、効果はスペルではないので）を凍結し、1体につき +1/+1。自分のユニットは自分のターン終了時、相手のは相手のターン終了時に解ける
    [Fact, Covers(225)]
    public void SnowWoman_FreezesEveryoneElse()
    {
        var g = NewGame();
        var ally = Put(g, 0, Row.Front, 0, V(3, 3, 4));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        var giant = Put(g, 1, Row.Rear, 0, Get(52)); // 呪禁巨像【禁呪】
        PlayUnit(g, 0, 225, Row.Front, 1);
        var self = g.At(0, Row.Front, 1)!;
        Assert.False(self.Frozen);
        Assert.Equal((5, 6), (self.Atk, self.Hp)); // 2/3 に、凍結した3体の分
        Assert.True(ally.Frozen && e.Frozen && giant.Frozen);
        g.Battle(0);
        Assert.Equal((4, 4, 20), (ally.Hp, e.Hp, g.Life[1]));
        g.EndTurn(0);
        Assert.False(ally.Frozen);
        Assert.True(e.Frozen && giant.Frozen);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal((4, 20), (ally.Hp, g.Life[0]));
        g.EndTurn(1);
        Assert.False(e.Frozen || giant.Frozen);
    }

    // 氷雪竜: 相手のプレイフェイズの終わりごとに、他の列の相手のユニットすべてを凍結する。同じ列と、自分のユニットは凍結しない。自分のターンには働かない
    [Fact, Covers(230)]
    public void FrostDragon_FreezesOtherColumnsOnOpponentsTurn()
    {
        var g = NewGame();
        var ally = Put(g, 0, Row.Front, 0, V(3, 3, 9));
        var e0 = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var e1 = Put(g, 1, Row.Front, 1, V(1, 1, 9));
        PlayUnit(g, 0, 230, Row.Front, 1);
        var dragon = g.At(0, Row.Front, 1)!;
        g.Battle(0);
        Assert.False(ally.Frozen || e0.Frozen);
        Assert.Equal((6, 4), (e0.Hp, e1.Hp));
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.True(e0.Frozen);
        Assert.False(ally.Frozen || e1.Frozen || dragon.Frozen);
        Assert.Equal((6, 6), (ally.Hp, e0.Hp)); // 列0は戦わない（減っているのは自分のターンの分）
        g.EndTurn(1);
        Assert.False(e0.Frozen); // 相手のユニットは解ける
    }

    // 炎の踊り子: 【挑発】【燃焼:6】。相手のユニットすべてに2ダメージ。燃やす前の山札が6枚以下なら、相手に5ダメージ。山札が足りなければあるだけ燃やし、負けにはならない
    [Fact, Covers(231)]
    public void FlameDancer_BurnsAndHitsAllEnemies()
    {
        var g = NewGame();
        StackDeck(g, 0, 7);
        var ally = Put(g, 0, Row.Front, 0, V(1, 1, 9));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var rear = Put(g, 1, Row.Rear, 1, V(3, 3, 9));
        PlayUnit(g, 0, 231, Row.Rear, 0);
        Assert.Equal((1, 6), (g.Deck[0].Count, g.Grave[0].Count));
        Assert.Equal((7, 7, 9, 20), (e.Hp, rear.Hp, ally.Hp, g.Life[1]));
        Assert.True(g.At(0, Row.Rear, 0)!.Has(Keyword.Taunt));
        PlayUnit(g, 0, 231, Row.Front, 1);
        Assert.Equal((5, 5, 15), (e.Hp, rear.Hp, g.Life[1]));
        Assert.Empty(g.Deck[0]);
        Assert.False(g.IsOver);
    }

    // 焔の矢: 5ダメージ、【燃焼:6】。燃やす前の山札が6枚以下なら、相手にも5ダメージ。後衛には当たらない
    [Theory, Covers(232)]
    [InlineData(7, 20)]
    [InlineData(6, 15)]
    public void FlameArrow_HitsFaceWhenDeckIsThin(int deck, int life)
    {
        var g = NewGame();
        StackDeck(g, 0, deck);
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 3, 9));
        Cast(g, 0, 232, Target.Slot(Row.Front, 0));
        Assert.Equal((4, 9, life), (e.Hp, rear.Hp, g.Life[1]));
        Assert.Equal(deck - 6, g.Deck[0].Count);
    }

    // 不死鳥: 【燃焼:6】【撤退】。燃やす前の山札が6枚以下なら【速攻】を得る。手札に戻って出し直すと、また山札の枚数で決まる
    [Theory, Covers(236)]
    [InlineData(7, false)]
    [InlineData(6, true)]
    public void Phoenix_BurnsRetreatsAndChargesWhenDeckIsThin(int deck, bool charge)
    {
        var g = NewGame();
        StackDeck(g, 0, deck);
        PlayUnit(g, 0, 236, Row.Front, 0);
        Assert.Equal(deck - 6, g.Deck[0].Count);
        Assert.Equal(charge, g.At(0, Row.Front, 0)!.Has(Keyword.Charge));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal([Get(236)], g.Hand[0]);
        StackDeck(g, 0, 20);
        PlayUnit(g, 0, 236, Row.Front, 0);
        Assert.False(g.At(0, Row.Front, 0)!.Has(Keyword.Charge));
    }

    // 破砕: 相手の【設置】と、【キーワード能力】を持つ相手のユニットすべてを破壊する。与えられた能力と【凍結】も数える。【禁呪】・能力のないユニット・自分の側には効かない
    [Fact, Covers(239)]
    public void Shatter_DestroysInstallationAndKeywordUnits()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Cast(g, 1, 101, Target.None); // 相手の修道院【設置】
        Put(g, 1, Row.Front, 0, Get(14)); // 斥候【撤退】
        Put(g, 1, Row.Front, 1, Get(30)); // 再生体【成長】
        var plain = Put(g, 1, Row.Front, 2, V(3, 3, 4));
        var berserk = Put(g, 1, Row.Front, 3, Get(42)); // 狂戦士（キーワード能力ではない能力）
        var giant = Put(g, 1, Row.Front, 4, Get(52)); // 呪禁巨像【禁呪】
        Freeze(g, Put(g, 1, Row.Front, 5, V(3, 3, 4)));
        var granted = Put(g, 1, Row.Front, 6, V(3, 3, 4));
        g.GrantKeyword(granted, Keyword.Poison);
        var mine = Put(g, 0, Row.Front, 0, Get(51)); // 巨人【貫通】
        Cast(g, 0, 239, Target.None);
        Assert.Null(g.InstallationOf(1));
        Assert.Equal([plain, berserk, giant], g.UnitsOf(1).Select(x => x.Unit));
        Assert.Same(mine, g.At(0, Row.Front, 0));
    }

    // 破砕: 軍医が与えている【成長】も数える（軍医自身は持たない）
    [Fact, Covers(239)]
    public void Shatter_CountsAuraGrowth()
    {
        var g = NewGame();
        var medic = Put(g, 1, Row.Rear, 0, Get(20));
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Cast(g, 0, 239, Target.None);
        Assert.Equal([medic], g.UnitsOf(1).Select(x => x.Unit));
    }

    // 獄炎: 【燃焼:3】。3ダメージ。【キーワード能力】を持つ（【凍結】も）なら合わせて5ダメージ
    [Fact, Covers(240)]
    public void Hellfire_HitsKeywordUnitsHarder()
    {
        var g = NewGame();
        var plain = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var giant = Put(g, 1, Row.Front, 1, Get(51)); // 巨人 7/8【貫通】
        var frozen = Freeze(g, Put(g, 1, Row.Front, 2, V(3, 3, 9)));
        StackDeck(g, 0, 10);
        for (int c = 0; c < 3; c++) Cast(g, 0, 240, Target.Slot(Row.Front, c));
        Assert.Single(g.Deck[0]);
        Assert.Equal((6, 3, 4), (plain.Hp, giant.Hp, frozen.Hp));
    }

    // 火山流: 相手のプレイするカードだけが【燃焼:1】を得る。【燃焼】が起きるたび（枚数によらず1回につき1つ、どちらの側でも）カウンターを1つ置く
    [Fact, Covers(241)]
    public void Volcano_BurnsOpponentsPlaysAndCounts()
    {
        var g = NewGame();
        StackDeck(g, 0, 20);
        StackDeck(g, 1, 20);
        Cast(g, 0, 241, Target.None);
        PlayUnit(g, 0, 4, Row.Front, 0); // 自分のカードは得ない
        Assert.Equal((20, 0), (g.Deck[0].Count, g.Counters[0]));
        PlayUnit(g, 1, 4, Row.Front, 0);
        Assert.Equal((19, 1), (g.Deck[1].Count, g.Counters[0]));
        Assert.True(g.At(1, Row.Front, 0)!.HasKeywordAbility); // 得た【燃焼】もキーワード能力
        Assert.True(g.Clone().At(1, Row.Front, 0)!.HasKeywordAbility);
        PlayUnit(g, 0, 236, Row.Front, 1); // 自分の不死鳥【燃焼:6】で1つ
        Assert.Equal((14, 2), (g.Deck[0].Count, g.Counters[0]));
        PlayUnit(g, 1, 236, Row.Front, 1); // 相手の不死鳥は、自分の【燃焼:6】と得た【燃焼:1】で2つ
        Assert.Equal((12, 4), (g.Deck[1].Count, g.Counters[0]));
        Cast(g, 1, 101, Target.None); // 相手の設置で置き換わっても、プレイした時に得た分は燃やす
        Assert.Equal((11, 0), (g.Deck[1].Count, g.Counters[0]));
        Assert.Null(g.InstallationOf(0));
    }

    // 火山流: カウンターが10個になったら、プレイ中のカードの効果の後に、この設置を破壊する（ユニットは残る）。山札が0枚なら【燃焼】は起きない
    [Fact, Covers(241)]
    public void Volcano_LeavesAtTenCounters()
    {
        var g = NewGame();
        StackDeck(g, 1, 18);
        Cast(g, 0, 241, Target.None);
        Put(g, 0, Row.Front, 0, V(3, 3, 20));
        for (int i = 0; i < 9; i++) Cast(g, 1, 58, Target.Slot(Row.Front, 0)); // 火花 x9（1枚引いてから、1枚燃やす）
        Assert.Equal(9, g.Counters[0]);
        PlayUnit(g, 1, 4, Row.Front, 0); // 山札が0枚なので増えない
        Assert.Equal(9, g.Counters[0]);
        StackDeck(g, 1, 3);
        g.Events = new();
        PlayUnit(g, 1, 4, Row.Rear, 0);
        Assert.Null(g.InstallationOf(0));
        Assert.Contains(Get(241), g.Grave[0]);
        Assert.Equal(0, g.Counters[0]);
        Assert.Equal(3, g.UnitCount());
        Assert.Contains(new CountersChanged(0, 10), g.Events);
    }
}
