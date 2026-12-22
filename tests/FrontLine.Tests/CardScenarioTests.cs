using System.Reflection;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// カードごとの効果の試験。小さな盤面を作り、効果が想定どおりに動くかを確かめる。
/// 効果つきのカードを足したら、ここに試験を足して [Covers(カードの No)] を付ける（足りないと網羅チェックが失敗する）。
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
        var covered = CoveredNos();
        var missing = CardPool.Everything.Where(c => !c.IsVanilla && !covered.Contains(c.No)).Select(c => $"{c.No} {c.Name}").ToList();
        Assert.True(missing.Count == 0,
            "試験で覆われていない効果つきカード: " + string.Join("、", missing));
    }

    /// <summary>[Covers] の No が CardPool に無いカード（欠番）を指していない（カードを消したときの置き忘れを防ぐ）</summary>
    [Fact]
    public void CoversAttributesPointToExistingCards()
    {
        var nos = new HashSet<int>(CardPool.Everything.Select(c => c.No));
        var unknown = CoveredNos().Where(n => !nos.Contains(n)).Order().ToList();
        Assert.True(unknown.Count == 0,
            "CardPool.All に無いカードの No を指す [Covers]: " + string.Join("、", unknown));
    }

    private static HashSet<int> CoveredNos()
    {
        var set = new HashSet<int>();
        foreach (var t in typeof(CardScenarioTests).Assembly.GetTypes())
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                foreach (var a in m.GetCustomAttributes<CoversAttribute>())
                    set.Add(a.CardNo);
        return set;
    }

    // ====================================================================
    // test_wave5.py の移植
    // ====================================================================

    // 後詰兵: 前進で +1/+1
    [Fact, Covers(22)]
    public void Reinforce_AdvanceGrowsPlusOne()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Rear, 0, Get(22));
        g.EndTurn(1); // 相手のターン終了では前進しない
        Assert.Same(u, g.At(0, Row.Rear, 0));
        Assert.Equal(2, u.Atk);
        g.EndTurn(0);
        Assert.Same(u, g.At(0, Row.Front, 0));
        Assert.Equal(3, u.Atk);
        Assert.Equal(4, u.Hp);
    }

    // 密集歩兵: 隣の列の前衛1体につき +1/+2。隣が倒れて耐久が下がり、ダメージを受けていると倒れる
    [Fact, Covers(23)]
    public void Phalanx_BoostPerAdjacentFrontUnit()
    {
        var g = NewGame();
        var card = Get(23);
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

    // 方陣: 後衛にいても上がる。隣の列の後衛も数える（同じ列は数えない）
    [Fact, Covers(23)]
    public void Phalanx_CountsRearAndWorksFromRear()
    {
        var g = NewGame();
        var m = Put(g, 0, Row.Rear, 0, Get(23));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 0, Row.Rear, -1, V(1, 1, 2));
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(4, m.Atk);
        Assert.Equal(7, m.Hp);
    }

    // 英雄: 戦闘時、戦う相手の攻撃力が今の自分の攻撃力（自分の強化も数える）以上なら、ずっと +2/+0
    [Fact, Covers(24)]
    public void Hero_GrowsWhenFightingStronger()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get(24)); // 2/4
        var e = Put(g, 1, Row.Front, 0, V(5, 2, 20));
        k.Hp = 100;
        Assert.Equal(2, k.Atk); // 正面にいるだけでは上がらない
        g.Battle(0);
        Assert.Equal((4, 16), (k.Atk, e.Hp)); // ダメージを与える前に上がる
        g.Turn++;
        g.Battle(1);
        Assert.Equal((4, 12), (k.Atk, e.Hp)); // 2 < 4 なので、もう上がらない
        g.GrowUnit(e, 2, 0);
        g.Turn++;
        g.Battle(1);
        Assert.Equal((6, 6), (k.Atk, e.Hp)); // 4 >= 4。相手のターンの攻撃でも上がる

        // 正面が空いていれば上がらない
        g = NewGame();
        k = Put(g, 0, Row.Front, 0, Get(24));
        g.Battle(0);
        Assert.Equal((2, 18), (k.Atk, g.Life[1]));
    }

    // 錬成卵（1/3）: 破壊されたら、その場所に 3/3 の錬成体を出す
    [Fact, Covers(25)]
    public void Egg_LeavesBeastToken()
    {
        var g = NewGame(6);
        var egg = Get(25);
        Assert.Equal((1, 3), (egg.Atk, egg.Hp));
        Put(g, 0, Row.Front, 0, egg);
        var attacker = Put(g, 1, Row.Front, 0, V(3, 3, 4), played: 1);
        g.Battle(1);
        var b = g.At(0, Row.Front, 0);
        Assert.NotNull(b);
        Assert.Same(CardPool.EggBeast, b!.Card);
        Assert.Equal(3, b.Atk);
        Assert.Equal(3, b.Hp);
        Assert.Equal(3, attacker.Hp); // 4 - 相手の攻撃の1
        Assert.Contains(egg, g.Grave[0]);
    }

    // 散棘蜥: 置いた時、同じ列と隣の列の相手の前衛すべてに2ダメージ。後衛・2列以上離れた前衛には当たらない。置き場所だけを選ぶ
    [Fact, Covers(34)]
    public void Javelin_DamagesSameAndAdjacentEnemyFronts()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 1, V(3, 3, 4));
        Put(g, 1, Row.Front, -1, V(2, 2, 2));
        Put(g, 1, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 2, V(1, 1, 3));
        Put(g, 1, Row.Rear, 0, V(1, 1, 3));
        Put(g, 0, Row.Front, -2, V(1, 1, 2));
        var c = Hold(g, 0, Get(34));

        var targets = g.Targets(0, c);
        Assert.NotEmpty(targets);
        Assert.All(targets, t => Assert.Equal(TargetKind.Slot, t.Kind));

        g.Place(0, c, Target.Slot(Row.Rear, 0));
        Assert.Equal(2, g.At(1, Row.Front, 1)!.Hp);
        Assert.Null(g.At(1, Row.Front, -1)); // 2/2 は倒れる
        Assert.Equal(1, g.At(1, Row.Front, 0)!.Hp); // 同じ列の正面にも当たる
        Assert.Equal(3, g.At(1, Row.Front, 2)!.Hp); // 2列離れていれば無傷
        Assert.Equal(3, g.At(1, Row.Rear, 0)!.Hp); // 後衛には当たらない
        Assert.Equal(2, g.At(0, Row.Front, -2)!.Hp); // 自分のユニットにも当たらない
    }

    // 人狼: 隣の列に自分の前衛がいない間 +3/+0
    [Fact, Covers(40)]
    public void LoneWolf_BonusWhenNoAdjacentFront()
    {
        var g = NewGame();
        var w = Put(g, 0, Row.Front, 0, Get(40));
        Assert.Equal(4, w.Atk);
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal(2, w.Atk);
    }

    // 破城槌: プレイ時、相手の設置を破壊する。破壊しなかった場合【貫通】を得る
    [Fact, Covers(41)]
    public void Ram_BreaksInstallationOrGainsTrample()
    {
        var g = NewGame();
        Cast(g, 1, 112, Target.None); // 相手の設置
        Assert.NotNull(g.InstallationOf(1));
        var r = PlaceUnit(g, 0, Get(41), Row.Front, 0);
        Assert.Null(g.InstallationOf(1));
        Assert.Contains(Get(112), g.Grave[1]);
        Assert.False(r.Has(Keyword.Trample)); // 破壊したので貫通は得ない

        g = NewGame();
        Cast(g, 0, 101, Target.None); // 自分の設置は壊さない
        r = PlaceUnit(g, 0, Get(41), Row.Front, 0);
        Assert.NotNull(g.InstallationOf(0));
        Assert.True(r.Has(Keyword.Trample)); // 相手の設置がないので貫通を得る
        Assert.Equal((2, 5), (r.Atk, r.Hp));
    }

    // 破城槌: 前進時 +3/+0（正面の相手がいるかどうかは関係ない）。前衛で出した時は +3/+0 されない
    [Fact, Covers(41)]
    public void Ram_AdvanceGrowsPlusThreeAttack()
    {
        var g = NewGame();
        var r = Put(g, 0, Row.Rear, 0, Get(41));
        Assert.Equal(2, r.Atk);
        g.EndTurn(0);
        Assert.Same(r, g.At(0, Row.Front, 0));
        Assert.Equal((5, 5), (r.Atk, r.Hp));

        g = NewGame();
        r = Put(g, 0, Row.Front, 0, Get(41));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(2, r.Atk); // 正面に相手がいても増えない
    }

    // 狂戦士: 受けているダメージ1につき +1/+0
    [Fact, Covers(42)]
    public void Berserk_AtkGrowsWithDamage()
    {
        var g = NewGame();
        var z = Put(g, 0, Row.Front, 0, Get(42));
        z.Hp -= 3;
        Assert.Equal(7, z.Atk);
    }

    // 戦場指揮官: 後衛にいる間、同じ列の自分の前衛は +3/+0
    [Fact, Covers(43)]
    public void Commander_BuffsFrontInSameColumn()
    {
        var g = NewGame();
        var f = Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 0, Row.Rear, 0, Get(43));
        Assert.Equal(4, f.Atk);
        // 別の列の前衛には効かない
        var other = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal(1, other.Atk);
    }

    // 反逆: 相手のユニット1体に、その元の攻撃力と同じダメージ
    [Fact, Covers(69)]
    public void Treason_DamageEqualsAtk()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(6, 6, 4));
        var h = Put(g, 1, Row.Rear, 1, V(6, 3, 10));
        var t = Get(69);
        g.Hand[0].Add(t);
        g.Hand[0].Add(t);
        g.Cast(0, t, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0)); // 6/4 は6ダメージで破壊
        g.Cast(0, t, Target.Slot(Row.Rear, 1));
        Assert.Equal(7, h.Hp); // 3/10 は3ダメージ
    }

    // 反逆: 修正を含めた今の攻撃力と同じダメージ
    [Fact, Covers(69)]
    public void Treason_UsesCurrentAtk()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 10));
        e.Grow += 2; // 5/12
        e.Hp = 10;
        Cast(g, 0, 69, Target.Slot(Row.Front, 0));
        Assert.Equal(5, e.Hp);
    }

    // 処刑人: 戦闘で相手のユニットを破壊するたび、ずっと +2/+2
    [Fact, Covers(44)]
    public void Executioner_GrowsOnCombatKill()
    {
        var g = NewGame();
        var x = Put(g, 0, Row.Front, 0, Get(44));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(0);
        Assert.Equal(5, x.Atk);
        Assert.Equal(6, x.Hp); // 6 - 2（相手の攻撃）+ 2（成長）
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 処刑人: 自分も倒れたら育たない／スペルで倒しても育たない
    [Fact, Covers(44)]
    public void Executioner_NoGrowthWhenItDiesOrSpellKills()
    {
        var g = NewGame();
        var x = Put(g, 0, Row.Front, 0, Get(44));
        Put(g, 1, Row.Front, 0, V(6, 6, 3));
        g.Battle(0); // 相打ち
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(0, x.Grow);

        g = NewGame();
        x = Put(g, 0, Row.Front, 0, Get(44));
        Put(g, 1, Row.Front, 5, V(1, 1, 1));
        Cast(g, 0, 59, Target.Slot(Row.Front, 5));
        Assert.Equal(0, x.Grow);
    }

    // 災厄の獣: 破壊された時、すべてのユニットに2ダメージ
    [Fact, Covers(45)]
    public void Calamity_DamagesAllUnitsOnDeath()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get(45));
        Put(g, 0, Row.Front, 1, V(2, 2, 2));
        Put(g, 1, Row.Front, 0, V(8, 7, 7), played: 1);
        Put(g, 1, Row.Rear, 3, V(4, 3, 6));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 1)); // 自分の側も巻き込まれる
        Assert.Null(g.At(1, Row.Front, 0)); // 相手の攻撃で 7-5=2 だったので倒れる
        Assert.Equal(4, g.At(1, Row.Rear, 3)!.Hp);
    }

    // 孤高の騎士: 他の自分のユニットがいない間 +2/+2（相手のユニットは数えない。コストは変わらない）
    [Fact, Covers(49)]
    public void LoneKnight_BuffWhenAlone()
    {
        var g = NewGame();
        Assert.Equal(4, g.CostOf(0, Get(49)));
        var k = Put(g, 0, Row.Front, 0, Get(49));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal((4, 5), (k.Atk, k.Hp));
        var o = Put(g, 0, Row.Rear, 3, V(1, 1, 2));
        Assert.Equal((2, 3), (k.Atk, k.Hp));
        g.Kill(new Pos(0, Row.Rear, 3));
        g.Refresh();
        Assert.Equal((4, 5), (k.Atk, k.Hp));
    }

    // 孤高の騎士: ダメージを受けた状態で味方が来ると、上乗せの耐久を失って倒れることがある
    [Fact, Covers(49)]
    public void LoneKnight_DiesWhenBuffLost()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get(49));
        k.Hp -= 4; // 残り2
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        g.Refresh();
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 抹消で災厄の獣を倒すと、隣も倒れる
    [Fact, Covers(70)]
    public void Erase_KillingCalamityTriggersItsDeath()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(45));
        Put(g, 1, Row.Front, 1, V(2, 2, 2));
        Cast(g, 0, 70, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 1));
    }

    // 抹消: 対象は相手のユニットだけ。破壊されたら相手の墓地へ
    [Fact, Covers(70)]
    public void Erase_TargetsOnlyEnemyUnits()
    {
        var g = NewGame();
        var big = V(6, 6, 10);
        Put(g, 1, Row.Front, 0, big);
        Put(g, 0, Row.Front, 3, V(1, 1, 2));
        var d = Hold(g, 0, Get(70));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, d));
        g.Cast(0, d, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Contains(big, g.Grave[1]);
    }

    // 占術: カードを2枚引く
    [Fact, Covers(68)]
    public void Divination_DrawsTwo()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Cast(g, 0, 68, Target.None);
        Assert.Equal(2, g.Hand[0].Count);
        Assert.Equal(8, g.Deck[0].Count);
    }

    // 火矢の雨: 相手のユニットすべてに3ダメージ（前衛・後衛とも）
    [Fact, Covers(66)]
    public void Rain_ThreeDamageToAllEnemyUnits()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(3, 2, 3));
        var b = Put(g, 1, Row.Rear, 1, V(3, 3, 4));
        var own = Put(g, 0, Row.Front, 0, V(2, 2, 2));
        Cast(g, 0, 66, Target.None);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, b.Hp);
        Assert.Equal(2, own.Hp); // 自分のユニットには当たらない
    }

    // 守りの結界: 自分が受けるダメージが1回ごとに2減る。使ったときには引かない
    [Fact, Covers(62)]
    public void Shield_ReducesFaceDamage()
    {
        var g = NewGame();
        StackDeck(g, 1, 10);
        Cast(g, 1, 62, Target.None);
        Assert.Equal(3, g.FaceDamage(1, 5));
        Assert.Equal(0, g.FaceDamage(1, 2)); // 0 未満にはならない
        Assert.Equal(5, g.FaceDamage(0, 5)); // 相手には働かない
        Assert.Empty(g.Hand[1]);
    }

    // 守りの結界: 場を離れた時（相手のターン終了時）に、使った人が1枚引く
    [Fact, Covers(62)]
    public void Shield_DrawsWhenLeaving()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        Cast(g, 0, 62, Target.None);
        g.EndTurn(0);
        Assert.Empty(g.Hand[0]); // 自分のターン終了ではまだ場にある
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Single(g.Hand[0]);
        Assert.Empty(g.Hand[1]);
    }

    // 守りの結界: 場を離れた時の1枚で山札切れになれば、そこで負ける
    [Fact, Covers(62)]
    public void Shield_DrawOnLeaveCanDeckOut()
    {
        var g = NewGame();
        Cast(g, 0, 62, Target.None);
        g.Turn = 6;
        g.EndTurn(1);
        Assert.True(g.DeckedOut[0]);
        Assert.Equal(20, g.Life[0]);
        Assert.True(g.IsOver);
        Assert.Equal(1, g.Winner);
    }

    // 守りの結界: 相手のターン終了時まで（自分のターン終了では残り、相手のターン終了で消える）
    [Fact, Covers(62)]
    public void Shield_LastsUntilOpponentsTurnEnd()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        Cast(g, 0, 62, Target.None);
        g.EndTurn(0);
        Assert.Equal(3, g.FaceDamage(0, 5));
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(5, g.FaceDamage(0, 5));
        Assert.Empty(g.Spells);
    }

    // 守りの結界: 戦闘の本体への攻撃も、攻撃してくるユニットごとに減る
    [Fact, Covers(62)]
    public void Shield_ReducesEachFaceAttackInBattle()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 10);
        Cast(g, 0, 62, Target.None);
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        Put(g, 1, Row.Front, 1, V(4, 4, 4));
        g.Battle(1);
        Assert.Equal(20 - 1 - 2, g.Life[0]); // 3-2=1 と 4-2=2
    }

    // 補強の【装甲:1】: 対象のユニットが受けるダメージを1回ごとに1減らす（スペル・効果のダメージも）。ほかの自分のユニットと相手のユニットには働かない
    [Fact, Covers(133)]
    public void ReinforceArmor_ReducesUnitDamage()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        var mine = Put(g, 0, Row.Front, 0, V(1, 1, 9));
        var other = Put(g, 0, Row.Front, 1, V(1, 1, 9)); // 対象にしていない自分のユニット
        var theirs = Put(g, 1, Row.Front, 0, V(1, 1, 9));
        Cast(g, 0, 133, Target.Slot(Row.Front, 0));
        Assert.Equal((1, 0, 0), (mine.Armor, other.Armor, theirs.Armor));
        g.Hurt(mine, 3);
        g.Hurt(other, 3);
        g.Hurt(theirs, 3);
        Assert.Equal(7, mine.Hp); // 3-1=2
        Assert.Equal(6, other.Hp);
        Assert.Equal(6, theirs.Hp);
        g.Hurt(mine, 1);
        Assert.Equal(7, mine.Hp); // 1-1=0。0 未満にはならない

        // スペルのダメージ（全体に3）でも1減る
        CastCard(g, 1, AreaThree, Target.None);
        Assert.Equal(5, mine.Hp); // 3-1=2
        Assert.Equal(3, other.Hp);
        Assert.Equal(3, theirs.Hp);
    }

    // 補強の【装甲:1】: 戦闘で受けるダメージも、攻撃してくるユニットごとに1減る。相手の攻撃のダメージは減らない（相手のユニットだから）
    [Fact, Covers(133)]
    public void ReinforceArmor_ReducesUnitCombatDamage()
    {
        var g = NewGame(6);
        StackDeck(g, 0, 10);
        var mine = Put(g, 0, Row.Front, 0, V(1, 2, 9));
        var attacker = Put(g, 1, Row.Front, 0, V(3, 4, 9));
        Cast(g, 0, 133, Target.Slot(Row.Front, 0));
        g.Battle(1);
        Assert.Equal(6, mine.Hp); // 4-1=3
        Assert.Equal(7, attacker.Hp); // 相手の攻撃の 2 は減らない
    }

    // 結界: 自分のユニットのダメージは減らさない（本体のダメージだけ）
    [Fact, Covers(62)]
    public void Shield_DoesNotReduceUnitDamage()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        var mine = Put(g, 0, Row.Front, 0, V(1, 1, 9));
        Cast(g, 0, 62, Target.None);
        g.Hurt(mine, 3);
        Assert.Equal(6, mine.Hp);
    }

    // 焼き討ち: 相手のユニット1体と相手本体に2ダメージずつ
    [Fact, Covers(64)]
    public void Fire_DamagesUnitAndFace()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Cast(g, 0, 64, Target.Slot(Row.Front, 0));
        Assert.Equal(2, e.Hp);
        Assert.Equal(18, g.Life[1]);
    }

    // 焼き討ち: 相手のユニットがいなければ使えない
    [Fact, Covers(64)]
    public void Fire_NeedsEnemyUnit()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2)); // 自分のユニットだけ
        Assert.Empty(g.Targets(0, Get(64)));
    }

    // ====================================================================
    // 残りの効果つきカード
    // ====================================================================

    // 撤退: 破壊されたら墓地ではなく持ち主の手札に戻る
    [Fact, Covers(14)]
    public void Retreat_ReturnsToHandWhenDestroyed()
    {
        var g = NewGame(6);
        var card = Get(14);
        Put(g, 0, Row.Front, 0, card);
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(card, g.Hand[0]);
        Assert.DoesNotContain(card, g.Grave[0]);
    }

    // 撤退: 奪われていたら、元の持ち主の手札に戻る
    [Fact, Covers(14)]
    public void Retreat_ReturnsToOwnersHandAfterSteal()
    {
        var g = NewGame();
        var card = Get(14);
        Put(g, 1, Row.Front, 0, card);
        Cast(g, 0, 71, Target.Column(0));
        Assert.Equal(1, g.At(0, Row.Front, 0)!.Owner);
        g.DamageUnit(new Pos(0, Row.Front, 0), 5);
        Assert.Contains(card, g.Hand[1]);
        Assert.Empty(g.Hand[0]);
    }

    // 刺客（速攻）: 出したターンでも、正面が空いていれば本体を攻撃する。正面にユニットがいれば、ふつうに戦う
    [Fact, Covers(15)]
    public void Assassin_ChargeHitsFaceOnPlayTurn()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(15), played: g.Turn);
        g.Battle(0);
        Assert.Equal(18, g.Life[1]); // 2/2

        g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(15), played: g.Turn);
        var blocker = Put(g, 1, Row.Front, 0, V(1, 1, 9));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
        Assert.Equal(7, blocker.Hp); // 9-2
        Assert.Equal(1, u.Hp); // 2-1
    }

    // 速攻: 出したターンでも本体を攻撃できる（通常のユニットは出したターンは本体を攻撃できない）
    [Fact, Covers(32)]
    public void Charge_AttacksFaceOnPlayTurn()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(32), played: g.Turn);
        g.Battle(0);
        Assert.Equal(17, g.Life[1]); // 2 + 自分の戦闘フェイズの +1

        g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 3, 4), played: g.Turn);
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 速攻: 正面に相手の前衛がいれば、普通に戦う
    [Fact, Covers(32)]
    public void Charge_FightsFrontNormally()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(32), played: g.Turn);
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 5));
        g.Battle(0);
        Assert.Equal(2, e.Hp); // 2 + 1 = 3 ダメージ
        Assert.Equal(1, u.Hp);
        Assert.Equal(20, g.Life[1]);
    }

    // 道連れ: 戦闘で破壊されたら、それにダメージを与えたユニットも破壊する
    [Fact, Covers(16)]
    public void Poison_DestroysWhoeverKilledIt()
    {
        var g = NewGame(6);
        var attackerCard = V(6, 3, 10);
        Put(g, 0, Row.Front, 0, Get(16));
        Put(g, 1, Row.Front, 0, attackerCard);
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0)); // 10 耐久でも道連れ
        Assert.Contains(attackerCard, g.Grave[1]);

        // 比べる：道連れでなければ、攻撃したほうは生き残る
        g = NewGame(6);
        Put(g, 0, Row.Front, 0, V(2, 2, 3));
        var survivor = Put(g, 1, Row.Front, 0, V(6, 3, 10));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Same(survivor, g.At(1, Row.Front, 0));
        Assert.Equal(8, survivor.Hp);
    }

    // 道連れ: 自分のターンの戦闘で破壊された場合も、破壊したユニットを道連れにする。毒蛇の【夜(道連れ)】は、自分のターンには働かない
    [Fact, Covers(16)]
    public void Poison_AttackerAlsoTakesCounterattackerDown()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Card.Unit("道連れ（試験用）", 3, 1, 1, Keyword.Poison));
        Put(g, 1, Row.Front, 0, V(6, 3, 10));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(16));
        var foe = Put(g, 1, Row.Front, 0, V(6, 3, 10));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(9, foe.Hp);
    }

    // 道連れ: ダメージを与えられずに破壊された（スペルなど）なら、誰も道連れにならない
    [Fact, Covers(16)]
    public void Poison_SpellKillTakesNoOneDown()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(16));
        var other = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Cast(g, 0, 59, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Same(other, g.At(0, Row.Front, 0));
    }

    // 先制攻撃: 先に殴って倒せば相手の攻撃を受けない（通常のユニットなら相手の攻撃を受ける）
    [Fact, Covers(17)]
    public void FirstStrike_KillsBeforeCounterattack()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(17));
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, u.Hp); // 相手の攻撃を受けていない

        g = NewGame();
        u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(0);
        Assert.Equal(1, u.Hp);
    }

    // 先制攻撃: 相手のターンでも働く（攻めてきた相手を先に倒す）。倒しきれなければ相手の攻撃も受ける
    [Fact, Covers(17)]
    public void FirstStrike_WorksOnOpponentsTurn()
    {
        var g = NewGame(6);
        var u = Put(g, 0, Row.Front, 0, Get(17));
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, u.Hp); // 相手の攻撃を受けていない

        g = NewGame(6);
        u = Put(g, 0, Row.Front, 0, Get(17));
        var e = Put(g, 1, Row.Front, 0, V(3, 2, 4));
        g.Battle(1);
        Assert.Equal(1, e.Hp);
        Assert.Null(g.At(0, Row.Front, 0)); // 先制で倒しきれないので相手の攻撃を受けて倒れる
    }

    // 突進猪: 自分の戦闘の間だけ +4/+0
    [Fact, Covers(18)]
    public void Assault_BonusOnlyDuringOwnBattle()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(18));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        Assert.Equal(1, u.Atk);
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0)); // 1+4=5 で倒す
        Assert.Equal(2, u.Hp); // 相手の攻撃の 1 を受けた
        Assert.Equal(1, u.Atk); // 戦闘が終われば元に戻る
        Assert.Equal(0, u.Bonus);
    }

    // 突進猪: 相手の戦闘では上がらない
    [Fact, Covers(18)]
    public void Assault_NoBonusOnOpponentsBattle()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get(18));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        g.Battle(1);
        Assert.Equal(4, e.Hp); // 相手の攻撃は 1
    }

    // 針鼠: 夜（相手の戦闘フェイズ開始時から相手のターン終了時まで）の間だけ +1/+0（自分の戦闘では上がらない）
    [Fact, Covers(2)]
    public void Hedgehog_BonusOnlyAtNight()
    {
        var g = NewGame(6);
        var u = Put(g, 0, Row.Front, 0, Get(2));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        Assert.Equal(2, u.Atk);
        g.Battle(1);
        Assert.Equal(2, e.Hp); // 相手の攻撃は 2+1=3
        Assert.Equal(3, u.Hp); // 1 ダメージを受けた
        Assert.Equal(3, u.Atk); // 相手のターン終了時まで続く
        g.EndTurn(1);
        Assert.Equal(2, u.Atk);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(2));
        e = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        g.Battle(0);
        Assert.Equal(3, e.Hp); // 自分の戦闘では 2 のまま
    }

    // 爆裂茸: 破壊された時、相手に1ダメージ
    [Fact, Covers(19)]
    public void DeathFace_DamagesOpponentOnDeath()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get(19));
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(19, g.Life[1]);
        Assert.Equal(20, g.Life[0]);
    }

    // 爆裂茸: 相手のライフが1なら、これで決着がつく
    [Fact, Covers(19)]
    public void DeathFace_CanFinishOpponent()
    {
        var g = NewGame();
        g.Life[1] = 1;
        Put(g, 0, Row.Front, 0, Get(19));
        Cast(g, 1, 59, Target.Slot(Row.Front, 0));
        Assert.Equal(0, g.Winner);
        Assert.False(g.IsDraw);
    }

    // 軍医: 同じ列の他の自分のユニットは【成長:+0/+1】（自分のターン終了時に +0/+1）
    [Fact, Covers(20)]
    public void Medic_GrowsHpInSameColumnAtOwnTurnEnd()
    {
        var g = NewGame();
        var f = Put(g, 0, Row.Front, 0, V(3, 3, 4));
        var medic = Put(g, 0, Row.Rear, 0, Get(20));
        var other = Put(g, 0, Row.Front, 1, V(3, 3, 4));
        g.EndTurn(1); // 相手のターン終了時には働かない
        Assert.Equal(4, f.Hp);
        g.EndTurn(0);
        Assert.Equal((3, 5, 5), (f.Atk, f.Hp, f.MaxHp));
        Assert.Equal((4, 4), (other.Hp, medic.Hp)); // ほかの列と、軍医自身は育たない
    }

    // 軍医: 前衛にいても、同じ列の後衛に効く
    [Fact, Covers(20)]
    public void Medic_HealsRearFromFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(20));
        var r = Put(g, 0, Row.Rear, 0, V(3, 3, 4));
        r.Hp = 1;
        g.EndTurn(0);
        Assert.Equal(2, r.Hp);
    }

    // 見習い魔術師: 自分がスペルをプレイするたび、ずっと +1/+1（相手のスペルでは育たない）
    [Fact, Covers(21)]
    public void SpellGrow_GrowsOnOwnSpellsOnly()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        var u = Put(g, 0, Row.Front, 0, Get(21));
        Cast(g, 1, 68, Target.None);
        Assert.Equal(3, u.Atk);
        Cast(g, 0, 68, Target.None);
        Assert.Equal(4, u.Atk);
        Assert.Equal(4, u.Hp);
        Assert.Equal(4, u.MaxHp);
        Cast(g, 0, 68, Target.None);
        Assert.Equal(5, u.Atk);
        Assert.Equal(5, u.Hp);
    }

    // 隊長: 前衛にいる間、隣の列の自分の前衛は +1/+0
    [Fact, Covers(29)]
    public void Captain_BuffsAdjacentFronts()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(29));
        var l = Put(g, 0, Row.Front, -1, V(1, 1, 2));
        var r = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        var far = Put(g, 0, Row.Front, 2, V(1, 1, 2));
        Assert.Equal(2, l.Atk);
        Assert.Equal(2, r.Atk);
        Assert.Equal(1, far.Atk);
    }

    // 切込隊長: 後衛にいても、隣の列の自分の前衛を +1/+0（隣の後衛には働かない）
    [Fact, Covers(29)]
    public void Captain_WorksFromRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(29));
        var n = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        var r = Put(g, 0, Row.Rear, 1, V(1, 1, 2));
        Assert.Equal(2, n.Atk);
        Assert.Equal(1, r.Atk);
    }

    // 再生体: 【成長:+0/+1】。自分のターン終了時に、ずっと +0/+1（元の耐久を超える）
    [Fact, Covers(30)]
    public void HpGrowth_AtOwnTurnEnd()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(30));
        g.EndTurn(1);
        Assert.Equal((3, 4), (u.Atk, u.Hp));
        g.EndTurn(0);
        g.EndTurn(0);
        Assert.Equal((3, 6, 6), (u.Atk, u.Hp, u.MaxHp));
    }

    // 脱皮獣: 破壊された場合、その場所に 1/1 の抜け殻トークンを出す（トークンは墓地に行かない）
    [Fact, Covers(38)]
    public void Husk_LeavesTokenOnDeath()
    {
        var g = NewGame(6);
        var card = Get(38);
        Put(g, 0, Row.Front, 0, card);
        var attacker = Put(g, 1, Row.Front, 0, V(6, 5, 6)); // 耐久5を倒す攻撃力5
        g.Battle(1);
        var t = g.At(0, Row.Front, 0);
        Assert.NotNull(t);
        Assert.Same(CardPool.Husk, t!.Card);
        Assert.Equal(1, t.Atk);
        Assert.Equal(1, t.Hp);
        Assert.Equal(2, attacker.Hp); // 6 - 4（相手の攻撃）
        Assert.Equal([card], g.Grave[0]);
    }

    // 射撃: 後衛から正面の前衛を撃つ。前衛は後衛を攻撃しない
    [Fact, Covers(39)]
    public void Shooter_ShootsFront()
    {
        var g = NewGame();
        var s = Put(g, 0, Row.Rear, 0, Get(39));
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 5));
        g.Battle(0);
        Assert.Equal(2, e.Hp); // 弓兵の攻撃力3
        Assert.Equal(4, s.Hp);
    }

    // 射撃の時機: 【先制攻撃】を持つ射撃（射手トークン）は先に撃つので、倒した相手の前衛は自分の前衛に攻撃しない
    [Fact, Covers(39)]
    public void Shooter_WithFirstStrikeFiresBeforeFrontCombat()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, CardPool.ArcherToken); // 射手 2/2【射撃】【先制攻撃】
        var mine = Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(3, 3, 2));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(3, mine.Hp);
    }

    // 射撃の時機: 【先制攻撃】を持たない射撃は、前衛同士の戦闘と同時に撃つ（相手の前衛も攻撃する）
    [Fact]
    public void Shooter_WithoutFirstStrikeFiresWithFrontCombat()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Card.Unit("射撃だけ（試験用）", 5, 4, 2, Keyword.Shooter));
        var mine = Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0)); // 同時なので、相手の前衛の攻撃も入る
        _ = mine;
    }

    // 弓兵: 後衛にいる間は【先制攻撃】を持つので、先に撃って倒した相手は自分の前衛を攻撃しない。前衛では持たない
    [Fact, Covers(39)]
    public void Archer_FirstStrikeOnlyInRear()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Rear, 0, Get(39));
        var mine = Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        Assert.True(a.Has(Keyword.FirstStrike));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(3, mine.Hp);

        g = NewGame();
        a = Put(g, 0, Row.Front, 0, Get(39));
        Assert.False(a.Has(Keyword.FirstStrike));
    }

    // 射撃: 相手の後衛の射撃も、自分のターンの戦闘で、同じ列の自分の前衛を攻撃する
    [Fact, Covers(39)]
    public void Shooter_EnemyShooterInSameColumnAttacksToo()
    {
        var g = NewGame();
        var card = Get(39);
        var s = Put(g, 0, Row.Rear, 0, card);
        var mine = Put(g, 0, Row.Front, 0, V(1, 0, 5));
        var e = Put(g, 1, Row.Front, 0, V(1, 0, 9));
        var es = Put(g, 1, Row.Rear, 0, card);
        g.Battle(0);
        Assert.Equal(6, e.Hp);
        Assert.Equal(2, mine.Hp);
        Assert.Equal(4, s.Hp);
        Assert.Equal(4, es.Hp);

        // 違う列の射撃には攻撃されない
        g = NewGame();
        Put(g, 0, Row.Rear, 0, card);
        mine = Put(g, 0, Row.Front, 0, V(1, 0, 5));
        Put(g, 1, Row.Front, 0, V(1, 0, 9));
        Put(g, 1, Row.Rear, 1, card);
        g.Battle(0);
        Assert.Equal(5, mine.Hp);
    }

    // 射撃（後衛）: 相手の前衛がいなければ、後衛が残っていても本体を攻撃する。出したターンは攻撃しない
    [Fact, Covers(39)]
    public void Shooter_RearHitsFaceWhenNoFront()
    {
        var g = NewGame();
        var s = Put(g, 0, Row.Rear, 0, Get(39)); // 3/4
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 5));
        g.Battle(0);
        Assert.Equal((17, 5), (g.Life[1], rear.Hp));

        s.Played = g.Turn;
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
    }

    // 射撃（前衛）: 相手の後衛 → 前衛 → 本体の順に、いるものを攻撃する。相手の前衛は、後衛を攻撃されていても正面を攻撃する
    [Fact, Covers(39)]
    public void Shooter_FrontAttacksRearFirst()
    {
        var g = NewGame();
        var s = Put(g, 0, Row.Front, 0, Get(39)); // 3/4
        var front = Put(g, 1, Row.Front, 0, V(1, 1, 5));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal((5, 3), (front.Hp, s.Hp));
        _ = rear;

        g.Battle(0); // 後衛がいないので前衛を攻撃する
        Assert.Equal((2, 2), (front.Hp, s.Hp));

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(39));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
    }

    // 射撃: 後衛の射撃は、相手のターンの戦闘でも相手の前衛を攻撃する（自分の後衛に射撃がいてもいなくても、1回だけ）。相手の本体は攻撃しない
    [Fact, Covers(39)]
    public void Shooter_AttacksInOpponentsBattleToo()
    {
        foreach (bool withRear in new[] { false, true })
        {
            var g = NewGame();
            var shooter = Card.Unit("射撃だけ（試験用）", 5, 2, 9, Keyword.Shooter);
            var s = Put(g, 0, Row.Front, 0, shooter);
            if (withRear) Put(g, 0, Row.Rear, 0, shooter);
            var front = Put(g, 1, Row.Front, 0, V(5, 5, 9));
            var b = Put(g, 1, Row.Rear, 0, shooter);
            g.Battle(0);
            Assert.Equal((2, 7), (s.Hp, b.Hp)); // 正面の5と、後衛の射撃の2
            Assert.Equal(withRear ? 7 : 9, front.Hp);
        }
        var h = NewGame();
        Put(h, 1, Row.Rear, 0, Get(39));
        Put(h, 1, Row.Front, 1, V(4, 4, 4));
        h.Battle(0);
        Assert.Equal((20, 20), (h.Life[0], h.Life[1])); // 相手のターンには本体を攻撃しない
    }

    // 射撃（前衛）+先制攻撃: 先に後衛を倒しても、残った前衛からは攻撃される。攻撃は1回だけ
    [Fact]
    public void Shooter_FirstStrikeAttacksOnce()
    {
        var g = NewGame();
        var s = Put(g, 0, Row.Front, 0, Card.Unit("射撃と先制（試験用）", 5, 3, 4, Keyword.Shooter | Keyword.FirstStrike));
        var front = Put(g, 1, Row.Front, 0, V(5, 5, 9));
        Put(g, 1, Row.Rear, 0, V(1, 1, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal((-1, 9), (s.Hp, front.Hp));
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 二段攻撃・貫通: 相手のターンの戦闘でも働く。貫通は後衛まで（本体へは通らない）
    [Fact]
    public void DoubleStrikeAndTrample_WorkInOpponentsBattle()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Card.Unit("二段貫通（試験用）", 5, 5, 9, Keyword.DoubleStrike | Keyword.Trample));
        Put(g, 1, Row.Front, 0, V(1, 1, 3));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 6));
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal((4, 20), (rear.Hp, g.Life[1])); // 1回目の余り2。2回目は正面が空いていて、相手のターンなので攻撃しない

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(51)); // 巨人 7/8【貫通】
        Put(g, 1, Row.Front, 0, V(1, 1, 3));
        g.Battle(1);
        Assert.Equal(20, g.Life[1]);
    }

    // 弓騎兵: 後衛からは、正面と1つ中央寄りの前衛がいなければ本体。前衛からは、正面の列（後衛 → 前衛）、1つ中央寄りの列（後衛 → 前衛）の順
    [Fact, Covers(125)]
    public void HorseArcher_FlankWithShooter()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(125)); // 3/2
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);

        g = NewGame();
        var a = Put(g, 0, Row.Front, 1, Get(125));
        var front = Put(g, 1, Row.Front, 0, V(5, 5, 9));
        var rear = Put(g, 1, Row.Rear, 0, V(5, 5, 9));
        g.Battle(0);
        Assert.Equal((6, 9, 2), (rear.Hp, front.Hp, a.Hp));
        var facing = Put(g, 1, Row.Front, 1, V(1, 0, 9));
        g.Battle(0);
        Assert.Equal((6, 6), (facing.Hp, rear.Hp));
    }

    // 喰札鬼: 手札がこれ1枚だけでもプレイでき、何も捨てない（育たない）
    [Fact, Covers(33)]
    public void DiscardOnPlay_AloneDiscardsNothing()
    {
        var g = NewGame();
        var beast = Hold(g, 0, Get(33));
        Assert.NotEmpty(g.Targets(0, beast));
        g.Place(0, beast, Target.Slot(Row.Front, 0));
        Assert.Empty(g.Grave[0]);
        Assert.Equal((5, 5), (g.At(0, Row.Front, 0)!.Atk, g.At(0, Row.Front, 0)!.Hp));
    }

    // 喰札鬼: 他の手札が1枚なら、その1枚だけ捨てて +1/+1
    [Fact, Covers(33)]
    public void DiscardOnPlay_DiscardsWhatIsThere()
    {
        var g = NewGame();
        var beast = Hold(g, 0, Get(33));
        var other = Hold(g, 0, V(2, 3, 3));
        g.Place(0, beast, Target.Slot(Row.Front, 0));
        Assert.Empty(g.Hand[0]);
        Assert.Equal([other], g.Grave[0]);
        Assert.Equal((6, 6), (g.At(0, Row.Front, 0)!.Atk, g.At(0, Row.Front, 0)!.Hp));
    }

    // 喰札鬼: プレイした時、他の手札からランダムに2枚捨て（3枚目は残る）、+2/+2
    [Fact, Covers(33)]
    public void DiscardOnPlay_DiscardsTwo()
    {
        var g = NewGame();
        var beast = Hold(g, 0, Get(33));
        Hold(g, 0, V(2, 3, 3));
        Hold(g, 0, V(3, 3, 4));
        Hold(g, 0, V(4, 4, 4));
        g.Place(0, beast, Target.Slot(Row.Front, 0));
        Assert.Single(g.Hand[0]);
        Assert.Equal(2, g.Grave[0].Count); // どれを捨てるかはランダム
        Assert.Equal((7, 7), (g.At(0, Row.Front, 0)!.Atk, g.At(0, Row.Front, 0)!.Hp));
    }

    // 将軍: 自分のユニットすべて（自分自身も、後衛も）は +0/+2。相手には働かない
    [Fact, Covers(48)]
    public void General_BuffsAllOwnUnits()
    {
        var g = NewGame();
        var gen = Put(g, 0, Row.Front, 0, Get(48));
        var a = Put(g, 0, Row.Front, -1, V(1, 1, 2));
        var b = Put(g, 0, Row.Front, 5, V(1, 1, 2));
        var rear = Put(g, 0, Row.Rear, 1, V(1, 1, 2));
        var enemy = Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal((4, 8), (gen.Atk, gen.Hp));
        Assert.Equal((1, 4), (a.Atk, a.Hp));
        Assert.Equal((1, 4), (b.Atk, b.Hp));
        Assert.Equal((1, 4), (rear.Atk, rear.Hp));
        Assert.Equal((1, 2), (enemy.Atk, enemy.Hp));
    }

    // 将軍: 後衛にいても、自分のユニットすべてを +0/+2
    [Fact, Covers(48)]
    public void General_WorksFromRear()
    {
        var g = NewGame();
        var gen = Put(g, 0, Row.Rear, 0, Get(48));
        var a = Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal((4, 8), (a.Hp, gen.Hp));
    }

    // 貫通: 余りを後衛へ
    [Fact, Covers(51)]
    public void Trample_ExcessGoesToRear()
    {
        var g = NewGame();
        var giant = Put(g, 0, Row.Front, 0, Get(51));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 5));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, rear.Hp); // 7-3=4 が後衛へ
        Assert.Equal(20, g.Life[1]);
        Assert.Equal(6, giant.Hp);
    }

    // 貫通: 後衛も倒せば、さらに余ったダメージを本体へ
    [Fact, Covers(51)]
    public void Trample_ExcessThroughRearToFace()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(51)); // 巨人 7
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        Put(g, 1, Row.Rear, 0, V(1, 1, 2));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal(18, g.Life[1]); // 7-3=4、後衛に2、残り2が本体へ
    }

    // 道連れ: 軽減して0になったダメージは「与えなかった」ので、そのユニットは道連れにならない
    [Fact, Covers(16)]
    public void Poison_ZeroDamageAfterShieldDoesNotCount()
    {
        var g = NewGame();
        StackDeck(g, 1, 5);
        var weak = Put(g, 0, Row.Rear, 0, Card.Unit("射撃1（試験用）", 2, 1, 9, Keyword.Shooter));
        Put(g, 0, Row.Front, 0, V(4, 4, 9));
        Put(g, 1, Row.Front, 0, Get(16)); // 毒蛇 1/1
        Cast(g, 1, 133, Target.Slot(Row.Front, 0)); // 相手の補強：毒蛇に【装甲:1】
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0)); // 前衛の 4-1=3 で倒れる。射撃は 1-1=0
        Assert.Null(g.At(0, Row.Front, 0)); // 前衛は道連れ
        Assert.Same(weak, g.At(0, Row.Rear, 0)); // 0ダメージの射撃は道連れにならない
    }

    // 道連れ: 前衛と【先制攻撃】を持たない射撃の同時の攻撃で破壊されたら、両方を破壊する
    [Fact, Covers(16)]
    public void Poison_DestroysBothSimultaneousAttackers()
    {
        var g = NewGame();
        var shooter = Put(g, 0, Row.Rear, 0, Card.Unit("射撃だけ（試験用）", 5, 2, 9, Keyword.Shooter));
        var front = Put(g, 0, Row.Front, 0, V(2, 2, 9));
        Put(g, 1, Row.Front, 0, Get(16)); // 毒蛇
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(0, Row.Rear, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        _ = shooter; _ = front;
    }

    // 貫通: 後衛がいなければ本体へ
    [Fact, Covers(51)]
    public void Trample_ExcessGoesToFaceWhenNoRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(51));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(0);
        Assert.Equal(16, g.Life[1]);
    }

    // 貫通: 余りがなければ後衛にも本体にも通らない
    [Fact, Covers(51)]
    public void Trample_NoExcessNoSpill()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(51));
        Put(g, 1, Row.Front, 0, V(6, 3, 10));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 5));
        g.Battle(0);
        Assert.Equal(5, rear.Hp);
        Assert.Equal(20, g.Life[1]);
    }

    // 竜（先制攻撃＋貫通）: 先に殴って倒し、余りを本体へ。相手の攻撃は受けない
    [Fact, Covers(53)]
    public void Dragon_FirstStrikeThenTrample()
    {
        var g = NewGame();
        var d = Put(g, 0, Row.Front, 0, Get(53));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(18, g.Life[1]); // 余り2が1回だけ本体へ
        Assert.Equal(5, d.Hp);
    }

    // 竜: 速攻。出したターンの戦闘で殴る
    [Fact, Covers(53)]
    public void Dragon_ChargeAttacksOnPlayedTurn()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(53), Row.Front, 0);
        g.Battle(0);
        Assert.Equal(15, g.Life[1]);
    }

    // 竜: 相手のターンでは先制攻撃だけ働く（貫通は手番の前衛戦だけ）
    [Fact, Covers(53)]
    public void Dragon_OnDefenseStrikesFirstWithoutTrample()
    {
        var g = NewGame(6);
        var d = Put(g, 0, Row.Front, 0, Get(53));
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(5, d.Hp);
        Assert.Equal(20, g.Life[1]);
        Assert.Equal(20, g.Life[0]);
    }

    // 火花: 相手のユニット1体に1ダメージ、カードを1枚引く。対象は相手のユニットだけ
    [Fact, Covers(58)]
    public void Spark_DamagesEnemyUnitAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var e = Put(g, 1, Row.Front, 0, V(2, 2, 5));
        Put(g, 0, Row.Front, 3, V(1, 1, 2));
        var s = Hold(g, 0, Get(58));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, s));
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Equal(4, e.Hp);
        Assert.Single(g.Hand[0]);
    }

    // 火花: キーワード能力を持つ対象にも1ダメージだけ。倒れたら、その後の1枚も引く
    [Fact, Covers(58)]
    public void Spark_OneDamageEvenToKeywordUnit()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var kw = Put(g, 1, Row.Front, 0, Get(51)); // 【貫通】の巨人 7/8
        var plain = Put(g, 1, Row.Front, 1, V(3, 3, 6));
        Cast(g, 0, 58, Target.Slot(Row.Front, 0));
        Assert.Equal(7, kw.Hp); // 8 - 1
        Cast(g, 0, 58, Target.Slot(Row.Front, 1));
        Assert.Equal(5, plain.Hp); // 6 - 1
        Assert.Equal(2, g.Hand[0].Count);

        // 倒れたら、その後の1枚も引く
        Put(g, 1, Row.Rear, 0, V(1, 1, 1));
        Cast(g, 0, 58, Target.Slot(Row.Rear, 0));
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal(3, g.Hand[0].Count);
    }

    // 雷撃: 相手のユニット1体（前衛でも後衛でも）に4ダメージ
    [Fact, Covers(59)]
    public void Lightning_FourDamageToFrontOrRear()
    {
        var g = NewGame();
        var f = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        Put(g, 1, Row.Rear, 1, V(1, 1, 2));
        var s = Hold(g, 0, Get(59));
        Assert.Equal(2, g.Targets(0, s).Count);
        g.Cast(0, s, Target.Slot(Row.Front, 0));
        Assert.Equal(1, f.Hp);
        Cast(g, 0, 59, Target.Slot(Row.Rear, 1));
        Assert.Null(g.At(1, Row.Rear, 1));
    }

    // 鼓舞: 自分のユニット1体を +2/+0 し、カードを1枚引く（場にある限り）
    [Fact, Covers(61)]
    public void Inspire_PlusTwoAndDraw()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var u = Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Cast(g, 0, 61, Target.Slot(Row.Front, 0));
        Assert.Equal((3, 2, true), (u.Atk, u.Hp, u.Growth.IsZero));
        Assert.Single(g.Hand[0]); // 1枚引く
        g.EndTurn(0);
        Assert.Equal((3, 2), (u.Atk, u.Hp)); // 自分のターン終了では残る
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(3, u.Atk); // 切れない
        Assert.Equal(3, g.Clone().At(0, Row.Front, 0)!.Atk);
    }

    // 鼓舞: 相手のターンの戦闘でも、相手の攻撃の攻撃力が上がっている
    [Fact, Covers(61)]
    public void Inspire_AppliesToCounterattackOnOpponentsTurn()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Front, 0, V(1, 1, 5));
        Cast(g, 0, 61, Target.Slot(Row.Front, 0));
        g.EndTurn(0);
        g.Turn = 6;
        var e = Put(g, 1, Row.Front, 0, V(2, 1, 5));
        g.Battle(1);
        Assert.Equal(2, e.Hp); // 相手の攻撃は 1+2=3
    }

    // 業火: すべてのユニットに3ダメージ（自分のも）
    [Fact]
    public void Inferno_ThreeDamageToEveryUnit()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 3, 3));
        var ef = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        Put(g, 1, Row.Rear, 0, V(2, 2, 2));
        CastCard(g, 0, AreaThree, Target.None);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(1, ef.Hp);
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal(20, g.Life[0]);
        Assert.Equal(20, g.Life[1]);
    }

    // 魅了: 正面に自分の前衛がいない、相手の前衛1体を奪い、同じ列の自分の前衛に置く
    [Fact, Covers(71)]
    public void Charm_StealsFrontFacingEmpty()
    {
        var g = NewGame();
        var a = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        var b = Put(g, 1, Row.Front, 1, V(2, 2, 3));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        var m = Hold(g, 0, Get(71));
        Assert.Equal([Target.Column(0)], g.Targets(0, m)); // 列1は正面に自分の前衛がいる
        g.Cast(0, m, Target.Column(0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Same(a, g.At(0, Row.Front, 0));
        Assert.Same(b, g.At(1, Row.Front, 1));
        Assert.Equal(1, a.Owner); // 持ち主は変わらない
        Assert.Equal(g.Turn, a.Played);
    }

    // 魅了: 奪ったユニットは出したターン扱い（本体を攻撃できない）で、倒れたら元の持ち主の墓地へ行く
    [Fact, Covers(71)]
    public void Charm_StolenUnitIsSummonSickAndGoesToOwnersGrave()
    {
        var g = NewGame();
        var card = V(3, 3, 4);
        Put(g, 1, Row.Front, 0, card);
        Cast(g, 0, 71, Target.Column(0));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
        g.DamageUnit(new Pos(0, Row.Front, 0), 99);
        Assert.Contains(card, g.Grave[1]);
        Assert.Empty(g.Grave[0]);
    }
}
