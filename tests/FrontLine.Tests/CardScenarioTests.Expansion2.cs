using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第二弾「陰謀と錬金」のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番。プレイヤー1の戦闘は g.Turn = 6 にしてから g.Battle(1)）。
/// </summary>
public partial class CardScenarioTests
{
    private static void FieldSpell(Game g, int owner, int no) => g.Spells.Add(new SpellOnField(owner, g.Turn, Get(no)));

    // ====================================================================
    // 錬金術
    // ====================================================================

    // 大爆発: 本体に3。自分の場の他のスペル1枚につき+3（相手のスペルは数えない）
    [Fact, Covers(78)]
    public void Detonation_CountsOwnOtherSpells()
    {
        var g = NewGame();
        Cast(g, 0, 78, Target.None);
        Assert.Equal(17, g.Life[1]);

        g = NewGame();
        FieldSpell(g, 0, 62);
        FieldSpell(g, 0, 68);
        FieldSpell(g, 1, 59); // 相手のスペルは数えない
        Cast(g, 0, 78, Target.None);
        Assert.Equal(20 - 9, g.Life[1]);
        Assert.Equal(3, g.OwnSpellsOnField(0)); // 大爆発自身も場に残る
    }

    // 大爆発: 相手のユニットにも撃てる（相手プレイヤーか、相手のユニット1体）
    [Fact, Covers(78)]
    public void Detonation_CanHitEnemyUnit()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Rear, 0, V(5, 5, 9));
        Assert.Contains(Target.None, g.Targets(0, Get(78)));
        Assert.Contains(Target.Slot(Row.Rear, 0), g.Targets(0, Get(78)));
        FieldSpell(g, 0, 62);
        Cast(g, 0, 78, Target.Slot(Row.Rear, 0));
        Assert.Equal(9 - 6, e.Hp);
        Assert.Equal(20, g.Life[1]);
    }

    // 火だるま: 自分のユニットを破壊し、その時の耐久と同じダメージを本体に。【禁呪】は対象にできない
    [Fact, Covers(79)]
    public void Immolate_DestroysOwnUnitAndHitsFaceByHp()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, V(4, 3, 6));
        u.Hp = 4;
        Put(g, 0, Row.Front, 1, Get(52));
        var s = Hold(g, 0, Get(79));
        Assert.Single(g.Targets(0, s)); // 呪禁巨像は対象にならない
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(16, g.Life[1]);
    }

    // 腐食液: 対象の相手のユニットを -4/-4（攻撃力は0で止まる。耐久が0になれば倒れる）、1枚引く
    [Fact, Covers(80)]
    public void Corrosion_WeakensAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        Put(g, 1, Row.Rear, 0, V(5, 3, 4));
        Cast(g, 0, 80, Target.Slot(Row.Front, 0));
        Assert.Equal((0, 5, 5), (e.Atk, e.Hp, e.MaxHp));
        Assert.Single(g.Hand[0]);
        Cast(g, 0, 80, Target.Slot(Row.Rear, 0));
        Assert.Null(g.At(1, Row.Rear, 0));
    }

    // 霊薬: 相手のユニットは相手のターン終了時まで攻撃しない（反撃はする）。2回復、1枚引く。後衛も対象にできる
    [Fact, Covers(82)]
    public void Elixir_StopsAttackUntilOpponentsTurnEnd()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        Put(g, 1, Row.Rear, 1, V(1, 1, 2));
        var mine = Put(g, 0, Row.Front, 0, V(2, 2, 9));
        g.Life[0] = 10;
        var s = Hold(g, 0, Get(82));
        Assert.Equal([Target.Slot(Row.Front, 0), Target.Slot(Row.Rear, 1)], g.Targets(0, s)); // 後衛も対象になる
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Single(g.Hand[0]);
        Assert.Equal(12, g.Life[0]);
        Assert.Equal(1, g.Clone().At(1, Row.Front, 0)!.Held); // AI の読みの複製にも残る

        g.Battle(0);
        Assert.Equal(6, mine.Hp); // 攻撃できなくても反撃はする
        Assert.Equal(7, e.Hp);
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal(6, mine.Hp); // 相手の戦闘で攻撃しない
        Assert.Equal(12, g.Life[0]);
        g.EndTurn(1);
        Assert.Equal(0, e.Held); // 相手のターン終了時に切れる
    }

    // 霊薬: 攻撃を止められた前衛は、正面が【先制攻撃】でも殴られない（攻撃しないので、やり取りが起きない）
    [Fact, Covers(82)]
    public void Elixir_NoExchangeWithFirstStriker()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var fs = Put(g, 0, Row.Front, 0, Get(17)); // 先斬螂 3/1【先制攻撃】
        StackDeck(g, 0, 1);
        Cast(g, 0, 82, Target.Slot(Row.Front, 0));
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal(9, e.Hp);
        Assert.Equal(1, fs.Hp);
    }

    // 霊薬: ライフを2回復（上限なし。初期ライフの20を超えてもよい）。1枚引く。相手のユニットがいなければ対象なしで使える
    [Fact, Covers(82)]
    public void Elixir_HealsFaceWithoutCap()
    {
        var g = NewGame();
        StackDeck(g, 0, 2);
        g.Life[0] = 15;
        Assert.Equal([Target.None], g.Targets(0, Get(82)));
        Cast(g, 0, 82, Target.None);
        Assert.Equal(17, g.Life[0]);
        Cast(g, 0, 82, Target.None);
        Assert.Equal(19, g.Life[0]);
        Assert.Equal(2, g.Hand[0].Count);
    }

    // 吸魂: 3ダメージ。自分のライフを2回復する（倒したかどうかに関わらず）
    [Fact, Covers(84)]
    public void SoulDrain_DamagesAndHeals()
    {
        var g = NewGame();
        g.Life[0] = 10;
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        Cast(g, 0, 84, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(12, g.Life[0]);

        g = NewGame();
        g.Life[0] = 10;
        var e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        Cast(g, 0, 84, Target.Slot(Row.Front, 0));
        Assert.Equal(6, e.Hp);
        Assert.Equal(12, g.Life[0]);
    }

    // ====================================================================
    // 陰謀
    // ====================================================================

    // 密使: 破壊されたら1枚引く
    [Fact, Covers(86)]
    public void Envoy_DrawsOnDeath()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        Put(g, 0, Row.Front, 0, Get(86));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Single(g.Hand[0]);
    }

    // 奸臣（2/4。【速攻】なし）: 自分の他のユニットが破壊されるたび +1/+1。相手のユニットと、破壊待ちの間は反応しない
    [Fact, Covers(87)]
    public void Traitor_GrowsWhenAllyDies()
    {
        var g = NewGame();
        Assert.False(Get(87).Has(Keyword.Charge));
        var t = Put(g, 0, Row.Rear, 0, Get(87));
        Assert.Equal((2, 4), (t.Atk, t.Hp));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        g.Kill(new Pos(0, Row.Front, 1));
        Assert.Equal((3, 5, 5), (t.Atk, t.Hp, t.MaxHp));
        g.Kill(new Pos(1, Row.Front, 0)); // 相手のユニット
        Assert.Equal(3, t.Atk);

        g = NewGame();
        t = Put(g, 0, Row.Rear, 0, Get(87));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        t.Hp = 0; // 破壊待ち
        g.Kill(new Pos(0, Row.Front, 1));
        Assert.Equal(0, t.Hp); // 生き返らない
    }

    // 死士（3/1【道連れ】）: 破壊されても、同じ列の相手の前衛にダメージを与えない（前でも後ろでも）
    [Fact, Covers(88)]
    public void Deathsworn_HasNoEffectOnDeath()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(88));
        var e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal(9, e.Hp);

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(88));
        e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        g.Kill(new Pos(0, Row.Rear, 0));
        Assert.Equal(9, e.Hp);
    }

    // 死士: 【道連れ】で、戦闘の相手を耐久9でも道連れにする（3ダメージを与えれば破壊）。自分も反撃の3で倒れる
    [Fact, Covers(88)]
    public void Deathsworn_PoisonTakesBigEnemyWithIt()
    {
        var g = NewGame();
        var d = Get(88);
        Assert.Equal((3, 1, true), (d.Atk, d.Hp, d.Has(Keyword.Poison)));
        Put(g, 0, Row.Front, 0, d);
        Put(g, 1, Row.Front, 0, V(5, 3, 9));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0)); // 9-3=6 でも道連れで破壊
        Assert.Null(g.At(0, Row.Front, 0)); // 3 の反撃で倒れる
    }

    // 落武者: 4/5【撤退】。出したターンは本体を攻撃できず、破壊されたら手札に戻る
    [Fact, Covers(89)]
    public void Ronin_Retreats()
    {
        var g = NewGame();
        var u = PlaceUnit(g, 0, Get(89), Row.Front, 0);
        Assert.Equal((4, 5), (u.Atk, u.Hp));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Same(Get(89), Assert.Single(g.Hand[0]));
    }

    // 暗殺者: 【先制攻撃】で小型を一方的に倒し、大型とは【道連れ】で相打ち
    [Fact, Covers(90)]
    public void Assassin_FirstStrikeAndPoison()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 0, Get(90));
        Put(g, 1, Row.Front, 0, V(2, 4, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(3, a.Hp);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(90));
        Put(g, 1, Row.Front, 0, V(6, 5, 9));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0)); // 道連れ
    }

    // 黒幕: 自分の他のユニットが破壊されるたび、相手の本体に2
    [Fact, Covers(92)]
    public void Mastermind_PingsFaceWhenAllyDies()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(92));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, 2, V(1, 1, 2));
        CastCard(g, 1, AreaThree, Target.None); // 乱射（両者に3）。黒幕は耐久6で残る
        Assert.Equal(16, g.Life[1]); // 2体 × 2
    }

    // 焦土はすべて同時に破壊する：一緒に倒れる黒幕は、味方の破壊に反応しない
    [Fact, Covers(92)]
    public void Mastermind_DoesNotReactToSimultaneousDestruction()
    {
        var g = NewGame();
        var m = Put(g, 0, Row.Front, 0, Get(92)); // 耐久6。焦土の4ダメージでは耐えるので、前もって傷を負わせて、先に倒れる値にする
        g.Hurt(m, 2);
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, 2, V(1, 1, 2));
        Cast(g, 1, 72, Target.None);
        Assert.Equal(0, g.UnitCount());
        Assert.Equal(20, g.Life[1]);
    }

    // 簒奪者: 同じ列の他の自分のユニットが破壊されるたび +1/+2（どちらのターンでも。前衛でも後衛でも）
    [Fact, Covers(93)]
    public void Usurper_GrowsWhenSameColumnAllyDies()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Rear, 0, Get(93));
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        g.Kill(new Pos(0, Row.Front, 1)); // 隣の列では育たない
        Assert.Equal((4, 6), (u.Atk, u.Hp));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal((5, 8), (u.Atk, u.Hp));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        g.Kill(new Pos(1, Row.Front, 0)); // 相手のユニットでは育たない
        Assert.Equal(5, u.Atk);
    }

    // 大悪魔: プレイした時、他の自分のユニットすべてを破壊し、その数だけ +2/+1。【速攻】【挑発】
    [Fact, Covers(94)]
    public void Tyrant_DestroysAlliesAndGrows()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 0, Row.Rear, 1, V(6, 5, 9));
        var t = PlaceUnit(g, 0, Get(94), Row.Front, 2);
        Assert.Single(g.UnitsOf(0));
        Assert.Equal((9, 10), (t.Atk, t.Hp));
        g.Battle(0);
        Assert.Equal(20 - 9, g.Life[1]); // 速攻で出したターンに本体へ

        g = NewGame();
        t = PlaceUnit(g, 0, Get(94), Row.Front, 0); // 他にいなくても出せる
        Assert.Equal((5, 8), (t.Atk, t.Hp));
    }

    // 毒塗り: 対象の自分のユニットに【道連れ】を与える（ドローはない）。AI の読みの複製にも残る
    [Fact, Covers(95)]
    public void PoisonCoat_GrantsPoison()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        var u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Put(g, 1, Row.Front, 0, V(6, 6, 9));
        Cast(g, 0, 95, Target.Slot(Row.Front, 0));
        Assert.Equal(2, u.Atk);
        Assert.Empty(g.Hand[0]); // 引かない
        Assert.True(g.Clone().At(0, Row.Front, 0)!.Has(Keyword.Poison));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0)); // 道連れ

        g = NewGame();
        u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Cast(g, 0, 95, Target.Slot(Row.Front, 0));
        g.EndTurn(0);
        g.Turn = 6;
        g.EndTurn(1);
        Assert.True(u.Has(Keyword.Poison)); // 場にある限り続く
        Assert.True(g.Clone().At(0, Row.Front, 0)!.Has(Keyword.Poison));
        Assert.Equal(2, u.Atk);
    }

    // 緊急招集: 自分の空いている前衛に 4/5【先制攻撃】の用心棒を出す。前衛だけが候補
    [Fact, Covers(97)]
    public void Hire_SummonsBodyguard()
    {
        var g = NewGame();
        Assert.Equal(5, Get(97).Cost);
        Assert.NotEmpty(g.Targets(0, Get(97)));
        Assert.All(g.Targets(0, Get(97)), t => Assert.Equal((TargetKind.Slot, Row.Front), (t.Kind, t.Row)));
        Cast(g, 0, 97, Target.Slot(Row.Front, 0));
        var b = g.At(0, Row.Front, 0)!;
        Assert.Equal(CardPool.Bodyguard, b.Card);
        Assert.Equal((4, 5), (b.Atk, b.Hp));
        Assert.Equal(g.Turn, b.Played);
        Assert.True(b.Has(Keyword.FirstStrike));
        Assert.Empty(g.Hand[0]);
        Assert.DoesNotContain(Target.Slot(Row.Front, 0), g.Targets(0, Get(97))); // 埋まった場所は選べない
    }

    // ====================================================================
    // テーマなし
    // ====================================================================

    // 魔術師: 【射撃】前進しない（前衛が空いても後衛に残る）
    [Fact, Covers(100)]
    public void Arcanist_NeverAdvances()
    {
        var g = NewGame();
        var m = Put(g, 0, Row.Rear, 0, Get(100), played: 5);
        var e = Put(g, 1, Row.Front, 0, V(5, 1, 9));
        g.Battle(0);
        Assert.Equal(5, e.Hp); // 出したターンから撃つ
        g.Kill(new Pos(1, Row.Front, 0));
        g.EndTurn(0);
        Assert.Same(m, g.At(0, Row.Rear, 0));
    }

    // 魔術師: 自分の戦場にスペルがある間（【設置】も）だけ +2/+0。相手のスペルは数えない。何枚あっても +2。スペルが離れたら戻る
    [Fact, Covers(100)]
    public void Arcanist_StrongerWhileOwnSpellOnField()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var m = Put(g, 0, Row.Rear, 0, Get(100));
        var e = Put(g, 1, Row.Front, 0, V(5, 1, 20));
        Cast(g, 1, 101, Target.None); // 相手の修道院
        Assert.Equal(4, m.Atk);
        Cast(g, 0, 59, Target.Slot(Row.Front, 0));
        Assert.Equal(6, m.Atk);
        Cast(g, 0, 59, Target.Slot(Row.Front, 0));
        Assert.Equal(6, m.Atk);
        g.EndTurn(0);
        g.Turn++;
        g.EndTurn(1); // 使ったスペルが離れる
        Assert.Equal(4, m.Atk);
        Cast(g, 0, 112, Target.None); // 鬨の声【設置】（後衛には効かない）
        Assert.Equal(6, m.Atk);
    }

    // セット：第二弾のカードは Set 2（1つの弾は16枚。基本セットは64枚）。トークンも
    [Fact]
    public void Expansion2_CardsAreInSetTwo()
    {
        Assert.All(CardPool.Expansion2, c => Assert.Equal(2, c.Set));
        Assert.Equal(16, CardPool.Expansion2.Count);
        Assert.Equal(16, CardPool.Expansion3.Count);
        Assert.All(CardPool.Expansion3, c => Assert.Equal(3, c.Set));
        Assert.Equal(16, CardPool.Expansion4.Count);
        Assert.All(CardPool.Expansion4, c => Assert.Equal(4, c.Set));
        Assert.Equal(15, CardPool.Expansion5.Count); // 事前準備（196）を欠番にしたので、第五弾は15枚（枠は空き）
        Assert.All(CardPool.Expansion5, c => Assert.Equal(5, c.Set));
        Assert.All(CardPool.Expansion5, c => Assert.Contains(c, CardPool.All));
        Assert.Contains(CardPool.Hound, CardPool.Tokens);
        Assert.Contains(CardPool.Sheep, CardPool.Tokens);
        Assert.Equal(2, CardPool.Bodyguard.Set);
        Assert.Equal(1, Get(59).Set);
        Assert.Equal(64, CardPool.All.Count(c => c.Set == 1));
    }
}
