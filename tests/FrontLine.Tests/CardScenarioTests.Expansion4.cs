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
    [Fact, Covers(120), Covers(124)]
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
        var scout = Put(g, 1, Row.Front, 2, Get(120)); // 物見 1/2
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 2));
        Assert.Equal(2, u.Hp);
        _ = scout;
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
        var u = Put(g, 0, Row.Front, 1, Get(129)); // 3/5
        Put(g, 1, Row.Front, 1, V(3, 4, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 1));
        Assert.Equal(5, u.Hp);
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
        Put(g, 0, Row.Rear, 1, Get(125)); // 2/3
        var front = Put(g, 1, Row.Front, 1, V(3, 0, 9));
        var side = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(7, side.Hp);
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

    // 野営地: 自分のターン終了時、両隣の列の空いている前衛に猟犬（相手のターンには出さない）
    [Fact, Covers(127)]
    public void Camp_SummonsHoundsAtOwnTurnEnd()
    {
        var g = NewGame(6);
        Put(g, 0, Row.Front, 0, Get(127));
        g.EndTurn(1);
        Assert.Null(g.At(0, Row.Front, 1));

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(127));
        g.EndTurn(0);
        Assert.Equal("猟犬", g.At(0, Row.Front, -1)!.Card.Name);
        Assert.Equal("猟犬", g.At(0, Row.Front, 1)!.Card.Name);
    }

    // 族長: 自分のユニットがいる列1つにつき +1/+0
    [Fact, Covers(128)]
    public void Chieftain_GrowsPerOwnColumn()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(128)); // 3/4
        Assert.Equal(4, u.Atk);
        Put(g, 0, Row.Rear, 0, V(3, 3, 3)); // 同じ列は数えない
        Put(g, 0, Row.Rear, 1, V(3, 3, 3));
        Put(g, 0, Row.Front, 3, V(3, 3, 3));
        Put(g, 1, Row.Front, 2, V(3, 3, 3)); // 相手のユニットの列は数えない
        Assert.Equal(6, u.Atk);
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

    // 物々交換: 3枚引いて、手札からランダムに2枚捨てる
    [Fact, Covers(142)]
    public void Barter_DrawsThreeDiscardsTwo()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Hold(g, 0, V(2, 2, 2));
        Cast(g, 0, 142, Target.None);
        Assert.Equal(2, g.Hand[0].Count);
        Assert.Equal(2, g.Grave[0].Count(c => c.IsVanilla));
    }

    // ====================================================================
    // 城塞
    // ====================================================================

    // 石工: 同じ列のもう一方の段が空いていれば、石塁を出す
    [Fact, Covers(131)]
    public void Mason_BuildsRampartInColumn()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(131), Row.Front, 0);
        Assert.Equal("石塁", g.At(0, Row.Rear, 0)!.Card.Name);

        g = NewGame();
        PlaceUnit(g, 0, Get(131), Row.Rear, 0);
        Assert.Equal("石塁", g.At(0, Row.Front, 0)!.Card.Name);
    }

    // 跳ね橋・矢狭間: 同じ列に他の自分のユニットがいる間 +N/+0
    [Fact, Covers(132), Covers(136)]
    public void Drawbridge_ArrowSlit_GrowWhenColumnShared()
    {
        var g = NewGame();
        var bridge = Put(g, 0, Row.Front, 0, Get(132)); // 0/4
        var slit = Put(g, 0, Row.Rear, 1, Get(136));    // 2/4
        Assert.Equal((0, 2), (bridge.Atk, slit.Atk));
        Put(g, 0, Row.Rear, 0, V(3, 3, 3));
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Assert.Equal((3, 4), (bridge.Atk, slit.Atk));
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

    // 鉄壁: 自分のユニットは戦闘で今の耐久力と同じダメージ（本体への攻撃も）。【禁呪】には効かない
    [Fact, Covers(138)]
    public void IronWall_DealsHpInCombat()
    {
        var g = NewGame();
        FieldSpell(g, 0, 138);
        Put(g, 0, Row.Front, 0, V(3, 1, 6));
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        Put(g, 0, Row.Front, 1, V(3, 1, 5));
        Put(g, 0, Row.Front, 2, Get(110)); // 聖騎士 4/4【禁呪】
        var e2 = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(3, e.Hp);
        Assert.Equal(15, g.Life[1]);
        Assert.Equal(5, e2.Hp);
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

        // 鉄壁なら耐久6で撃つ
        g = NewGame();
        FieldSpell(g, 0, 138);
        Put(g, 0, Row.Rear, 0, Get(139));
        Put(g, 1, Row.Front, 1, V(3, 0, 1));
        g.Battle(0);
        Assert.Equal(14, g.Life[1]);
    }

    // 砲塔: ふつうの【射撃】。鉄壁なら耐久8で撃つ
    [Fact, Covers(140)]
    public void Turret_ShootsWithHpUnderIronWall()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(140));
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(8, e.Hp);

        g = NewGame();
        FieldSpell(g, 0, 138);
        Put(g, 0, Row.Rear, 0, Get(140));
        e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(1, e.Hp);
    }
}
