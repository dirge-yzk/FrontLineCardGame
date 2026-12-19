using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第6弾・第7弾で足したカードの効果の試験。旧 Python 版の試験の確認内容を移し、境界も見る。
/// 盤面の約束は CardScenarioTests と同じ（Turn=5 はプレイヤー0の手番。プレイヤー1の戦闘は NewGame(6) にして g.Battle(1)）。
/// </summary>
public partial class CardScenarioTests
{
    /// <summary>手札に加えて、その場所に出す（プレイ。マナの支払いは試験の対象外）</summary>
    private static Unit PlaceUnit(Game g, int p, Card card, Row row, int col)
    {
        Hold(g, p, card);
        g.Place(p, card, Target.Slot(row, col));
        return g.At(p, row, col)!;
    }

    // ====================================================================
    // 小悪魔・先遣隊
    // ====================================================================

    // 小悪魔: 正面の相手の前衛と後衛を入れ替える
    [Fact, Covers(26)]
    public void Breach_SwapsFrontAndRearFacing()
    {
        var g = NewGame();
        var f = Put(g, 1, Row.Front, 0, V(6, 6, 7));
        var r = Put(g, 1, Row.Rear, 0, V(4, 3, 3));
        var other = Put(g, 1, Row.Front, 1, V(1, 1, 2));
        PlaceUnit(g, 0, Get(26), Row.Front, 0);
        Assert.Same(r, g.At(1, Row.Front, 0));
        Assert.Same(f, g.At(1, Row.Rear, 0));
        Assert.Same(other, g.At(1, Row.Front, 1)); // ほかの列は動かない
        Assert.Equal(7, f.Hp); // 入れ替えただけで、ダメージも出ない
    }

    // 小悪魔: 後衛に出しても、正面（同じ列）の相手の前衛と後衛を入れ替える
    [Fact, Covers(26)]
    public void Breach_WorksFromRearToo()
    {
        var g = NewGame();
        var f = Put(g, 1, Row.Front, 0, V(6, 6, 7));
        var r = Put(g, 1, Row.Rear, 0, V(4, 3, 3));
        PlaceUnit(g, 0, Get(26), Row.Rear, 0);
        Assert.Same(r, g.At(1, Row.Front, 0));
        Assert.Same(f, g.At(1, Row.Rear, 0));
    }

    // 小悪魔: 前衛だけなら後衛へ、後衛だけなら前衛へ動かす
    [Fact, Covers(26)]
    public void Breach_MovesLoneUnitToOtherRow()
    {
        var g = NewGame();
        var f = Put(g, 1, Row.Front, 0, V(6, 6, 7));
        PlaceUnit(g, 0, Get(26), Row.Front, 0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Same(f, g.At(1, Row.Rear, 0));

        g = NewGame();
        var r = Put(g, 1, Row.Rear, 0, V(4, 3, 3));
        PlaceUnit(g, 0, Get(26), Row.Front, 0);
        Assert.Same(r, g.At(1, Row.Front, 0));
        Assert.Null(g.At(1, Row.Rear, 0));
    }

    // 小悪魔: 正面に相手のユニットがいなければ何もしない
    [Fact, Covers(26)]
    public void Breach_DoesNothingWhenFacingEmpty()
    {
        var g = NewGame();
        var other = Put(g, 1, Row.Front, 1, V(1, 1, 2));
        var otherRear = Put(g, 1, Row.Rear, 1, V(1, 1, 2));
        PlaceUnit(g, 0, Get(26), Row.Front, 0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Same(other, g.At(1, Row.Front, 1));
        Assert.Same(otherRear, g.At(1, Row.Rear, 1));
    }

    // 先遣隊: 正面が空いた前衛に出したら1枚引く（正面が空いていれば、相手の後衛がいても引く）
    [Fact, Covers(27)]
    public void Scout_DrawsWhenFrontIsOpen()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 1, Row.Front, 1, V(1, 1, 2));
        PlaceUnit(g, 0, Get(27), Row.Front, 0);
        Assert.Equal(4, g.Deck[0].Count);
        Assert.Single(g.Hand[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 1, Row.Rear, 0, V(1, 1, 2)); // 正面の相手の後衛は関係ない
        PlaceUnit(g, 0, Get(27), Row.Front, 0);
        Assert.Equal(4, g.Deck[0].Count);
    }

    // 先遣隊: 正面に相手の前衛がいれば引かない／後衛に出したら（正面が空いていても）引かない
    [Fact, Covers(27)]
    public void Scout_NoDrawWhenFacingEnemyOrFromRear()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        PlaceUnit(g, 0, Get(27), Row.Front, 0);
        Assert.Equal(5, g.Deck[0].Count);
        Assert.Empty(g.Hand[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 1, Row.Front, 1, V(1, 1, 2));
        PlaceUnit(g, 0, Get(27), Row.Rear, 0);
        Assert.Equal(5, g.Deck[0].Count);
    }

    // ====================================================================
    // 略奪者
    // ====================================================================

    // 略奪者: 戦闘で本体にダメージを与えると1枚引く（ほかのユニットが本体に当てた分では引かない）
    [Fact, Covers(31)]
    public void Plunder_DrawsOnFaceDamageInBattle()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Front, 0, Get(31));
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        g.Battle(0);
        Assert.Equal(16, g.Life[1]); // 3 + 1
        Assert.Single(g.Hand[0]); // 2体が当てても、引くのは略奪者の1枚だけ
    }

    // 略奪者: 正面に相手の前衛がいれば本体には当たらないので引かない
    [Fact, Covers(31)]
    public void Plunder_NoDrawWhenBlocked()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Front, 0, Get(31));
        Put(g, 1, Row.Front, 0, V(1, 1, 9));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
        Assert.Empty(g.Hand[0]);
    }

    // 略奪者: 守りの結界でダメージが0になったら引かない（減らしても1以上残れば引く）
    [Fact, Covers(31)]
    public void Plunder_ShieldAbsorbingAllDamageDrawsNothing()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        var pl = Put(g, 0, Row.Front, 0, Get(31));
        pl.Grow += 1; // 4/5
        Cast(g, 1, 62, Target.None); // 4 - 3 = 1 は通る
        g.Battle(0);
        Assert.Equal(19, g.Life[1]);
        Assert.Single(g.Hand[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Put(g, 0, Row.Front, 0, Get(31));
        Cast(g, 1, 62, Target.None); // 3 - 3 → 0
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
        Assert.Empty(g.Hand[0]);
    }

    // 略奪者: 魅了で奪われたら、引くのは奪った側（場に置いている側）。元の持ち主は引かない
    [Fact, Covers(31)]
    public void Plunder_StolenUnitDrawsForController()
    {
        var g = NewGame(3);
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Put(g, 1, Row.Front, 0, Get(31));
        Cast(g, 0, 71, Target.Column(0)); // 奪ったターンは本体を攻撃できないので、次の自分のターンまで進める
        g.Turn = 5;
        var stolen = g.At(0, Row.Front, 0)!;
        Assert.Equal(1, stolen.Owner);
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
        Assert.Single(g.Hand[0]);
        Assert.Empty(g.Hand[1]);
    }

    // 略奪者: 本体を倒す戦闘でも、戦闘の処理として最後まで進めて1枚引く
    [Fact, Covers(31)]
    public void Plunder_DrawsEvenWhenFaceAttackIsLethal()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        g.Life[1] = 3;
        Put(g, 0, Row.Front, 0, Get(31));
        g.Battle(0);
        Assert.Equal(0, g.Winner);
        Assert.Single(g.Hand[0]);
    }

    // ====================================================================
    // 鎧喰らい
    // ====================================================================

    // 鎧喰らい: 前衛にプレイした時、正面のユニットに3ダメージ（倒れれば破壊）
    [Fact, Covers(35)]
    public void ArmorBreak_DamagesFacingUnit()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(6, 3, 10));
        PlaceUnit(g, 0, Get(35), Row.Front, 0);
        Assert.Equal(7, e.Hp);

        g = NewGame();
        Put(g, 1, Row.Front, 0, V(2, 3, 3));
        PlaceUnit(g, 0, Get(35), Row.Front, 0);
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 鎧喰らい: 後衛にプレイしたら何もしない（後衛には正面がない）
    [Fact, Covers(35)]
    public void ArmorBreak_NothingFromRear()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(6, 3, 10));
        PlaceUnit(g, 0, Get(35), Row.Rear, 0);
        Assert.Equal(10, e.Hp);
    }

    // 鎧喰らい: 正面のユニットだけが対象（相手の後衛・隣の列・自分のユニットにはダメージがない）
    [Fact, Covers(35)]
    public void ArmorBreak_OnlyFacingFront()
    {
        var g = NewGame();
        var rear = Put(g, 1, Row.Rear, 0, V(6, 3, 10));
        var side = Put(g, 1, Row.Front, 1, V(6, 3, 10));
        var mine = Put(g, 0, Row.Front, 1, V(6, 3, 10));
        PlaceUnit(g, 0, Get(35), Row.Front, 0);
        Assert.Equal(10, rear.Hp);
        Assert.Equal(10, side.Hp);
        Assert.Equal(10, mine.Hp);
    }

    // ====================================================================
    // 弩兵隊
    // ====================================================================

    // 弩兵隊: 前衛に出して後衛が空なら、射手トークン 2/2（射撃）を出す。次の戦闘で撃つ。トークンは墓地へ行かない
    [Fact, Covers(46)]
    public void Crossbow_FrontPlaySummonsShooterToken()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(46), Row.Front, 0);
        var t = g.At(0, Row.Rear, 0);
        Assert.NotNull(t);
        Assert.Same(CardPool.ArcherToken, t!.Card);
        Assert.Equal(2, t.Atk);
        Assert.Equal(2, t.Hp);
        Assert.True(t.Card.Has(Keyword.Shooter));

        // 次の戦闘で撃つ（トークン 2 + 弩兵隊本体の前衛戦 2）
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(5, e.Hp);

        g.Kill(new Pos(0, Row.Rear, 0));
        Assert.Empty(g.Grave[0]);
    }

    // 弩兵隊: 後衛に出したらトークンは出ない
    [Fact, Covers(46)]
    public void Crossbow_RearPlayNoToken()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(46), Row.Rear, 0);
        Assert.Equal(1, g.CountUnits(0));
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 弩兵隊: 後衛が埋まっていればトークンは出ない（埋まっている後衛もそのまま）
    [Fact, Covers(46)]
    public void Crossbow_NoTokenWhenRearOccupied()
    {
        var g = NewGame();
        var rear = Put(g, 0, Row.Rear, 0, V(2, 2, 3));
        PlaceUnit(g, 0, Get(46), Row.Front, 0);
        Assert.Same(rear, g.At(0, Row.Rear, 0));
        Assert.Equal(2, g.CountUnits(0));
    }

    // ====================================================================
    // 投石機
    // ====================================================================

    // 投石機: 後衛にいる間、自分の戦闘の初めに、隣の列の相手の前衛すべてに2ダメージ（正面には当たらない）
    [Fact, Covers(47)]
    public void Mortar_HitsSameAndAdjacentEnemyFronts()
    {
        var g = NewGame(7);
        var m = Put(g, 0, Row.Rear, 0, Get(47));
        var a = Put(g, 1, Row.Front, -1, V(3, 3, 4));
        var b = Put(g, 1, Row.Front, 1, V(1, 1, 2));
        var mid = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        var far = Put(g, 1, Row.Front, 2, V(3, 3, 4));
        var farRear = Put(g, 1, Row.Rear, 1, V(3, 3, 4));
        g.Battle(0);
        Assert.Equal(2, a.Hp);
        Assert.Null(g.At(1, Row.Front, 1)); // 2 ダメージで倒れる
        Assert.Equal(2, mid.Hp); // 正面（同じ列）にも当たる
        Assert.Equal(4, far.Hp); // 2列離れた前衛には当たらない
        Assert.Equal(4, farRear.Hp); // 後衛には当たらない
        Assert.Equal(4, m.Hp);
    }

    // 投石機: 前衛にいる時は何もしない／相手の戦闘フェイズでは撃たない
    [Fact, Covers(47)]
    public void Mortar_OnlyFromRearOnOwnBattle()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(47));
        var a = Put(g, 1, Row.Front, 1, V(3, 3, 4));
        g.Battle(0);
        Assert.Equal(4, a.Hp);

        g = NewGame(6);
        Put(g, 0, Row.Rear, 0, Get(47));
        var e = Put(g, 1, Row.Front, 1, V(3, 3, 4));
        g.Battle(1);
        Assert.Equal(4, e.Hp);
    }

    // 投石機: 道連れの相手を倒しても、戦闘ダメージではないので投石機は道連れにならない
    [Fact, Covers(47)]
    public void Mortar_KillingPoisonUnitDoesNotDestroyIt()
    {
        var g = NewGame();
        var m = Put(g, 0, Row.Rear, 0, Get(47));
        var p = Put(g, 1, Row.Front, 1, Get(16));
        p.Hp = 2;
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 1));
        Assert.Same(m, g.At(0, Row.Rear, 0));
        Assert.Equal(4, m.Hp);
    }

    // ====================================================================
    // 戦争の化身
    // ====================================================================

    // 戦争の化身: すべての前衛が受ける戦闘ダメージ +2（自分の前衛も受ける）
    [Fact, Covers(36)]
    public void WarBeast_AddsTwoToFrontCombatDamage()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 5, Get(36));
        var u = Put(g, 0, Row.Front, 0, V(3, 3, 8));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 8));
        g.Battle(0);
        Assert.Equal(3, u.Hp);
        Assert.Equal(3, e.Hp);
    }

    // 戦争の化身: 2体で +4。0ダメージには足さない
    [Fact, Covers(36)]
    public void WarBeast_TwoStackButZeroDamageStaysZero()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 5, Get(36));
        Put(g, 1, Row.Rear, 6, Get(36));
        var u = Put(g, 0, Row.Front, 0, V(3, 3, 10));
        var e = Put(g, 1, Row.Front, 0, V(0, 0, 10));
        g.Battle(0);
        Assert.Equal(3, e.Hp); // 3 + 4
        Assert.Equal(10, u.Hp); // 攻撃力0の反撃には足さない
    }

    // 戦争の化身: 射撃のダメージ（戦闘ダメージ）には足す
    [Fact, Covers(36)]
    public void WarBeast_AddsToShooterDamage()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 5, Get(36));
        Put(g, 0, Row.Rear, 0, Get(39));
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(3, e.Hp); // 4 + 2
    }

    // 戦争の化身: 戦闘ではないダメージ（棘蜥蜴・投石機）には足さない
    [Fact, Covers(36)]
    public void WarBeast_DoesNotAddToEffectDamage()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 5, Get(36));
        var e = Put(g, 1, Row.Front, 1, V(3, 3, 8));
        PlaceUnit(g, 0, Get(34), Row.Rear, 0);
        Assert.Equal(6, e.Hp);

        g = NewGame();
        Put(g, 0, Row.Rear, 5, Get(36));
        Put(g, 0, Row.Rear, 0, Get(47));
        e = Put(g, 1, Row.Front, 1, V(3, 3, 8));
        g.Battle(0);
        Assert.Equal(6, e.Hp);
    }

    // 戦争の化身: 貫通で後衛に入るダメージには足さない（前衛への分には足す）
    [Fact, Covers(36)]
    public void WarBeast_DoesNotAddToTrampleSpillIntoRear()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 5, Get(36));
        var giant = Put(g, 0, Row.Front, 0, Get(51));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        var rear = Put(g, 1, Row.Rear, 0, V(1, 1, 10));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(6, rear.Hp); // 余り 7-3=4 がそのまま
        Assert.Equal(4, giant.Hp); // 反撃 2+2=4
    }

    // ====================================================================
    // 破陣騎士
    // ====================================================================

    // 騎馬兵: 前衛にいて正面に相手の前衛がいなければ +3/+0
    [Fact, Covers(37)]
    public void Breaker_BonusWhenFrontIsOpen()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get(37));
        Assert.Equal(7, k.Atk);
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(4, k.Atk);

        g = NewGame();
        k = Put(g, 0, Row.Front, 0, Get(37));
        Put(g, 1, Row.Rear, 0, V(1, 1, 2)); // 正面の後衛は関係ない
        Assert.Equal(7, k.Atk);
    }

    // 騎馬兵: 後衛にいる間は働かない。正面が空いたら上がる
    [Fact, Covers(37)]
    public void Breaker_NoBonusFromRearAndFollowsFrontChanges()
    {
        var g = NewGame();
        var r = Put(g, 0, Row.Rear, 0, Get(37));
        Assert.Equal(4, r.Atk);

        g = NewGame();
        var k = Put(g, 0, Row.Front, 0, Get(37));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(4, k.Atk);
        Cast(g, 0, 59, Target.Slot(Row.Front, 0));
        Assert.Equal(7, k.Atk);
    }

    // ====================================================================
    // 共生獣
    // ====================================================================

    // 共生獣: 自分の本体が戦闘でダメージを受けると、同じダメージを受ける。相手の本体へのダメージには反応しない
    [Fact, Covers(50)]
    public void Symbiote_SharesFaceDamageFromBattle()
    {
        var g = NewGame(6);
        var s = Put(g, 0, Row.Front, 3, Get(50));
        Put(g, 1, Row.Front, 0, V(3, 3, 4), played: 1);
        g.Battle(1);
        Assert.Equal(17, g.Life[0]);
        Assert.Equal(5, s.Hp);

        g.DamageEnemyFace(0, 2); // 相手（プレイヤー1）の本体へのダメージ
        Assert.Equal(5, s.Hp);
    }

    // 共生獣: 本体へのダメージで倒れる（ちょうど0でも）
    [Fact, Covers(50)]
    public void Symbiote_DiesFromFaceDamage()
    {
        foreach (int hp in new[] { 2, 3 })
        {
            var g = NewGame(6);
            var card = Get(50);
            var s = Put(g, 0, Row.Front, 3, card);
            s.Hp = hp;
            Put(g, 1, Row.Front, 0, V(3, 3, 4), played: 1);
            g.Battle(1);
            Assert.Null(g.At(0, Row.Front, 3));
            Assert.Contains(card, g.Grave[0]);
        }
    }

    // 共生獣: 焼き討ち（本体2ダメージ）・爆裂茸・デッキ切れでも同じダメージを受ける
    [Fact, Covers(50)]
    public void Symbiote_SharesSpellDeathAndFatigueDamage()
    {
        // 焼き討ち: 相手（プレイヤー1）が使う
        var g = NewGame(6);
        var s = Put(g, 0, Row.Front, 3, Get(50));
        Put(g, 0, Row.Front, 0, V(2, 2, 5));
        Cast(g, 1, 64, Target.Slot(Row.Front, 0));
        Assert.Equal(18, g.Life[0]);
        Assert.Equal(6, s.Hp);

        // 爆裂茸: 相手の爆裂茸が倒れて、こちらの本体に1ダメージ
        g = NewGame();
        s = Put(g, 0, Row.Front, 3, Get(50));
        Put(g, 1, Row.Front, 0, Get(19));
        Cast(g, 0, 59, Target.Slot(Row.Front, 0));
        Assert.Equal(19, g.Life[0]);
        Assert.Equal(7, s.Hp);

        // デッキ切れ: 1回目 1、2回目 2
        g = NewGame();
        s = Put(g, 0, Row.Front, 3, Get(50));
        g.DrawCard(0);
        g.DrawCard(0);
        Assert.Equal(17, g.Life[0]);
        Assert.Equal(5, s.Hp);
    }

    // 共生獣: 結界で減らした後のダメージを受ける（本体は3減り、共生獣自身の受けるダメージはさらに1減る。0になれば何も起きない）
    [Fact, Covers(50)]
    public void Symbiote_SharesOnlyDamageAfterShield()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var s = Put(g, 0, Row.Front, 3, Get(50));
        Cast(g, 0, 62, Target.None);
        g.DamageEnemyFace(1, 5);
        Assert.Equal(18, g.Life[0]); // 5-3=2
        Assert.Equal(7, s.Hp); // 2 を共有し、結界で 1 減って 1
        g.DamageEnemyFace(1, 3);
        Assert.Equal(18, g.Life[0]);
        Assert.Equal(7, s.Hp);
    }

    // ====================================================================
    // 補給兵・魔力の泉（マナ = 基本3 + 盤面のユニット数 + 場のスペル数 + 加速）
    // ====================================================================

    // 補給兵: 自分のターン開始時のマナ +1、引く枚数 +1。2体なら2倍
    [Fact, Covers(28)]
    public void Supply_AddsManaAndDrawAtOwnTurnStart()
    {
        var g = NewGame(4);
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Rear, 0, Get(28));
        Assert.Equal(3 + 1 + 1, g.StartTurn());
        Assert.Equal(2, g.Hand[0].Count);

        g = NewGame(4);
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Rear, 0, Get(28));
        Put(g, 0, Row.Rear, 1, Get(28));
        Assert.Equal(3 + 2 + 2, g.StartTurn());
        Assert.Equal(3, g.Hand[0].Count);
    }

    // 補給兵: 相手のターンの開始時には働かない。場のスペルの数は普通に足される
    [Fact, Covers(28)]
    public void Supply_OnlyOnOwnTurnAndSpellsStillCount()
    {
        var g = NewGame(5);
        StackDeck(g, 1, 3);
        Put(g, 0, Row.Rear, 0, Get(28));
        Assert.Equal(3 + 1, g.StartTurn()); // プレイヤー1のターン：加速なし
        Assert.Single(g.Hand[1]);

        g = NewGame(4);
        StackDeck(g, 0, 5);
        Put(g, 0, Row.Rear, 0, Get(28));
        Cast(g, 0, 68, Target.None);
        Assert.Equal(3 + 1 + 1 + 1, g.StartTurn()); // 基本 + ユニット + スペル + 補給兵
    }

    // 補給兵: 魅了で奪われたら、加速は奪った側（場に置いている側）のターンに働く
    [Fact, Covers(28)]
    public void Supply_WorksForController()
    {
        var g = NewGame(5);
        StackDeck(g, 1, 5);
        var u = new Unit(Get(28), 5, 0, 0);
        g.Put(1, Row.Rear, 0, u); // 持ち主は0、場に置いているのは1
        Assert.Equal(3 + 1 + 1, g.StartTurn());
        Assert.Equal(2, g.Hand[1].Count);
    }

    // 魔力の泉（ユニット）: 置いた次の自分のターンの開始時に、マナを数える前に割れて、そのターンのマナを +4 する。
    // 割れる魔力の泉自身は、マナのユニット数にも数えない。相手のターンには割れない
    [Fact, Covers(63)]
    public void ManaWell_BurstsAtNextOwnTurnStartAndAddsMana()
    {
        var g = NewGame(5);
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        var card = Get(63);
        PlaceUnit(g, 0, card, Row.Front, 0);
        g.EndTurn(0);
        Assert.Equal(3 + 1, g.StartTurn()); // ターン6（プレイヤー1）：魔力の泉は場にいて、ユニット数に数えられる
        Assert.NotNull(g.At(0, Row.Front, 0));
        g.EndTurn(1);

        g.Events = new();
        Assert.Equal(3 + 4, g.StartTurn()); // ターン7（プレイヤー0）：魔力の泉自身は数えず +4
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(card, g.Grave[0]);
        Assert.Equal(0, g.CountUnits(0));
        // 破壊は TurnStarted のあと
        int started = g.Events.FindIndex(e => e is TurnStarted);
        int destroyed = g.Events.FindIndex(e => e is UnitDestroyed);
        Assert.True(started >= 0 && destroyed > started);
        Assert.Equal(7, ((TurnStarted)g.Events[started]).Mana);

        g.EndTurn(0);
        g.StartTurn();
        g.EndTurn(1);
        Assert.Equal(3, g.StartTurn()); // 次の次のターンには残らない
    }

    // 魔力の泉: 割れた直後に盤面の補正を計算し直す（隣の孤高の騎士は、割れた後は「他のユニットがいない」）
    [Fact, Covers(63)]
    public void ManaWell_RefreshesAurasAfterBurst()
    {
        var g = NewGame(5);
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        PlaceUnit(g, 0, Get(63), Row.Rear, 0);
        var k = PlaceUnit(g, 0, Get(49), Row.Front, 1);
        g.Refresh();
        Assert.Equal((3, 4), (k.Atk, k.Hp)); // 魔力の泉がいる間は補正なし
        g.EndTurn(0);
        g.StartTurn();
        g.EndTurn(1);
        g.StartTurn(); // 魔力の泉が割れる
        Assert.Null(g.At(0, Row.Rear, 0));
        Assert.Equal((5, 6), (k.Atk, k.Hp));
    }

    // 魔力の泉: ほかのユニットはマナに数える。2体なら +8。補給兵のマナも足される（割れる魔力の泉の分は足さない）
    [Fact, Covers(63)]
    public void ManaWell_StacksAndOtherUnitsStillCount()
    {
        var g = NewGame(5);
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        PlaceUnit(g, 0, Get(63), Row.Front, 0);
        PlaceUnit(g, 0, Get(63), Row.Front, 1);
        Put(g, 0, Row.Front, 2, V(1, 1, 2));
        g.EndTurn(0);
        g.StartTurn();
        g.EndTurn(1);
        Assert.Equal(3 + 1 + 8, g.StartTurn()); // 基本 + 通常ユニット1体 + 魔力の泉2体の +8
        Assert.Equal(1, g.CountUnits(0));

        // 補給兵がいれば、そのマナも足される
        g = NewGame(5);
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        PlaceUnit(g, 0, Get(63), Row.Front, 0);
        Put(g, 0, Row.Rear, 1, Get(28));
        g.EndTurn(0);
        g.StartTurn();
        g.EndTurn(1);
        Assert.Equal(3 + 1 + 1 + 4, g.StartTurn());
    }

    // 魔力の泉: 盤面の複製（AIの先読み）でも同じように割れる。元の盤面は変わらない
    [Fact, Covers(63)]
    public void ManaWell_WorksAfterClone()
    {
        var g = NewGame(5);
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        PlaceUnit(g, 0, Get(63), Row.Front, 0);
        var c = g.Clone();
        c.EndTurn(0);
        c.StartTurn();
        c.EndTurn(1);
        Assert.Equal(3 + 4, c.StartTurn());
        Assert.Null(c.At(0, Row.Front, 0));
        Assert.NotNull(g.At(0, Row.Front, 0)); // 元は場に残っている
        Assert.Equal(5, g.Turn);
    }

    // ====================================================================
    // 呪禁巨像
    // ====================================================================

    // 呪禁巨像: 相手のユニットを対象にするスペルの候補に入らない（ほかのユニットは入る）
    [Fact, Covers(52)]
    public void Untargetable_NotInEnemyUnitTargets()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(52));
        Put(g, 1, Row.Rear, 2, Get(52));
        Put(g, 1, Row.Front, 1, V(1, 1, 2));
        foreach (var name in new[] { 58, 59, 64, 69, 70 })
            Assert.Equal([Target.Slot(Row.Front, 1)], g.Targets(0, Get(name)));
    }

    // 呪禁巨像: 魅了の候補（列）に入らない
    [Fact, Covers(52)]
    public void Untargetable_NotInCharmTargets()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(52));
        Put(g, 1, Row.Front, 1, V(1, 1, 2));
        Assert.Equal([Target.Column(1)], g.Targets(0, Get(71)));
    }

    // 呪禁巨像: 自分のユニットを対象にするスペル（鼓舞）の候補にも入らない
    [Fact, Covers(52)]
    public void Untargetable_NotInOwnUnitTargets()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 3, Get(52));
        Put(g, 0, Row.Front, 4, V(1, 1, 2));
        Assert.Equal([Target.Slot(Row.Front, 4)], g.Targets(0, Get(61)));

        // 巨像しかいなければ、対象を取るスペルは使えない
        g = NewGame();
        Put(g, 0, Row.Front, 3, Get(52));
        Assert.Empty(g.Targets(0, Get(61)));
    }

    // 呪禁巨像: スペルの影響をすべて受けない。全体ダメージの乱射・斉射も、焦土の破壊も効かない
    [Fact, Covers(52)]
    public void Untargetable_UnaffectedByAreaSpells()
    {
        var g = NewGame();
        var theirs = Put(g, 1, Row.Front, 0, Get(52));
        var mine = Put(g, 0, Row.Front, 3, Get(52));
        var other = Put(g, 1, Row.Rear, 0, V(3, 3, 5));
        Cast(g, 0, 67, Target.None); // 乱射
        Assert.Equal(9, theirs.Hp);
        Assert.Equal(9, mine.Hp);
        Assert.Equal(2, other.Hp); // ほかのユニットには当たる

        g = NewGame();
        theirs = Put(g, 1, Row.Front, 0, Get(52));
        mine = Put(g, 0, Row.Front, 3, Get(52));
        Cast(g, 0, 66, Target.None); // 斉射
        Assert.Equal(9, theirs.Hp);
        Assert.Equal(9, mine.Hp);

        g = NewGame();
        theirs = Put(g, 1, Row.Front, 0, Get(52));
        mine = Put(g, 0, Row.Front, 3, Get(52));
        var normal = Put(g, 1, Row.Front, 1, V(1, 1, 2));
        Cast(g, 0, 72, Target.None); // 焦土
        Assert.Same(theirs, g.At(1, Row.Front, 0));
        Assert.Same(mine, g.At(0, Row.Front, 3));
        Assert.Null(g.At(1, Row.Front, 1)); // ほかのユニットは破壊される
        Assert.Contains(normal.Card, g.Grave[1]);
    }

    // 呪禁巨像: 結界のユニットのダメージ軽減も効かない（受けるダメージはそのまま）
    [Fact, Covers(52)]
    public void Untargetable_NotAffectedByShieldReduction()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var colossus = Put(g, 0, Row.Front, 3, Get(52));
        var normal = Put(g, 0, Row.Front, 4, V(1, 1, 9));
        Cast(g, 0, 62, Target.None);
        g.Hurt(colossus, 3);
        g.Hurt(normal, 3);
        Assert.Equal(6, colossus.Hp); // 軽減されない
        Assert.Equal(7, normal.Hp); // 3-1=2
    }

    // ====================================================================
    // 崩地蟲
    // ====================================================================

    // 崩地蟲: プレイした時、ほかのすべてのユニット（自分のも）に2ダメージ。自分は無傷
    [Fact, Covers(54)]
    public void Quake_DamagesEveryOtherUnit()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 1, V(3, 3, 4));
        var weak = Put(g, 0, Row.Rear, 1, V(2, 2, 2));
        var b = Put(g, 1, Row.Front, 0, V(4, 4, 4));
        var c = Put(g, 1, Row.Rear, 2, V(2, 2, 2));
        var q = PlaceUnit(g, 0, Get(54), Row.Front, 0);
        Assert.Equal(2, a.Hp);
        Assert.Equal(2, b.Hp);
        Assert.Null(g.At(0, Row.Rear, 1)); // 自分の後衛も倒れる
        Assert.Contains(weak.Card, g.Grave[0]);
        Assert.Null(g.At(1, Row.Rear, 2));
        Assert.Contains(c.Card, g.Grave[1]);
        Assert.Equal(8, q.Hp);
        Assert.Equal(20, g.Life[0]);
        Assert.Equal(20, g.Life[1]);
    }

    // ====================================================================
    // 皇帝
    // ====================================================================

    // 皇帝: コストは盤面によって変わらない（7のまま）
    [Fact, Covers(55)]
    public void Emperor_CostIsFixed()
    {
        var g = NewGame();
        var h = Get(55);
        Assert.Equal(7, g.CostOf(0, h));
        Put(g, 0, Row.Front, 1, V(3, 3, 4));
        Put(g, 0, Row.Rear, 2, V(2, 2, 2));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        Assert.Equal(7, g.CostOf(0, h));
        Assert.Equal(7, g.CostOf(1, h));
    }

    // 皇帝: プレイした時、ほかの自分のユニットすべてをずっと +2/+2（相手と自分自身は対象外）
    [Fact, Covers(55)]
    public void Emperor_RalliesOtherOwnUnitsPermanently()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 1, V(3, 3, 4));
        var b = Put(g, 0, Row.Rear, 2, V(2, 2, 2));
        var e = Put(g, 1, Row.Front, 0, V(1, 1, 2));
        var k = PlaceUnit(g, 0, Get(55), Row.Front, 0);
        Assert.Equal((5, 6), (a.Atk, a.Hp));
        Assert.Equal((4, 4), (b.Atk, b.Hp));
        Assert.Equal(6, a.MaxHp);
        Assert.Equal((1, 2), (e.Atk, e.Hp));
        Assert.Equal((5, 6), (k.Atk, k.Hp));

        g.EndTurn(0); // ターンが過ぎても残る
        Assert.Equal((5, 6), (a.Atk, a.Hp));
    }

    // ====================================================================
    // 殲滅竜
    // ====================================================================

    // 殲滅竜: コストは盤面によって変わらない（9のまま）
    [Fact, Covers(56)]
    public void Doom_CostIsFixed()
    {
        var g = NewGame();
        var d = Get(56);
        Assert.Equal(9, g.CostOf(0, d));
        for (int c = 0; c < 4; c++) Put(g, 1, Row.Front, c, V(2, 2, 2));
        Put(g, 0, Row.Front, 5, V(3, 3, 4));
        Assert.Equal(9, g.CostOf(0, d));
    }

    // 殲滅竜: プレイした時、相手のユニットすべてと相手プレイヤーに5ダメージ（自分のユニットと自分自身は無傷）
    [Fact, Covers(56)]
    public void Doom_DamagesEnemyUnitsAndFace()
    {
        var g = NewGame();
        for (int c = 0; c < 4; c++) Put(g, 1, Row.Front, c, V(2, 2, 5));
        var tough = Put(g, 1, Row.Rear, 0, V(2, 2, 8));
        var mine = Put(g, 0, Row.Front, 5, V(3, 3, 4));
        var d = PlaceUnit(g, 0, Get(56), Row.Front, 0);
        for (int c = 0; c < 4; c++) Assert.Null(g.At(1, Row.Front, c));
        Assert.Equal(3, tough.Hp);
        Assert.Equal(4, mine.Hp);
        Assert.Equal(9, d.Hp);
        Assert.Equal(15, g.Life[1]); // 相手プレイヤーにも5ダメージ
        Assert.Equal(20, g.Life[0]);
    }

    // 殲滅竜: 本体へのダメージで決着がつく。【速攻】はないので、出したターンの戦闘では本体を攻撃できない
    [Fact, Covers(56)]
    public void Doom_CanFinishOpponentAndCannotAttackOnPlayTurn()
    {
        var g = NewGame();
        g.Life[1] = 5;
        PlaceUnit(g, 0, Get(56), Row.Front, 0);
        Assert.Equal(0, g.Winner);

        g = NewGame();
        PlaceUnit(g, 0, Get(56), Row.Front, 0);
        Assert.Equal(15, g.Life[1]);
        g.Battle(0);
        Assert.Equal(15, g.Life[1]); // 出したターンは攻撃しない
    }

    // ====================================================================
    // 天変地異
    // ====================================================================

    // 天変地異: 戦場のユニット（両者）1体につきコスト-1。0未満にならない
    [Fact, Covers(72)]
    public void Annihilate_CostDropsPerAnyUnit()
    {
        var g = NewGame();
        var a = Get(72);
        Assert.Equal(9, g.CostOf(0, a));
        Put(g, 0, Row.Front, 0, V(6, 6, 6));
        Put(g, 1, Row.Rear, 1, V(3, 3, 3));
        Put(g, 1, Row.Front, 2, V(2, 2, 2));
        Assert.Equal(6, g.CostOf(0, a));
        Assert.Equal(6, g.CostOf(1, a));

        g = NewGame();
        for (int c = 0; c < 6; c++)
        {
            Put(g, 0, Row.Front, c, V(1, 1, 2));
            Put(g, 1, Row.Front, c, V(1, 1, 2));
        }
        Assert.Equal(0, g.CostOf(0, a));
    }

    // 天変地異: すべてのユニットを破壊する。不滅の卵の怪物・脱皮獣の抜け殻は残る。墓地へ行くカードは墓地へ、撤退は手札へ
    [Fact, Covers(72)]
    public void Annihilate_DestroysAllExceptTokensLeftByDeath()
    {
        var g = NewGame();
        var big = V(6, 6, 6);
        var small = V(3, 3, 3);
        var egg = Get(25);
        var retreat = Get(14);
        Put(g, 0, Row.Front, 0, big);
        Put(g, 0, Row.Front, 4, Get(38));
        Put(g, 1, Row.Rear, 1, small);
        Put(g, 1, Row.Front, 2, egg);
        Put(g, 1, Row.Rear, 3, retreat);
        Cast(g, 0, 72, Target.None);

        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Rear, 1));
        Assert.Null(g.At(1, Row.Rear, 3));
        Assert.Same(CardPool.EggBeast, g.At(1, Row.Front, 2)!.Card);
        Assert.Equal(3, g.At(1, Row.Front, 2)!.Atk);
        Assert.Same(CardPool.Husk, g.At(0, Row.Front, 4)!.Card);
        Assert.Equal(2, g.CountUnits(0) + g.CountUnits(1)); // 残るのはトークン2体だけ
        Assert.Contains(big, g.Grave[0]);
        Assert.Contains(small, g.Grave[1]);
        Assert.Contains(egg, g.Grave[1]);
        Assert.Contains(retreat, g.Hand[1]);
        Assert.DoesNotContain(retreat, g.Grave[1]);
    }
}
