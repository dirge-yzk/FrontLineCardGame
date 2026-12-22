using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 拡張5「狂気と道化」のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。
/// </summary>
public partial class CardScenarioTests
{
    // 道化師: プレイした時、正面の相手の前衛と攻撃力を入れ替える（耐久はそのまま）
    [Fact, Covers(173)]
    public void Clown_SwapsAtkWithFacing()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(5, 8, 8));
        var u = PlaceUnit(g, 0, Get(173), Row.Front, 0);
        Assert.Equal((8, 3), (u.Atk, u.Hp));
        Assert.Equal((3, 8), (e.Atk, e.Hp));
        // AI も入れ替えた後の攻撃で数える（永続の修正）
        Assert.Equal(8 + 3 * 0.6, FrontLine.Core.Ai.SearchAi.UnitValue(g, new Pos(0, Row.Front, 0), u), 6);

        g = NewGame(); // 後衛に出しても働く
        e = Put(g, 1, Row.Front, 0, V(5, 8, 8));
        u = PlaceUnit(g, 0, Get(173), Row.Rear, 0);
        Assert.Equal((8, 3), (u.Atk, e.Atk));
    }

    // 腹話術師: 1つ内側の同じ段の自分のユニットの攻撃力で戦う。列0では0
    [Fact, Covers(174)]
    public void Ventriloquist_UsesInnerAtk()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 6, 2));
        var r = Put(g, 0, Row.Front, 1, Get(174));
        var l = Put(g, 0, Row.Front, -1, Get(174));
        Assert.Equal((6, 6), (r.Atk, l.Atk));
        var z = Put(g, 0, Row.Rear, 0, Get(174));
        Assert.Equal(0, z.Atk);
        var far = Put(g, 0, Row.Front, 2, Get(174)); // 内側の腹話術師の攻撃力（6）
        Assert.Equal(6, far.Atk);
    }

    // 玉乗り: 自分のターン終了時、外側へ1列移る（攻撃していなくても）。列0では移らない。埋まっていれば移らない。相手のターン終了時には移らない
    [Fact, Covers(175)]
    public void BallRider_MovesOutwardAtOwnTurnEnd()
    {
        foreach (var row in new[] { Row.Front, Row.Rear })
        {
            var g = NewGame();
            var u = Put(g, 0, row, 1, Get(175));
            Put(g, 0, Row.Front, 3, V(1, 0, 5));
            Put(g, 0, Row.Rear, 3, V(1, 0, 5));
            g.Battle(0);
            Assert.Same(u, g.At(0, row, 1)); // 戦闘では移らない
            g.EndTurn(0);
            Assert.Same(u, g.At(0, Row.Front, 2)); // 後衛なら、移った先の列で前進する
            g.Turn++;
            g.EndTurn(1);
            Assert.Same(u, g.At(0, Row.Front, 2));
            g.Turn++;
            g.EndTurn(0);
            Assert.Same(u, g.At(0, Row.Front, 2)); // 埋まっている
        }
        var h = NewGame();
        var c = Put(h, 0, Row.Front, 0, Get(175));
        var left = Put(h, 0, Row.Front, -1, Get(175));
        h.EndTurn(0);
        Assert.Same(c, h.At(0, Row.Front, 0));
        Assert.Same(left, h.At(0, Row.Front, -2));
    }

    // 綱渡り: 列0から1列離れるごとに +1/+0（上限なし）
    [Fact, Covers(176)]
    public void Tightrope_GainsAtkByDistance()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 0, Get(176));
        var b = Put(g, 0, Row.Front, -1, Get(176));
        var c = Put(g, 0, Row.Front, 2, Get(176));
        var d = Put(g, 0, Row.Front, 3, Get(176));
        Assert.Equal((2, 3, 4, 5), (a.Atk, b.Atk, c.Atk, d.Atk));
        Assert.Equal(3, a.Hp + 0 * b.Hp);
    }

    // 妖刀: 攻撃した後、正面が空いていれば、そこへ移って相手のユニットになる（持ち主は変わらない）
    [Fact, Covers(177)]
    public void CursedBlade_DefectsAfterClearingFront()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(177));
        Put(g, 1, Row.Front, 0, V(3, 2, 3));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Same(u, g.At(1, Row.Front, 0));
        Assert.Equal(0, u.Owner);
        Assert.Equal(1, u.Hp); // 3-2

        // 倒しきれなければ移らない
        g = NewGame();
        u = Put(g, 0, Row.Front, 0, Get(177));
        Put(g, 1, Row.Front, 0, V(3, 1, 9));
        g.Battle(0);
        Assert.Same(u, g.At(0, Row.Front, 0));

        // 相手の場で破壊されたら、持ち主の墓地へ
        g = NewGame();
        u = Put(g, 0, Row.Front, 0, Get(177));
        g.Battle(0); // 正面は空いているので本体を攻撃し、相手の前衛へ移る
        Assert.Equal(15, g.Life[1]); // 20-5
        Assert.Same(u, g.At(1, Row.Front, 0));
        g.DamageUnit(new Pos(1, Row.Front, 0), 4);
        Assert.Contains(Get(177), g.Grave[0]);
    }

    // 人間大砲: 後衛から前進した時、相手に4ダメージを与える（自分は残る）。前衛に出しても撃たない。【撤退】
    [Fact, Covers(179)]
    public void HumanCannon_FiresOnAdvance()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(179));
        g.EndTurn(0);
        Assert.Equal(16, g.Life[1]);
        Assert.Same(Get(179), g.At(0, Row.Front, 0)!.Card);
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Same(Get(179), Assert.Single(g.Hand[0]));

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(179));
        g.EndTurn(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 軽業師: 自分の戦闘フェイズ開始時、同じ列の相手の後衛に2ダメージ。正面とはふつうに戦う
    [Fact, Covers(180)]
    public void Acrobat_StrikesRear()
    {
        foreach (var row in new[] { Row.Front, Row.Rear })
        {
            var g = NewGame();
            Put(g, 0, row, 0, Get(180));
            var b = Put(g, 1, Row.Rear, 0, V(3, 1, 3));
            var side = Put(g, 1, Row.Rear, 1, V(3, 1, 3));
            var f = Put(g, 1, Row.Front, 0, V(3, 0, 5));
            g.Battle(0);
            Assert.Equal((1, 3), (b.Hp, side.Hp));
            Assert.Equal(row == Row.Front ? 3 : 5, f.Hp);
            Assert.Equal(20, g.Life[1]);
        }
    }

    // 復活の棺: 破壊されたら墓地へ行き、相手（場の側から見て）の手札に1枚加わる。相手が出したものが破壊されれば、こちらの手札に加わる
    [Fact, Covers(181)]
    public void UndyingCoffin_GivesCopyToOpponentOnDeath()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(181));
        g.DamageUnit(new Pos(0, Row.Front, 0), 99);
        Assert.Equal(0, g.UnitCount());
        Assert.Contains(Get(181), g.Grave[0]);
        Assert.Same(Get(181), Assert.Single(g.Hand[1]));
        Assert.Empty(g.Hand[0]);

        g = NewGame();
        Put(g, 1, Row.Rear, 0, Get(181));
        g.Kill(new Pos(1, Row.Rear, 0));
        Assert.Same(Get(181), Assert.Single(g.Hand[0]));

        // 【成長】
        g = NewGame();
        var c = Put(g, 0, Row.Front, 0, Get(181));
        int hp = c.Hp;
        g.EndTurn(0);
        Assert.Equal(hp + c.Growth.Hp, c.Hp);
        Assert.True(c.Growth.Hp > 0);
    }

    // 火花: キーワード能力（【維持コスト:X】【成長】を含む）の有無にかかわらず、ダメージは1のまま
    [Fact, Covers(58)]
    public void Spark_DamageIsOneRegardlessOfKeywords()
    {
        foreach (int no in new[] { 152, 30, 181 })
        {
            var g = NewGame();
            var e = Put(g, 1, Row.Front, 0, Get(no));
            int hp = e.Hp;
            Cast(g, 0, 58, Target.Slot(Row.Front, 0));
            Assert.Equal(hp - 1, e.Hp);
        }
        var g2 = NewGame();
        var v = Put(g2, 1, Row.Front, 0, V(3, 3, 5));
        Cast(g2, 0, 58, Target.Slot(Row.Front, 0));
        Assert.Equal(4, v.Hp);
    }

    // 写し鏡: 対象の相手の前衛と同じ攻撃力と耐久力（残り）の鏡像を正面に出す
    [Fact, Covers(182)]
    public void MirrorSpell_CopiesStats()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, Get(169)); // 暴徒 6/7【速攻】
        g.Hurt(e, 2);
        Cast(g, 0, 182, Target.Column(0));
        var m = g.At(0, Row.Front, 0)!;
        Assert.Equal((6, 5), (m.Atk, m.Hp));
        Assert.False(m.Has(Keyword.Charge));
        Assert.True(m.Card.IsToken);
    }

    // 魂の天秤: 両プレイヤーのライフを入れ替える
    [Fact, Covers(183)]
    public void SoulScale_SwapsLife()
    {
        var g = NewGame();
        g.Life[0] = 5;
        g.Life[1] = 17;
        Cast(g, 0, 183, Target.None);
        Assert.Equal((17, 5), (g.Life[0], g.Life[1]));
    }

    // 時間の逆行: ダメージと強化・弱体化（【衰弱】を含む）をなくす。常在効果は残る。【禁呪】には効かない。1枚引く
    [Fact, Covers(184)]
    public void Rewind_ResetsModifiers()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var a = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        var e = Put(g, 1, Row.Front, 0, V(3, 4, 4));
        g.GrowUnit(a, 2);
        g.Hurt(a, 3);
        g.Weaken(e, 2, 2);
        Put(g, 0, Row.Front, 1, Get(186)); // 常在効果は残る（時の番人。Turn=5 で +1/+1）
        var k = Put(g, 1, Row.Front, 1, Get(52)); // 呪禁巨像【禁呪】
        g.Hurt(k, 3);
        int hand = g.Hand[0].Count;
        Cast(g, 0, 184, Target.None);
        Assert.Equal((3, 3), (a.Atk, a.Hp));
        Assert.Equal((4, 4), (e.Atk, e.Hp));
        Assert.Equal((3, 4), (g.At(0, Row.Front, 1)!.Atk, g.At(0, Row.Front, 1)!.Hp));
        Assert.Equal(5, k.Hp); // 8 - 3 のまま
        Assert.Equal(hand + 1, g.Hand[0].Count); // 1枚引いた（使ったスペルは手札から出ている）
    }

    // 時の番人: ターン5以上・10以上・15以上でそれぞれ +1/+1
    [Fact, Covers(186)]
    public void Timekeeper_GrowsWithTurns()
    {
        var g = NewGame(4);
        var u = Put(g, 0, Row.Front, 0, Get(186));
        Assert.Equal((2, 3), (u.Atk, u.Hp));
        g.StartTurn(); // ターン5
        Assert.Equal((3, 4), (u.Atk, u.Hp));
        g.Turn = 15;
        g.Refresh();
        Assert.Equal((5, 6), (u.Atk, u.Hp));
    }

    // 虚空: すべてのユニット（相手も）が【貫通】を持つ
    [Fact, Covers(187)]
    public void Void_GivesTrampleToAll()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(187));
        Put(g, 0, Row.Front, 0, V(3, 5, 5));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 2));
        Assert.True(e.Has(Keyword.Trample));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
    }

    // 頂点捕食者: 戦闘時、攻撃力が、戦う相手の耐久力と同じ値になる（元の値が変わるだけで、修正はその上に足す）
    [Fact, Covers(188)]
    public void Predator_AtkBecomesEnemyHp()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(188));
        Put(g, 1, Row.Front, 0, V(5, 1, 9));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal((9, 4), (u.Atk, u.Hp)); // 攻撃力は9のまま残る
        g.Turn += 2;
        g.Battle(0);
        Assert.Equal(11, g.Life[1]);

        // 正面にユニットがいなければ、変わらない
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(188));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);

        // 相手のターンの攻撃でも。修正（-3）は残るので、倒しきれない
        g = NewGame();
        var a = Put(g, 0, Row.Front, 0, V(5, 2, 7));
        var p = Put(g, 1, Row.Front, 0, Get(188));
        g.Weaken(p, 3, 0);
        g.Battle(0);
        Assert.Equal((4, 3), (p.Atk, p.Hp));
        Assert.Equal(3, a.Hp); // 7-(7-3)
    }

    // 落とし子: プレイした時、攻撃力・耐久力を場で最も高い値にする（自分のユニットも数える）。【衰弱】
    [Fact, Covers(189)]
    public void Spawn_CopiesHighestStats()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(3, 7, 2));
        Put(g, 0, Row.Front, 1, V(3, 1, 9));
        var u = PlaceUnit(g, 0, Get(189), Row.Front, 0);
        Assert.Equal((7, 9), (u.Atk, u.Hp));
        Assert.True(u.Has(Keyword.Plague));
    }

    // 眠れる神（22コスト）: コストがターン数だけ少ない（最低1）。他のユニットすべて -2/-0。【貫通】
    [Fact, Covers(192)]
    public void SleepingGod_CheaperAndWeakensOthers()
    {
        var g = NewGame(7);
        Assert.Equal(15, g.CostOf(0, Get(192))); // 22 - ターン7
        g.Turn = 22;
        Assert.Equal(1, g.CostOf(0, Get(192)));
        g = NewGame();
        var a = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 3));
        var s = Put(g, 0, Row.Front, 0, Get(192));
        Assert.Equal((1, 0, 10), (a.Atk, e.Atk, s.Atk));
        Assert.True(s.Has(Keyword.Trample));
    }

    // 「他の」を外したカードは、自分自身も強化・弱体化・ダメージを受け、場では元の値になる
    [Fact, Covers(135), Covers(48), Covers(54), Covers(55)]
    public void SelfIncludedAuras_RestoreOriginalStats()
    {
        var g = NewGame();
        var tower = Put(g, 0, Row.Rear, 0, Get(135)); // 櫓 1/2 +0/+2
        Assert.Equal((1, 4), (tower.Atk, tower.Hp));
        var gen = Put(g, 0, Row.Front, 3, Get(48)); // 将軍 4/6 +0/+2
        Assert.Equal((4, 8), (gen.Atk, gen.Hp));

        g = NewGame();
        var emp = PlaceUnit(g, 0, Get(55), Row.Front, 0); // 皇帝 4/4 +2/+2
        Assert.Equal((6, 6), (emp.Atk, emp.Hp));
        var quake = PlaceUnit(g, 0, Get(54), Row.Front, 1); // 崩地蟲 5/9 に自分も2ダメージ
        Assert.Equal(7, quake.Hp);
        Assert.Equal(4, emp.Hp);
    }

    // キーワード能力の表示用の一覧に、すべてのキーワードが載っている（足し忘れを防ぐ）
    [Fact]
    public void KeywordHelp_ListsEveryKeyword()
    {
        foreach (var k in Enum.GetValues<Keyword>().Where(k => k != Keyword.None))
            Assert.Contains(KeywordHelp.All, h => h.Flag == k);
        Assert.Contains(KeywordHelp.For(Get(152)), h => h.Name == "維持コスト"); // 剣客【維持コスト:3】
        Assert.Contains(KeywordHelp.For(Get(170)), h => h.Name == "二段攻撃"); // 狂人
        // 能力を持たないユニットとトークンは【能力なし】
        Assert.Equal("【能力なし】", V(3, 3, 3).Text);
        Assert.Contains(KeywordHelp.For(V(3, 3, 3)), h => h.Name == "能力なし");
        Assert.Equal("【能力なし】", CardPool.Sheep.Text);
        Assert.DoesNotContain(KeywordHelp.For(Get(152)), h => h.Name == "能力なし");
    }

    // 拡張5は16枚で確定し、ゲームに入れた
    [Fact]
    public void Expansion6_IsFinal()
    {
        Assert.Equal(16, CardPool.Expansion6.Count);
        Assert.All(CardPool.Expansion6, c => Assert.Equal(6, c.Set));
        Assert.All(CardPool.Expansion6, c => Assert.Contains(c, CardPool.All));
    }
}
