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

    // 氷雪竜: 相手のプレイフェイズの終わりごとに、他の列のユニットすべて（両者）を凍結する。同じ列は凍結しない。自分のターンには働かない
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
        Assert.True(ally.Frozen && e0.Frozen);
        Assert.False(e1.Frozen || dragon.Frozen);
        Assert.Equal((6, 6), (ally.Hp, e0.Hp)); // 列0は戦わない（減っているのは自分のターンの分）
        g.EndTurn(1);
        Assert.False(e0.Frozen); // 相手のユニットは解ける
        Assert.True(ally.Frozen); // 自分のユニットは、次の自分のターン終了時まで凍結したまま
        g.EndTurn(0);
        Assert.False(ally.Frozen);
    }

    // 炎の踊り子: 山札の上から6枚を墓地へ。同じ列の相手の前衛に2ダメージ（後衛に出しても）。山札が足りなければあるだけ燃やし、負けにはならない
    [Fact, Covers(231)]
    public void FlameDancer_BurnsAndHitsTheColumn()
    {
        var g = NewGame();
        StackDeck(g, 0, 8);
        Put(g, 0, Row.Front, 0, V(1, 1, 9));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var other = Put(g, 1, Row.Front, 1, V(3, 3, 9));
        PlayUnit(g, 0, 231, Row.Rear, 0);
        Assert.Equal((2, 6), (g.Deck[0].Count, g.Grave[0].Count));
        Assert.Equal((7, 9), (e.Hp, other.Hp));
        PlayUnit(g, 0, 231, Row.Front, 1);
        Assert.Empty(g.Deck[0]);
        Assert.False(g.IsOver);
    }

    // 焔の矢: 6ダメージ、【燃焼:6】。燃やす前の山札が6枚以下なら、同じ列の後衛と相手にも6ダメージ
    [Theory, Covers(232)]
    [InlineData(7, 9, 20)]
    [InlineData(6, 3, 14)]
    public void FlameArrow_PiercesWhenDeckIsThin(int deck, int rearHp, int life)
    {
        var g = NewGame();
        StackDeck(g, 0, deck);
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 3, 9));
        Cast(g, 0, 232, Target.Slot(Row.Front, 0));
        Assert.Equal((3, rearHp, life), (e.Hp, rear.Hp, g.Life[1]));
        Assert.Equal(deck - 6, g.Deck[0].Count);
    }

    // 焔の矢: 後衛を対象にしたときは、前衛には当たらない（後衛に2回も当たらない）
    [Fact, Covers(232)]
    public void FlameArrow_OnRearHitsItOnce()
    {
        var g = NewGame();
        var front = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 3, 9));
        Cast(g, 0, 232, Target.Slot(Row.Rear, 0));
        Assert.Equal((9, 3, 14), (front.Hp, rear.Hp, g.Life[1]));
    }

    // 不死鳥: 【燃焼:7】。燃やす前の山札が7枚未満なら【速攻】。【撤退】で手札に戻る
    [Theory, Covers(236)]
    [InlineData(7, 20)]
    [InlineData(6, 15)]
    public void Phoenix_ChargesWhenDeckIsThin(int deck, int life)
    {
        var g = NewGame();
        StackDeck(g, 0, deck);
        PlayUnit(g, 0, 236, Row.Front, 0);
        Assert.Empty(g.Deck[0]);
        g.Battle(0);
        Assert.Equal(life, g.Life[1]);
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal([Get(236)], g.Hand[0]);
    }
}
