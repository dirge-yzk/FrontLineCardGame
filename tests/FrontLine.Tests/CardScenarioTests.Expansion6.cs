using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第六弾「道化と狂気」（候補）のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。
/// </summary>
public partial class CardScenarioTests
{
    // 道化師: 前衛にプレイした時、正面の相手の前衛と攻撃力を入れ替える（耐久はそのまま）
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

    // 玉乗り: 攻撃した後、外側へ1列移る。列0では移らない。埋まっていれば移らない
    [Fact, Covers(175)]
    public void BallRider_MovesOutwardAfterAttack()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 1, Get(175));
        g.Battle(0);
        Assert.Same(u, g.At(0, Row.Front, 2));
        Assert.Equal(18, g.Life[1]);

        g = NewGame();
        u = Put(g, 0, Row.Front, 0, Get(175));
        g.Battle(0);
        Assert.Same(u, g.At(0, Row.Front, 0));

        g = NewGame();
        u = Put(g, 0, Row.Front, -1, Get(175));
        Put(g, 0, Row.Front, -2, V(1, 0, 5));
        g.Battle(0);
        Assert.Same(u, g.At(0, Row.Front, -1));

        // 攻撃していない（出したターンで、正面が空き）なら移らない
        g = NewGame();
        u = Put(g, 0, Row.Front, 1, Get(175), played: 5);
        g.Battle(0);
        Assert.Same(u, g.At(0, Row.Front, 1));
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
        Assert.Equal(1, u.Hp);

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
        Assert.Equal(13, g.Life[1]);
        Assert.Same(u, g.At(1, Row.Front, 0));
        g.DamageUnit(new Pos(1, Row.Front, 0), 5);
        Assert.Contains(Get(177), g.Grave[0]);
    }

    // 生き人形: 受けたダメージを、今いる側のプレイヤーも受ける（戦闘とスペル）
    [Fact, Covers(178)]
    public void LivingDoll_SharesDamageWithSide()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(178));
        Put(g, 1, Row.Front, 0, V(3, 3, 9));
        g.Battle(0);
        Assert.Equal(17, g.Life[0]);
        Assert.Equal(20, g.Life[1]);

        g = NewGame();
        var u = Put(g, 1, Row.Front, 0, Get(178));
        g.Hurt(u, 2);
        Assert.Equal(18, g.Life[1]);

        // 本体へのダメージで片付けが走っても（共生獣）、スペルのダメージで落ちない
        g = NewGame();
        Put(g, 1, Row.Front, 1, Get(50));
        Put(g, 1, Row.Front, 0, Get(178));
        Assert.True(g.DamageUnit(new Pos(1, Row.Front, 0), 9));
        Assert.Null(g.At(1, Row.Front, 0));

        // 【疫病】の -X/-X はダメージではない
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(160));
        Put(g, 1, Row.Front, 0, Get(178));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 人間大砲: 後衛から前進した時、相手に6ダメージを与えて自分を破壊する。前衛に出しても撃たない
    [Fact, Covers(179)]
    public void HumanCannon_FiresOnAdvance()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(179));
        g.EndTurn(0);
        Assert.Equal(14, g.Life[1]);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(Get(179), g.Grave[0]);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(179));
        g.EndTurn(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 軽業師: 正面を飛び越えて同じ列の後衛を攻撃する（後衛からは反撃、正面からはなし）。後衛がいなければ本体
    [Fact, Covers(180)]
    public void Acrobat_VaultsToRear()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(180));
        var f = Put(g, 1, Row.Front, 0, V(3, 5, 5));
        var b = Put(g, 1, Row.Rear, 0, V(3, 1, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal(5, f.Hp);
        Assert.Equal(1, u.Hp); // 後衛の反撃 1
        Assert.Equal(20, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(180));
        Put(g, 1, Row.Front, 0, V(3, 5, 5));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
        Assert.NotNull(g.At(0, Row.Front, 0));
    }

    // 不死の棺: 持ち主の場で破壊されたら、相手の同じ列の空き（前衛、埋まっていれば後衛）に出て相手のユニットになる
    [Fact, Covers(181)]
    public void UndyingCoffin_DefectsOnDeath()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(181));
        g.DamageUnit(new Pos(0, Row.Front, 0), 9);
        var n = g.At(1, Row.Front, 0)!;
        Assert.Equal("不死の棺", n.Card.Name);
        Assert.Equal((0, 5), (n.Owner, n.Hp));
        Assert.DoesNotContain(Get(181), g.Grave[0]);
        // 相手の場で破壊されたら、持ち主の墓地へ（戻らない）
        g.DamageUnit(new Pos(1, Row.Front, 0), 9);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(Get(181), g.Grave[0]);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(181));
        Put(g, 1, Row.Front, 0, V(1, 0, 5));
        g.DamageUnit(new Pos(0, Row.Front, 0), 9);
        Assert.Equal("不死の棺", g.At(1, Row.Rear, 0)!.Card.Name);
    }

    // 写し鏡: 対象の相手の前衛と同じ攻撃力と耐久力（残り）の鏡像を正面に出す
    [Fact, Covers(182)]
    public void MirrorSpell_CopiesStats()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, Get(169)); // 暴徒 6/6【速攻】
        g.Hurt(e, 2);
        Cast(g, 0, 182, Target.Column(0));
        var m = g.At(0, Row.Front, 0)!;
        Assert.Equal((6, 4), (m.Atk, m.Hp));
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

    // 時間の巻き戻し: ダメージと強化・弱体化（【疫病】を含む）をなくす。常在効果は残る。【禁呪】には効かない。1枚引く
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

    // 時間からの影: 対象を除外して時空装置を置く。置かれた側のターン終了時に、元のユニットが新しく戻る
    [Fact, Covers(185)]
    public void ShadowOutOfTime_ExilesUntilTurnEnd()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 4, 4));
        g.Hurt(e, 2);
        g.GrowUnit(e, 1);
        Cast(g, 0, 185, Target.Slot(Row.Front, 0));
        var d = g.At(1, Row.Front, 0)!;
        Assert.Equal("時空装置", d.Card.Name);
        // 時空装置はダメージを受けない
        Put(g, 0, Row.Front, 0, V(3, 5, 5));
        g.Battle(0);
        Assert.Same(d, g.At(1, Row.Front, 0));
        g.EndTurn(0); // 使った側のターン終了では戻らない
        Assert.Same(d, g.At(1, Row.Front, 0));
        g.Turn = 6;
        g.EndTurn(1);
        var back = g.At(1, Row.Front, 0)!;
        Assert.Equal((4, 4, 1), (back.Atk, back.Hp, back.Owner));
        Assert.Empty(g.Grave[1]);

        // 複製しても預かったカードを持っている
        g = NewGame();
        Put(g, 1, Row.Front, 0, V(3, 4, 4));
        Cast(g, 0, 185, Target.Slot(Row.Front, 0));
        var c = g.Clone();
        c.Turn = 6;
        c.EndTurn(1);
        Assert.Equal(4, c.At(1, Row.Front, 0)!.Atk);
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

    // 異界の捕食者: ユニットとは相手の耐久力で戦う。本体にはふつうの攻撃力
    [Fact, Covers(188)]
    public void Predator_MatchesHp()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(188));
        Put(g, 1, Row.Front, 0, V(5, 1, 9));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(5, u.Hp);

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(188));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);

        // 反撃も相手の耐久力
        g = NewGame();
        var a = Put(g, 0, Row.Front, 0, V(5, 2, 7));
        Put(g, 1, Row.Front, 0, Get(188));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 落とし子: プレイした時、攻撃力・耐久力を場で最も高い値にする（自分のユニットも数える）。【疫病】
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

    // 時空の神: カードの効果の「隣の列」がすべての列になる（城主・伍長・側面攻撃・牧童）。置ける列は変わらない
    [Fact, Covers(190)]
    public void TimeGod_MakesAllColumnsAdjacent()
    {
        var g = NewGame();
        var far = Put(g, 0, Row.Front, 3, V(3, 2, 2));
        Put(g, 0, Row.Front, 2, V(1, 0, 1));
        Put(g, 0, Row.Front, 1, V(1, 0, 1));
        Put(g, 0, Row.Rear, 0, Get(141)); // 城主：同じ列と隣の列 +1/+1
        Assert.Equal(2, far.Atk);
        Put(g, 0, Row.Rear, 1, Get(190));
        Assert.Equal((3, 3), (far.Atk, far.Hp));
        Assert.Equal(new[] { -1, 0, 1, 2, 3, 4 }, g.LegalCols()); // 置ける列は今までどおり

        // 【側面攻撃】：相手の前衛すべての中から、列0から最も遠いもの
        g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(190));
        var wolf = Put(g, 0, Row.Front, 0, Get(126)); // 狼乗り【側面攻撃】
        var e = Put(g, 1, Row.Front, -3, V(3, 1, 9));
        Put(g, 1, Row.Front, -2, V(1, 0, 1));
        Put(g, 1, Row.Front, -1, V(1, 0, 1));
        g.Battle(0);
        Assert.Equal(9 - wolf.Atk, e.Hp);
    }

    // 深海の王: すべてのユニットの攻撃力は、耐久力（残り）を超えない。場を離れれば戻る
    [Fact, Covers(191)]
    public void DeepKing_CapsAtkByHp()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, V(3, 7, 3));
        var k = Put(g, 0, Row.Rear, 0, Get(191));
        Assert.Equal(3, e.Atk);
        g.Hurt(e, 1);
        Assert.Equal(2, e.Atk);
        Assert.Equal(6, k.Atk);
        g.DamageUnit(new Pos(0, Row.Rear, 0), 9);
        g.Refresh();
        Assert.Equal(7, e.Atk);
    }

    // 眠れる神: コストがターン数だけ少ない（最低1）。他のユニットすべて -2/-0。【貫通】
    [Fact, Covers(192)]
    public void SleepingGod_CheaperAndWeakensOthers()
    {
        var g = NewGame(7);
        Assert.Equal(13, g.CostOf(0, Get(192)));
        g.Turn = 30;
        Assert.Equal(1, g.CostOf(0, Get(192)));
        g = NewGame();
        var a = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        var e = Put(g, 1, Row.Front, 0, V(3, 1, 3));
        var s = Put(g, 0, Row.Front, 0, Get(192));
        Assert.Equal((1, 0, 10), (a.Atk, e.Atk, s.Atk));
        Assert.True(s.Has(Keyword.Trample));
    }

    // 「他の」を外したカードは、自分自身も強化・弱体化・ダメージを受け、場では元の値になる
    [Fact, Covers(135), Covers(141), Covers(48), Covers(54), Covers(55)]
    public void SelfIncludedAuras_RestoreOriginalStats()
    {
        var g = NewGame();
        var tower = Put(g, 0, Row.Rear, 0, Get(135)); // 櫓 1/2 +0/+2
        Assert.Equal((1, 4), (tower.Atk, tower.Hp));
        var lord = Put(g, 0, Row.Front, 1, Get(141)); // 城主 3/5 +1/+1
        Assert.Equal((4, 6), (lord.Atk, lord.Hp));
        var gen = Put(g, 0, Row.Front, 3, Get(48)); // 将軍 4/6 前衛で +1/+0
        Assert.Equal(5, gen.Atk);

        g = NewGame();
        var emp = PlaceUnit(g, 0, Get(55), Row.Front, 0); // 皇帝 3/4 +2/+2
        Assert.Equal((5, 6), (emp.Atk, emp.Hp));
        var quake = PlaceUnit(g, 0, Get(54), Row.Front, 1); // 崩地蟲 6/10 に自分も2ダメージ
        Assert.Equal(8, quake.Hp);
        Assert.Equal(4, emp.Hp);
    }

    // キーワード能力の表示用の一覧に、すべてのキーワードが載っている（足し忘れを防ぐ）
    [Fact]
    public void KeywordHelp_ListsEveryKeyword()
    {
        foreach (var k in Enum.GetValues<Keyword>().Where(k => k != Keyword.None))
            Assert.Contains(KeywordHelp.All, h => h.Flag == k);
        Assert.Contains(KeywordHelp.For(Get(152)), h => h.Name == "維持コスト"); // 剣客【維持コスト2】
        Assert.Contains(KeywordHelp.For(Get(170)), h => h.Name == "二段攻撃"); // 狂人
        // 能力を持たないユニットとトークンは【能力なし】
        Assert.Equal("【能力なし】", V(3, 3, 3).Text);
        Assert.Contains(KeywordHelp.For(V(3, 3, 3)), h => h.Name == "能力なし");
        Assert.Equal("【能力なし】", CardPool.Sheep.Text);
        Assert.DoesNotContain(KeywordHelp.For(Get(152)), h => h.Name == "能力なし");
    }

    // 第六弾は候補なので All には入らず、Everything と --sets=6 で使う
    [Fact]
    public void Expansion6_IsCandidateOnly()
    {
        Assert.All(CardPool.Expansion6, c => Assert.Equal(6, c.Set));
        Assert.DoesNotContain(CardPool.Expansion6[0], CardPool.All);
        Assert.Contains(CardPool.Expansion6[0], CardPool.Everything);
    }
}
