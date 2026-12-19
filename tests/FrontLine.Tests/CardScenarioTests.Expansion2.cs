using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第二弾「陰謀・錬金術」のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番。プレイヤー1の戦闘は g.Turn = 6 にしてから g.Battle(1)）。
/// </summary>
public partial class CardScenarioTests
{
    private static void FieldSpell(Game g, int owner, int no) => g.Spells.Add(new SpellOnField(owner, g.Turn, Get(no)));

    // ====================================================================
    // 錬金術
    // ====================================================================

    // 大爆成: 本体に4。自分の場の他のスペル1枚につき+2（相手のスペルは数えない）
    [Fact, Covers(78)]
    public void Detonation_CountsOwnOtherSpells()
    {
        var g = NewGame();
        Cast(g, 0, 78, Target.None);
        Assert.Equal(16, g.Life[1]);

        g = NewGame();
        FieldSpell(g, 0, 62);
        FieldSpell(g, 0, 68);
        FieldSpell(g, 1, 59); // 相手のスペルは数えない
        Cast(g, 0, 78, Target.None);
        Assert.Equal(20 - 8, g.Life[1]);
        Assert.Equal(3, g.OwnSpellsOnField(0)); // 大爆成自身も場に残る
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

    // 腐食液: 2ダメージ。自分の場に他のスペルがあれば5ダメージ
    [Fact, Covers(80)]
    public void Corrosion_FiveWithAnotherOwnSpell()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        Cast(g, 0, 80, Target.Slot(Row.Front, 0));
        Assert.Equal(7, e.Hp);

        g = NewGame();
        e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        FieldSpell(g, 1, 59); // 相手のスペルだけでは5にならない
        Cast(g, 0, 80, Target.Slot(Row.Front, 0));
        Assert.Equal(7, e.Hp);
        FieldSpell(g, 0, 62);
        Cast(g, 0, 80, Target.Slot(Row.Front, 0));
        Assert.Equal(2, e.Hp);
    }

    // 凍結瓶: 相手の前衛は相手のターン終了時まで攻撃しない（反撃はする）。1枚引く。後衛は対象にできない
    [Fact, Covers(81)]
    public void FreezeVial_StopsAttackUntilOpponentsTurnEnd()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        Put(g, 1, Row.Rear, 1, V(1, 1, 2));
        var mine = Put(g, 0, Row.Front, 0, V(2, 2, 9));
        var s = Hold(g, 0, Get(81));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, s)); // 後衛は対象にならない
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Single(g.Hand[0]);
        Assert.Equal(1, g.Clone().At(1, Row.Front, 0)!.Frozen); // AI の読みの複製にも残る

        g.Battle(0);
        Assert.Equal(6, mine.Hp); // 凍結されても反撃はする
        Assert.Equal(7, e.Hp);
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal(6, mine.Hp); // 相手の戦闘で攻撃しない
        Assert.Equal(20, g.Life[0]);
        g.EndTurn(1);
        Assert.Equal(0, e.Frozen); // 相手のターン終了時に切れる
    }

    // 凍結瓶: 凍結された前衛は、正面が【先制攻撃】でも殴られない（攻撃しないので、やり取りが起きない）
    [Fact, Covers(81)]
    public void FreezeVial_NoExchangeWithFirstStriker()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 9));
        var fs = Put(g, 0, Row.Front, 0, Get(17)); // 先斬螂 3/1【先制攻撃】
        Cast(g, 0, 81, Target.Slot(Row.Front, 0));
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal(9, e.Hp);
        Assert.Equal(1, fs.Hp);
    }

    // 霊薬: ライフを3回復（上限20）。1枚引く
    [Fact, Covers(82)]
    public void Elixir_HealsFaceUpToStartingLife()
    {
        var g = NewGame();
        StackDeck(g, 0, 2);
        g.Life[0] = 15;
        Cast(g, 0, 82, Target.None);
        Assert.Equal(18, g.Life[0]);
        Cast(g, 0, 82, Target.None);
        Assert.Equal(20, g.Life[0]);
        Assert.Equal(2, g.Hand[0].Count);
    }

    // 膏薬: 自分のユニットのダメージをすべて取り除く。1枚引く
    [Fact, Covers(83)]
    public void Salve_RemovesAllDamage()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        var u = Put(g, 0, Row.Front, 0, V(4, 3, 6));
        u.Hp = 2;
        Cast(g, 0, 83, Target.Slot(Row.Front, 0));
        Assert.Equal(6, u.Hp);
        Assert.Single(g.Hand[0]);
    }

    // 吸魂: 4ダメージ。実際に減らした耐久だけ回復する
    [Fact, Covers(84)]
    public void SoulDrain_HealsByDamageActuallyDealt()
    {
        var g = NewGame();
        g.Life[0] = 10;
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        Cast(g, 0, 84, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(13, g.Life[0]); // 耐久3なので3だけ

        g = NewGame();
        g.Life[0] = 10;
        var e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        FieldSpell(g, 1, 62); // 相手の結界でユニットへのダメージ -1
        Cast(g, 0, 84, Target.Slot(Row.Front, 0));
        Assert.Equal(6, e.Hp);
        Assert.Equal(13, g.Life[0]);
    }

    // 複製: 場の他のスペル（相手のも）と同じカードを手札に加える。同じ名前は対象にできない
    [Fact, Covers(85)]
    public void Duplicate_CopiesSpellOnField()
    {
        var g = NewGame();
        FieldSpell(g, 1, 59);
        FieldSpell(g, 1, 59); // 同じカードは1回だけ候補になる
        FieldSpell(g, 0, 85); // 複製は対象にできない
        FieldSpell(g, 0, 82);
        var s = Hold(g, 0, Get(85));
        var ts = g.Targets(0, s);
        Assert.Equal([Target.Spell(0), Target.Spell(3)], ts);
        Assert.True(Get(85).Spell!.Effects[0].AiValue(g, 0, Target.Spell(3)) > 0);
        g.Cast(0, s, Target.Spell(0));
        Assert.Same(Get(59), Assert.Single(g.Hand[0]));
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

    // 奸臣: 自分の他のユニットが破壊されるたび +1/+1。相手のユニットと、破壊待ちの間は反応しない
    [Fact, Covers(87)]
    public void Traitor_GrowsWhenAllyDies()
    {
        var g = NewGame();
        var t = Put(g, 0, Row.Rear, 0, Get(87));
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

    // 死士: 前衛で破壊されたら正面のユニットに3。後衛では何もしない
    [Fact, Covers(88)]
    public void Deathsworn_HitsFacingWhenDiesInFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(88));
        var e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Equal(6, e.Hp);

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(88));
        e = Put(g, 1, Row.Front, 0, V(5, 3, 9));
        g.Kill(new Pos(0, Row.Rear, 0));
        Assert.Equal(9, e.Hp);
    }

    // 落武者: 【速攻】【撤退】。出したターンに本体を攻撃でき、破壊されたら手札に戻る
    [Fact, Covers(89)]
    public void Ronin_ChargesAndRetreats()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(89), Row.Front, 0);
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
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
        Assert.Equal(2, a.Hp);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(90));
        Put(g, 1, Row.Front, 0, V(6, 5, 9));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0)); // 道連れ
    }

    // 毒狩人: 後衛から撃つ。前衛で戦闘で倒されたら相手も道連れ
    [Fact, Covers(91)]
    public void PoisonHunter_ShootsAndPoisons()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(91));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        g.Battle(0);
        Assert.Equal(3, e.Hp);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(91));
        Put(g, 1, Row.Front, 0, V(5, 4, 9));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 黒幕: 自分の他のユニットが破壊されるたび、相手の本体に1
    [Fact, Covers(92)]
    public void Mastermind_PingsFaceWhenAllyDies()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(92));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, 2, V(1, 1, 2));
        Cast(g, 1, 67, Target.None); // 乱射（両者に3）。黒幕は耐久6で残る
        Assert.Equal(18, g.Life[1]);
    }

    // 焦土は同時の破壊：黒幕も一緒に破壊されるので反応しない
    [Fact, Covers(92)]
    public void Mastermind_DoesNotReactToSimultaneousDestruction()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(92));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, 2, V(1, 1, 2));
        Cast(g, 1, 72, Target.None);
        Assert.Equal(0, g.UnitCount());
        Assert.Equal(20, g.Life[1]);
    }

    // 簒奪者: 同じ列の前衛が相手のターンに破壊されていたら、前進した時 +3/+3
    [Fact, Covers(93)]
    public void Usurper_GrowsWhenFrontFellOnEnemyTurn()
    {
        var g = NewGame(6); // 相手（プレイヤー1）のターン
        var u = Put(g, 0, Row.Rear, 0, Get(93));
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.True(g.Clone().At(0, Row.Rear, 0)!.FrontLost); // AI の読みの複製にも残る
        g.Turn = 7;
        g.EndTurn(0);
        Assert.Same(u, g.At(0, Row.Front, 0));
        Assert.Equal((7, 8), (u.Atk, u.Hp));
    }

    // 簒奪者: 出したターンの前進や、自分のターンに前衛が倒れた後の前進では育たない
    [Fact, Covers(93)]
    public void Usurper_NoGrowthOtherwise()
    {
        var g = NewGame();
        var u = PlaceUnit(g, 0, Get(93), Row.Rear, 0);
        g.EndTurn(0);
        Assert.Same(u, g.At(0, Row.Front, 0));
        Assert.Equal((4, 5), (u.Atk, u.Hp));

        g = NewGame();
        u = Put(g, 0, Row.Rear, 0, Get(93));
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        g.Kill(new Pos(0, Row.Front, 0)); // 自分のターン
        g.EndTurn(0);
        Assert.Equal(4, u.Atk);

        g = NewGame(6);
        u = Put(g, 0, Row.Rear, 0, Get(93));
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        g.Kill(new Pos(0, Row.Front, 0));
        g.Turn = 7;
        Put(g, 0, Row.Front, 0, V(1, 1, 2)); // 置き直したので前進しない。印はターンの終わりに消える
        g.EndTurn(0);
        Assert.False(u.FrontLost);
    }

    // 暴君: プレイする時、他の自分のユニット1体（自動なら価値の一番低いもの）を破壊する。いなければ何もしない。【速攻】
    [Fact, Covers(94)]
    public void Tyrant_SacrificesWeakestAllyAndCharges()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        var big = Put(g, 0, Row.Front, 1, V(6, 5, 9));
        PlaceUnit(g, 0, Get(94), Row.Front, 2);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Same(big, g.At(0, Row.Front, 1));
        g.Battle(0);
        Assert.Equal(20 - 9 - 5, g.Life[1]); // 速攻で出したターンに本体へ

        g = NewGame();
        var small = Put(g, 0, Row.Front, 0, V(1, 1, 2));
        big = Put(g, 0, Row.Front, 1, V(6, 5, 9));
        g.PendingSacrifices = new Queue<int>([big.Id]); // 人が選ぶ
        PlaceUnit(g, 0, Get(94), Row.Front, 2);
        Assert.Null(g.At(0, Row.Front, 1));
        Assert.Same(small, g.At(0, Row.Front, 0));

        g = NewGame();
        PlaceUnit(g, 0, Get(94), Row.Front, 0); // 他にいなくても出せる
        Assert.NotNull(g.At(0, Row.Front, 0));
    }

    // 毒塗り: 相手のターン終了時まで +2/+0 と【道連れ】。AI の読みの複製にも残る
    [Fact, Covers(95)]
    public void PoisonCoat_TemporaryPoison()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Put(g, 1, Row.Front, 0, V(6, 6, 9));
        Cast(g, 0, 95, Target.Slot(Row.Front, 0));
        Assert.Equal(4, u.Atk);
        Assert.True(g.Clone().At(0, Row.Front, 0)!.Has(Keyword.Poison));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0)); // 道連れ

        g = NewGame();
        u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Cast(g, 0, 95, Target.Slot(Row.Front, 0));
        g.EndTurn(0);
        Assert.True(u.Has(Keyword.Poison)); // 相手のターンの間は続く
        g.Turn = 6;
        g.EndTurn(1);
        Assert.False(u.Has(Keyword.Poison));
        Assert.Equal(2, u.Atk);
    }

    // 招集: 自分の空いている前衛に 3/3 の手下（出したターン扱い）。前衛だけが候補
    [Fact, Covers(96)]
    public void Muster_SummonsMinionOnEmptyFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        var s = Hold(g, 0, Get(96));
        var ts = g.Targets(0, s);
        Assert.All(ts, t => Assert.Equal(Row.Front, t.Row));
        Assert.DoesNotContain(Target.Slot(Row.Front, 0), ts);
        g.Cast(0, s, Target.Slot(Row.Front, 1));
        var m = g.At(0, Row.Front, 1)!;
        Assert.Equal(CardPool.Minion, m.Card);
        Assert.Equal(g.Turn, m.Played);
    }

    // 雇い入れ: 自分の空いている前衛に 5/5【先制攻撃】の用心棒
    [Fact, Covers(97)]
    public void Hire_SummonsBodyguard()
    {
        var g = NewGame();
        Cast(g, 0, 97, Target.Slot(Row.Front, 0));
        var b = g.At(0, Row.Front, 0)!;
        Assert.Equal(CardPool.Bodyguard, b.Card);
        Assert.True(b.Has(Keyword.FirstStrike));
    }

    // ====================================================================
    // テーマなし
    // ====================================================================

    // 鷹匠: 後衛にいる間、自分の戦闘の初めに本体へ1（結界で減る）。前衛では何もしない
    [Fact, Covers(98)]
    public void Falconer_PingsFaceFromRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(98));
        Put(g, 0, Row.Front, 0, V(9, 1, 30));
        Put(g, 1, Row.Front, 0, V(9, 1, 30));
        g.Battle(0);
        Assert.Equal(19, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(98));
        FieldSpell(g, 1, 62);
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(98), played: 5);
        g.Battle(0);
        Assert.Equal(20, g.Life[1]); // 前衛（出したターンなので本体も攻撃しない）
    }

    // 大盾兵: 前衛にいる間、同じ列の自分の後衛 +0/+2
    [Fact, Covers(99)]
    public void ShieldBearer_BuffsRearBehind()
    {
        var g = NewGame();
        var r = Put(g, 0, Row.Rear, 0, V(1, 1, 2));
        var side = Put(g, 0, Row.Rear, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, 0, Get(99));
        Assert.Equal((4, 4), (r.Hp, r.MaxHp));
        Assert.Equal(2, side.MaxHp);
    }

    // 魔術師: 出したターンは撃たない。次の自分のターンから撃つ。前進しない
    [Fact, Covers(100)]
    public void Arcanist_HoldsFireOnPlayTurnAndNeverAdvances()
    {
        var g = NewGame();
        var m = Put(g, 0, Row.Rear, 0, Get(100), played: 5);
        var e = Put(g, 1, Row.Front, 0, V(5, 1, 9));
        g.Battle(0);
        Assert.Equal(9, e.Hp);
        g.Kill(new Pos(1, Row.Front, 0));
        g.EndTurn(0);
        Assert.Same(m, g.At(0, Row.Rear, 0)); // 前衛が空いても前進しない

        g = NewGame(7);
        Put(g, 0, Row.Rear, 0, Get(100), played: 5);
        e = Put(g, 1, Row.Front, 0, V(5, 1, 9));
        g.Battle(0);
        Assert.Equal(5, e.Hp);
    }

    // セット：第二弾のカードは Set 2。トークンも
    [Fact]
    public void Expansion2_CardsAreInSetTwo()
    {
        Assert.All(CardPool.Expansion2, c => Assert.Equal(2, c.Set));
        Assert.Equal(23, CardPool.Expansion2.Count);
        Assert.Equal(2, CardPool.Minion.Set);
        Assert.Equal(1, Get(59).Set);
        Assert.Equal(67, CardPool.All.Count(c => c.Set == 1));
    }
}
