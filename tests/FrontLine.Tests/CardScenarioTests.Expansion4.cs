using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第四弾「遊牧・城塞」（候補23枚）のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。列0は最初に置いた列で、【側面攻撃】は列0から遠い相手を選ぶ。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 【側面攻撃】
    // ====================================================================

    // 側面攻撃: 同じ列と両隣の列の相手の前衛のうち、列0から最も遠いものを攻撃する。正面以外なら反撃を受けない
    [Fact, Covers(124)]
    public void Flank_AttacksFarthestWithoutCounter()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 1, Get(124)); // 馬賊 2/3
        var front = Put(g, 1, Row.Front, 1, V(3, 3, 5));
        var side = Put(g, 1, Row.Front, 2, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal(3, side.Hp);
        Assert.Equal(5, front.Hp);
        Assert.Equal(3, u.Hp); // 反撃なし
        Assert.Equal(20, g.Life[1]);

        // 正面だけなら正面と戦う（反撃あり）
        g = NewGame();
        u = Put(g, 0, Row.Front, 1, Get(124));
        front = Put(g, 1, Row.Front, 1, V(3, 1, 5));
        Put(g, 1, Row.Front, 0, V(3, 1, 5)); // 列0は正面より近いので選ばない
        g.Battle(0);
        Assert.Equal(3, front.Hp);
        Assert.Equal(2, u.Hp);

        // 列0にいて、両隣が同じ遠さ：正面を攻撃。正面が空いていれば本体
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(124));
        Put(g, 1, Row.Front, -1, V(3, 1, 5));
        Put(g, 1, Row.Front, 1, V(3, 1, 5));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);

        // 攻撃した相手が【側面攻撃】を持っていれば、反撃を受ける
        g = NewGame();
        u = Put(g, 0, Row.Front, 1, Get(124));
        var other = Put(g, 1, Row.Front, 2, Get(124)); // 馬賊 2/3
        g.Battle(0);
        Assert.Equal(1, other.Hp);
        Assert.Equal(1, u.Hp);
    }

    // 狼乗り: 【速攻】なので、出したターンに側面攻撃で本体まで届く
    [Fact, Covers(126)]
    public void WolfRider_ChargesWithFlank()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 5, V(3, 1, 5)); // 遠くの列
        PlaceUnit(g, 0, Get(126), Row.Front, 4);
        g.Battle(0);
        Assert.Equal(2, g.At(1, Row.Front, 5)!.Hp); // 列5は列4より遠いので、そこを攻撃
    }

    // 隼: 【側面攻撃】【先制攻撃】。先に倒すので反撃も受けない
    [Fact, Covers(129)]
    public void Falcon_FlanksWithFirstStrike()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 1, Get(129)); // 3/4
        Put(g, 1, Row.Front, 1, V(3, 4, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 1));
        Assert.Equal(4, u.Hp);
    }

    // 大汗: 【側面攻撃】【貫通】。余りは攻撃した列の後衛へ、さらに本体へ
    [Fact, Covers(130)]
    public void GreatKhan_FlankTramplesThroughThatColumn()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 1, Get(130)); // 5/6
        Put(g, 1, Row.Front, 2, V(3, 1, 2));
        Put(g, 1, Row.Rear, 2, V(3, 1, 2));
        Put(g, 1, Row.Rear, 1, V(3, 1, 9)); // 正面の列の後衛には行かない
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 2));
        Assert.Null(g.At(1, Row.Rear, 2));
        Assert.Equal(9, g.At(1, Row.Rear, 1)!.Hp);
        Assert.Equal(19, g.Life[1]);
    }

    // 騎射: 後衛から、同じ列と両隣の列の前衛のうち列0から最も遠いものを撃つ。本体は撃たない
    [Fact, Covers(125)]
    public void MountedArcher_ShootsFarthestFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(125)); // 弓騎兵 3/2
        var front = Put(g, 1, Row.Front, 1, V(3, 0, 9));
        var side = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(6, side.Hp);
        Assert.Equal(9, front.Hp);

        g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(125));
        Put(g, 1, Row.Front, 4, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // ====================================================================
    // 猟犬を出すカード・遊牧のほか
    // ====================================================================

    // 牧童: プレイした時、両隣の列の空いている前衛に猟犬
    [Fact, Covers(121)]
    public void Herder_SummonsHoundsBeside()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        PlaceUnit(g, 0, Get(121), Row.Front, 0);
        Assert.Equal("猟犬", g.At(0, Row.Front, -1)!.Card.Name);
        Assert.NotEqual("猟犬", g.At(0, Row.Front, 1)!.Card.Name); // 埋まっている列には出ない
    }

    // 遠征: 対象の自分の前衛の両隣に猟犬、1枚引く。後衛は対象にならない
    [Fact, Covers(122)]
    public void Expedition_SummonsAroundTargetAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, V(3, 3, 3));
        Put(g, 0, Row.Rear, 2, V(3, 3, 3));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, Get(122)));
        Cast(g, 0, 122, Target.Slot(Row.Front, 0));
        Assert.Equal("猟犬", g.At(0, Row.Front, -1)!.Card.Name);
        Assert.Equal("猟犬", g.At(0, Row.Front, 1)!.Card.Name);
        Assert.Single(g.Hand[0]);
    }

    // 荷下ろし: 手札をすべて捨て、同じ枚数引く。山札が足りなければデッキ切れのダメージとマナ
    [Fact, Covers(123)]
    public void Unload_RedrawsWholeHand()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var a = Hold(g, 0, V(2, 2, 2));
        var b = Hold(g, 0, V(3, 3, 3));
        var c = Hold(g, 0, V(4, 4, 4));
        Cast(g, 0, 123, Target.None);
        Assert.Equal(3, g.Hand[0].Count);
        Assert.DoesNotContain(a, g.Hand[0]);
        Assert.Contains(a, g.Grave[0]);
        Assert.Contains(b, g.Grave[0]);
        Assert.Contains(c, g.Grave[0]);

        g = NewGame();
        Hold(g, 0, V(2, 2, 2));
        Hold(g, 0, V(3, 3, 3));
        Cast(g, 0, 123, Target.None);
        Assert.Equal(17, g.Life[0]); // 1 + 2
        Assert.Equal(3, g.NextTurnMana[0]);
    }

    // 放牧: 相手のユニットを0/1の羊にする（持ち主はそのまま）。破壊ではないので、破壊された時の効果・【撤退】は働かない。【禁呪】は対象にならない
    [Fact, Covers(145)]
    public void Pasture_TurnsUnitIntoSheep()
    {
        var g = NewGame();
        StackDeck(g, 1, 3);
        var spy = Put(g, 1, Row.Front, 0, Get(86)); // 密使（破壊されたら1枚引く）
        Put(g, 1, Row.Rear, 0, Get(89)); // 落武者【撤退】
        Put(g, 1, Row.Front, 1, Get(110)); // 聖騎士【禁呪】
        Assert.DoesNotContain(Target.Slot(Row.Front, 1), g.Targets(0, Get(145)));
        Cast(g, 0, 145, Target.Slot(Row.Front, 0));
        var sheep = g.At(1, Row.Front, 0)!;
        Assert.Equal(("羊", 0, 1, 1), (sheep.Card.Name, sheep.Atk, sheep.Hp, sheep.Owner));
        Assert.Empty(g.Hand[1]); // 密使の1枚は引かない
        Cast(g, 0, 145, Target.Slot(Row.Rear, 0));
        Assert.Equal("羊", g.At(1, Row.Rear, 0)!.Card.Name);
        Assert.Empty(g.Hand[1]); // 【撤退】で手札に戻らない
        _ = spy;
    }

    // 物々交換: 手札からランダムに2枚捨て（足りなければある分だけ）、その後4枚引く
    [Fact, Covers(142)]
    public void Barter_DiscardsTwoThenDrawsFour()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var a = Hold(g, 0, V(2, 2, 2));
        Cast(g, 0, 142, Target.None);
        Assert.Equal(4, g.Hand[0].Count);
        Assert.Contains(a, g.Grave[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        for (int i = 0; i < 3; i++) Hold(g, 0, V(2, 2, 2));
        Cast(g, 0, 142, Target.None);
        Assert.Equal(5, g.Hand[0].Count);
        Assert.Equal(2, g.Grave[0].Count(c => c.IsVanilla));
    }

    // ====================================================================
    // 城塞
    // ====================================================================

    // 矢狭間: 同じ列に他の自分のユニットがいる間 +2/+0
    [Fact, Covers(136)]
    public void ArrowSlit_GrowsWhenColumnShared()
    {
        var g = NewGame();
        var slit = Put(g, 0, Row.Rear, 1, Get(136)); // 2/4
        Put(g, 0, Row.Front, 0, V(3, 3, 3));
        Assert.Equal(2, slit.Atk);
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Assert.Equal(4, slit.Atk);
    }

    // 補強: 対象の自分のユニットを +0/+4、1枚引く
    [Fact, Covers(133)]
    public void Reinforce_GrowsAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var u = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        Cast(g, 0, 133, Target.Slot(Row.Front, 0));
        Assert.Equal((3, 7, 7), (u.Atk, u.Hp, u.MaxHp));
        Assert.Single(g.Hand[0]);
    }

    // 石垣（隣の列 +0/+2）・櫓（同じ列 +0/+2）・射楼（同じ列 +3/+0）・城主（同じ列と隣の列 +1/+1）
    [Fact, Covers(134), Covers(135), Covers(137), Covers(141)]
    public void ColumnAuras()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(134)); // 石垣
        var same = Put(g, 0, Row.Rear, 0, V(3, 3, 3));
        var adj = Put(g, 0, Row.Rear, 1, V(3, 3, 3));
        Assert.Equal((3, 5), (same.Hp, adj.Hp));

        g = NewGame();
        var tower = Put(g, 0, Row.Rear, 0, Get(135)); // 櫓
        same = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        adj = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Assert.Equal((5, 3, 4), (same.Hp, adj.Hp, tower.Hp));

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(137)); // 射楼
        same = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        adj = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Assert.Equal((6, 3), (same.Atk, adj.Atk));

        g = NewGame();
        var lord = Put(g, 0, Row.Front, 0, Get(141)); // 城主 4/6
        same = Put(g, 0, Row.Rear, 0, V(3, 3, 3));
        adj = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        var far = Put(g, 0, Row.Front, 2, V(3, 3, 3));
        Assert.Equal((4, 4, 3, 4), (same.Atk, adj.Hp, far.Atk, lord.Atk));
    }

    // 体当たり: このターン、自分のユニットは戦闘で今の耐久力と同じダメージ（本体への攻撃も）。【禁呪】には効かない。1枚引く
    [Fact, Covers(138)]
    public void BodySlam_DealsHpInCombat()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, V(3, 1, 6));
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        Put(g, 0, Row.Front, 1, V(3, 1, 5));
        Put(g, 0, Row.Front, 2, Get(110)); // 聖騎士 4/4【禁呪】
        var e2 = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        Cast(g, 0, 138, Target.None);
        Assert.Single(g.Hand[0]);
        Put(g, 0, Row.Front, 3, V(3, 1, 5)); // 後から出したユニットには効かない
        g.Battle(0);
        Assert.Equal(3, e.Hp);
        Assert.Equal(14, g.Life[1]); // 5 + 1
        Assert.Equal(5, e2.Hp);

        // 次の自分のターンにも効く（場にある限り。複製にも引き継ぐ）
        g = g.Clone();
        g.Turn = 7;
        g.Battle(0);
        Assert.Equal(0, g.At(1, Row.Front, 0)?.Hp ?? 0);

        // 寝返りで奪ったユニット（持ち主は相手）にも、今いる側の体当たりが効く
        g = NewGame();
        StackDeck(g, 0, 3);
        var stolen = new Unit(V(3, 1, 6), 6, 1, 0);
        g.Put(0, Row.Front, 0, stolen);
        g.Refresh();
        e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        Cast(g, 0, 138, Target.None);
        g.Battle(0);
        Assert.Equal(3, e.Hp);
    }

    // 大弩: 【射撃】【貫通】。前衛 → 後衛 → 本体の順に余りを送る。空いた列なら本体まで届く
    [Fact, Covers(139)]
    public void Ballista_PiercesToRearAndFace()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(139)); // 2/6
        Put(g, 1, Row.Front, 0, V(3, 0, 1));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 0, 2));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, rear.Hp);
        Assert.Equal(20, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(139));
        Put(g, 1, Row.Front, 1, V(3, 0, 1));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);

        // 体当たりを受けていれば耐久6で撃つ
        g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Rear, 0, Get(139));
        Put(g, 1, Row.Front, 1, V(3, 0, 1));
        Cast(g, 0, 138, Target.None);
        g.Battle(0);
        Assert.Equal(14, g.Life[1]);
    }
}
