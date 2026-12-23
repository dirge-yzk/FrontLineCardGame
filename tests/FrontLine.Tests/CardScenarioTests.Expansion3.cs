using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 拡張2「信仰と略奪」のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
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

    // 修道院: 設置は相手のターン終了時にも消えない。自分のターン終了時、手札が3枚以下なら、カードを1枚引き、ライフを1回復する
    [Fact, Covers(101)]
    public void Monastery_StaysAndDrawsAndHealsWhenHandIsSmall()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Cast(g, 0, 101, Target.None);
        Assert.Equal(4, Get(101).Cost);
        g.Life[0] = 15;
        Hold(g, 0, V(1, 1, 1));
        g.EndTurn(0);
        Assert.Equal(2, g.Hand[0].Count); // 1枚 → 引いて2枚
        Assert.Equal(16, g.Life[0]); // 1回復
        g.Turn = 6;
        g.EndTurn(1);
        Assert.NotNull(g.InstallationOf(0)); // 相手のターン終了時にも残る
        Assert.Equal(16, g.Life[0]); // 相手のターン終了では働かない
        Hold(g, 0, V(1, 1, 1));
        g.Turn = 7;
        g.EndTurn(0);
        Assert.Equal(4, g.Hand[0].Count); // 3枚 → 引いて4枚（3枚以下は引く）
        Assert.Equal(17, g.Life[0]);
        g.Turn = 8;
        g.EndTurn(1);
        g.Turn = 9;
        g.EndTurn(0);
        Assert.Equal(4, g.Hand[0].Count); // 4枚なので引かない
        Assert.Equal(17, g.Life[0]); // 回復もしない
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

    // 大聖堂: 自分のユニットが破壊されるたびにカウンター。3つで手札に大天使を加え、設置は墓地へ。相手のユニットは数えない
    [Fact, Covers(102)]
    public void Cathedral_ThreeDeathsGiveSeraph()
    {
        var g = NewGame();
        Cast(g, 0, 102, Target.None);
        var e = Put(g, 1, Row.Front, 0, V(1, 1, 1));
        g.DamageUnit(new Pos(1, Row.Front, 0), 5);
        Assert.Equal(0, g.Counters[0]);
        Put(g, 0, Row.Front, 0, V(1, 1, 1));
        g.DamageUnit(new Pos(0, Row.Front, 0), 5);
        Assert.Equal(1, g.Counters[0]);
        Assert.NotNull(g.InstallationOf(0));
        for (int i = 1; i < 3; i++)
        {
            Put(g, 0, Row.Front, i, V(1, 1, 1));
            g.DamageUnit(new Pos(0, Row.Front, i), 5);
        }
        // 3個目が置かれても、処理の区切り（ここではターン終了時）まではそのまま。区切りで設置を破壊し、熾天使を加える
        Assert.Equal((3, 0), (g.Counters[0], g.Hand[0].Count));
        g.EndTurn(0);
        Assert.Contains(CardPool.Archangel, g.Hand[0]);
        Assert.Null(g.InstallationOf(0));
        Assert.Equal(0, g.Counters[0]);
        Assert.Equal(0, CardPool.Archangel.Cost);
        Assert.Equal("熾天使", CardPool.Archangel.Name);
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
        Assert.Equal(4, k.Atk);
        g.RemoveInstallation(0);
        g.Refresh();
        Assert.Equal(2, f.Atk);
    }

    // ====================================================================
    // 宗教
    // ====================================================================

    // 熾天使【二段攻撃】: 正面が空いていれば本体に2回。1回目で正面を倒せば、2回目は本体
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
        Assert.Equal(8, a.Hp); // 1回目は相手の攻撃なし

        // 1回目で倒れなければ、2回目はふつうの戦闘（相手の攻撃あり）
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

    // 黙示録: すべてのユニットをずっと +1/+0 してから、それぞれの攻撃力と同じダメージ。【禁呪】には効かない
    [Fact, Covers(105)]
    public void LastJudgment_DamagesByOwnAtk()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(5, 5, 4));
        var k = Put(g, 1, Row.Front, 1, Get(110));
        Cast(g, 0, 105, Target.None);
        Assert.Equal(1, a.Hp);  // 攻撃力1 → 2 にしてから2ダメージ
        Assert.Equal(2, a.Atk);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(4, k.Hp);
        Assert.Equal(4, k.Atk);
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

    // 聖歌隊: 同じ列のもう一方の段の自分のユニットは【先制攻撃】。聖歌隊が倒れると外れる
    [Fact, Covers(107)]
    public void Choir_GivesFirstStrikeToSameColumn()
    {
        // 前衛にいれば、同じ列の後衛に
        var h = NewGame();
        Put(h, 0, Row.Front, 0, Get(107));
        var rear = Put(h, 0, Row.Rear, 0, V(3, 3, 2));
        Assert.True(rear.Has(Keyword.FirstStrike));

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

    // 審問官: 戦闘で相手を倒すたび、ライフを2回復し、自分のダメージも2取り除く（相手のターンの攻撃でも）
    [Fact, Covers(108)]
    public void Inquisitor_HealsOnCombatKill()
    {
        var g = NewGame();
        var inq = Put(g, 0, Row.Front, 0, Get(108));
        Put(g, 1, Row.Front, 0, V(1, 2, 2));
        g.Turn = 6;
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(22, g.Life[0]);
        Assert.Equal(5, inq.Hp); // 2受けて、2取り除く

        // 奪われていれば、今いる側が回復する
        g = NewGame();
        g.Put(0, Row.Front, 0, new Unit(Get(108), 5, 1, 0));
        Put(g, 1, Row.Front, 0, V(1, 2, 2));
        g.Battle(0);
        Assert.Equal((22, 20), (g.Life[0], g.Life[1]));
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

    // 焼き討ち: 対象なし。相手の設置があれば墓地に置き、なければ相手に2ダメージ。どちらでも1枚引く（自分の設置は数えない）
    [Fact, Covers(113)]
    public void Burn_DestroysInstallationOrDamagesFace()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        g.Spells.Add(new SpellOnField(1, 4, Get(101)));
        Assert.Equal([Target.None], g.Targets(0, Get(113)));
        Cast(g, 0, 113, Target.None);
        Assert.Null(g.InstallationOf(1));
        Assert.Contains(Get(101), g.Grave[1]);
        Assert.Equal(20, g.Life[1]); // 設置があったので、ダメージは与えない
        Assert.Single(g.Hand[0]);

        // 相手の設置がなければ、相手に2ダメージ
        Cast(g, 0, 113, Target.None);
        Assert.Equal(18, g.Life[1]);
        Assert.Equal(2, g.Hand[0].Count);

        // 自分の設置は数えない：相手に2ダメージで、自分の設置は残る
        g = NewGame();
        StackDeck(g, 0, 3);
        g.Spells.Add(new SpellOnField(0, 4, Get(101)));
        Cast(g, 0, 113, Target.None);
        Assert.Equal(18, g.Life[1]);
        Assert.NotNull(g.InstallationOf(0));
        Assert.Single(g.Hand[0]);
    }

    // 銛投げ: 【射撃】【貫通】で【先制攻撃】を持たない。前衛同士の戦闘と同時に撃つ
    [Fact, Covers(115)]
    public void Harpooner_FiresWithFrontCombat()
    {
        var g = NewGame();
        var h = Get(115);
        Assert.True(h.Has(Keyword.Shooter) && h.Has(Keyword.Trample) && !h.Has(Keyword.FirstStrike));
        Put(g, 0, Row.Rear, 0, h);
        Put(g, 0, Row.Front, 0, V(1, 1, 3));
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 銛投げ: 後衛から撃って、倒して余ったダメージが同じ列の後衛、さらに余れば本体へ抜ける（貫通射撃）
    [Fact, Covers(115)]
    public void Harpooner_ShotPiercesThroughRearToFace()
    {
        // 2/3 の射撃：前衛(耐久1)に2 → 余り1が後衛(耐久3)へ。本体には届かない
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(115));
        Put(g, 1, Row.Front, 0, V(3, 0, 1));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 0, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(2, rear.Hp); // 3-1
        Assert.Equal(20, g.Life[1]);

        // 前衛がいない列：後衛がいても本体を攻撃する
        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(115));
        rear = Put(g, 1, Row.Rear, 0, V(3, 0, 1));
        g.Battle(0);
        Assert.Equal((1, 18), (rear.Hp, g.Life[1]));

        // 前衛から：相手の後衛(耐久1)に2 → 余り1が本体へ。間の前衛は受けない
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(115));
        var front = Put(g, 1, Row.Front, 0, V(3, 0, 1));
        Put(g, 1, Row.Rear, 0, V(3, 0, 1));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Rear, 0));
        Assert.Equal((1, 19), (front.Hp, g.Life[1]));

        // 前衛も後衛もいない列：2ダメージがそのまま本体へ
        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(115));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);
    }

    // 夜襲者: プレイした時、相手の設置を墓地へ。なければ正面に2ダメージ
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
        PlayUnit(g, 0, 116, Row.Rear, 0); // 後衛に出しても働く
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 艦砲: 前衛・後衛どちらでも、戦闘フェイズの初めに同じ列の相手の前衛に5、その両隣の前衛と同じ列の後衛に2
    [Fact, Covers(117)]
    public void Gunboat_HitsFrontAndSplashes()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(117));
        var front = Put(g, 1, Row.Front, 1, V(3, 0, 9));
        var left = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        var right = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        var rear = Put(g, 1, Row.Rear, 1, V(3, 0, 9));
        var diag = Put(g, 1, Row.Rear, 0, V(3, 0, 9)); // 後衛の隣には当たらない
        g.Battle(0);
        Assert.Equal(4, front.Hp);
        Assert.Equal((7, 7, 7, 9), (left.Hp, right.Hp, rear.Hp, diag.Hp));

        // 同じ列の前衛がいなくても、後衛と両隣には当たる。前衛にいても働く
        g = NewGame();
        Put(g, 0, Row.Front, 1, Get(117));
        rear = Put(g, 1, Row.Rear, 1, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(7, rear.Hp);
    }

    // 海中の恐怖: プレイした時、正面を破壊して今の攻撃力を加える（耐久力は加えない。【禁呪】も呑める）。正面が空いていれば何もしない
    [Fact, Covers(119)]
    public void Leviathan_DevoursFrontAndTakesBaseStats()
    {
        var g = NewGame();
        var e = Put(g, 1, Row.Front, 0, Get(110)); // 聖騎士 4/4【禁呪】
        e.Hp = 1;
        var d = PlaceUnit(g, 0, Get(119), Row.Front, 0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal((7, 5, 5), (d.Atk, d.Hp, d.MaxHp)); // 3/5 に攻撃力4

        g = NewGame();
        Put(g, 1, Row.Front, 1, V(3, 3, 3));
        d = PlaceUnit(g, 0, Get(119), Row.Front, 0);
        Assert.Equal((3, 5), (d.Atk, d.Hp));
        Assert.NotNull(g.At(1, Row.Front, 1));

        g = NewGame(); // 後衛に出しても働く
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        d = PlaceUnit(g, 0, Get(119), Row.Rear, 0);
        Assert.Equal((6, 5), (d.Atk, d.Hp));
        Assert.Null(g.At(1, Row.Front, 0));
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
        Assert.Equal(5, k.Hp);        // 正面とは戦う
    }

    // 設置はお互いに1枚ずつ：設置を出すと、自分の前の設置だけが墓地へ。相手の設置は残る
    [Fact, Covers(112), Covers(101)]
    public void Installation_OneEach_PlayingOneReplacesOnlyOwn()
    {
        // 相手の設置（修道院）は残り、両方が場に並ぶ
        var g = NewGame();
        g.Spells.Add(new SpellOnField(1, 4, Get(101)));
        Cast(g, 0, 112, Target.None);
        Assert.Same(Get(101), g.InstallationOf(1)!.Value.Card);
        Assert.Empty(g.Grave[1]);
        Assert.Same(Get(112), g.InstallationOf(0)!.Value.Card);
        Assert.Equal(2, g.Spells.Count);

        // 自分の設置も墓地へ（建て替え）
        g = NewGame();
        g.Spells.Add(new SpellOnField(0, 4, Get(101)));
        Cast(g, 0, 112, Target.None);
        Assert.Contains(Get(101), g.Grave[0]);
        Assert.Same(Get(112), g.InstallationOf(0)!.Value.Card);
        Assert.Single(g.Spells);

        // 両方にある時に相手が出し直すと、相手の前のものだけが墓地へ
        g = NewGame();
        g.Spells.Add(new SpellOnField(0, 4, Get(101)));
        g.Spells.Add(new SpellOnField(1, 4, Get(112)));
        Cast(g, 1, 112, Target.None);
        Assert.Same(Get(101), g.InstallationOf(0)!.Value.Card);
        Assert.Empty(g.Grave[0]);
        Assert.Equal([Get(112)], g.Grave[1]);
        Assert.Equal(2, g.Spells.Count);
    }
}
