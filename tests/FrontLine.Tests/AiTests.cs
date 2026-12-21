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
}
