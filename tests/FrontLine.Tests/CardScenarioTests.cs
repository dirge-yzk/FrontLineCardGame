using System.Reflection;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// カードごとの効果の試験。小さな盤面を作り、効果が想定どおりに動くかを確かめる。
/// 効果つきのカードを足したら、ここに試験を足して [Covers("カード名")] を付ける（足りないと網羅チェックが失敗する）。
/// 前半は旧 Python 版の試験の移植（数値は今のカードプールに合わせてある）。
/// 盤面の約束：Turn=5 はプレイヤー0の手番。プレイヤー1の戦闘は g.Turn = 6 にしてから g.Battle(1)。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 網羅チェック
    // ====================================================================

    /// <summary>効果つきのカード（通常ユニット以外のすべて。スペルも含む）が、どれかの試験で覆われている</summary>
    [Fact]
    public void AllEffectCardsAreCoveredByTests()
    {
        var covered = CoveredNames();
        var missing = CardPool.All.Where(c => !c.IsVanilla && !covered.Contains(c.Name)).Select(c => c.Name).ToList();
        Assert.True(missing.Count == 0,
            "試験で覆われていない効果つきカード: " + string.Join("、", missing));
    }

    /// <summary>[Covers] の名前が CardPool に無いカードを指していない（カード名を直したときの置き忘れを防ぐ）</summary>
    [Fact]
    public void CoversAttributesPointToExistingCards()
    {
        var names = new HashSet<string>(CardPool.All.Select(c => c.Name));
        var unknown = CoveredNames().Where(n => !names.Contains(n)).OrderBy(n => n).ToList();
        Assert.True(unknown.Count == 0,
            "CardPool.All に無いカード名を指す [Covers]: " + string.Join("、", unknown));
    }

    private static HashSet<string> CoveredNames()
    {
        var set = new HashSet<string>();
        foreach (var t in typeof(CardScenarioTests).Assembly.GetTypes())
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                foreach (var a in m.GetCustomAttributes<CoversAttribute>())
                    set.Add(a.CardName);
        return set;
    }

    // ====================================================================
    // test_wave5.py の移植
    // ====================================================================

    // 後詰兵: 前進で +1/+1
    [Fact, Covers("後詰兵2 2/3")]
    public void Reinforce_AdvanceGrowsPlusOne()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Rear, 0, Get("後詰兵2 2/3"));
        g.EndTurn(1); // 相手のターン終了では前進しない
        Assert.Same(u, g.At(0, Row.Rear, 0));
        Assert.Equal(2, u.Atk);
        g.EndTurn(0);
        Assert.Same(u, g.At(0, Row.Front, 0));
        Assert.Equal(3, u.Atk);
        Assert.Equal(4, u.Hp);
    }

    // 密集歩兵: 隣の列の前衛1体につき +1/+2。隣が倒れて耐久が下がり、ダメージを受けていると倒れる
    [Fact, Covers("密集歩兵2 2/3")]
    public void Phalanx_BoostPerAdjacentFrontUnit()
    {
        var g = NewGame();
        var card = Get("密集歩兵2 2/3");
        var m = Put(g, 0, Row.Front, 0, card);
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, -1, V(1, 1, 2));
        Assert.Equal(4, m.Atk);
        Assert.Equal(7, m.Hp);

        m.Hp -= 5; // 残り2
        g.Kill(new Pos(0, Row.Front, -1));
        g.Refresh(); // 耐久の上乗せが2減って 0 になり倒れる
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(card, g.Grave[0]);
    }

    // 巨人殺し: 正面の相手の前衛の元の攻撃力が4以上なら +3/+0
    // 密集歩兵: 後衛にいる間は、隣の列に自分の前衛がいても上がらない
    [Fact, Covers("密集歩兵2 2/3")]
    public void Phalanx_NoBoostInRear()
    {
        var g = NewGame();
        var m = Put(g, 0, Row.Rear, 0, Get("密集歩兵2 2/3"));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Front, -1, V(1, 1, 2));
        Assert.Equal(2, m.Atk);
        Assert.Equal(3, m.Hp);
    }

    // 巨人殺し: 正面の前衛の今の攻撃力を見る（修正で4以上になれば上がり、4未満に下がれば上がらない）
    [Fact, Covers("巨人殺し2 2/4")]
    public void GiantSlayer_UsesCurrentAtk()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get("巨人殺し2 2/4"));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 6));
        Assert.Equal(2, k.Atk);
        e.Grow += 1; // 4/6 になる
        g.Refresh();
        Assert.Equal(5, k.Atk);

        g = NewGame();
        k = Put(g, 0, Row.Front, 0, Get("巨人殺し2 2/4"));
        e = Put(g, 1, Row.Front, 0, V(4, 4, 4));
        Assert.Equal(5, k.Atk);
        e.Grow -= 1; // 3/4 になる
        g.Refresh();
        Assert.Equal(2, k.Atk);
    }

    [Fact, Covers("巨人殺し2 2/4")]
    public void GiantSlayer_BonusAgainstBigFront()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get("巨人殺し2 2/4"));
        Put(g, 1, Row.Front, 0, V(4, 4, 4));
        Assert.Equal(5, k.Atk);

        g = NewGame();
        k = Put(g, 0, Row.Front, 0, Get("巨人殺し2 2/4"));
        Put(g, 1, Row.Front, 0, V(3, 3, 6));
        Assert.Equal(2, k.Atk);
    }

    // 不滅の卵: 破壊されたら、その場所に 3/3 の怪物トークンを出す
    [Fact, Covers("不滅の卵2 0/3")]
    public void Egg_LeavesBeastToken()
    {
        var g = NewGame(6);
        var egg = Get("不滅の卵2 0/3");
        Put(g, 0, Row.Front, 0, egg);
        var attacker = Put(g, 1, Row.Front, 0, V(3, 3, 4), played: 1);
        g.Battle(1);
        var b = g.At(0, Row.Front, 0);
        Assert.NotNull(b);
        Assert.Same(CardPool.EggBeast, b!.Card);
        Assert.Equal(3, b.Atk);
        Assert.Equal(3, b.Hp);
        Assert.Equal(4, attacker.Hp); // 攻撃力0なので反撃はない
        Assert.Contains(egg, g.Grave[0]);
    }

    // 投槍兵: 置いた時、隣の列の相手の前衛すべてに2ダメージ。正面には当たらない。置き場所だけを選ぶ
    [Fact, Covers("投槍兵4 2/3")]
    public void Javelin_DamagesAdjacentEnemyFronts()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 1, V(3, 3, 4));
        Put(g, 1, Row.Front, -1, V(2, 2, 2));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Put(g, 0, Row.Front, -2, V(1, 1, 2));
        var c = Hold(g, 0, Get("投槍兵4 2/3"));

        var targets = g.Targets(0, c);
        Assert.NotEmpty(targets);
        Assert.All(targets, t => Assert.Equal(TargetKind.Slot, t.Kind));

        g.Place(0, c, Target.Slot(Row.Rear, 0));
        Assert.Equal(2, g.At(1, Row.Front, 1)!.Hp);
        Assert.Null(g.At(1, Row.Front, -1)); // 2/2 は倒れる
        Assert.Equal(2, g.At(1, Row.Front, 0)!.Hp); // 正面は無傷（元から 2）
    }

    // 一匹狼: 隣の列に自分の前衛がいない間 +3/+0
    [Fact, Covers("一匹狼5 3/6")]
    public void LoneWolf_BonusWhenNoAdjacentFront()
    {
        var g = NewGame();
        var w = Put(g, 0, Row.Front, 0, Get("一匹狼5 3/6"));
        Assert.Equal(6, w.Atk);
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal(3, w.Atk);
    }

    // 破城槌: 前衛にいて、正面に相手の前衛がいる間 +3/+0
    [Fact, Covers("破城槌5 2/7")]
    public void Ram_BonusWhenFacingEnemyFront()
    {
        var g = NewGame();
        var r = Put(g, 0, Row.Front, 0, Get("破城槌5 2/7"));
        Assert.Equal(2, r.Atk);
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(5, r.Atk);
    }

    // 狂戦士: 受けているダメージ1につき +1/+0
    [Fact, Covers("狂戦士5 3/7")]
    public void Berserk_AtkGrowsWithDamage()
    {
        var g = NewGame();
        var z = Put(g, 0, Row.Front, 0, Get("狂戦士5 3/7"));
        z.Hp -= 3;
        Assert.Equal(6, z.Atk);
    }

    // 戦場指揮官: 後衛にいる間、同じ列の自分の前衛は +3/+0
    [Fact, Covers("戦場指揮官5 3/5")]
    public void Commander_BuffsFrontInSameColumn()
    {
        var g = NewGame();
        var f = Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 0, Row.Rear, 0, Get("戦場指揮官5 3/5"));
        Assert.Equal(4, f.Atk);
        // 別の列の前衛には効かない
        var other = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal(1, other.Atk);
    }

    // 反逆: 相手のユニット1体に、その元の攻撃力と同じダメージ
    [Fact, Covers("反逆3")]
    public void Treason_DamageEqualsAtk()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(6, 6, 4));
        var h = Put(g, 1, Row.Rear, 1, V(6, 3, 10));
        var t = Get("反逆3");
        g.Hand[0].Add(t);
        g.Hand[0].Add(t);
        g.Cast(0, t, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0)); // 6/4 は6ダメージで破壊
        g.Cast(0, t, Target.Slot(Row.Rear, 1));
        Assert.Equal(7, h.Hp); // 3/10 は3ダメージ
    }

    // 反逆: 修正を含めた今の攻撃力と同じダメージ
    [Fact, Covers("反逆3")]
    public void Treason_UsesCurrentAtk()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 10));
        e.Grow += 2; // 5/12
        e.Hp = 10;
        Cast(g, 0, "反逆3", Target.Slot(Row.Front, 0));
        Assert.Equal(5, e.Hp);
    }

    // 処刑獣: 戦闘で相手のユニットを破壊するたび、ずっと +2/+2
    [Fact, Covers("処刑獣5 4/4")]
    public void Executioner_GrowsOnCombatKill()
    {
        var g = NewGame();
        var x = Put(g, 0, Row.Front, 0, Get("処刑獣5 4/4"));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(0);
        Assert.Equal(6, x.Atk);
        Assert.Equal(4, x.Hp); // 4 - 2（反撃）+ 2（成長）
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 処刑獣: 自分も倒れたら育たない／スペルで倒しても育たない
    [Fact, Covers("処刑獣5 4/4")]
    public void Executioner_NoGrowthWhenItDiesOrSpellKills()
    {
        var g = NewGame();
        var x = Put(g, 0, Row.Front, 0, Get("処刑獣5 4/4"));
        Put(g, 1, Row.Front, 0, V(6, 4, 4));
        g.Battle(0); // 相打ち
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(0, x.Grow);

        g = NewGame();
        x = Put(g, 0, Row.Front, 0, Get("処刑獣5 4/4"));
        Put(g, 1, Row.Front, 5, V(1, 1, 1));
        Cast(g, 0, "雷撃1", Target.Slot(Row.Front, 5));
        Assert.Equal(0, x.Grow);
    }

    // 災厄の獣: 破壊された時、すべてのユニットに2ダメージ
    [Fact, Covers("災厄の獣5 5/5")]
    public void Calamity_DamagesAllUnitsOnDeath()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get("災厄の獣5 5/5"));
        Put(g, 0, Row.Front, 1, V(2, 2, 2));
        Put(g, 1, Row.Front, 0, V(8, 7, 7), played: 1);
        Put(g, 1, Row.Rear, 3, V(4, 3, 6));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 1)); // 自分の側も巻き込まれる
        Assert.Null(g.At(1, Row.Front, 0)); // 反撃で 7-5=2 だったので倒れる
        Assert.Equal(4, g.At(1, Row.Rear, 3)!.Hp);
    }

    // 孤高の騎士: 他の自分のユニットがいない間 +2/+2（相手のユニットは数えない。コストは変わらない）
    [Fact, Covers("孤高の騎士4 3/4")]
    public void LoneKnight_BuffWhenAlone()
    {
        var g = NewGame();
        Assert.Equal(4, g.CostOf(0, Get("孤高の騎士4 3/4")));
        var k = Put(g, 0, Row.Front, 0, Get("孤高の騎士4 3/4"));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal((5, 6), (k.Atk, k.Hp));
        var o = Put(g, 0, Row.Rear, 3, V(1, 1, 2));
        Assert.Equal((3, 4), (k.Atk, k.Hp));
        g.Kill(new Pos(0, Row.Rear, 3));
        g.Refresh();
        Assert.Equal((5, 6), (k.Atk, k.Hp));
    }

    // 孤高の騎士: ダメージを受けた状態で味方が来ると、上乗せの耐久を失って倒れることがある
    [Fact, Covers("孤高の騎士4 3/4")]
    public void LoneKnight_DiesWhenBuffLost()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get("孤高の騎士4 3/4"));
        k.Hp -= 4; // 残り2
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        g.Refresh();
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 抹消で災厄の獣を倒すと、隣も倒れる
    [Fact, Covers("抹消5")]
    public void Erase_KillingCalamityTriggersItsDeath()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get("災厄の獣5 5/5"));
        Put(g, 1, Row.Front, 1, V(2, 2, 2));
        Cast(g, 0, "抹消5", Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 1));
    }

    // 抹消: 対象は相手のユニットだけ。破壊されたら相手の墓地へ
    [Fact, Covers("抹消5")]
    public void Erase_TargetsOnlyEnemyUnits()
    {
        var g = NewGame();
        var big = V(6, 6, 10);
        Put(g, 1, Row.Front, 0, big);
        Put(g, 0, Row.Front, 3, V(1, 1, 2));
        var d = Hold(g, 0, Get("抹消5"));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, d));
        g.Cast(0, d, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Contains(big, g.Grave[1]);
    }

    // 奇襲の矢: 相手に2ダメージ、1枚引く
    [Fact, Covers("奇襲の矢1")]
    public void SneakArrow_FaceDamageAndDraw()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Cast(g, 0, "奇襲の矢1", Target.None);
        Assert.Equal(18, g.Life[1]);
        Assert.Single(g.Hand[0]);
    }

    // 叡智
    [Fact, Covers("叡智3")]
    public void DrawThree()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Cast(g, 0, "叡智3", Target.None);
        Assert.Equal(3, g.Hand[0].Count);
        Assert.Equal(7, g.Deck[0].Count);
    }

    // 火矢の雨: 相手のユニットすべてに3ダメージ（前衛・後衛とも）
    [Fact, Covers("火矢の雨4")]
    public void Rain_ThreeDamageToAllEnemyUnits()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(3, 2, 3));
        var b = Put(g, 1, Row.Rear, 1, V(3, 3, 4));
        var own = Put(g, 0, Row.Front, 0, V(2, 2, 2));
        Cast(g, 0, "火矢の雨4", Target.None);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, b.Hp);
        Assert.Equal(2, own.Hp); // 自分のユニットには当たらない
    }

    // 守りの結界: 自分が受けるダメージが1回ごとに3減る。使ったときには引かない
    [Fact, Covers("守りの結界1")]
    public void Shield_ReducesFaceDamage()
    {
        var g = NewGame();
        StackDeck(g, 1, 10);
        Cast(g, 1, "守りの結界1", Target.None);
        Assert.Equal(2, g.FaceDamage(1, 5));
        Assert.Equal(0, g.FaceDamage(1, 2)); // 0 未満にはならない
        Assert.Equal(5, g.FaceDamage(0, 5)); // 相手には働かない
        Assert.Empty(g.Hand[1]);
    }

    // 守りの結界: 場を離れた時（相手のターン終了時）に、使った人が1枚引く
    [Fact, Covers("守りの結界1")]
    public void Shield_DrawsWhenLeaving()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        Cast(g, 0, "守りの結界1", Target.None);
        g.EndTurn(0);
        Assert.Empty(g.Hand[0]); // 自分のターン終了ではまだ場にある
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Single(g.Hand[0]);
        Assert.Empty(g.Hand[1]);
    }

    // 守りの結界: 場を離れた時の1枚でデッキ切れになれば、ダメージを受け、それで決着することもある
    [Fact, Covers("守りの結界1")]
    public void Shield_DrawOnLeaveCanFatigue()
    {
        var g = NewGame();
        Cast(g, 0, "守りの結界1", Target.None);
        g.Life[0] = 1;
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(1, g.Fatigue[0]);
        Assert.Equal(0, g.Life[0]);
        Assert.True(g.IsOver);
        Assert.Equal(1, g.Winner);
    }

    // 守りの結界: 相手のターン終了時まで（自分のターン終了では残り、相手のターン終了で消える）
    [Fact, Covers("守りの結界1")]
    public void Shield_LastsUntilOpponentsTurnEnd()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Cast(g, 0, "守りの結界1", Target.None);
        g.EndTurn(0);
        Assert.Equal(2, g.FaceDamage(0, 5));
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(5, g.FaceDamage(0, 5));
        Assert.Empty(g.Spells);
    }

    // 守りの結界: 戦闘の本体への攻撃も、攻撃してくるユニットごとに減る
    [Fact, Covers("守りの結界1")]
    public void Shield_ReducesEachFaceAttackInBattle()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 10);
        Cast(g, 0, "守りの結界1", Target.None);
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        Put(g, 1, Row.Front, 1, V(4, 4, 4));
        g.Battle(1);
        Assert.Equal(20 - 0 - 1, g.Life[0]); // 3-3=0 と 4-3=1
    }

    // 火炎: 相手のユニット1体と相手本体に2ダメージずつ
    [Fact, Covers("火炎2")]
    public void Fire_DamagesUnitAndFace()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Cast(g, 0, "火炎2", Target.Slot(Row.Front, 0));
        Assert.Equal(2, e.Hp);
        Assert.Equal(18, g.Life[1]);
    }

    // 火炎: 相手のユニットがいなければ使えない
    [Fact, Covers("火炎2")]
    public void Fire_NeedsEnemyUnit()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2)); // 自分のユニットだけ
        Assert.Empty(g.Targets(0, Get("火炎2")));
    }

    // ====================================================================
    // 残りの効果つきカード
    // ====================================================================

    // 撤退: 破壊されたら墓地ではなく持ち主の手札に戻る
    [Fact, Covers("斥候1 1/1")]
    public void Retreat_ReturnsToHandWhenDestroyed()
    {
        var g = NewGame(6);
        var card = Get("斥候1 1/1");
        Put(g, 0, Row.Front, 0, card);
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(card, g.Hand[0]);
        Assert.DoesNotContain(card, g.Grave[0]);
    }

    // 撤退: 奪われていたら、元の持ち主の手札に戻る
    [Fact, Covers("斥候1 1/1")]
    public void Retreat_ReturnsToOwnersHandAfterSteal()
    {
        var g = NewGame();
        var card = Get("斥候1 1/1");
        Put(g, 1, Row.Front, 0, card);
        Cast(g, 0, "魅了6", Target.Column(0));
        Assert.Equal(1, g.At(0, Row.Front, 0)!.Owner);
        g.DamageUnit(new Pos(0, Row.Front, 0), 5);
        Assert.Contains(card, g.Hand[1]);
        Assert.Empty(g.Hand[0]);
    }

    // 速攻・直接攻撃: 出したターンでも、正面のユニットをすり抜けて本体を攻撃する。正面は反撃しない
    [Fact, Covers("密偵2 2/3")]
    public void ChargeDirect_HitsFaceThroughBlockerOnPlayTurn()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get("密偵2 2/3"), played: g.Turn);
        var blocker = Put(g, 1, Row.Front, 0, V(1, 1, 9));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);
        Assert.Equal(9, blocker.Hp);
        Assert.Equal(3, u.Hp);
    }

    // 速攻: 出したターンでも本体を攻撃できる（通常のユニットは出したターンは本体を攻撃できない）
    [Fact, Covers("騎兵4 3/3")]
    public void Charge_AttacksFaceOnPlayTurn()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get("騎兵4 3/3"), played: g.Turn);
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 3, 4), played: g.Turn);
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 速攻: 正面に相手の前衛がいれば、普通に戦う
    [Fact, Covers("騎兵4 3/3")]
    public void Charge_FightsFrontNormally()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get("騎兵4 3/3"), played: g.Turn);
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 5));
        g.Battle(0);
        Assert.Equal(2, e.Hp);
        Assert.Equal(1, u.Hp);
        Assert.Equal(20, g.Life[1]);
    }

    // 猛毒: 戦闘で破壊されたら、それにダメージを与えたユニットも破壊する
    [Fact, Covers("毒蛇2 2/3")]
    public void Poison_DestroysWhoeverKilledIt()
    {
        var g = NewGame(6);
        var attackerCard = V(6, 3, 10);
        Put(g, 0, Row.Front, 0, Get("毒蛇2 2/3"));
        Put(g, 1, Row.Front, 0, attackerCard);
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0)); // 10 耐久でも道連れ
        Assert.Contains(attackerCard, g.Grave[1]);

        // 比べる：猛毒でなければ、攻撃したほうは生き残る
        g = NewGame(6);
        Put(g, 0, Row.Front, 0, V(2, 2, 3));
        var survivor = Put(g, 1, Row.Front, 0, V(6, 3, 10));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Same(survivor, g.At(1, Row.Front, 0));
        Assert.Equal(8, survivor.Hp);
    }

    // 猛毒: 自分から攻撃して、反撃で破壊された場合も、反撃したユニットを道連れにする
    [Fact, Covers("毒蛇2 2/3")]
    public void Poison_AttackerAlsoTakesCounterattackerDown()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get("毒蛇2 2/3"));
        Put(g, 1, Row.Front, 0, V(6, 3, 10));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 猛毒: ダメージを与えられずに破壊された（スペルなど）なら、誰も道連れにならない
    [Fact, Covers("毒蛇2 2/3")]
    public void Poison_SpellKillTakesNoOneDown()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get("毒蛇2 2/3"));
        var other = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Cast(g, 0, "雷撃1", Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Same(other, g.At(0, Row.Front, 0));
    }

    // 先制攻撃: 先に殴って倒せば反撃を受けない（通常のユニットなら反撃を受ける）
    [Fact, Covers("大蟷螂2 2/3")]
    public void FirstStrike_KillsBeforeCounterattack()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get("大蟷螂2 2/3"));
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(3, u.Hp);

        g = NewGame();
        u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(0);
        Assert.Equal(1, u.Hp);
    }

    // 先制攻撃: 相手のターンでも働く（攻めてきた相手を先に倒す）。倒しきれなければ反撃も受ける
    [Fact, Covers("大蟷螂2 2/3")]
    public void FirstStrike_WorksOnOpponentsTurn()
    {
        var g = NewGame(6);
        var u = Put(g, 0, Row.Front, 0, Get("大蟷螂2 2/3"));
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(3, u.Hp);

        g = NewGame(6);
        u = Put(g, 0, Row.Front, 0, Get("大蟷螂2 2/3"));
        var e = Put(g, 1, Row.Front, 0, V(3, 2, 4));
        g.Battle(1);
        Assert.Equal(2, e.Hp);
        Assert.Equal(1, u.Hp); // 先制で倒しきれないので反撃を受ける
    }

    // 暴れ猪: 自分の戦闘の間だけ +2/+0
    [Fact, Covers("暴れ猪2 2/3")]
    public void Assault_BonusOnlyDuringOwnBattle()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get("暴れ猪2 2/3"));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 4));
        Assert.Equal(2, u.Atk);
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0)); // 2+2=4 で倒す
        Assert.Equal(2, u.Hp); // 反撃の 1 を受けた
        Assert.Equal(2, u.Atk); // 戦闘が終われば元に戻る
        Assert.Equal(0, u.Bonus);
    }

    // 暴れ猪: 相手の戦闘では上がらない
    [Fact, Covers("暴れ猪2 2/3")]
    public void Assault_NoBonusOnOpponentsBattle()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get("暴れ猪2 2/3"));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        g.Battle(1);
        Assert.Equal(3, e.Hp); // 反撃は 2
    }

    // 爆裂茸: 破壊された時、相手に1ダメージ
    [Fact, Covers("爆裂茸2 3/3")]
    public void DeathFace_DamagesOpponentOnDeath()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get("爆裂茸2 3/3"));
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(19, g.Life[1]);
        Assert.Equal(20, g.Life[0]);
    }

    // 爆裂茸: 相手のライフが1なら、これで決着がつく
    [Fact, Covers("爆裂茸2 3/3")]
    public void DeathFace_CanFinishOpponent()
    {
        var g = NewGame();
        g.Life[1] = 1;
        Put(g, 0, Row.Front, 0, Get("爆裂茸2 3/3"));
        Cast(g, 1, "雷撃1", Target.Slot(Row.Front, 0));
        Assert.Equal(0, g.Winner);
        Assert.False(g.IsDraw);
    }

    // 軍医: 後衛にいる間、自分のターン終了時に、同じ列の自分の前衛のダメージを2取り除く（最大耐久まで）
    [Fact, Covers("軍医2 3/4")]
    public void Medic_HealsFrontInSameColumnAtOwnTurnEnd()
    {
        var g = NewGame();
        var f = Put(g, 0, Row.Front, 0, V(3, 3, 4));
        Put(g, 0, Row.Rear, 0, Get("軍医2 3/4"));
        var other = Put(g, 0, Row.Front, 1, V(3, 3, 4));
        f.Hp = 1;
        other.Hp = 1;
        g.EndTurn(1); // 相手のターン終了では癒さない
        Assert.Equal(1, f.Hp);
        g.EndTurn(0);
        Assert.Equal(3, f.Hp);
        Assert.Equal(1, other.Hp); // ほかの列は癒さない
        g.EndTurn(0);
        Assert.Equal(4, f.Hp); // 最大耐久を超えない
    }

    // 見習い魔術師: 自分がスペルをプレイするたび、ずっと +1/+1（相手のスペルでは育たない）
    [Fact, Covers("見習い魔術師2 3/3")]
    public void SpellGrow_GrowsOnOwnSpellsOnly()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        var u = Put(g, 0, Row.Front, 0, Get("見習い魔術師2 3/3"));
        Cast(g, 1, "叡智3", Target.None);
        Assert.Equal(3, u.Atk);
        Cast(g, 0, "叡智3", Target.None);
        Assert.Equal(4, u.Atk);
        Assert.Equal(4, u.Hp);
        Assert.Equal(4, u.MaxHp);
        Cast(g, 0, "叡智3", Target.None);
        Assert.Equal(5, u.Atk);
        Assert.Equal(5, u.Hp);
    }

    // 隊長: 前衛にいる間、隣の列の自分の前衛は +1/+0
    [Fact, Covers("隊長3 3/3")]
    public void Captain_BuffsAdjacentFronts()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get("隊長3 3/3"));
        var l = Put(g, 0, Row.Front, -1, V(1, 1, 2));
        var r = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        var far = Put(g, 0, Row.Front, 2, V(1, 1, 2));
        Assert.Equal(2, l.Atk);
        Assert.Equal(2, r.Atk);
        Assert.Equal(1, far.Atk);
    }

    // 隊長: 後衛にいる間は働かない
    [Fact, Covers("隊長3 3/3")]
    public void Captain_NoEffectFromRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get("隊長3 3/3"));
        var n = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal(1, n.Atk);
    }

    // 粘体: 毎ターン終了時（両者のターン）に、ダメージを1取り除く
    [Fact, Covers("粘体3 3/4")]
    public void Regen_HealsOneAtEveryTurnEnd()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get("粘体3 3/4"));
        u.Hp = 1;
        g.EndTurn(0);
        Assert.Equal(2, u.Hp);
        g.EndTurn(1);
        Assert.Equal(3, u.Hp);
        g.EndTurn(0);
        g.EndTurn(1);
        Assert.Equal(4, u.Hp); // 最大耐久まで
    }

    // 脱皮獣: 破壊された場合、その場所に 1/1 の抜け殻トークンを出す（トークンは墓地に行かない）
    [Fact, Covers("脱皮獣5 4/5")]
    public void Husk_LeavesTokenOnDeath()
    {
        var g = NewGame(6);
        var card = Get("脱皮獣5 4/5");
        Put(g, 0, Row.Front, 0, card);
        var attacker = Put(g, 1, Row.Front, 0, V(6, 5, 6)); // 耐久5を倒す攻撃力5
        g.Battle(1);
        var t = g.At(0, Row.Front, 0);
        Assert.NotNull(t);
        Assert.Same(CardPool.Husk, t!.Card);
        Assert.Equal(1, t.Atk);
        Assert.Equal(1, t.Hp);
        Assert.Equal(2, attacker.Hp); // 6 - 4（反撃）
        Assert.Equal([card], g.Grave[0]);
    }

    // 射撃: 後衛から正面の前衛を撃ち、反撃を受けない
    [Fact, Covers("弓兵5 3/3")]
    public void Shooter_ShootsFrontWithoutCounter()
    {
        var g = NewGame();
        var s = Put(g, 0, Row.Rear, 0, Get("弓兵5 3/3"));
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 4));
        g.Battle(0);
        Assert.Equal(1, e.Hp);
        Assert.Equal(3, s.Hp);
    }

    // 射撃: 同じ列の後衛に相手の射撃がいれば、自分の前衛が撃ち返される
    [Fact, Covers("弓兵5 3/3")]
    public void Shooter_EnemyShooterInSameColumnShootsBack()
    {
        var g = NewGame();
        var card = Get("弓兵5 3/3");
        var s = Put(g, 0, Row.Rear, 0, card);
        var mine = Put(g, 0, Row.Front, 0, V(1, 0, 5));
        var e = Put(g, 1, Row.Front, 0, V(1, 0, 9));
        var es = Put(g, 1, Row.Rear, 0, card);
        g.Battle(0);
        Assert.Equal(6, e.Hp);
        Assert.Equal(2, mine.Hp);
        Assert.Equal(3, s.Hp);
        Assert.Equal(3, es.Hp);

        // 違う列の射撃には撃ち返されない
        g = NewGame();
        Put(g, 0, Row.Rear, 0, card);
        mine = Put(g, 0, Row.Front, 0, V(1, 0, 5));
        Put(g, 1, Row.Front, 0, V(1, 0, 9));
        Put(g, 1, Row.Rear, 1, card);
        g.Battle(0);
        Assert.Equal(5, mine.Hp);
    }

    // 射撃: 後衛の射撃は、正面に相手の前衛がいなければ何もしない（本体は撃たない）
    [Fact, Covers("弓兵5 3/3")]
    public void Shooter_DoesNotHitFace()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get("弓兵5 3/3"));
        Put(g, 1, Row.Front, 1, V(1, 1, 2));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 大鬼: 手札がこれ1枚だけでもプレイでき、何も捨てない
    [Fact, Covers("大鬼4 7/8")]
    public void DiscardOnPlay_AloneDiscardsNothing()
    {
        var g = NewGame();
        var beast = Hold(g, 0, Get("大鬼4 7/8"));
        Assert.NotEmpty(g.Targets(0, beast));
        g.Place(0, beast, Target.Slot(Row.Front, 0));
        Assert.Empty(g.Grave[0]);
        Assert.Equal(7, g.At(0, Row.Front, 0)!.Atk);
    }

    // 大鬼: 他の手札が1枚なら、その1枚だけ捨ててプレイできる
    [Fact, Covers("大鬼4 7/8")]
    public void DiscardOnPlay_DiscardsWhatIsThere()
    {
        var g = NewGame();
        var beast = Hold(g, 0, Get("大鬼4 7/8"));
        var other = Hold(g, 0, V(2, 3, 3));

        g.Place(0, beast, Target.Slot(Row.Front, 0));
        Assert.Empty(g.Hand[0]);
        Assert.Equal([other], g.Grave[0]);
        Assert.Equal(7, g.At(0, Row.Front, 0)!.Atk);
    }

    // 大鬼: プレイする時、他の手札を2枚捨てる（3枚目は残る）
    [Fact, Covers("大鬼4 7/8")]
    public void DiscardOnPlay_DiscardsTwo()
    {
        var g = NewGame();
        var beast = Hold(g, 0, Get("大鬼4 7/8"));
        Hold(g, 0, V(2, 3, 3));
        Hold(g, 0, V(3, 3, 4));
        Hold(g, 0, V(4, 4, 4));
        g.Place(0, beast, Target.Slot(Row.Front, 0));
        Assert.Single(g.Hand[0]);
        Assert.Equal(2, g.Grave[0].Count);
    }

    // 将軍: 前衛にいる間、ほかの自分の前衛すべては +1/+0（後衛と自分には働かない）
    [Fact, Covers("将軍6 5/6")]
    public void General_BuffsOtherFronts()
    {
        var g = NewGame();
        var gen = Put(g, 0, Row.Front, 0, Get("将軍6 5/6"));
        var a = Put(g, 0, Row.Front, -1, V(1, 1, 2));
        var b = Put(g, 0, Row.Front, 5, V(1, 1, 2));
        var rear = Put(g, 0, Row.Rear, 1, V(1, 1, 2));
        var enemy = Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(5, gen.Atk);
        Assert.Equal(2, a.Atk);
        Assert.Equal(2, b.Atk);
        Assert.Equal(1, rear.Atk);
        Assert.Equal(1, enemy.Atk);
    }

    // 将軍: 後衛にいる間は働かない
    [Fact, Covers("将軍6 5/6")]
    public void General_NoEffectFromRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get("将軍6 5/6"));
        var a = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal(1, a.Atk);
    }

    // 貫通: 余りを後衛へ
    [Fact, Covers("巨人7 6/6")]
    public void Trample_ExcessGoesToRear()
    {
        var g = NewGame();
        var giant = Put(g, 0, Row.Front, 0, Get("巨人7 6/6"));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 5));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(2, rear.Hp); // 6-3=3 が後衛へ
        Assert.Equal(20, g.Life[1]);
        Assert.Equal(4, giant.Hp);
    }

    // 貫通: 後衛がいなければ本体へ
    [Fact, Covers("巨人7 6/6")]
    public void Trample_ExcessGoesToFaceWhenNoRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get("巨人7 6/6"));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
    }

    // 貫通: 余りがなければ後衛にも本体にも通らない
    [Fact, Covers("巨人7 6/6")]
    public void Trample_NoExcessNoSpill()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get("巨人7 6/6"));
        Put(g, 1, Row.Front, 0, V(6, 3, 10));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 5));
        g.Battle(0);
        Assert.Equal(5, rear.Hp);
        Assert.Equal(20, g.Life[1]);
    }

    // 竜（先制攻撃＋貫通）: 先に殴って倒し、余りを本体へ。反撃は受けない
    [Fact, Covers("竜8 6/5")]
    public void Dragon_FirstStrikeThenTrample()
    {
        var g = NewGame();
        var d = Put(g, 0, Row.Front, 0, Get("竜8 6/5"));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(17, g.Life[1]); // 余り3が1回だけ本体へ
        Assert.Equal(5, d.Hp);
    }

    // 竜: 速攻。出したターンの戦闘で殴る
    [Fact, Covers("竜8 6/5")]
    public void Dragon_ChargeAttacksOnPlayedTurn()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get("竜8 6/5"), Row.Front, 0);
        g.Battle(0);
        Assert.Equal(14, g.Life[1]);
    }

    // 竜: 相手のターンでは先制攻撃だけ働く（貫通は手番の前衛戦だけ）
    [Fact, Covers("竜8 6/5")]
    public void Dragon_OnDefenseStrikesFirstWithoutTrample()
    {
        var g = NewGame(6);
        var d = Put(g, 0, Row.Front, 0, Get("竜8 6/5"));
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(5, d.Hp);
        Assert.Equal(20, g.Life[1]);
        Assert.Equal(20, g.Life[0]);
    }

    // 生贄: 自分のユニット1体を破壊し、正面のユニットにその攻撃力と同じダメージ、同じ枚数を引く
    [Fact, Covers("生贄1")]
    public void Sacrifice_DamagesFacingAndDrawsByAtk()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var card = V(2, 3, 3);
        Put(g, 0, Row.Front, 0, card);
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 5));
        var s = Hold(g, 0, Get("生贄1"));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, s)); // 相手のユニットは対象にならない
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(card, g.Grave[0]);
        Assert.Equal(2, e.Hp);
        Assert.Equal(3, g.Hand[0].Count);
    }

    // 生贄: 攻撃力は修正を含めた今の値。ダメージで倒れれば破壊
    [Fact, Covers("生贄1")]
    public void Sacrifice_UsesCurrentAtk()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        var u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        u.Grow += 2; // 4/5
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Cast(g, 0, "生贄1", Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(4, g.Hand[0].Count);
    }

    // 生贄: 後衛のユニットや、正面が空いている前衛ならダメージはなく、引くだけ
    [Fact, Covers("生贄1")]
    public void Sacrifice_NoFacingOnlyDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Put(g, 0, Row.Rear, 0, V(2, 3, 3));
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 5));
        Cast(g, 0, "生贄1", Target.Slot(Row.Rear, 0));
        Assert.Equal(5, e.Hp);
        Assert.Equal(3, g.Hand[0].Count);

        g = NewGame();
        StackDeck(g, 0, 10);
        Put(g, 0, Row.Front, 1, V(2, 3, 3));
        Put(g, 1, Row.Front, 0, V(2, 2, 5));
        Cast(g, 0, "生贄1", Target.Slot(Row.Front, 1));
        Assert.Equal(5, g.At(1, Row.Front, 0)!.Hp);
        Assert.Equal(3, g.Hand[0].Count);
    }

    // 生贄: 自分のユニットがいなければ使えない
    [Fact, Covers("生贄1")]
    public void Sacrifice_NeedsOwnUnit()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Empty(g.Targets(0, Get("生贄1")));
    }

    // 火花: 相手のユニット1体に1ダメージ、カードを1枚引く
    [Fact, Covers("火花1")]
    public void Spark_DamagesEnemyUnitAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 2));
        Put(g, 0, Row.Front, 3, V(1, 1, 2));
        var s = Hold(g, 0, Get("火花1"));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, s));
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Equal(1, e.Hp);
        Assert.Single(g.Hand[0]);
    }

    // 雷撃: 相手のユニット1体（前衛でも後衛でも）に3ダメージ
    [Fact, Covers("雷撃1")]
    public void Lightning_ThreeDamageToFrontOrRear()
    {
        var g = NewGame();
        var f = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Put(g, 1, Row.Rear, 1, V(1, 1, 2));
        var s = Hold(g, 0, Get("雷撃1"));
        Assert.Equal(2, g.Targets(0, s).Count);
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Equal(1, f.Hp);
        Cast(g, 0, "雷撃1", Target.Slot(Row.Rear, 1));
        Assert.Null(g.At(1, Row.Rear, 1));
    }

    // 鼓舞: 自分のユニット1体は、相手のターン終了時まで +2/+0。カードを1枚引く
    [Fact, Covers("鼓舞1")]
    public void Inspire_PlusTwoUntilOpponentsTurnEnd()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var u = Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Cast(g, 0, "鼓舞1", Target.Slot(Row.Front, 0));
        Assert.Equal(3, u.Atk);
        Assert.Single(g.Hand[0]);
        g.EndTurn(0);
        Assert.Equal(3, u.Atk); // 自分のターン終了では残る
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(1, u.Atk); // 相手のターン終了で切れる
        Assert.Empty(g.Buffs);
    }

    // 鼓舞: 相手のターンの戦闘でも、反撃の攻撃力が上がっている
    [Fact, Covers("鼓舞1")]
    public void Inspire_AppliesToCounterattackOnOpponentsTurn()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Front, 0, V(1, 1, 5));
        Cast(g, 0, "鼓舞1", Target.Slot(Row.Front, 0));
        g.EndTurn(0);
        g.Turn = 6;
        var e = Put(g, 1, Row.Front, 0, V(2, 1, 5));
        g.Battle(1);
        Assert.Equal(2, e.Hp); // 反撃は 1+2=3
    }

    // 業火: すべてのユニットに3ダメージ（自分のも）
    [Fact, Covers("業火3")]
    public void Inferno_ThreeDamageToEveryUnit()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 3, 3));
        var ef = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Put(g, 1, Row.Rear, 0, V(2, 2, 2));
        Cast(g, 0, "業火3", Target.None);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(1, ef.Hp);
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal(20, g.Life[0]);
        Assert.Equal(20, g.Life[1]);
    }

    // 魅了: 正面に自分の前衛がいない、相手の前衛1体を奪い、同じ列の自分の前衛に置く
    [Fact, Covers("魅了6")]
    public void Charm_StealsFrontFacingEmpty()
    {
        var g = NewGame();
        var a = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        var b = Put(g, 1, Row.Front, 1, V(2, 2, 3));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        var m = Hold(g, 0, Get("魅了6"));
        Assert.Equal([Target.Column(0)], g.Targets(0, m)); // 列1は正面に自分の前衛がいる
        g.Cast(0, m, Target.Column(0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Same(a, g.At(0, Row.Front, 0));
        Assert.Same(b, g.At(1, Row.Front, 1));
        Assert.Equal(1, a.Owner); // 持ち主は変わらない
        Assert.Equal(g.Turn, a.Played);
    }

    // 魅了: 奪ったユニットは出したターン扱い（本体を攻撃できない）で、倒れたら元の持ち主の墓地へ行く
    [Fact, Covers("魅了6")]
    public void Charm_StolenUnitIsSummonSickAndGoesToOwnersGrave()
    {
        var g = NewGame();
        var card = V(3, 3, 4);
        Put(g, 1, Row.Front, 0, card);
        Cast(g, 0, "魅了6", Target.Column(0));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
        g.DamageUnit(new Pos(0, Row.Front, 0), 99);
        Assert.Contains(card, g.Grave[1]);
        Assert.Empty(g.Grave[0]);
    }
}
