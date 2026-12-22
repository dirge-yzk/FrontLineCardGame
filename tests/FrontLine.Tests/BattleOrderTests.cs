using FrontLine.Core;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using Xunit;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 戦闘の結果が、処理の順番（左の列から、プレイヤー0から）に左右されないことを確かめる。
/// ランダムな盤面と、その左右・プレイヤーを入れ替えた盤面で同じ戦闘をして、結果も入れ替えたものになるかを比べる
/// </summary>
public class BattleOrderTests
{
    private readonly record struct Placed(int Player, Row Row, int Col, Card Card, int Hurt, int Grow, Keyword Granted, bool Fresh, bool Frozen, bool Held, int Owner);

    private static readonly Card[] Units = CardPool.All.Where(c => c.Kind == CardKind.Unit).Concat(CardPool.Tokens).Append(CardPool.Archangel).ToArray();
    private static readonly Card[] Installs = CardPool.All.Where(c => c.Kind == CardKind.Spell && c.Spell!.Installation is not null).ToArray();

    private static List<Placed> RandomBoard(Random r, Card[] pool)
    {
        var list = new List<Placed>();
        for (int pl = 0; pl < 2; pl++)
            for (int row = 0; row < 2; row++)
                for (int c = -2; c <= 2; c++)
                {
                    if (r.NextDouble() > (row == 0 ? 0.8 : 0.5)) continue;
                    var card = pool[r.Next(pool.Length)];
                    var kw = r.Next(8) switch { 0 => Keyword.FirstStrike, 1 => Keyword.Poison, 2 => Keyword.Retreat, 3 => Keyword.Trample, _ => Keyword.None };
                    list.Add(new(pl, (Row)row, c, card, r.Next(3) == 0 ? r.Next(4) : 0, r.Next(4) == 0 ? r.Next(3) : 0, kw, r.Next(4) == 0, r.Next(12) == 0, r.Next(12) == 0, r.Next(12) == 0 ? 1 - pl : pl));
                }
        return list;
    }

    /// <summary>盤面を作って戦闘をし、結果を（入れ替えを戻した形の）文字にする。戦闘の前に倒れるユニットがある盤面は null</summary>
    private static string? Fight(List<Placed> board, int attacker, int[] life, Card?[] installs, bool mirror, bool swap, bool reverse)
    {
        int P(int p) => swap ? 1 - p : p;
        int C(int c) => mirror ? -c : c;
        var g = NewGame(P(attacker) == 0 ? 7 : 8); // 手番はターン数の奇数・偶数で決まる
        for (int p = 0; p < 2; p++)
        {
            StackDeck(g, p, 20);
            g.Life[P(p)] = life[p];
            if (installs[p] is { } inst) g.Spells.Add(new SpellOnField(P(p), 0, inst));
        }
        var units = new List<(Placed, Unit)>();
        foreach (var x in reverse ? Enumerable.Reverse(board) : board)
        {
            var u = new Unit(x.Card, x.Card.Hp, P(x.Owner), x.Fresh ? g.Turn : 0);
            g.Put(P(x.Player), x.Row, C(x.Col), u);
            units.Add((x, u));
        }
        foreach (var (x, u) in units)
        {
            if (x.Grow > 0) g.GrowUnit(u, x.Grow);
            u.GrantedKeywords |= x.Granted;
            if (x.Held) g.HoldAttack(u);
            if (x.Frozen) g.Freeze(u);
        }
        g.Refresh();
        foreach (var (x, u) in units)
            u.Hp = Math.Max(1, u.Hp - x.Hurt);
        g.Refresh();
        if (units.Any(x => g.PosOf(x.Item2) is null)) return null;
        Assert.Equal(P(attacker), g.CurrentPlayer);
        g.Battle(P(attacker));

        var sb = new System.Text.StringBuilder();
        for (int p = 0; p < 2; p++)
        {
            int k = P(p);
            sb.Append($"P{p} life{g.Life[k]} deck{g.Deck[k].Count} counters{g.Counters[k]} hand[{Names(g.Hand[k])}] grave[{Names(g.Grave[k])}]\n");
            for (int row = 0; row < 2; row++)
                for (int c = -5; c <= 5; c++)
                    if (g.At(k, (Row)row, C(c)) is { } u)
                        sb.Append($"  {(Row)row}{c} {u.Card.Name} {u.Atk}/{u.Hp}/{u.MaxHp} owner{P(u.Owner)} lost{u.FrontLost} hurt{u.DamagedThisTurn}\n");
        }
        return sb.ToString();
    }

    private static string Names(List<Card> cards) => string.Join(",", cards.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));

    private static void Check(int seed, int games, Card[] pool)
    {
        var failures = new Dictionary<string, (int Count, string Detail)>();
        int fought = 0;
        for (int i = 0; i < games; i++)
        {
            var r = new Random(seed + i);
            var board = RandomBoard(r, pool);
            int attacker = r.Next(2);
            int[] life = [r.Next(5, 25), r.Next(5, 25)];
            Card?[] installs = [r.Next(4) == 0 ? Installs[r.Next(Installs.Length)] : null, r.Next(4) == 0 ? Installs[r.Next(Installs.Length)] : null];
            if (Fight(board, attacker, life, installs, false, false, false) is not { } expected) continue;
            fought++;
            foreach (var (mirror, swap) in new[] { (true, false), (false, true), (true, true) })
            {
                string? actual = Fight(board, attacker, life, installs, mirror, swap, true);
                if (actual == expected) continue;
                string key = $"mirror={mirror} swap={swap}";
                string detail = $"seed {seed + i} attacker {attacker} {key}\n{string.Join("\n", board)}\n--- expected\n{expected}--- actual\n{actual}";
                failures[key] = failures.TryGetValue(key, out var f) ? (f.Count + 1, f.Detail.Length <= detail.Length ? f.Detail : detail) : (1, detail);
            }
        }
        Assert.True(fought > games / 3, $"{fought}/{games}"); // 試した盤面が少なすぎないこと
        Assert.True(failures.Count == 0, string.Join("\n\n", failures.Select(f => $"{f.Key}: {f.Value.Count}/{games}\n{f.Value.Detail}")));
    }

    [Fact]
    public void Battle_ResultDoesNotDependOnOrder_AllCards() => Check(1, 6000, Units);

    // 破壊・攻撃後・戦闘時の効果を持つカードだけの、起きやすい盤面
    [Fact]
    public void Battle_ResultDoesNotDependOnOrder_DeathAndFightCards()
        => Check(1_000_000, 12000, Units.Where(c => new[] { "爆裂茸", "錬成卵", "脱皮獣", "死爆蟲", "密使", "殉教者", "母蜘蛛", "双螺旋", "復活の棺", "奸臣", "黒幕", "簒奪者", "毒蛇", "死士", "暗殺者",
            "英雄", "頂点捕食者", "処刑人", "審問官", "妖刀", "玉乗り", "花火鼠", "狂人", "弓兵", "弓騎兵", "隼", "将軍", "艦砲", "投石機", "軽業師", "黒死", "排除装置", "腹話術師", "妖精女王", "山猫" }.Contains(c.Name)).ToArray());

    // 同時に破壊された時は、全員を取り除いてから、残ったユニットへのダメージ → トークンの順。死爆蟲のダメージは、一緒に出るトークンに当たらない
    [Theory, InlineData(0), InlineData(1)]
    public void Calamity_DoesNotHitTokensOfUnitsDestroyedTogether(int side)
    {
        var g = NewGame();
        Put(g, side, Row.Front, 0, Get(45)); // 死爆蟲 4/4【道連れ】
        Put(g, 1 - side, Row.Front, 0, Get(25)); // 錬成卵 1/3
        g.At(side, Row.Front, 0)!.Hp = 1;
        g.Battle(0);
        Assert.Null(g.At(side, Row.Front, 0));
        Assert.Equal(("錬成体", 3), (g.At(1 - side, Row.Front, 0)!.Card.Name, g.At(1 - side, Row.Front, 0)!.Hp));
    }

    // 花火鼠と妖刀: 攻撃後の効果は同時なので、生き残った花火鼠が攻撃後に破壊されても、妖刀はその場所へ移らない
    [Theory, InlineData(0), InlineData(1)]
    public void Blade_DoesNotTakePlaceOfRatDyingAfterAttack(int side)
    {
        var g = NewGame();
        var blade = Put(g, side, Row.Front, 0, Get(177)); // 妖刀 5/3
        var rat = Put(g, 1 - side, Row.Front, 0, Get(247)); // 花火鼠 4/2
        blade.Hp = rat.Hp = 9;
        g.Battle(0);
        Assert.Same(blade, g.At(side, Row.Front, 0));
        Assert.Null(g.At(1 - side, Row.Front, 0));
        Assert.Equal(1, g.UnitCount());
    }

    // 道連れで破壊されるのは戦闘ではないので、そのユニットの【道連れ】は働かない
    [Theory, InlineData(0), InlineData(1)]
    public void Poison_DoesNotChain(int side)
    {
        var g = NewGame();
        Put(g, side, Row.Front, 0, Card.Unit("道連れ（試験用）", 3, 1, 1, Keyword.Poison));
        var b = Put(g, 1 - side, Row.Front, 0, Card.Unit("道連れ（試験用）", 3, 1, 9, Keyword.Poison));
        var rear = Put(g, side, Row.Rear, 0, Card.Unit("射撃（試験用）", 3, 1, 9, Keyword.Shooter));
        g.Battle(0);
        Assert.True(b.Hp <= 0);
        Assert.Equal((1, 9), (g.UnitCount(), rear.Hp)); // b の攻撃は前衛に当たっている
    }

    // 英雄: 戦う相手の攻撃力は、互いの「戦闘時」の効果が起きる前の値を見る
    [Theory, InlineData(0), InlineData(1)]
    public void Hero_ComparesAttackBeforeFightEffects(int side)
    {
        var g = NewGame();
        var a = Put(g, side, Row.Front, 0, Get(24)); // 英雄 2/4
        var b = Put(g, 1 - side, Row.Front, 0, Get(24));
        g.GrowUnit(b, 1, 9);
        g.GrowUnit(a, 0, 9);
        g.Battle(0);
        Assert.Equal((4, 3), (a.Atk, b.Atk));
    }

    // 玉乗り: 並んでいれば、一緒に外側へ移る（左右どちらでも同じ）
    [Theory, InlineData(1), InlineData(-1)]
    public void BallRiders_MoveOutwardTogether(int s)
    {
        var g = NewGame();
        var inner = Put(g, 0, Row.Front, s, Get(175));
        var outer = Put(g, 0, Row.Front, 2 * s, Get(175));
        g.EndTurn(0);
        Assert.Same(inner, g.At(0, Row.Front, 2 * s));
        Assert.Same(outer, g.At(0, Row.Front, 3 * s));
    }

    // 攻撃後の移動は、全員が動き終わってから、倒れるユニットを見る：妖刀が左右で入れ替わっても、方陣の隣は前も後も1体なので倒れない
    [Theory, InlineData(0, 1), InlineData(1, 1), InlineData(0, -1), InlineData(1, -1)]
    public void AfterAttackMoves_SettleTogether(int side, int s)
    {
        var g = NewGame(side == 0 ? 5 : 6);
        var phalanx = Put(g, 1, Row.Front, 0, Get(23)); // 方陣
        Put(g, 0, Row.Front, 0, V(1, 0, 30));
        Put(g, 0, Row.Front, -s, Get(177)); // 妖刀 5/3
        Put(g, 1, Row.Front, -s, V(1, 1, 2));
        Put(g, 0, Row.Front, s, V(1, 1, 2));
        Put(g, 1, Row.Front, s, Get(177));
        g.Refresh();
        phalanx.Hp = phalanx.MaxHp - 3;
        g.Battle(side);
        Assert.Same(phalanx, g.At(1, Row.Front, 0));
        Assert.Equal("妖刀", g.At(1, Row.Front, -s)!.Card.Name);
        Assert.Equal("妖刀", g.At(0, Row.Front, s)!.Card.Name);
    }

    // 先に取り除かれた排除装置の【撤退】は、その後の死爆蟲のダメージで倒れるユニットには働かない
    [Theory, InlineData(0), InlineData(1)]
    public void RemovedUnitsAuras_DoNotApplyToLaterDeaths(int side)
    {
        var g = NewGame();
        Put(g, side, Row.Front, 0, Get(204)); // 排除装置 6/7
        Put(g, side, Row.Front, 1, Get(45)); // 死爆蟲 4/4
        var big = V(7, 7, 8);
        Put(g, 1 - side, Row.Front, 0, big);
        Put(g, 1 - side, Row.Front, 1, V(4, 4, 12));
        g.Battle(0);
        Assert.Empty(g.Hand[1 - side]);
        Assert.Contains(big, g.Grave[1 - side]);
    }

    // 同じラウンドの回復と本体へのダメージは、両方を数えてから、ライフを見る黒死の耐久力を決める
    [Fact]
    public void HealAndFaceDamageOfSameRound_CountTogether()
    {
        var g = NewGame();
        g.Life[1] = 18;
        Put(g, 0, Row.Front, 0, V(3, 3, 9));
        Put(g, 0, Row.Front, 2, V(3, 3, 9));
        Put(g, 1, Row.Front, 0, Get(106)).Hp = 3; // 殉教者
        var plague = Put(g, 1, Row.Rear, 0, Get(172)); // 黒死 20/20 - 18
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);
        Assert.Equal((2, 2), (plague.Atk, plague.Hp));
    }

    // 頂点捕食者: 攻撃するラウンドで戦う相手の耐久力を見る。先制攻撃ラウンドで入れ替わった相手にも合わせる
    [Fact]
    public void Predator_LooksAtUnitItActuallyFights()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 0, Get(188)); // 3/5
        Put(g, 0, Row.Rear, 0, Get(39)); // 弓兵
        Put(g, 1, Row.Front, 0, Get(25)).Hp = 1; // 錬成卵 → 3/3の錬成体
        g.Battle(0);
        Assert.Equal(3, u.Atk);
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 貫通: 【装甲】で減って倒しきれなければ、余剰ダメージはない。倒したら、減った分も引いて余りを送る
    [Theory, InlineData(4, 1, 20), InlineData(5, 0, 20), InlineData(7, 0, 18)]
    public void Trample_CountsArmor(int atk, int hpLeft, int life)
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Card.Unit("貫通（試験用）", 5, atk, 20, Keyword.Trample));
        Put(g, 1, Row.Front, 0, Get(207)); // 巡回機 4/3【装甲:2】
        g.Battle(0);
        Assert.Equal(hpLeft, g.At(1, Row.Front, 0)?.Hp ?? 0);
        Assert.Equal(life, g.Life[1]);
    }

    // 黒死: 倒れるかどうかは、同じラウンドで減ったライフの分も数えて決める（ライフ16 → 10 なので 10/10 で、ダメージ4）
    [Theory, InlineData(0), InlineData(1)]
    public void BlackDeath_SurvivesByFaceDamageOfSameRound(int side)
    {
        var g = NewGame(side == 0 ? 5 : 6);
        g.Life[1 - side] = 16;
        Put(g, side, Row.Front, 0, Card.Unit("先制（試験用）", 4, 4, 30, Keyword.FirstStrike)); // 黒死も【先制攻撃】を持つ
        Put(g, side, Row.Front, 2, Card.Unit("先制（試験用）", 4, 6, 4, Keyword.FirstStrike));
        var plague = Put(g, 1 - side, Row.Front, 0, Get(172));
        g.Refresh();
        Assert.Equal((4, 4), (plague.Atk, plague.Hp));
        g.Battle(side);
        Assert.Equal((10, 6), (plague.Atk, plague.Hp));
        Assert.Same(plague, g.At(1 - side, Row.Front, 0));
    }

    // 黒死: 【道連れ】で破壊されたら、同じラウンドでライフが減っても残らない
    [Fact]
    public void BlackDeath_PoisonedStillDies()
    {
        var g = NewGame();
        g.Life[1] = 16;
        Put(g, 0, Row.Front, 0, Card.Unit("道連れ（試験用）", 3, 1, 1, Keyword.Poison));
        Put(g, 0, Row.Front, 2, V(4, 6, 4));
        Put(g, 1, Row.Front, 0, Get(172));
        g.Battle(0);
        Assert.Equal(1, g.UnitCount());
        Assert.Equal(10, g.Life[1]);
    }
}
