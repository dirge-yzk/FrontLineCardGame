using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

// 拡張8「夜と狩人」：【夜】と、消滅
public partial class CardScenarioTests
{
    // ---------------- 【夜】 ----------------

    // 狼憑き: 夜（相手の戦闘フェイズ開始時から相手のターン終了時まで）だけ 3/3【先制攻撃】。自分のターンは 2/3
    [Fact, Covers(251)]
    public void Night_WerewolfTouchedIsStrongerOnlyInTheOpponentsBattle()
    {
        foreach (int turn in new[] { 5, 6 })
        {
            var g = NewGame(turn);
            int p = g.CurrentPlayer;
            var wolf = Put(g, 1, Row.Front, 0, Get(251));
            var foe = Put(g, 0, Row.Front, 0, V(3, 3, 3));
            Assert.Equal(2, wolf.Atk); // プレイフェイズは、相手のターンでも夜ではない
            g.Battle(p);
            if (turn == 5) // 手番はプレイヤー0。狼憑きの側の夜：先制の3点で倒し、攻撃を受けない
            {
                Assert.Equal((3, 0), (wolf.Hp, foe.Hp));
                Assert.Null(g.At(0, Row.Front, 0));
                Assert.Equal(3, wolf.Atk); // 夜はターン終了時まで続く
                Assert.True(wolf.Has(Keyword.FirstStrike));
            }
            else // 自分のターン：2点を与え、3点を受けて倒れる
            {
                Assert.Equal(1, foe.Hp);
                Assert.Null(g.At(1, Row.Front, 0));
            }
            g.EndTurn(p);
            Assert.Equal(2, wolf.Atk);
            Assert.False(wolf.Has(Keyword.FirstStrike));
        }
    }

    // 狼憑き: 複製した盤面でも、夜の途中から続けられる。凍結の間は、夜の効果も働かない
    [Fact]
    public void Night_SurvivesCloneAndIsOffWhileFrozen()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(251));
        var ice = Freeze(g, Put(g, 1, Row.Front, 1, Get(251)));
        g.Battle(0);
        Assert.Equal(2, ice.Atk);
        var c = g.Clone();
        c.Refresh();
        Assert.Equal(3, c.At(1, Row.Front, 0)!.Atk);
        c.EndTurn(0);
        Assert.Equal(2, c.At(1, Row.Front, 0)!.Atk);
    }

    // 蝙蝠: 夜に破壊されると、同じ場所に効果のない1/1の蝙蝠トークンが出る。トークンからは出ない
    [Fact, Covers(254)]
    public void Night_BatLeavesATokenOnlyAtNight()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(254));
        Put(g, 0, Row.Front, 0, V(3, 3, 9));
        g.Battle(0);
        var token = g.At(1, Row.Front, 0)!;
        Assert.Same(CardPool.BatToken, token.Card);
        Assert.Equal((1, 1, 1), (token.Atk, token.Hp, g.Grave[1].Count));
        g.EndTurn(0);
        g.Turn = 7;
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));

        // 自分のターンの戦闘と、相手のプレイフェイズのスペル（夜の前）では出ない
        var day = NewGame(6);
        Put(day, 1, Row.Front, 0, Get(254));
        Put(day, 0, Row.Front, 0, V(3, 3, 9));
        day.Battle(1);
        Assert.Null(day.At(1, Row.Front, 0));
        var play = NewGame();
        Put(play, 1, Row.Front, 0, Get(254));
        Cast(play, 0, 59, Target.Slot(Row.Front, 0)); // 雷撃
        Assert.Null(play.At(1, Row.Front, 0));
    }

    // 蝙蝠: 先制攻撃ラウンドで倒れると、トークンは攻撃ラウンドで正面をふさぎ、攻撃する
    [Fact]
    public void Night_BatTokenJoinsTheSecondRound()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(254));
        var first = Put(g, 0, Row.Front, 0, Card.Unit("先制（試験用）", 3, 2, 5, Keyword.FirstStrike));
        g.Battle(0);
        Assert.Same(CardPool.BatToken, g.At(1, Row.Front, 0)!.Card);
        Assert.Equal((4, 20), (first.Hp, g.Life[1]));
    }

    // 満月: 自分のユニットは夜だけ +1/+0。いつでも【キーワード能力】を持つ扱い。禁呪には効かない。場を離れれば消える
    [Fact, Covers(255)]
    public void FullMoon_GivesNightToOwnUnits()
    {
        var g = NewGame(6);
        var a = Put(g, 1, Row.Front, 0, V(2, 2, 9));
        var rear = Put(g, 1, Row.Rear, 0, V(2, 2, 9));
        var ward = Put(g, 1, Row.Front, 1, Get(52)); // 呪禁巨像 4/8【禁呪】
        var foe = Put(g, 0, Row.Front, 0, V(2, 2, 9));
        Cast(g, 1, 255, Target.None);
        Assert.True(a.HasKeywordAbility);
        Assert.False(foe.HasKeywordAbility);
        Assert.Equal(2, a.Atk);
        g.Battle(1);
        Assert.Equal((2, 7), (a.Atk, foe.Hp));
        g.EndTurn(1);
        g.Turn = 7;
        g.Battle(0);
        Assert.Equal((3, 3, 4, 2), (a.Atk, rear.Atk, ward.Atk, foe.Atk));
        Assert.Equal(4, foe.Hp); // 7 − 3
        g.EndTurn(0);
        Assert.Equal((2, 2), (a.Atk, rear.Atk));
        g.RemoveInstallation(1);
        Assert.False(a.HasKeywordAbility);
        g.Turn = 9;
        g.Battle(0);
        Assert.Equal(2, a.Atk);
    }

    // ---------------- 人狼・吸血鬼 ----------------

    // 人狼: 相手のターンの戦闘でも、正面が空いていればプレイヤーを攻撃する。ふさがれていればユニットを攻撃する。ほかのユニットは攻撃しない
    [Fact, Covers(252)]
    public void Werewolf_AttacksThePlayerInBothTurns()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(252));
        Put(g, 1, Row.Front, 1, V(3, 3, 9));
        var mine = Put(g, 0, Row.Front, 2, V(2, 2, 9)); // 正面は空き
        g.Battle(0);
        Assert.Equal((16, 18), (g.Life[0], g.Life[1])); // 同じ戦闘で、両方のプレイヤーがダメージを受ける
        Assert.Equal(9, mine.Hp);
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal((9, 18), (g.Life[0], g.Life[1])); // 自分のターンは、どちらも攻撃する（4 + 3）

        var h = NewGame();
        Put(h, 1, Row.Front, 0, Get(252));
        var wall = Put(h, 0, Row.Front, 0, V(2, 1, 9));
        h.Battle(0);
        Assert.Equal((5, 20), (wall.Hp, h.Life[0]));

        var s = NewGame(); // 結界で減る。両者のライフが同時に0以下になれば引き分け
        Put(s, 1, Row.Front, 0, Get(252));
        Put(s, 0, Row.Front, 1, V(4, 4, 4));
        Cast(s, 0, 62, Target.None);
        s.Battle(0);
        Assert.Equal((18, 16), (s.Life[0], s.Life[1]));
        s.Life[0] = 2;
        s.Life[1] = 4;
        s.Battle(0);
        Assert.True(s.IsDraw);
    }

    // 人狼: 相手のターンに本体へ与えたダメージも、与えたユニットごとにイベントで出る（受けたプレイヤーが正しい）
    [Fact]
    public void Werewolf_FaceDamageEventsNameTheRightPlayer()
    {
        var g = NewGame();
        var wolf = Put(g, 1, Row.Front, 0, Get(252));
        var mine = Put(g, 0, Row.Front, 1, V(3, 3, 9));
        g.Events = [];
        g.Battle(0);
        Assert.Equal([(1, 3, (int?)mine.Id, 17), (0, 4, (int?)wolf.Id, 16)],
            g.Events.OfType<FaceDamaged>().Select(e => (e.Player, e.Amount, e.SourceId, e.Life)));
    }

    // 吸血鬼: 自分のターンに与えたダメージ（ユニットとプレイヤー）の分だけ、ターン終了時に耐久力が増える。相手のターンの分は数えない
    [Fact, Covers(253)]
    public void Vampire_GrowsByTheDamageItDealtThisTurn()
    {
        var g = NewGame();
        var v = Put(g, 0, Row.Front, 0, Get(253));
        g.Battle(0);
        g.EndTurn(0);
        Assert.Equal((16, 4, 8), (g.Life[1], v.Atk, v.Hp)); // プレイヤーに4
        g.Turn = 6;
        var foe = Put(g, 1, Row.Front, 0, Card.Unit("装甲（試験用）", 3, 1, 20, "", new FrontLine.Core.Cards.Abilities.ArmorAbility(1)));
        g.Battle(1);
        g.EndTurn(1);
        Assert.Equal((17, 7), (foe.Hp, v.Hp)); // 相手のターンに与えた3は数えない
        g.Turn = 7;
        g.Battle(0);
        g.EndTurn(0);
        Assert.Equal((14, 7 - 1 + 3), (foe.Hp, v.Hp)); // 【装甲】で減った後の3
    }

    // ---------------- 狩人 ----------------

    // 祓魔師: 戦闘で破壊したユニットは消滅する：破壊時の効果も【撤退】も【道連れ】も働かず、墓地にも手札にも行かない
    [Fact, Covers(256)]
    public void Exorcist_VanishesWhatItKills()
    {
        foreach (int no in new[] { 25, 14, 86, 19 }) // 錬成卵、斥候【撤退】、密使（1枚引く）、爆裂茸
        {
            var g = NewGame();
            StackDeck(g, 1, 3);
            var priest = Put(g, 0, Row.Front, 0, Get(256));
            var foe = Put(g, 1, Row.Front, 0, Get(no));
            g.Battle(0);
            Assert.Null(g.At(1, Row.Front, 0));
            Assert.Equal((0, 0, 4 - foe.Atk, 20), (g.Hand[1].Count, g.Grave[1].Count, priest.Hp, g.Life[0]));
        }
        // 相手のターンの戦闘でも。【道連れ】は「戦闘で破壊時」の効果なので働かない
        var h = NewGame(6);
        var p = Put(h, 0, Row.Front, 0, Get(256));
        Put(h, 1, Row.Front, 0, Get(16)); // 毒蛇
        h.Battle(1);
        Assert.Equal(3, p.Hp);
        Assert.Empty(h.Grave[1]);
        // 倒しきれなければ、消滅の印は残らない
        var k = NewGame();
        Put(k, 0, Row.Front, 0, Get(256));
        var big = Put(k, 1, Row.Front, 0, V(5, 1, 9));
        k.Battle(0);
        Assert.False(big.Vanish);
    }

    // 祓魔師: 相打ちでも、道連れで破壊した相手も消滅させる。「破壊されるたび」はふつうに働く
    [Fact]
    public void Exorcist_VanishesEvenWhenItDies()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(256));
        Put(g, 1, Row.Front, 0, Card.Unit("相打ち（試験用）", 4, 4, 4, Keyword.Retreat));
        var schemer = Put(g, 1, Row.Front, 3, Get(87)); // 奸臣
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal((1, 0, 0), (g.Grave[0].Count, g.Grave[1].Count, g.Hand[1].Count)); // 祓魔師はふつうに墓地へ
        Assert.Equal(3, schemer.Atk);

        var h = NewGame();
        var priest = Put(h, 0, Row.Front, 0, Get(256));
        h.GrantKeyword(priest, Keyword.Poison);
        Put(h, 1, Row.Front, 0, Card.Unit("大きい（試験用）", 4, 4, 9, Keyword.Retreat));
        h.Battle(0);
        Assert.Equal((0, 0), (h.UnitCount(), h.Hand[1].Count + h.Grave[1].Count));
    }

    // 祓魔師: 夜の蝙蝠も消滅する
    [Fact]
    public void Exorcist_StopsTheBat()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(256));
        Put(g, 1, Row.Front, 0, Get(254));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
    }

    // 聖火: 今いる相手のユニットは、いつ、何で破壊されても消滅する。後から出たユニットと、禁呪、自分のユニットには働かない。1枚引く
    [Fact, Covers(257)]
    public void HolyFire_EnemiesVanishWhenDestroyed()
    {
        var g = NewGame();
        StackDeck(g, 0, 1);
        var egg = Put(g, 1, Row.Front, 0, Get(25));
        var ward = Put(g, 1, Row.Front, 1, Get(52));
        var own = Put(g, 0, Row.Front, 3, Get(25));
        Cast(g, 0, 257, Target.None);
        Assert.Equal((true, false, false, 1), (egg.Vanish, ward.Vanish, own.Vanish, g.Hand[0].Count));
        var late = Put(g, 1, Row.Front, 2, Get(25));
        Assert.True(g.Clone().At(1, Row.Front, 0)!.Vanish);
        g.EndTurn(0);
        g.Turn = 7; // ターンが変わっても続く
        Cast(g, 0, 59, Target.Slot(Row.Front, 0));
        Cast(g, 0, 59, Target.Slot(Row.Front, 2));
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Same(CardPool.EggBeast, g.At(1, Row.Front, 2)!.Card);
        Assert.Equal([late.Card], g.Grave[1]);
    }

    // 聖火: 時間の逆行で消える。凍結の間は働かず、ふつうに墓地へ行く
    [Fact]
    public void HolyFire_IsRemovedByRewindAndOffWhileFrozen()
    {
        var g = NewGame();
        var u = Put(g, 1, Row.Front, 0, Get(86));
        g.GrantVanish(u);
        Cast(g, 0, 184, Target.None);
        Assert.False(u.Vanish);
        g.GrantVanish(u);
        Freeze(g, u);
        g.Kill(new Pos(1, Row.Front, 0));
        Assert.Single(g.Grave[1]);
    }

    // 熟練の狩人: 戦闘で相手のユニットを破壊するたび（どちらのターンでも）1枚引く。倒しきれなければ引かない
    [Fact, Covers(258)]
    public void VeteranHunter_DrawsOnCombatKill()
    {
        foreach (int turn in new[] { 5, 6 })
            foreach (int hp in new[] { 3, 4 })
            {
                var g = NewGame(turn);
                StackDeck(g, 0, 3);
                var hunter = Put(g, 0, Row.Front, 0, Get(258));
                Put(g, 1, Row.Front, 0, V(3, 2, hp));
                g.Battle(g.CurrentPlayer);
                Assert.Equal(hp == 3 ? (1, 5) : (0, 3), (g.Hand[0].Count, hunter.Hp));
            }
    }

    // 説明欄：【夜(…)】の括弧の中のキーワード能力の説明も出る
    [Fact]
    public void Night_HelpListsTheKeywordsInside()
    {
        Assert.Equal(["先制攻撃", "夜"], KeywordHelp.For(Get(251)).Select(k => k.Name));
        Assert.Equal(["夜"], KeywordHelp.For(Get(254)).Select(k => k.Name));
        Assert.True(Get(254).HasKeywordAbility);
        Assert.False(CardPool.BatToken.HasKeywordAbility);
    }
}
