using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>エンジン全体の性質の試験（再現性・複製・盤面の広がり・片付けの順番）</summary>
public class EngineTests
{
    // ====================================================================
    // 再現性
    // ====================================================================

    /// <summary>CardPool から、同じ種からいつも同じ30枚のデッキを組む</summary>
    private static List<Card> BuildDeck(ulong seed)
    {
        var rng = new Rng(seed);
        var deck = new List<Card>();
        var counts = new Dictionary<Card, int>();
        while (deck.Count < 30)
        {
            var c = rng.Choice(CardPool.All);
            counts.TryGetValue(c, out int n);
            if (n >= Math.Min(c.MaxCopies, 3)) continue;
            counts[c] = n + 1;
            deck.Add(c);
        }
        return deck;
    }

    private static (int? Winner, int Turn, int Life0, int Life1, int Face0, int Face1, int Placed, int Spells) RunOnce(int seed)
    {
        var g = new Game(Rules.Current, BuildDeck((ulong)seed * 2), BuildDeck((ulong)seed * 2 + 1),
            [new SearchAi(), new SearchAi()], new Rng((ulong)seed));
        var winner = g.Run();
        return (winner, g.Turn, g.Life[0], g.Life[1], g.Stats.FaceDamage[0], g.Stats.FaceDamage[1], g.Stats.Placed, g.Stats.Spells);
    }

    /// <summary>同じ乱数の種と同じデッキで Run() を2回すると、同じ結果になる</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(42)]
    [InlineData(1000)]
    public void Run_IsDeterministicForSameSeedAndDecks(int seed)
    {
        var a = RunOnce(seed);
        var b = RunOnce(seed);
        Assert.Equal(a, b);
        Assert.True(a.Turn > 0);
        Assert.True(a.Placed > 0, "ユニットが1体も出ていない試合では、再現性の試験にならない");
    }

    // ====================================================================
    // 複製
    // ====================================================================

    private sealed record Snapshot(
        int Hp, int Atk, int Bonus, int Grow, int HandCount, int DeckCount, int GraveCount,
        int Spells, int Buffs, int Life0, int Life1, int Units, int Turn, int Winner);

    private static Snapshot Snap(Game g, Unit u) => new(
        u.Hp, u.Atk, u.Bonus, u.Grow, g.Hand[0].Count, g.Deck[0].Count, g.Grave[0].Count + g.Grave[1].Count,
        g.Spells.Count, g.Buffs.Count(), g.Life[0], g.Life[1], g.UnitCount(), g.Turn, g.Winner);

    /// <summary>Clone() した盤面を変えても、元の盤面が変わらない（ユニット・手札・デッキ・墓地・一時的な効果・スペル）</summary>
    [Fact]
    public void Clone_MutatingCopyDoesNotChangeOriginal()
    {
        var g = NewGame();
        StackDeck(g, 0, 6);
        var a = Put(g, 0, Row.Front, 0, V(2, 2, 4));
        Put(g, 0, Row.Front, 1, Get(29)); // a に常在効果 +1/+0
        Put(g, 1, Row.Front, 0, V(3, 3, 5));
        g.Hand[0].Add(V(1, 1, 1));
        g.Grave[1].Add(V(1, 1, 1));
        g.AddBuff(a, 3); // 一時的な効果 +3/+0
        g.Spells.Add(new SpellOnField(0, g.Turn, Get(61))); // 場のスペル
        Assert.Equal(6, a.Atk);

        var before = Snap(g, a);
        var c = g.Clone();

        // 複製のユニットは別のオブジェクトで、同じ値を持つ
        var ca = c.At(0, Row.Front, 0)!;
        Assert.NotSame(a, ca);
        Assert.Equal(before, Snap(c, ca));
        Assert.Single(c.Buffs);
        Assert.Same(ca, c.Buffs.Single().Unit); // 一時的な効果は複製のユニットに付いている

        // 複製をいろいろ変える
        ca.Hp -= 3;
        ca.Grow += 5;
        c.Hand[0].Clear();
        c.Deck[0].Clear();
        c.Grave[0].Add(V(9, 9, 9));
        c.Life[0] = 1;
        c.Life[1] = 2;
        c.Kill(new Pos(0, Row.Front, 1)); // 隊長を倒す
        c.Put(1, Row.Rear, 7, new Unit(V(1, 1, 1), 1, 1, 0));
        c.Refresh();
        c.Turn = 6;
        c.EndTurn(1); // 一時的な効果とスペルの期限切れ
        Assert.Empty(c.Buffs);
        Assert.Empty(c.Spells);
        Assert.Equal(0, ca.Bonus);

        // 元は何も変わっていない
        Assert.Equal(before, Snap(g, a));
        Assert.Same(a, g.At(0, Row.Front, 0));
        Assert.NotNull(g.At(0, Row.Front, 1));
        Assert.Null(g.At(1, Row.Rear, 7));
        Assert.Single(g.Buffs);
        Assert.Same(a, g.Buffs.Single().Unit);
        Assert.Equal(6, a.Atk);
        Assert.Equal(20, g.Life[0]);
        Assert.Equal(20, g.Life[1]);
    }

    /// <summary>元を変えても複製は変わらない／複製を2つ取ってもそれぞれ独立している（複製から複製も）</summary>
    [Fact]
    public void Clone_MultipleClonesAreIndependent()
    {
        var g = NewGame();
        StackDeck(g, 0, 6);
        var a = Put(g, 0, Row.Front, 0, V(2, 2, 4));
        g.AddBuff(a, 3);
        g.Spells.Add(new SpellOnField(0, g.Turn, Get(61)));
        var c1 = g.Clone();
        var c2 = g.Clone();
        var c3 = c1.Clone();

        g.At(0, Row.Front, 0)!.Hp = 1;
        c1.Turn = 6;
        c1.EndTurn(1); // c1 の一時的な効果だけが切れる

        Assert.Equal(4, c2.At(0, Row.Front, 0)!.Hp);
        Assert.Equal(4, c3.At(0, Row.Front, 0)!.Hp);
        Assert.Equal(5, c2.At(0, Row.Front, 0)!.Atk);
        Assert.Equal(5, c3.At(0, Row.Front, 0)!.Atk);
        Assert.Single(c2.Buffs);
        Assert.Single(c3.Buffs);
        Assert.Same(c2.At(0, Row.Front, 0), c2.Buffs.Single().Unit);
        Assert.Same(c3.At(0, Row.Front, 0), c3.Buffs.Single().Unit);
        Assert.Equal(2, c1.At(0, Row.Front, 0)!.Atk);
        Assert.Single(g.Buffs);
        Assert.Same(a, g.Buffs.Single().Unit);
    }

    /// <summary>複製した盤面は、同じ手を打てば元と同じ結果になる（戦闘と前進と常在効果）</summary>
    [Fact]
    public void Clone_BehavesLikeOriginal()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(3, 3, 4));
        Put(g, 0, Row.Rear, 1, Get(22));
        Put(g, 0, Row.Front, 2, Get(23));
        Put(g, 1, Row.Front, 0, V(2, 2, 3));
        var c = g.Clone();
        foreach (var x in new[] { g, c })
        {
            x.Battle(0);
            x.EndTurn(0);
        }
        Assert.Equal(g.Life[1], c.Life[1]);
        Assert.Equal(g.UnitCount(), c.UnitCount());
        foreach (var (pos, u) in g.AllUnits())
        {
            var cu = c.At(pos);
            Assert.NotNull(cu);
            Assert.Equal((u.Card, u.Atk, u.Hp), (cu!.Card, cu.Atk, cu.Hp));
        }
    }

    // ====================================================================
    // 盤面が初期の幅を超えて伸びる
    // ====================================================================

    /// <summary>列 -N や +N にユニットを置いて、At で読める（途中で盤面が広がっても、前に置いたユニットは残る）</summary>
    [Theory]
    [InlineData(40)]
    [InlineData(300)]
    [InlineData(2000)]
    public void Board_GrowsBeyondInitialWidth(int n)
    {
        var g = NewGame();
        var mid = Put(g, 0, Row.Front, 0, V(1, 1, 2));
        var left = Put(g, 0, Row.Front, -n, V(2, 2, 3));
        var right = Put(g, 1, Row.Rear, n, V(3, 3, 4));
        var left2 = Put(g, 1, Row.Front, -n + 1, V(4, 4, 4));

        Assert.Same(mid, g.At(0, Row.Front, 0));
        Assert.Same(left, g.At(0, Row.Front, -n));
        Assert.Same(right, g.At(1, Row.Rear, n));
        Assert.Same(left2, g.At(1, Row.Front, -n + 1));
        Assert.Null(g.At(0, Row.Rear, -n));
        Assert.Null(g.At(0, Row.Front, n));
        Assert.Null(g.At(0, Row.Front, -n - 1));
        Assert.Null(g.At(0, Row.Front, n * 10)); // 範囲の外は null
        Assert.Null(g.At(0, Row.Front, -n * 10));
        Assert.Equal(-n, g.MinCol);
        Assert.Equal(n, g.MaxCol);
        Assert.Equal(4, g.UnitCount());

        // 走査の順番：プレイヤー0 → 1、前衛 → 後衛、列の小さいほうから
        Assert.Equal([left, mid, left2, right], g.AllUnits().Select(x => x.Unit).ToList());
    }

    /// <summary>広がった盤面での、ユニットを置ける列の計算</summary>
    [Fact]
    public void Board_LegalColsOnWideBoard()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 0, Row.Front, -40, V(1, 1, 2));
        Put(g, 1, Row.Front, 40, V(1, 1, 2));

        Assert.Equal([-41, -40, -39, -1, 0, 1, 39, 40, 41], g.LegalCols());
        Assert.True(g.IsLegalCol(-41));
        Assert.True(g.IsLegalCol(41));
        Assert.False(g.IsLegalCol(2));
        Assert.False(g.IsLegalCol(-38));
        Assert.False(g.IsLegalCol(42));
        Assert.False(g.IsLegalCol(-1000));

        // 合法な置き場所（列ごとに 前衛 → 後衛、空いているところだけ）
        var slots = g.LegalSlots(0);
        Assert.Contains(Target.Slot(Row.Rear, -40), slots);
        Assert.DoesNotContain(Target.Slot(Row.Front, -40), slots); // 埋まっている
        Assert.Contains(Target.Slot(Row.Front, 41), slots);
        Assert.DoesNotContain(Target.Slot(Row.Front, 2), slots);

    }

    /// <summary>広がった盤面へ、プレイで置く（合法でなければ置けない）</summary>
    [Fact]
    public void Board_PlaceOnWideBoard()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, -40, V(1, 1, 2));
        var c = Hold(g, 0, V(1, 1, 2));
        g.Place(0, c, Target.Slot(Row.Front, -41));
        Assert.NotNull(g.At(0, Row.Front, -41));
        Assert.Equal(-41, g.MinCol);

        var d = Hold(g, 0, V(1, 1, 2));
        Assert.Throws<InvalidOperationException>(() => g.Place(0, d, Target.Slot(Row.Front, 0))); // 列0は離れている
        Assert.Throws<InvalidOperationException>(() => g.Place(0, d, Target.Slot(Row.Front, -40))); // 埋まっている
    }

    /// <summary>広がった盤面でも、戦闘・常在効果・前進・ユニットを取り除いたときの範囲の縮みが正しい</summary>
    [Fact]
    public void Board_BattleAuraAdvanceAndBoundsOnWideBoard()
    {
        var g = NewGame();
        var cap = Put(g, 0, Row.Front, 39, Get(29));
        var buffed = Put(g, 0, Row.Front, 40, V(1, 1, 2));
        var fighter = Put(g, 0, Row.Front, -40, V(3, 3, 4));
        var enemy = Put(g, 1, Row.Front, -40, V(2, 2, 3));
        var rear = Put(g, 0, Row.Rear, 60, Get(22));
        Assert.Equal(2, buffed.Atk);

        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, -40)); // 3 ダメージで倒れる
        Assert.Equal(2, fighter.Hp); // 相手の攻撃の 2 を受けた
        Assert.Equal(15, g.Life[1]); // 隊長（3）と、隊長の隣の 1/2（+1 で 2）が本体を攻撃

        g.EndTurn(0);
        Assert.Same(rear, g.At(0, Row.Front, 60)); // 前進
        Assert.Equal(60, g.MaxCol);

        g.Take(0, Row.Front, 60);
        Assert.Equal(-40, g.MinCol);
        Assert.Equal(40, g.MaxCol);
        g.Take(0, Row.Front, 40);
        Assert.Equal(39, g.MaxCol);
        g.Take(0, Row.Front, -40);
        Assert.Equal(39, g.MinCol);
        Assert.Same(cap, g.At(0, Row.Front, 39));
    }

    /// <summary>広がった盤面を複製しても、すべてのユニットが同じ列にいる</summary>
    [Fact]
    public void Board_CloneKeepsWideBoard()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, -40, V(1, 1, 2));
        Put(g, 1, Row.Rear, 40, V(2, 2, 3));
        Put(g, 0, Row.Front, 0, V(3, 3, 4));
        var c = g.Clone();
        Assert.Equal(g.MinCol, c.MinCol);
        Assert.Equal(g.MaxCol, c.MaxCol);
        foreach (var (pos, u) in g.AllUnits())
        {
            var cu = c.At(pos);
            Assert.NotNull(cu);
            Assert.NotSame(u, cu);
            Assert.Equal(u.Card, cu!.Card);
        }
        // 複製をさらに広げても元は変わらない
        c.Put(0, Row.Front, -400, new Unit(V(1, 1, 1), 1, 0, 0));
        Assert.Equal(-40, g.MinCol);
        Assert.Null(g.At(0, Row.Front, -400));
        Assert.Equal(-400, c.MinCol);
    }

    // ====================================================================
    // 片付けの順番（ルールの決定事項）
    //   同時に倒れたユニットは「プレイヤー0 → 1、前衛 → 後衛、列の小さいほうから」の順に破壊される
    // ====================================================================

    // 置く順はわざとばらばらにする。名前（コスト違いの 1/1）で墓地に入った順番を読む
    private static readonly string[] ExpectedGraveNames =
    [
        "通常2 1/1", // 前衛 -1
        "通常3 1/1", // 前衛 0
        "通常1 1/1", // 前衛 2
        "通常4 1/1", // 後衛 -3
        "通常5 1/1", // 後衛 5
    ];

    private static void PlaceScrambled(Game g, int p)
    {
        Put(g, p, Row.Rear, 5, V(5, 1, 1));
        Put(g, p, Row.Front, 2, V(1, 1, 1));
        Put(g, p, Row.Rear, -3, V(4, 1, 1));
        Put(g, p, Row.Front, 0, V(3, 1, 1));
        Put(g, p, Row.Front, -1, V(2, 1, 1));
    }

    /// <summary>業火（スペルで同時にダメージ）：前衛 → 後衛、列の小さいほうから</summary>
    [Fact]
    public void CleanupOrder_SpellDamage()
    {
        var g = NewGame();
        PlaceScrambled(g, 0);
        PlaceScrambled(g, 1);
        CastCard(g, 0, AreaThree, Target.None);
        Assert.Equal(0, g.UnitCount());
        Assert.Equal(ExpectedGraveNames, g.Grave[0].Select(c => c.Name));
        Assert.Equal(ExpectedGraveNames, g.Grave[1].Select(c => c.Name));
    }

    /// <summary>Refresh（耐久0のユニットの片付け）：同じ順番</summary>
    [Fact]
    public void CleanupOrder_Refresh()
    {
        var g = NewGame();
        PlaceScrambled(g, 0);
        PlaceScrambled(g, 1);
        foreach (var (_, u) in g.AllUnits().ToList()) u.Hp = 0;
        g.Refresh();
        Assert.Equal(0, g.UnitCount());
        Assert.Equal(ExpectedGraveNames, g.Grave[0].Select(c => c.Name));
        Assert.Equal(ExpectedGraveNames, g.Grave[1].Select(c => c.Name));
    }

    /// <summary>戦闘で同時に倒れたとき（前衛だけ）：列の小さいほうから</summary>
    [Fact]
    public void CleanupOrder_Battle()
    {
        var g = NewGame(6);
        foreach (int col in new[] { 2, -1, 0 })
        {
            Put(g, 0, Row.Front, col, V(col + 10, 1, 1));
            Put(g, 1, Row.Front, col, V(1, 5, 9));
        }
        g.Battle(1);
        Assert.Equal(["通常9 1/1", "通常10 1/1", "通常12 1/1"], g.Grave[0].Select(c => c.Name));
    }

    /// <summary>P0の後衛とP1の前衛が同時に倒れるとき、どちらも破壊される。
    /// 爆裂茸が互いに相手のライフを0にするので、破壊の順番によらず引き分け</summary>
    [Theory]
    [InlineData("inferno")]
    [InlineData("refresh")]
    public void CleanupOrder_PlayerBeforeRow(string how)
    {
        var g = NewGame();
        g.Life[0] = g.Life[1] = 1;
        var egg0 = Put(g, 0, Row.Rear, 0, Get(19));
        var egg1 = Put(g, 1, Row.Front, 0, Get(19));
        if (how == "inferno")
        {
            CastCard(g, 0, AreaThree, Target.None);
        }
        else
        {
            egg0.Hp = 0;
            egg1.Hp = 0;
            g.Refresh();
        }
        Assert.Equal(0, g.UnitCount());
        Assert.True(g.IsDraw);
        Assert.Equal(-1, g.Winner);
        Assert.Equal(0, g.Life[0]);
        Assert.Equal(0, g.Life[1]);
    }

    // ====================================================================
    // 勝敗：処理は最後まで行い、終わったところでライフで判定する。両者とも0以下なら引き分け
    // ====================================================================

    /// <summary>戦闘中に爆裂茸どうしが相打ちになり、両者のライフが0になる → 引き分け（手番プレイヤーの勝ちにはしない）</summary>
    [Fact]
    public void Outcome_BattleMutualDeathFace_IsDraw()
    {
        var g = NewGame(6);
        g.Life[0] = g.Life[1] = 1;
        Put(g, 0, Row.Front, 0, Get(19));
        Put(g, 1, Row.Front, 0, Get(19));
        g.Battle(1);
        Assert.True(g.IsOver);
        Assert.True(g.IsDraw);
        Assert.Equal(-1, g.Winner);
    }

    /// <summary>戦闘の途中で手番プレイヤーのライフが0になっても、戦闘は最後まで行う。本体への攻撃で相手も0になれば引き分け</summary>
    [Fact]
    public void Outcome_BattleContinuesAfterAttackerDies()
    {
        var g = NewGame(6);
        g.Life[0] = 1;
        g.Life[1] = 1;
        Put(g, 0, Row.Front, 0, Get(19));
        Put(g, 1, Row.Front, 0, V(3, 3, 4)); // 爆裂茸を倒す → P1 に1ダメージ
        Put(g, 1, Row.Front, 1, V(2, 2, 2)); // 正面が空いている → P0 に2ダメージ
        g.Battle(1);
        Assert.True(g.IsDraw);
    }

    /// <summary>片方だけが0以下なら、もう片方の勝ち</summary>
    [Fact]
    public void Outcome_OneSideDown_OtherWins()
    {
        var g = NewGame(6);
        g.Life[0] = 2;
        Put(g, 1, Row.Front, 0, V(2, 2, 2));
        g.Battle(1);
        Assert.False(g.IsDraw);
        Assert.Equal(1, g.Winner);
    }

    /// <summary>スペルも最後まで解決する：火花で相手の爆裂茸を破壊して自分のライフが0になっても、そのあとの1枚を引く（山札切れも起きる）。
    /// 勝つのは相手</summary>
    [Fact]
    public void Outcome_SpellResolvesFully_DeckOutAfterLethal()
    {
        var g = NewGame();
        g.Life[0] = 1;   // 爆裂茸で 1 → 0
        var kaboom = Put(g, 1, Row.Front, 0, Get(19));
        kaboom.Hp = 1;
        Cast(g, 0, 58, Target.Slot(Row.Front, 0)); // 火花：1ダメージで倒す → 爆裂茸で自分が1ダメージ。その後に1枚引く
        Assert.True(g.DeckedOut[0]);  // 倒されて決着がついても、引く処理は最後まで進む
        Assert.Equal(0, g.Life[0]);
        Assert.True(g.IsOver);
        Assert.Equal(1, g.Winner);
    }

    /// <summary>ターン開始の引きで山札が0枚なら、そこで負け（ライフが残っていても）</summary>
    [Fact]
    public void Outcome_DeckOutAtTurnStart_Loses()
    {
        var g = NewGame(4); // 次は Turn 5 = プレイヤー0。デッキは空
        int mana = g.StartTurn();
        Assert.Equal(-1, mana);
        Assert.Equal(20, g.Life[0]);
        Assert.True(g.DeckedOut[0]);
        Assert.Equal(1, g.Winner);
    }

    /// <summary>両者が同じ処理の中で山札切れになれば引き分け</summary>
    [Fact]
    public void Outcome_BothDeckOut_IsDraw()
    {
        var g = NewGame();
        g.DrawCard(0);
        g.DrawCard(1);
        Assert.True(g.IsDraw);
        Assert.Equal(-1, g.Winner);
    }

    /// <summary>マナチャージ：手札を1枚墓地へ送り、このターンのマナを+1する。1ターンに1回で、次のターンにはまたできる</summary>
    [Fact]
    public void ManaCharge_OncePerTurn()
    {
        var g = NewGame(4);
        g.Deck[0].AddRange([Get(58), Get(58)]);
        g.Deck[1].Add(Get(58));
        var spark = Get(59);
        g.Hand[0].AddRange([spark, Get(5)]);
        g.StartTurn();
        Assert.True(g.CanCharge(0));
        g.Charge(0, spark);
        Assert.Equal(1, g.TakeManaGain(0));
        Assert.Contains(spark, g.Grave[0]);
        Assert.DoesNotContain(spark, g.Hand[0]);
        Assert.False(g.CanCharge(0));
        Assert.Throws<InvalidOperationException>(() => g.Charge(0, g.Hand[0][0]));
        g.EndTurn(0);
        g.StartTurn();
        g.EndTurn(1);
        g.StartTurn();
        Assert.True(g.CanCharge(0));
    }

    /// <summary>破壊された時に出たトークンは、同じスペルのダメージを受けない（倒れる対象は先に決まっている）</summary>
    [Fact]
    public void CleanupOrder_TokensLeftByDeathSurviveTheSameSpell()
    {
        var g = NewGame();
        var husk = Get(38);
        Put(g, 0, Row.Front, 0, husk).Hp = 3; // 業火の3ダメージで倒れるように削っておく
        Put(g, 0, Row.Front, 1, husk).Hp = 3;
        CastCard(g, 0, AreaThree, Target.None);
        Assert.Same(CardPool.Husk, g.At(0, Row.Front, 0)!.Card);
        Assert.Same(CardPool.Husk, g.At(0, Row.Front, 1)!.Card);
        Assert.Equal(2, g.Grave[0].Count);
    }

    // AI の評価は、攻撃と耐久で違う量の永続の修正（鼓舞 +2/+0、補強 +0/+4、汚染水 -2/-1）を、攻撃と耐久に分けて数える
    [Fact]
    public void UnitValue_CountsSplitGrowth()
    {
        var g = NewGame();
        var pos = new Pos(0, Row.Front, 0);
        var u = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        double base0 = SearchAi.UnitValue(g, pos, u);
        g.GrowUnit(u, 2, 0);
        Assert.Equal(base0 + 2 * AiWeights.Default.Atk, SearchAi.UnitValue(g, pos, u), 6);

        var t = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        var tp = new Pos(0, Row.Front, 1);
        g.GrowUnit(t, 0, 4);
        Assert.Equal(base0 + 4 * AiWeights.Default.Hp, SearchAi.UnitValue(g, tp, t), 6);

        var w = Put(g, 0, Row.Front, 2, V(3, 3, 3));
        var wp = new Pos(0, Row.Front, 2);
        g.Weaken(w, 2, 1);
        Assert.Equal(base0 - 2 * AiWeights.Default.Atk - 1 * AiWeights.Default.Hp, SearchAi.UnitValue(g, wp, w), 6);
    }
}
