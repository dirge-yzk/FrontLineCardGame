using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 焦土のプレイ禁止・後衛に出せる場所・【挑発】の試験（2026-12-21 の仕様）。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 焦土: 場にある間、誰もカードをプレイできない
    // ====================================================================

    // 焦土: 使ったターンも相手のターンも、両者ともプレイできない。相手のターンが終わって場を離れると、またプレイできる
    [Fact, Covers(72)]
    public void Annihilate_BlocksPlayUntilOpponentTurnEnds()
    {
        var g = NewGame();
        var unit = V(1, 1, 2);
        Hold(g, 0, unit);
        Hold(g, 1, V(1, 1, 2));
        Assert.True(g.CanPlay(0, unit));
        Cast(g, 0, 72, Target.None);
        Assert.Single(g.Spells);
        Assert.False(g.CanPlay(0, unit)); // 自分もプレイできない
        Assert.Empty(g.Targets(0, unit));
        Assert.False(g.CanPlay(1, g.Hand[1][0])); // 相手もできない
        Assert.Empty(g.Targets(1, g.Hand[1][0]));
        Assert.False(g.CanPlay(0, Get(61)));

        g.EndTurn(0); // 自分のターン終了では残る
        Assert.Single(g.Spells);
        g.Turn = 6;
        Assert.False(g.CanPlay(1, g.Hand[1][0])); // 相手のターンの間も
        g.EndTurn(1);
        Assert.Empty(g.Spells); // 相手のターン終了で場を離れる
        Assert.Contains(Get(72), g.Grave[0]);
        Assert.True(g.CanPlay(1, g.Hand[1][0]));
        Assert.NotEmpty(g.Targets(1, g.Hand[1][0]));
        Assert.True(g.CanPlay(0, unit));
    }

    // ====================================================================
    // 後衛に出せる場所
    // ====================================================================

    private static bool CanPlace(Game g, int p, Row row, int col) => g.LegalSlots(p).Contains(Target.Slot(row, col));

    // 後衛の制限: 盤面が空なら列0の前衛だけ
    [Fact]
    public void RearRule_EmptyBoardAllowsOnlyFrontColumnZero()
    {
        var g = NewGame();
        Assert.Equal([Target.Slot(Row.Front, 0)], g.LegalSlots(0));
        Assert.Equal([Target.Slot(Row.Front, 0)], g.LegalSlots(1));
    }

    // 後衛の制限: 相手のユニットがいる列・自分のユニットの隣の列・自分の前衛の真後ろには出せる。どれでもない列には出せない（前衛は出せる）
    [Fact]
    public void RearRule_AllowedNextToOwnOrFacingEnemyOrBehindOwnFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 1, Row.Front, 3, V(1, 1, 2)); // 相手は離れた列
        Assert.True(CanPlace(g, 0, Row.Rear, 0)); // 自分の前衛の真後ろ
        Assert.True(CanPlace(g, 0, Row.Rear, 1)); // 自分のユニットの隣
        Assert.True(CanPlace(g, 0, Row.Rear, -1)); // 反対側の隣
        Assert.True(CanPlace(g, 0, Row.Rear, 3)); // 相手のユニットがいる列
        Assert.True(CanPlace(g, 0, Row.Front, 2)); // 前衛は制限されない
        Assert.False(CanPlace(g, 0, Row.Rear, 2)); // どれでもない列の後衛
        Assert.False(CanPlace(g, 0, Row.Rear, 4));

        // 相手の後衛だけでも、その列は出せる。自分の後衛のユニットの隣も出せる
        g = NewGame();
        Put(g, 0, Row.Rear, 0, V(1, 1, 2));
        Put(g, 1, Row.Rear, 3, V(1, 1, 2));
        Assert.True(CanPlace(g, 0, Row.Rear, 3));
        Assert.True(CanPlace(g, 0, Row.Rear, 1));
        Assert.False(CanPlace(g, 0, Row.Rear, 2));
    }

    // ====================================================================
    // 【挑発】
    // ====================================================================

    // 挑発: 相手の前衛に挑発がいれば、その正面の前衛にしか出せない（後衛も出せない）
    [Fact, Covers(94)]
    public void Taunt_ForcesPlayInFrontOfTauntingFront()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 1, Row.Front, 1, Get(94));
        Assert.Equal([Target.Slot(Row.Front, 1)], g.LegalSlots(0));
        Assert.Equal([Target.Slot(Row.Front, 1)], g.Targets(0, V(1, 1, 1)));

        // 相手が出す側でも同じ（自分の前衛の挑発は、相手のプレイだけを縛る）
        Assert.NotEqual([Target.Slot(Row.Front, 1)], g.LegalSlots(1));
    }

    // 挑発: 挑発が複数ならどれかの正面
    [Fact, Covers(94)]
    public void Taunt_MultipleTauntsAllowAnyOfTheirFronts()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 1, Row.Front, 1, Get(94));
        Put(g, 1, Row.Front, 2, Get(94));
        Put(g, 1, Row.Front, 3, V(1, 1, 2)); // 挑発でないユニットの正面は縛られない
        var slots = g.LegalSlots(0);
        Assert.Equal(2, slots.Count);
        Assert.Contains(Target.Slot(Row.Front, 1), slots);
        Assert.Contains(Target.Slot(Row.Front, 2), slots);

        // 片方の正面が埋まれば、残りだけ
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Equal([Target.Slot(Row.Front, 2)], g.LegalSlots(0));
    }

    // 挑発: 正面がすべて埋まっていれば制限なし
    [Fact, Covers(94)]
    public void Taunt_NoRestrictionWhenAllFrontsFilled()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Put(g, 1, Row.Front, 1, Get(94));
        var slots = g.LegalSlots(0);
        Assert.Contains(Target.Slot(Row.Front, 0), slots);
        Assert.Contains(Target.Slot(Row.Front, 2), slots);
        Assert.Contains(Target.Slot(Row.Rear, 1), slots);
    }

    // 挑発: 後衛の挑発は効かない
    [Fact, Covers(94)]
    public void Taunt_RearTauntHasNoEffect()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, V(1, 1, 2));
        Put(g, 1, Row.Rear, 1, Get(94));
        var slots = g.LegalSlots(0);
        Assert.Contains(Target.Slot(Row.Front, 2), slots);
        Assert.Contains(Target.Slot(Row.Front, 1), slots);
        Assert.Contains(Target.Slot(Row.Rear, 0), slots);
    }
}
