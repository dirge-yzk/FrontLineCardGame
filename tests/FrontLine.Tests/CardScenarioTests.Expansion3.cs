using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第三弾「宗教・海賊」のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番。プレイヤー1の戦闘は g.Turn = 6 にしてから g.Battle(1)）。
/// </summary>
public partial class CardScenarioTests
{
    private static void PlayUnit(Game g, int p, int no, Row row, int col)
    {
        var card = Hold(g, p, Get(no));
        g.Play(p, card, Target.Slot(row, col));
    }

    // ====================================================================
    // 設置
    // ====================================================================

    // 修道院: 設置は相手のターン終了時にも消えない。自分のターン終了時、手札が1枚以下なら1枚引く
    [Fact, Covers(101)]
    public void Monastery_StaysAndDrawsWhenHandIsSmall()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Cast(g, 0, 101, Target.None);
        Hold(g, 0, V(1, 1, 1));
        g.EndTurn(0);
        Assert.Equal(2, g.Hand[0].Count); // 1枚 → 引いて2枚
        g.Turn = 6;
        g.EndTurn(1);
        Assert.NotNull(g.InstallationOf(0)); // 相手のターン終了時にも残る
        g.Turn = 7;
        g.EndTurn(0);
        Assert.Equal(2, g.Hand[0].Count); // 2枚なので引かない
    }

    // 設置は1人1枚：新しく出すと、古いものは墓地へ（建て替え）。場のスペルとしてマナにも数える
    [Fact, Covers(101), Covers(112)]
    public void Installation_ReplacesOldOne()
    {
        var g = NewGame();
        Cast(g, 0, 101, Target.None);
        Cast(g, 0, 112, Target.None);
        Assert.Single(g.Spells);
        Assert.Equal("鬨の声", g.InstallationOf(0)!.Value.Card.Name);
        Assert.Contains(g.Grave[0], c => c.Name == "修道院");
    }

    // 大聖堂: 自分のユニットが破壊されるたびに祈り。3つで手札に大天使を加え、設置は墓地へ。相手のユニットは数えない
    [Fact, Covers(102)]
    public void Cathedral_ThreeDeathsGiveArchangel()
    {
        var g = NewGame();
        Cast(g, 0, 102, Target.None);
        var e = Put(g, 1, Row.Front, 0, V(1, 1, 1));
        g.DamageUnit(new Pos(1, Row.Front, 0), 5);
        Assert.Equal(0, g.Marks[0]);
        for (int i = 0; i < 3; i++)
        {
            Put(g, 0, Row.Front, i, V(1, 1, 1));
            g.DamageUnit(new Pos(0, Row.Front, i), 5);
        }
        Assert.Contains(CardPool.Archangel, g.Hand[0]);
        Assert.Null(g.InstallationOf(0));
        Assert.Equal(0, g.Marks[0]);
        Assert.Equal(0, CardPool.Archangel.Cost);
    }

    // 鬨の声: 自分の前衛すべて +1/+0。後衛と【禁呪】には効かない。墓地に置かれたら外れる
    [Fact, Covers(112)]
    public void WarCry_BuffsFronts()
    {
        var g = NewGame();
        var f = Put(g, 0, Row.Front, 0, V(1, 2, 2));
        var r = Put(g, 0, Row.Rear, 0, V(1, 2, 2));
        var k = Put(g, 0, Row.Front, 1, Get(110));
        Cast(g, 0, 112, Target.None);
        Assert.Equal(3, f.Atk);
        Assert.Equal(2, r.Atk);
        Assert.Equal(5, k.Atk);
        g.RemoveInstallation(0);
        g.Refresh();
        Assert.Equal(2, f.Atk);
    }

    // ====================================================================
    // 宗教
    // ====================================================================

    // 大天使【二段攻撃】: 正面が空いていれば本体に2回。1回目で正面を倒せば、2回目は本体
    [Fact, Covers(102)]
    public void Archangel_DoubleStrike()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, CardPool.Archangel);
        g.Battle(0);
        Assert.Equal(12, g.Life[1]);

        g = NewGame();
        var a = Put(g, 0, Row.Front, 0, CardPool.Archangel);
        Put(g, 1, Row.Front, 0, V(3, 3, 4));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(16, g.Life[1]);
        Assert.Equal(8, a.Hp); // 1回目は反撃なし

        // 1回目で倒れなければ、2回目はふつうの戦闘（反撃あり）
        g = NewGame();
        a = Put(g, 0, Row.Front, 0, CardPool.Archangel);
        Put(g, 1, Row.Front, 0, V(3, 5, 6));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(3, a.Hp);
        Assert.Equal(20, g.Life[1]);

        // 出したターンは本体を攻撃できない
        g = NewGame();
        Put(g, 0, Row.Front, 0, CardPool.Archangel, played: 5);
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // 巡礼: 1枚引く。自分の場に設置があれば、さらにライフを2回復
    [Fact, Covers(103)]
    public void Pilgrimage_DrawsAndHealsWithInstallation()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        g.Life[0] = 10;
        Cast(g, 0, 103, Target.None);
        Assert.Single(g.Hand[0]);
        Assert.Equal(10, g.Life[0]);
        Cast(g, 0, 101, Target.None);
        Cast(g, 0, 103, Target.None);
        Assert.Equal(12, g.Life[0]);
    }

    // 昇天: 相手のユニットを破壊し、その持ち主は攻撃力の分だけ回復する
    [Fact, Covers(104)]
    public void Ascension_DestroysAndOwnerHeals()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, V(5, 5, 9));
        Cast(g, 0, 104, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(25, g.Life[1]);
    }

    // 最後の審判: すべてのユニットに、それぞれの攻撃力と同じダメージ。【禁呪】には効かない
    [Fact, Covers(105)]
    public void LastJudgment_DamagesByOwnAtk()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(5, 5, 4));
        var k = Put(g, 1, Row.Front, 1, Get(110));
        Cast(g, 0, 105, Target.None);
        Assert.Equal(2, a.Hp);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(5, k.Hp);
    }

    // 殉教者: 破壊されたら、自分のライフを3回復
    [Fact, Covers(106)]
    public void Martyr_HealsOnDeath()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(106));
        g.DamageUnit(new Pos(0, Row.Front, 0), 5);
        Assert.Equal(23, g.Life[0]);
    }

    // 聖歌隊: 後衛にいる間、同じ列の自分の前衛は【先制攻撃】。聖歌隊が倒れると外れる
    [Fact, Covers(107)]
    public void Choir_GivesFirstStrikeToFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(107));
        var f = Put(g, 0, Row.Front, 0, V(3, 3, 2));
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        Assert.True(f.Has(Keyword.FirstStrike));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(2, f.Hp);

        g.DamageUnit(new Pos(0, Row.Rear, 0), 9);
        g.Refresh();
        Assert.False(f.Has(Keyword.FirstStrike));
    }

    // 異端審問官: 戦闘で相手を倒すたび2回復（相手のターンの反撃でも）
    [Fact, Covers(108)]
    public void Inquisitor_HealsOnCombatKill()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(108));
        Put(g, 1, Row.Front, 0, V(1, 1, 2));
        g.Turn = 6;
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(22, g.Life[0]);
    }

    // 贖罪者: 自分のライフが相手より少ない間、+2/+0【貫通】
    [Fact, Covers(109)]
    public void Penitent_StrongerWhileBehind()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(109));
        Assert.Equal(3, u.Atk);
        Assert.False(u.Has(Keyword.Trample));
        g.Life[0] = 10;
        g.Refresh();
        Assert.Equal(5, u.Atk);
        Assert.True(u.Has(Keyword.Trample));
    }

    // 聖騎士: 【禁呪】なのでスペルの対象にならない
    [Fact, Covers(110)]
    public void Paladin_IsUntargetable()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(110));
        Hold(g, 0, Get(59));
        Assert.Empty(g.Targets(0, Get(59)));
    }

    // ====================================================================
    // 海賊
    // ====================================================================

    // 焼き討ち: 相手の設置を墓地へ。または自分のユニットを相手ターンの終了時まで +2/+2。どちらでも1枚引く
    [Fact, Covers(113)]
    public void Burn_DestroysInstallationOrGrows()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        g.Spells.Add(new SpellOnField(1, 4, Get(101)));
        var u = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        var targets = g.Targets(0, Get(113));
        Assert.Contains(Target.Spell(0), targets);
        Assert.Contains(Target.Slot(Row.Front, 0), targets);
        Cast(g, 0, 113, Target.Spell(0));
        Assert.Null(g.InstallationOf(1));
        Assert.Single(g.Hand[0]);

        Cast(g, 0, 113, Target.Slot(Row.Front, 0));
        Assert.Equal(4, u.Atk);
        Assert.Equal(5, u.Hp);
        g.EndTurn(0);
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(2, u.Atk);
        Assert.Equal(3, u.Hp);
    }

    // 甲板長: 前衛にいる間、隣の列の自分の前衛は【速攻】（出したターンでも本体を攻撃できる）
    [Fact, Covers(114)]
    public void Bosun_GivesChargeToAdjacent()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(114));
        Put(g, 1, Row.Front, 0, V(9, 0, 9));
        Put(g, 0, Row.Front, 1, V(3, 3, 3), played: 5);
        Put(g, 0, Row.Front, 2, V(3, 3, 3), played: 5); // 隣ではない
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);
    }

    // 銛投げ: 【先制攻撃】を持たない射撃。前衛同士の戦闘と同時に撃つ
    [Fact, Covers(115)]
    public void Harpooner_FiresWithFrontCombat()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(115));
        Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 夜襲者: 前衛にプレイした時、相手の設置を墓地へ。なければ正面に2ダメージ
    [Fact, Covers(116)]
    public void NightRaider_BurnsInstallationOrHitsFacing()
    {
        var g = NewGame();
        g.Spells.Add(new SpellOnField(1, 4, Get(101)));
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        PlayUnit(g, 0, 116, Row.Front, 0);
        Assert.Null(g.InstallationOf(1));
        Assert.Equal(4, e.Hp);

        g = NewGame();
        e = Put(g, 1, Row.Front, 0, V(3, 3, 4));
        PlayUnit(g, 0, 116, Row.Front, 0);
        Assert.Equal(2, e.Hp);
    }

    // 艦砲: 後衛から、戦闘フェイズの初めに同じ列の相手の後衛に2。いなければ本体に2
    [Fact, Covers(117)]
    public void Gunboat_HitsRearOrFace()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(117));
        var r = Put(g, 1, Row.Rear, 0, V(3, 1, 4));
        g.Battle(0);
        Assert.Equal(2, r.Hp);
        Assert.Equal(20, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(117));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);
    }

    // 大海魔: 前衛にいる間、隣の列の相手の前衛は攻撃できない（正面とはふつうに戦う）
    [Fact, Covers(118)]
    public void Kraken_HoldsAdjacentEnemyFronts()
    {
        var g = NewGame();
        var k = Put(g, 0, Row.Front, 1, Get(118));
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        Put(g, 1, Row.Front, 1, V(3, 2, 3));
        Put(g, 1, Row.Front, 2, V(3, 3, 3));
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal(20, g.Life[0]); // 隣の列の2体は本体を攻撃できない
        Assert.Equal(7, k.Hp);        // 正面とは戦う
    }
}
