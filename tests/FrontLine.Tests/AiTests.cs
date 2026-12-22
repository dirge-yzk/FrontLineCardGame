using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// AI の改善案（AiWeights のフラグ。既定はオフで、測定に使う AI は変わらない）の試験。
/// 盤面の約束は CardScenarioTests と同じ（Turn=5 はプレイヤー0の手番）。
/// </summary>
public class AiTests
{
    private static readonly AiWeights LethalOn = AiWeights.Default with { Lethal = true };

    // 案1：鼓舞2枚なら勝てる（3+2+2=7 ≥ 7）のに、1枚ずつの選び方では 2コスト 5/5 を出してしまう。読みがあれば鼓舞を2枚出して勝つ
    [Fact]
    public void Lethal_FindsTwoCardWin()
    {
        Game Setup()
        {
            var g = NewGame();
            StackDeck(g, 0, 5);
            g.Life[1] = 7;
            Put(g, 0, Row.Front, 0, Card.Vanilla(3, 3, 3));
            Hold(g, 0, Get(61));
            Hold(g, 0, Get(61));
            Hold(g, 0, Card.Vanilla(2, 5, 5));
            return g;
        }

        var on = Setup();
        new SearchAi { Noise = 0, W = LethalOn }.Play(on, 0, 2);
        on.Battle(0);
        Assert.True(on.IsOver && on.Winner == 0);

        var off = Setup();
        new SearchAi { Noise = 0 }.Play(off, 0, 2);
        off.Battle(0);
        Assert.False(off.IsOver); // 今の AI は勝ちを逃す（この盤面を選んだ理由）
    }

    // 案1：相手の 3/3 が2列とも本体を狙い、自分のライフは2。1体だけ止めても負けるので、今の AI は何も出さない。読みがあれば 1/1 を2体出して両方止める
    [Fact]
    public void Defense_FindsTwoCardBlock()
    {
        Game Setup()
        {
            var g = NewGame();
            StackDeck(g, 0, 5);
            g.Life[0] = 2;
            Put(g, 1, Row.Front, 0, Card.Vanilla(3, 3, 3));
            Put(g, 1, Row.Front, 1, Card.Vanilla(3, 3, 3));
            Hold(g, 0, Card.Vanilla(1, 1, 1));
            Hold(g, 0, Card.Vanilla(1, 1, 2));
            Hold(g, 0, Card.Vanilla(2, 5, 5));
            return g;
        }

        var on = Setup();
        new SearchAi { Noise = 0, W = LethalOn }.Play(on, 0, 2);
        Assert.True(SearchAi.Evaluate(on.Clone(), 0) > -1e4);

        var off = Setup();
        new SearchAi { Noise = 0 }.Play(off, 0, 2);
        Assert.True(SearchAi.Evaluate(off.Clone(), 0) <= -1e4);
    }

    // 案2：序盤は、抹消を 1/1 に撃たずに残す。終盤（残す価値が0）なら撃つ。フラグがなければ序盤でも撃つ
    [Fact]
    public void RemovalHold_KeepsEraseForBiggerTargetsEarly()
    {
        Game Setup(int turn)
        {
            var g = NewGame(turn);
            StackDeck(g, 0, 5);
            Put(g, 1, Row.Front, 0, Card.Vanilla(1, 1, 1));
            Hold(g, 0, Get(70));
            return g;
        }
        var hold = AiWeights.Default with { RemovalHold = 1.0 };

        var early = Setup(5);
        new SearchAi { Noise = 0, W = hold }.Play(early, 0, 6);
        Assert.NotNull(early.At(1, Row.Front, 0));

        var late = Setup(17);
        new SearchAi { Noise = 0, W = hold }.Play(late, 0, 6);
        Assert.Null(late.At(1, Row.Front, 0));

        var off = Setup(5);
        new SearchAi { Noise = 0 }.Play(off, 0, 6);
        Assert.Null(off.At(1, Row.Front, 0));
    }

    // 強さは2段階：「普通」は勝ち切り・負け筋だけを読み、「強い」は数ターン先まで読む。測定用の AI（既定）はどちらも使わない
    [Fact]
    public void Levels_OnlyStrongReadsAhead()
    {
        Assert.Equal(["普通", "強い"], AiWeights.Levels.Select(l => l.Name));
        Assert.Same(AiWeights.Npc, AiWeights.Levels[0].Weights);
        Assert.Same(AiWeights.Strong, AiWeights.Levels[1].Weights);
        Assert.True(AiWeights.Npc.Lethal);
        Assert.Equal(0, AiWeights.Npc.Rollouts);
        Assert.Equal((9, true), (AiWeights.Strong.RolloutTurns, AiWeights.Strong.Rollouts > 0));
        Assert.Equal(0, new SearchAi().W.Rollouts);
        Assert.False(new SearchAi().W.Lethal);
    }

    // ---------------- 仮想の続きを打たせる読み（AiWeights.Rollouts） ----------------

    private static readonly AiWeights RolloutOn = AiWeights.Default with { Lethal = true, Rollouts = 200, RolloutTurns = 5 };

    private static void StackVaried(Game g, int p, params int[] nos)
    {
        foreach (int no in nos) g.Deck[p].Add(Get(no));
    }

    // 5マナで、5コスト 5/5 を1体より、3コスト 4/4 と 2コスト 4/4 の2体のほうがよい。1枚ずつの選び方は 5/5 を出してマナを使い切る
    [Fact]
    public void Rollout_PrefersTwoCheapUnitsOverOneBig()
    {
        Game Setup()
        {
            var g = NewGame();
            StackDeck(g, 0, 8);
            StackDeck(g, 1, 8);
            Hold(g, 0, V(5, 5, 5));
            Hold(g, 0, V(3, 4, 4));
            Hold(g, 0, V(2, 4, 4));
            return g;
        }

        var on = Setup();
        // 5ターン先まで読むと、この盤面はほぼ互角で乱数しだいになる。NPC と同じ3ターン先なら、種を変えても2体を選ぶ
        new SearchAi { W = RolloutOn with { Rollouts = 600, RolloutTurns = 3 } }.Play(on, 0, 5);
        Assert.Equal(2, on.CountUnits(0));

        var off = Setup();
        new SearchAi().Play(off, 0, 5);
        Assert.Equal(1, off.CountUnits(0)); // 今の AI は1体だけ（この盤面を選んだ理由）
    }

    /// <summary>両者に盤面と手札のある中盤の局面。相手の手札と両者の山札は hidden で変わる（枚数は同じ）</summary>
    private static Game MidGame(bool hidden)
    {
        var g = NewGame(7);
        Put(g, 0, Row.Front, 0, Get(4));
        Put(g, 1, Row.Front, 0, Get(6));
        Put(g, 1, Row.Front, 1, Get(16));
        foreach (int no in new[] { 59, 61, 35, 25, 68 }) Hold(g, 0, Get(no));
        // 自分の山札は中身が同じで並びだけ違う。相手の手札と山札は中身も違う
        int[] mine = [3, 9, 51, 58, 70, 39, 27, 41];
        StackVaried(g, 0, hidden ? mine.Reverse().ToArray() : mine);
        StackVaried(g, 1, hidden ? [72, 72, 56, 54, 70, 66] : [3, 3, 4, 5, 6, 7]);
        foreach (int no in hidden ? new[] { 72, 70, 56 } : [14, 58, 3]) Hold(g, 1, Get(no));
        g.Refresh();
        return g;
    }

    // 人が知り得ない情報を使わない：自分の山札の並びと、相手の手札・山札の中身だけが違う2つの局面で、同じ手を選ぶ
    // （占術で引いた後は手札が本当に違うので、引くカードを外した手札でも、入れた手札の1枚目でも確かめる）
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rollout_IgnoresHiddenCards(bool withDraw)
    {
        Game a = MidGame(false), b = MidGame(true);
        foreach (var g in new[] { a, b })
        {
            if (!withDraw) g.Hand[0].RemoveAll(c => c.No is 61 or 68);
            g.Events = new();
        }
        var ai = new SearchAi { W = RolloutOn };
        ai.Play(a, 0, 6);
        ai.Play(b, 0, 6);
        var pa = a.Events!.OfType<CardPlayed>().Select(e => e.ToString()).ToList();
        var pb = b.Events!.OfType<CardPlayed>().Select(e => e.ToString()).ToList();
        Assert.NotEmpty(pa);
        if (withDraw) Assert.Equal(pa[0], pb[0]);
        else Assert.Equal(pa, pb);
    }

    // 見えない情報の引き直し：枚数・自分の山札の中身・相手の手札のトークン（手札に加わるところが見えている）は変わらず、元の盤面には触らない
    [Fact]
    public void Determinize_KeepsWhatIsPublic()
    {
        var g = MidGame(false);
        Hold(g, 1, CardPool.Bodyguard);
        string before = string.Join(",", g.Deck[0]) + "|" + string.Join(",", g.Hand[1]) + "|" + string.Join(",", g.Deck[1]);
        var d = SearchAi.Determinize(g, 0, new Rng(3));
        Assert.Equal(before, string.Join(",", g.Deck[0]) + "|" + string.Join(",", g.Hand[1]) + "|" + string.Join(",", g.Deck[1]));
        Assert.Equal(g.Hand[0], d.Hand[0]);
        Assert.Equal(g.Deck[0].OrderBy(c => c.No), d.Deck[0].OrderBy(c => c.No));
        Assert.Equal(g.Hand[1].Count, d.Hand[1].Count);
        Assert.Equal(g.Deck[1].Count, d.Deck[1].Count);
        Assert.Contains(CardPool.Bodyguard, d.Hand[1]);
    }

    // 並列に読んでも、同じ手を選ぶ（画面では並列、測定では1本で動かすため）
    [Fact]
    public void Rollout_ParallelGivesSameMoves()
    {
        List<string> Moves(bool parallel)
        {
            var g = MidGame(false);
            g.Events = new();
            new SearchAi { W = RolloutOn with { RolloutParallel = parallel } }.Play(g, 0, 6);
            return g.Events.Select(e => e.ToString()!).ToList();
        }
        Assert.Equal(Moves(false), Moves(true));
    }

    // 計算の量の上限：とても小さくしても止まらずに、反則のない手を選んで終わる
    [Fact]
    public void Rollout_WorkLimitStillPlays()
    {
        var g = MidGame(false);
        new SearchAi { W = RolloutOn with { RolloutWork = 0 } }.Play(g, 0, 6);
        Assert.True(g.CountUnits(0) + g.Spells.Count > 1); // 初めからいた1体のほかに、何か出している
    }
}
