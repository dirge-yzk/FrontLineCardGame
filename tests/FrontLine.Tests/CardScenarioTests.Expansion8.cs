using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

// 拡張7「氷と炎（仮）」：【凍結】【燃焼】と、仮確定のカード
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
        var shooter = Freeze(g, Put(g, 0, Row.Rear, 0, Get(100))); // 魔術師 4/5【射撃】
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
        StackDeck(g, 1, 3);
        g.EndTurn(0);
        g.StartTurn();
        Assert.True(e0.Frozen);
        var late = Put(g, 1, Row.Front, 2, V(1, 1, 9));
        g.Battle(1);
        Assert.False(late.Frozen); // ターン開始時の後に出したユニットは凍らない
        Assert.True(e0.Frozen);
        Assert.False(ally.Frozen || e1.Frozen || dragon.Frozen);
        Assert.Equal((6, 6), (ally.Hp, e0.Hp)); // 列0は戦わない（減っているのは自分のターンの分）
        g.EndTurn(1);
        Assert.False(e0.Frozen); // 相手のユニットは解ける
    }

    // 炎の踊り子: 【挑発】【燃焼:6】。相手のユニットすべてに2ダメージ。燃やした後の山札が6枚以下なら、相手に4ダメージ。山札が足りなければあるだけ燃やし、負けにはならない
    [Fact, Covers(231)]
    public void FlameDancer_BurnsAndHitsAllEnemies()
    {
        var g = NewGame();
        StackDeck(g, 0, 13);
        var ally = Put(g, 0, Row.Front, 0, V(1, 1, 9));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var rear = Put(g, 1, Row.Rear, 1, V(3, 3, 9));
        PlayUnit(g, 0, 231, Row.Rear, 0);
        Assert.Equal((7, 6), (g.Deck[0].Count, g.Grave[0].Count));
        Assert.Equal((7, 7, 9, 20), (e.Hp, rear.Hp, ally.Hp, g.Life[1]));
        Assert.True(g.At(0, Row.Rear, 0)!.Has(Keyword.Taunt));
        PlayUnit(g, 0, 231, Row.Front, 1);
        Assert.Equal((5, 5, 16), (e.Hp, rear.Hp, g.Life[1]));
        PlayUnit(g, 0, 231, Row.Front, 2);
        Assert.Empty(g.Deck[0]);
        Assert.False(g.IsOver);
    }

    // 焔の矢: 4ダメージ、【燃焼:6】。燃やした後の山札が6枚以下なら、相手にも4ダメージ。後衛には当たらない
    [Theory, Covers(232)]
    [InlineData(13, 20)]
    [InlineData(12, 16)]
    public void FlameArrow_HitsFaceWhenDeckIsThin(int deck, int life)
    {
        var g = NewGame();
        StackDeck(g, 0, deck);
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 3, 9));
        Cast(g, 0, 232, Target.Slot(Row.Front, 0));
        Assert.Equal((5, 9, life), (e.Hp, rear.Hp, g.Life[1]));
        Assert.Equal(deck - 6, g.Deck[0].Count);
    }

    // 不死鳥: 【燃焼:6】【撤退】。山札が6枚以下の間【速攻】を持つ。後から減れば得て、増えれば失う
    [Theory, Covers(236)]
    [InlineData(13, false)]
    [InlineData(12, true)]
    public void Phoenix_BurnsRetreatsAndChargesWhenDeckIsThin(int deck, bool charge)
    {
        var g = NewGame();
        StackDeck(g, 0, deck);
        PlayUnit(g, 0, 236, Row.Front, 0);
        Assert.Equal(deck - 6, g.Deck[0].Count);
        Assert.Equal(charge, g.At(0, Row.Front, 0)!.Has(Keyword.Charge));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal([Get(236)], g.Hand[0]);
    }

    // 不死鳥: 【速攻】は今の山札の枚数で決まる。引いて6枚になれば得て、山札が増えれば失う
    [Fact, Covers(236)]
    public void Phoenix_ChargeFollowsTheDeck()
    {
        var g = NewGame();
        StackDeck(g, 0, 13);
        PlayUnit(g, 0, 236, Row.Front, 0);
        var u = g.At(0, Row.Front, 0)!;
        Assert.False(u.Has(Keyword.Charge)); // 7枚
        Put(g, 1, Row.Front, 1, V(1, 1, 5));
        Cast(g, 0, 58, Target.Slot(Row.Front, 1)); // 火花で1枚引く
        Assert.Equal(6, g.Deck[0].Count);
        Assert.True(u.Has(Keyword.Charge));
        StackDeck(g, 0, 1);
        g.Refresh();
        Assert.False(u.Has(Keyword.Charge));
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

    // 火山流: 両者のプレイするカードが【燃焼:1】を得る（火山流自身は得ない）。得た【燃焼】はもとの【燃焼】に加わり、キーワード能力にも数える。何回燃やしても場に残る
    [Fact, Covers(241)]
    public void Volcano_BurnsBothPlayersPlays()
    {
        var g = NewGame();
        StackDeck(g, 0, 20);
        StackDeck(g, 1, 20);
        Cast(g, 0, 241, Target.None);
        Assert.Equal(20, g.Deck[0].Count);
        PlayUnit(g, 0, 4, Row.Front, 0); // 自分のカードも得る
        Assert.Equal(19, g.Deck[0].Count);
        for (int c = 0; c < 12; c++) PlayUnit(g, 1, 4, Row.Front, c);
        Assert.Equal(8, g.Deck[1].Count);
        Assert.NotNull(g.InstallationOf(0));
        Assert.True(g.At(1, Row.Front, 0)!.HasKeywordAbility);
        Assert.True(g.Clone().At(1, Row.Front, 0)!.HasKeywordAbility);
        PlayUnit(g, 1, 236, Row.Rear, 0); // 不死鳥【燃焼:6】と合わせて7枚
        Assert.Single(g.Deck[1]);
        Cast(g, 1, 101, Target.None); // 相手の設置で置き換わっても、プレイした時に得た分は燃やす
        Assert.Empty(g.Deck[1]);
        Assert.Null(g.InstallationOf(0));
        PlayUnit(g, 1, 4, Row.Rear, 1); // 火山流が離れた後は得ない
        Assert.False(g.At(1, Row.Rear, 1)!.HasKeywordAbility);
    }

    // 薄氷: 今の耐久力が最も高いユニットを、敵味方とも、同じ値ならまとめて破壊し、破壊した自分のユニットの数だけ引く。【禁呪】は破壊されず、引く数にも入らない
    [Fact, Covers(243)]
    public void ThinIce_DestroysHighestHpOnBothSides()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Front, 0, V(3, 1, 7));
        Put(g, 1, Row.Rear, 1, V(3, 5, 7));
        var hurt = Put(g, 1, Row.Front, 0, V(3, 9, 9));
        g.Hurt(hurt, 3); // 残り6なので、最も高くない
        Cast(g, 0, 243, Target.None);
        Assert.Equal([hurt], g.AllUnits().Select(x => x.Unit));
        Assert.Single(g.Hand[0]); // 引けるのは自分のユニットの分だけ
        var giant = Put(g, 1, Row.Front, 1, Get(52)); // 呪禁巨像 4/8【禁呪】
        Cast(g, 0, 243, Target.None);
        Assert.Equal([hurt, giant], g.AllUnits().Select(x => x.Unit).OrderBy(u => u.Id));
        Assert.Single(g.Hand[0]);
    }

    // 火祭り: 【燃焼:6】。自分のユニットすべてを永続で +2/+2。【禁呪】と相手には効かない
    [Fact, Covers(244)]
    public void FireFestival_BurnsAndGrowsOwnUnits()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        var a = Put(g, 0, Row.Front, 0, V(3, 3, 4));
        var b = Put(g, 0, Row.Rear, 1, V(1, 1, 2));
        var giant = Put(g, 0, Row.Front, 1, Get(52));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Cast(g, 0, 244, Target.None);
        Assert.Equal(4, g.Deck[0].Count);
        Assert.Equal((5, 6, 3, 4), (a.Atk, a.Hp, b.Atk, b.Hp));
        Assert.Equal((4, 8, 3, 4), (giant.Atk, giant.Hp, e.Atk, e.Hp));
    }

    // 火牛の計: 【燃焼:6】。中央とその両隣の空いている前衛に 3/1【速攻】。埋まっている所には出ない。出したターンに相手を攻撃できる
    [Fact, Covers(245)]
    public void FireOxen_FillCenterThreeAndCharge()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Cast(g, 0, 245, Target.None);
        Assert.Equal(4, g.Deck[0].Count);
        Assert.Equal(3, g.CountUnits(0));
        g.Battle(0);
        Assert.Equal(20 - 9, g.Life[1]);

        g = NewGame();
        var mine = Put(g, 0, Row.Front, 0, V(3, 0, 9));
        Cast(g, 0, 245, Target.None);
        Assert.Same(mine, g.At(0, Row.Front, 0));
        Assert.Same(CardPool.FireOx, g.At(0, Row.Front, 1)!.Card);
        Assert.Same(CardPool.FireOx, g.At(0, Row.Front, -1)!.Card);
        Assert.Equal(3, g.CountUnits(0));
    }

    // 滑降風: 両者の、後衛が空いている列の前衛を後衛に動かし、動かした自分のユニットの数だけ引く。後衛が埋まっている列と【禁呪】は動かない。自分のユニットは自分のターン終了時に前進する
    [Fact, Covers(248)]
    public void Katabatic_PushesBothSidesToRear()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var mine = Put(g, 0, Row.Front, 0, Get(22)); // 旗持ち 2/3：前進時、+1/+1
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        var blocked = Put(g, 1, Row.Front, 1, V(3, 3, 4));
        Put(g, 1, Row.Rear, 1, V(1, 1, 2));
        var giant = Put(g, 1, Row.Front, -1, Get(52)); // 呪禁巨像【禁呪】
        Cast(g, 0, 248, Target.None);
        Assert.Single(g.Hand[0]);
        Assert.Same(mine, g.At(0, Row.Rear, 0));
        Assert.Same(e, g.At(1, Row.Rear, 0));
        Assert.Same(blocked, g.At(1, Row.Front, 1));
        Assert.Same(giant, g.At(1, Row.Front, -1));
        g.EndTurn(0);
        Assert.Same(mine, g.At(0, Row.Front, 0));
        Assert.Equal((3, 4), (mine.Atk, mine.Hp));
        Assert.Same(e, g.At(1, Row.Rear, 0));
    }

    // 滑走嘴: 後衛から前進した時、+2/+0 し【貫通】を得る。前衛に出したら得ない
    [Fact, Covers(249)]
    public void SlidingBeak_GainsAtkAndTrampleOnAdvance()
    {
        var g = NewGame();
        PlayUnit(g, 0, 249, Row.Rear, 0);
        PlayUnit(g, 0, 249, Row.Front, 1);
        g.EndTurn(0);
        var u = g.At(0, Row.Front, 0)!;
        Assert.Equal((5, 3, true), (u.Atk, u.Hp, u.Has(Keyword.Trample)));
        var f = g.At(0, Row.Front, 1)!;
        Assert.Equal((3, 3, false), (f.Atk, f.Hp, f.Has(Keyword.Trample)));
    }

    // 氷牢: 出したターンは凍結。相手のターンは解けて【挑発】の壁。自分のターン開始時、耐久力が5以上ならまた凍結し、4以下なら代わりに攻撃力が8になる（重ならない）
    [Fact, Covers(250)]
    public void IcePrison_RefreezesUntilHurtThenRages()
    {
        var g = NewGame();
        StackDeck(g, 0, 9);
        StackDeck(g, 1, 9);
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 9));
        PlayUnit(g, 0, 250, Row.Front, 0);
        var u = g.At(0, Row.Front, 0)!;
        Assert.True(u.Frozen);
        Assert.False(u.Has(Keyword.Taunt));
        g.Battle(0);
        Assert.Equal((5, 9), (u.Hp, e.Hp));
        g.EndTurn(0);
        Assert.False(u.Frozen);
        Assert.True(u.Has(Keyword.Taunt));

        g.StartTurn(); // 相手のターン開始時には働かない
        Assert.False(u.Frozen);
        g.EndTurn(1);
        g.StartTurn();
        Assert.True(u.Frozen); // 無傷なので、また凍結
        Assert.Equal(0, u.Atk);
        g.EndTurn(0);

        g.StartTurn();
        g.Battle(1);
        Assert.Equal(4, u.Hp);
        g.EndTurn(1);
        g.StartTurn();
        Assert.False(u.Frozen);
        Assert.Equal((8, 4), (u.Atk, u.Hp));
        g.EndTurn(0);
        g.StartTurn();
        g.EndTurn(1);
        g.StartTurn();
        Assert.Equal((8, 4), (u.Atk, u.Hp));
    }

    // 花火鼠: 攻撃後、破壊される。相手のターンの反撃では破壊されず、出したターンに正面が空いていれば攻撃しないので残る。次のターンに相手を攻撃して破壊される
    [Fact, Covers(247)]
    public void FireworkRat_DiesAfterAttacking()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        PlayUnit(g, 0, 247, Row.Front, 0);
        PlayUnit(g, 0, 247, Row.Front, 1);
        g.Battle(0);
        Assert.Equal(5, e.Hp);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.NotNull(g.At(0, Row.Front, 1));
        Assert.Equal(20, g.Life[1]);

        Put(g, 1, Row.Front, 1, V(1, 0, 9));
        g.Turn = 6;
        g.Battle(1);
        Assert.NotNull(g.At(0, Row.Front, 1)); // 反撃しただけ
        g.Kill(new Pos(1, Row.Front, 1));
        g.Turn = 7;
        g.Battle(0);
        Assert.Equal(16, g.Life[1]);
        Assert.Equal(0, g.CountUnits(0));
    }

    // 没落: プラスの修正（常在効果の分も）を同じ大きさのマイナスにする。それで破壊した場合だけ1枚引く。マイナスの修正はそのまま
    [Fact, Covers(242)]
    public void Downfall_InvertsBuffs()
    {
        var g = NewGame();
        StackDeck(g, 0, 9);
        var big = Put(g, 1, Row.Front, 0, V(4, 4, 4));
        g.GrowUnit(big, 3);
        Cast(g, 0, 242, Target.Slot(Row.Front, 0));
        Assert.Equal((1, 1, 1), (big.Atk, big.Hp, big.MaxHp));
        Assert.Empty(g.Hand[0]);

        var small = Put(g, 1, Row.Front, 1, V(2, 2, 2));
        g.GrowUnit(small, 3);
        Cast(g, 0, 242, Target.Slot(Row.Front, 1));
        Assert.Null(g.At(1, Row.Front, 1));
        Assert.Single(g.Hand[0]);

        Cast(g, 0, 242, Target.Slot(Row.Front, 0)); // -3/-3 のユニットには何もしない
        Assert.Equal((1, 1), (big.Atk, big.Hp));
        Assert.Single(g.Hand[0]);
    }

    // 修正の処理順：(1)「Xになる」 (2)プラス (3)マイナス。付いた順によらない
    [Fact, Covers(250), Covers(189)]
    public void ModifierOrder_SetThenPlusThenMinus()
    {
        var g = NewGame();
        StackDeck(g, 0, 9);
        StackDeck(g, 1, 9);
        var u = Put(g, 0, Row.Front, 0, Get(250));
        g.GrowUnit(u, 2, 0);
        g.Weaken(u, 3, 0);
        g.Hurt(u, 1);
        Assert.Equal(0, u.Atk); // 0+2-3
        for (int i = 0; i < 2; i++)
        {
            g.StartTurn();
            if (g.CurrentPlayer != 0) { g.EndTurn(1); g.StartTurn(); }
            Assert.Equal((7, 4), (u.Atk, u.Hp)); // 8+2-3。毎ターン重ならない
            g.EndTurn(0);
        }

        // 氷牢：攻撃力が8になっても、汚染水の -3 は残る（先に付いていても、後から付いても 8-3=5）
        g = NewGame();
        StackDeck(g, 0, 9);
        StackDeck(g, 1, 9);
        u = Put(g, 0, Row.Front, 0, Get(250));
        g.Hurt(u, 1);
        Cast(g, 1, 161, Target.Slot(Row.Front, 0));
        Assert.Equal(0, u.Atk);
        g.StartTurn();
        if (g.CurrentPlayer != 0) { g.EndTurn(1); g.StartTurn(); }
        Assert.Equal((5, 4), (u.Atk, u.Hp));

        // 落とし子：最も高い値になってから、鬨の声の +1 を足す
        g = NewGame();
        Cast(g, 0, 112, Target.None);
        Put(g, 1, Row.Front, 1, V(3, 6, 7));
        var s = PlaceUnit(g, 0, Get(189), Row.Front, 0);
        Assert.Equal((7, 7), (s.Atk, s.Hp));
        // 「Xになる」はプラスの修正ではないので、没落で変わるのは鬨の声の分だけ
        g.InvertBuffs(s);
        Assert.Equal((5, 7), (s.Atk, s.Hp));
        g.InvertBuffs(s); // 同じ分を2度は引かない
        Assert.Equal((5, 7), (s.Atk, s.Hp));
        // 複製しても同じ。時間の逆行で、「Xになる」もなくなる
        Assert.Equal((5, 7), (g.Clone().At(0, Row.Front, 0)!.Atk, g.Clone().At(0, Row.Front, 0)!.Hp));
        g.ResetUnit(s);
        Assert.Equal((1, 1), (s.Atk, s.Hp)); // 0/1 に鬨の声
    }

    // 没落: プラスとマイナスは相殺しない（4/5 に +3/+3 と -1/-1 → 0/1）
    [Fact, Covers(242)]
    public void Downfall_DoesNotNetPlusAndMinus()
    {
        var g = NewGame();
        var u = Put(g, 1, Row.Front, 0, V(4, 4, 5));
        g.GrowUnit(u, 3);
        g.Weaken(u, 1, 1);
        Cast(g, 0, 242, Target.Slot(Row.Front, 0));
        Assert.Equal((0, 1), (u.Atk, u.Hp)); // 4-3-1 / 5-3-1
    }

    // 没落: 将軍（+0/+2）と鬨の声（+1/+0）の分もマイナスにする
    [Fact, Covers(242)]
    public void Downfall_IncludesAuras()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var u = Put(g, 1, Row.Front, 0, V(4, 4, 6));
        Put(g, 1, Row.Rear, 1, Get(48));
        Cast(g, 1, 112, Target.None);
        Assert.Equal((5, 8), (u.Atk, u.Hp));
        Cast(g, 0, 242, Target.Slot(Row.Front, 0));
        Assert.Equal((3, 4), (u.Atk, u.Hp));
    }
}
