using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第七弾（候補21枚。docs/expansion-07.md）と、【装甲】【成長】の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 【装甲】【成長】
    // ====================================================================

    // 巡回機【装甲:2】：戦闘でも効果でも、受けるダメージを2軽減する。【衰弱】は軽減しない
    [Fact, Covers(207)]
    public void Armor_ReducesCombatAndEffectDamageButNotPlague()
    {
        var g = NewGame();
        var a = Put(g, 1, Row.Front, 0, Get(207)); // 4/5
        Put(g, 0, Row.Front, 0, V(3, 3, 9));
        g.Battle(0);
        Assert.Equal(4, a.Hp); // 3 - 2
        g.Hurt(a, 3);
        Assert.Equal(3, a.Hp);

        g = NewGame();
        a = Put(g, 1, Row.Front, 0, Get(207));
        Put(g, 0, Row.Front, 0, Get(160)); // 溝鼠 2/3【衰弱】
        g.Battle(0);
        Assert.Equal((2, 3), (a.Atk, a.Hp)); // 装甲で減らない
    }

    // 幼虫【成長:1】：自分のターン終了時だけ +1/+1。相手のターン終了時には育たない
    [Fact, Covers(209)]
    public void Growth_OnlyAtOwnTurnEnd()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Rear, 0, Get(209)); // 0/2
        var e = Put(g, 1, Row.Rear, 1, Get(209));
        g.EndTurn(0);
        Assert.Equal((1, 3), (u.Atk, u.Hp));
        Assert.Equal((0, 2), (e.Atk, e.Hp));
        Assert.True(Get(209).HasKeywordAbility);
    }

    // 蜉蝣【成長:-1】：自分のターン終了時に -1/-1。耐久が0になれば破壊される
    [Fact, Covers(211)]
    public void NegativeGrowth_Shrinks()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(211)); // 4/4
        g.EndTurn(0);
        Assert.Equal((3, 3), (u.Atk, u.Hp));
        u.Hp = 1;
        g.Turn = 5;
        g.EndTurn(0);
        Assert.Null(g.At(0, Row.Front, 0));
    }

    // 仔熊【成長:2】
    [Fact, Covers(216)]
    public void Cub_GrowsByTwo()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Rear, 0, Get(216)); // 1/1
        g.EndTurn(0);
        Assert.Equal((3, 3), (u.Atk, u.Hp));
    }

    // 森の祝福：【成長:1】を与えて1枚引く。カードの【成長】と足し合わせる。複製にも写る
    [Fact, Covers(210)]
    public void ForestBlessing_GrantsGrowthThatStacks()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var u = Put(g, 0, Row.Rear, 0, Get(209));
        Cast(g, 0, 210, Target.Slot(Row.Rear, 0));
        Assert.Single(g.Hand[0]);
        Assert.Equal(2, u.Growth);
        var c = g.Clone();
        Assert.Equal(2, c.At(0, Row.Rear, 0)!.Growth);
        g.EndTurn(0);
        Assert.Equal((2, 4), (u.Atk, u.Hp));
        g.ResetUnit(u);
        Assert.Equal(1, u.Growth);
    }

    // ====================================================================
    // 機械
    // ====================================================================

    // 突風：後衛が空いている相手の前衛だけを選べ、後衛に動かす。1枚引く
    [Fact, Covers(199)]
    public void Gust_PushesFrontToEmptyRear()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 1, Row.Front, 0, V(3, 3, 3));
        Put(g, 1, Row.Front, 1, V(3, 3, 3));
        Put(g, 1, Row.Rear, 1, V(3, 3, 3));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.Targets(0, Get(199)));
        Cast(g, 0, 199, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.NotNull(g.At(1, Row.Rear, 0));
        Assert.Single(g.Hand[0]);
    }

    // 突風：AI は、列を開ければ自分の前衛が相手を攻撃できて勝てる盤面で使う
    [Fact, Covers(199)]
    public void Gust_AiOpensLaneForLethal()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        g.Life[1] = 5;
        Put(g, 0, Row.Front, 0, V(5, 6, 6));
        Put(g, 1, Row.Front, 0, V(5, 1, 8));
        var gust = Hold(g, 0, Get(199));
        new SearchAi { Noise = 0 }.Play(g, 0, 1);
        Assert.DoesNotContain(gust, g.Hand[0]);
    }

    // 誘導電流：対象と、上下左右につながる相手のユニットに3ダメージ。離れたユニットと【禁呪】には伝わらない
    [Fact, Covers(200)]
    public void InducedCurrent_SpreadsOrthogonally()
    {
        var g = NewGame();
        var a = Put(g, 1, Row.Front, 0, V(3, 1, 9));
        var b = Put(g, 1, Row.Rear, 0, V(3, 1, 9));
        var c = Put(g, 1, Row.Front, 1, V(3, 1, 9));
        var d = Put(g, 1, Row.Rear, 2, V(3, 1, 9)); // 斜めの先（前衛1 から見て斜め）
        var w = Put(g, 1, Row.Front, -1, Get(218)); // 木霊【禁呪】
        var x = Put(g, 1, Row.Front, -2, V(3, 1, 9)); // 木霊の向こう
        Cast(g, 0, 200, Target.Slot(Row.Front, 0));
        Assert.Equal((6, 6, 6, 9, 4, 9), (a.Hp, b.Hp, c.Hp, d.Hp, w.Hp, x.Hp));
    }

    // 脱出口：自分のユニットすべてに【撤退】（破壊されたら手札へ）。トークンは手札に戻らない。1枚引く
    [Fact, Covers(201)]
    public void EscapeHatch_GrantsRetreat()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(209));
        Put(g, 0, Row.Front, 1, CardPool.Part);
        Cast(g, 0, 201, Target.None);
        Assert.Single(g.Hand[0]);
        g.Kill(new Pos(0, Row.Front, 0));
        g.Kill(new Pos(0, Row.Front, 1));
        Assert.Equal(2, g.Hand[0].Count);
        Assert.Contains(Get(209), g.Hand[0]);
    }

    // 狡猾な罠：相手が前衛にプレイしたユニットに3ダメージを与えて墓地へ。後衛と、トークンを出すだけの時は働かない
    [Fact, Covers(202)]
    public void CunningTrap_HitsFrontPlay()
    {
        var g = NewGame();
        Cast(g, 0, 202, Target.None);
        g.Turn = 6;
        var r = PlaceUnit(g, 1, V(3, 3, 5), Row.Rear, 0);
        Assert.Equal(5, r.Hp);
        Assert.NotNull(g.InstallationOf(0));
        var f = PlaceUnit(g, 1, V(3, 3, 5), Row.Front, 0);
        Assert.Equal(2, f.Hp);
        Assert.Null(g.InstallationOf(0));
        Assert.Contains(Get(202), g.Grave[0]);
    }

    // 量産工場：自分のターン終了時、中央の前衛が空いていれば 1/1【装甲:1】の部品を出す
    [Fact, Covers(203)]
    public void Factory_MakesPartsInCenter()
    {
        var g = NewGame();
        Cast(g, 0, 203, Target.None);
        g.EndTurn(0);
        var part = g.At(0, Row.Front, 0)!;
        Assert.Equal(CardPool.Part, part.Card);
        g.Hurt(part, 1);
        Assert.Equal(1, part.Hp);
        g.Turn = 7;
        g.EndTurn(0);
        Assert.Same(part, g.At(0, Row.Front, 0)); // 埋まっていれば出ない
    }

    // 排除装置：正面のユニットは【撤退】を持つ
    [Fact, Covers(204)]
    public void Excluder_GivesFacingRetreat()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(204));
        var e = Put(g, 1, Row.Front, 0, Get(209));
        var o = Put(g, 1, Row.Front, 1, V(3, 3, 3));
        g.Refresh();
        Assert.True(e.Has(Keyword.Retreat));
        Assert.False(o.Has(Keyword.Retreat));
        g.Kill(new Pos(1, Row.Front, 0));
        Assert.Contains(Get(209), g.Hand[1]);
    }

    // 自律機：【側面攻撃】【道連れ】
    [Fact, Covers(205)]
    public void Autonomous_FlankAndPoison()
    {
        var c = Get(205);
        Assert.True(c.Has(Keyword.Flank) && c.Has(Keyword.Poison));
        var g = NewGame();
        Put(g, 0, Row.Front, 0, c);
        var e = Put(g, 1, Row.Front, 0, V(5, 5, 5));
        g.Battle(1);
        Assert.Null(g.At(1, Row.Front, 0)); // 道連れ
        Assert.Equal(0, e.Hp);
    }

    // 放熱機械：攻撃後、ずっと +1/+0
    [Fact, Covers(206)]
    public void Radiator_GainsAtkAfterAttack()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(206)); // 2/5
        g.Battle(0);
        Assert.Equal(3, u.Atk);
        g.Turn = 7;
        g.EndTurn(0);
        Assert.Equal(3, u.Atk);
    }

    // 双螺旋：破壊時、同じ場所に 3/3【貫通】の螺旋。螺旋は戦場を離れたら消える
    [Fact, Covers(208)]
    public void DoubleHelix_LeavesSpiral()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(208));
        g.DamageUnit(new Pos(0, Row.Front, 0), 9);
        var s = g.At(0, Row.Front, 0)!;
        Assert.Equal(CardPool.Spiral, s.Card);
        Assert.True(s.Has(Keyword.Trample));
    }

    // ====================================================================
    // 森
    // ====================================================================

    // 母蜘蛛：破壊時、両隣の空いている前衛に子蜘蛛（0/1【衰弱】【成長:1】）
    [Fact, Covers(212)]
    public void MotherSpider_SpawnsSpiderlings()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(212));
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        g.DamageUnit(new Pos(0, Row.Front, 0), 5);
        Assert.Equal(CardPool.Spiderling, g.At(0, Row.Front, -1)!.Card);
        Assert.NotEqual(CardPool.Spiderling, g.At(0, Row.Front, 1)!.Card);
        var s = g.At(0, Row.Front, -1)!;
        Assert.True(s.Has(Keyword.Plague));
        Assert.Equal(1, s.Growth);
    }

    // 吸血蛭：自分のターン終了時、正面のユニットを -1/-1 し、+1/+1
    [Fact, Covers(213)]
    public void Leech_DrainsFacing()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(213)); // 1/2
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 3));
        g.EndTurn(0);
        Assert.Equal((2, 3), (u.Atk, u.Hp));
        Assert.Equal((2, 2), (e.Atk, e.Hp));
        g.EndTurn(1); // 相手のターン終了時には働かない
        Assert.Equal((2, 2), (e.Atk, e.Hp));
    }

    // 森へ還す：自分のユニットを破壊し、耐久力ぶんのマナとライフを得る
    [Fact, Covers(214)]
    public void ReturnToForest_GivesManaAndLife()
    {
        var g = NewGame();
        g.Life[0] = 10;
        var u = Put(g, 0, Row.Front, 0, V(3, 2, 6));
        u.Hp = 4;
        Cast(g, 0, 214, Target.Slot(Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Equal(4, g.TakeManaGain(0));
        Assert.Equal(14, g.Life[0]);
    }

    // 蝗害：すべてのユニットを -1/-1（【禁呪】には効かない）
    [Fact, Covers(215)]
    public void Locusts_WeakenAll()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        var b = Put(g, 1, Row.Front, 0, V(3, 2, 1));
        var w = Put(g, 1, Row.Front, 1, Get(218));
        Cast(g, 0, 215, Target.None);
        Assert.Equal((2, 2), (a.Atk, a.Hp));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal((1, 4), (w.Atk, w.Hp));
        Assert.Equal(0, b.Hp);
    }

    // 森の狩人：【射撃】【衰弱】
    [Fact, Covers(217)]
    public void ForestHunter_ShootsWithPlague()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 1, 9));
        Put(g, 0, Row.Rear, 0, Get(217));
        var e = Put(g, 1, Row.Front, 0, V(3, 4, 9));
        g.Battle(0);
        Assert.Equal((2, 6), (e.Atk, e.Hp)); // 射撃2（衰弱）と前衛の1
    }

    // 木霊：前衛にいる間、正面のユニットは攻撃できない。【禁呪】
    [Fact, Covers(218)]
    public void Kodama_HoldsFacing()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(218));
        var e = Put(g, 1, Row.Front, 0, V(3, 5, 5));
        var o = Put(g, 1, Row.Front, 1, V(3, 5, 5));
        g.Refresh();
        Assert.True(e.CantAttack);
        Assert.False(o.CantAttack);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal(15, g.Life[0]); // 隣の列の 5 だけが本体に入る
    }

    // 妖精女王：自分のユニットは自分のターン終了時に +1/+1、相手のユニットは相手のターン終了時に -1/-1
    [Fact, Covers(219)]
    public void FairyQueen_GrowsOwnShrinksEnemy()
    {
        var g = NewGame();
        var q = Put(g, 0, Row.Rear, 0, Get(219)); // 3/8
        var a = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        var e = Put(g, 1, Row.Front, 1, V(3, 3, 3));
        g.EndTurn(0);
        Assert.Equal((4, 9, 4, 4, 3, 3), (q.Atk, q.Hp, a.Atk, a.Hp, e.Atk, e.Hp));
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal((2, 2), (e.Atk, e.Hp));
        Assert.Equal((4, 4), (a.Atk, a.Hp));
    }

    // ターン終了時に【成長:-1】で耐久が0になった後衛は、前進せずに破壊される（人間大砲の前進時の効果も起きない）
    [Fact, Covers(211)]
    public void ShrunkToZero_DiesBeforeAdvance()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(179)); // 人間大砲 0/2
        Put(g, 1, Row.Rear, 1, Get(219)); // 相手の妖精女王
        g.At(0, Row.Rear, 0)!.Hp = 1;
        g.EndTurn(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(0, Row.Rear, 0));
        Assert.Equal(20, g.Life[1]);
    }

    // AI：ほかに出す物がなければ、狡猾な罠と量産工場を出す。相手の小さいユニットばかりの時は蝗害を撃つ
    [Fact, Covers(202), Covers(203), Covers(215)]
    public void Ai_UsesTrapFactoryAndLocusts()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Put(g, 1, Row.Front, 1, V(3, 3, 3));
        var trap = Hold(g, 0, Get(202));
        new SearchAi { Noise = 0 }.Play(g, 0, 2);
        Assert.DoesNotContain(trap, g.Hand[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Put(g, 1, Row.Front, 1, V(3, 3, 3));
        var factory = Hold(g, 0, Get(203));
        new SearchAi { Noise = 0 }.Play(g, 0, 3);
        Assert.DoesNotContain(factory, g.Hand[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Put(g, 0, Row.Front, 0, V(5, 5, 5));
        for (int c = -1; c <= 1; c++) Put(g, 1, Row.Front, c, V(1, 1, 1));
        Put(g, 1, Row.Rear, 0, V(1, 1, 1));
        var locusts = Hold(g, 0, Get(215));
        new SearchAi { Noise = 0 }.Play(g, 0, 2);
        Assert.DoesNotContain(locusts, g.Hand[0]);
    }

    // 第七弾を入れたデッキ同士で、AI同士と人の窓口（GameSession）の両方で、例外なく決着まで進む
    [Fact]
    public void Expansion7_RandomGamesFinish()
    {
        static List<Card> Deck(Rng rng)
        {
            var d = CardPool.Expansion7.SelectMany(c => new[] { c }).ToList();
            while (d.Count < 30)
            {
                var c = CardPool.All[rng.Next(CardPool.All.Count)];
                if (d.Count(x => x == c) < c.MaxCopies) d.Add(c);
            }
            return d;
        }
        for (int seed = 1; seed <= 40; seed++)
        {
            var rng = Rng.FromSeeds(seed);
            var g = new Game(Rules.Current, Deck(rng), Deck(rng), [new SearchAi(), new SearchAi()], rng);
            g.Events = new List<GameEvent>();
            g.Run();

            var r2 = Rng.FromSeeds(seed + 1000);
            var s = new GameSession(new Game(Rules.Current, Deck(r2), Deck(r2), [new SearchAi(), new SearchAi()], r2), seed % 2);
            var pick = new Rng((ulong)seed * 31);
            s.Advance();
            while (s.Phase == SessionPhase.HumanPlay)
            {
                while (pick.NextDouble() < 0.85)
                {
                    var playable = Enumerable.Range(0, s.Game.Hand[s.Human].Count).Where(s.CanPlay).ToList();
                    if (playable.Count == 0) break;
                    int i = playable[pick.Next(playable.Count)];
                    var ts = s.TargetsFor(i);
                    var others = Enumerable.Range(0, s.Game.Hand[s.Human].Count).Where(k => k != i).OrderBy(_ => pick.Next(1000)).Take(s.DiscardsRequired(i)).ToList();
                    Assert.True(s.Play(i, ts[pick.Next(ts.Count)], others).Ok);
                    if (s.Phase != SessionPhase.HumanPlay) break;
                }
                if (s.Phase != SessionPhase.HumanPlay) break;
                s.EndPlay();
            }
            Assert.Equal(SessionPhase.Over, s.Phase);
        }
    }
}
