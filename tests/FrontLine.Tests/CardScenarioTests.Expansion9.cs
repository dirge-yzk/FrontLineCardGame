using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

// 拡張8「闇夜と狩人」：【夜】と、消滅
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

    // 満月: 自分のユニットは夜だけ +1/+1（受けたダメージは残る）。いつでも【キーワード能力】を持つ扱い。禁呪には効かない。場を離れれば消える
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
        Assert.Equal((4, 10, 8), (foe.Hp, rear.Hp, ward.Hp)); // 7 − 3
        g.EndTurn(0);
        Assert.Equal((2, 2, 9, 9), (a.Atk, rear.Atk, rear.Hp, rear.MaxHp));
        g.RemoveInstallation(1);
        Assert.False(a.HasKeywordAbility);
        g.Turn = 9;
        g.Battle(0);
        Assert.Equal(2, a.Atk);
    }

    // 満月: 夜の間に元の耐久力以上のダメージを受けたユニットは、夜の終わりに倒れる。同時に倒れるので、並びによらない（奸臣は育って生き残らない）
    [Theory, InlineData(1), InlineData(-1)]
    public void FullMoon_WoundedUnitsDieTogetherWhenNightEnds(int side)
    {
        var g = NewGame();
        Put(g, 1, Row.Front, side, Get(87)); // 奸臣 2/4
        Put(g, 1, Row.Front, 2 * side, V(1, 1, 1));
        Put(g, 0, Row.Front, side, V(4, 4, 9));
        Put(g, 0, Row.Front, 2 * side, V(1, 1, 9));
        Cast(g, 1, 255, Target.None);
        g.Battle(0);
        Assert.Equal((1, 1), (g.At(1, Row.Front, side)!.Hp, g.At(1, Row.Front, 2 * side)!.Hp));
        g.EndTurn(0);
        Assert.Null(g.At(1, Row.Front, side));
        Assert.Null(g.At(1, Row.Front, 2 * side));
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
        Assert.Equal((17, 18), (g.Life[0], g.Life[1])); // 同じ戦闘で、両方のプレイヤーがダメージを受ける
        Assert.Equal(9, mine.Hp);
        g.EndTurn(0);
        g.Turn = 6;
        g.Battle(1);
        Assert.Equal((11, 18), (g.Life[0], g.Life[1])); // 自分のターンは、どちらも攻撃する（3 + 3）

        var h = NewGame();
        Put(h, 1, Row.Front, 0, Get(252));
        var wall = Put(h, 0, Row.Front, 0, V(2, 1, 9));
        h.Battle(0);
        Assert.Equal((6, 20), (wall.Hp, h.Life[0]));

        var s = NewGame(); // 結界で減る。両者のライフが同時に0以下になれば引き分け
        Put(s, 1, Row.Front, 0, Get(252));
        Put(s, 0, Row.Front, 1, V(4, 4, 4));
        Cast(s, 0, 62, Target.None);
        s.Battle(0);
        Assert.Equal((19, 16), (s.Life[0], s.Life[1]));
        s.Life[0] = 1;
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
        Assert.Equal([(1, 3, (int?)mine.Id, 17), (0, 3, (int?)wolf.Id, 17)],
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

    // 祓魔師: 相打ちでも消滅させる。「破壊されるたび」はふつうに働く。【道連れ】で破壊した相手は、戦闘で破壊したのではないので消滅しない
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
        Assert.Equal((0, 1), (h.UnitCount(), h.Hand[1].Count)); // 【撤退】が働く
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

    // 熟練の狩人・処刑人: 味方の【道連れ】で倒れた相手は、戦闘で破壊したのではないので数えない
    [Fact]
    public void CombatKill_DoesNotCountPoison()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, Get(258));
        Put(g, 0, Row.Rear, 0, Card.Unit("道連れ（試験用）", 1, 1, 1, Keyword.Poison));
        var executioner = Put(g, 0, Row.Front, 1, Get(44));
        Put(g, 1, Row.Front, 0, Card.Unit("射撃（試験用）", 5, 2, 6, Keyword.Shooter | Keyword.FirstStrike)); // 後衛を撃つ
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Empty(g.Hand[0]);
        Assert.Equal((3, 6), (executioner.Atk, executioner.Hp));
    }

    // 魔女裁判: 3ダメージ。倒しきれなければ（【装甲】で減って0でも）【凍結】。倒した時に同じ場所へ出たトークンは凍らない
    [Fact, Covers(260)]
    public void WitchTrial_FreezesTheSurvivor()
    {
        var g = NewGame();
        var big = Put(g, 1, Row.Front, 0, V(4, 3, 5));
        Cast(g, 0, 260, Target.Slot(Row.Front, 0));
        Assert.Equal((2, true), (big.Hp, big.Frozen));
        Put(g, 1, Row.Front, 1, Get(25)); // 錬成卵
        Cast(g, 0, 260, Target.Slot(Row.Front, 1));
        var beast = g.At(1, Row.Front, 1)!;
        Assert.Equal((CardPool.EggBeast, false), (beast.Card, beast.Frozen));
        var armored = Put(g, 1, Row.Front, 2, Card.Unit("装甲（試験用）", 3, 1, 2, "", new FrontLine.Core.Cards.Abilities.ArmorAbility(3)));
        Cast(g, 0, 260, Target.Slot(Row.Front, 2));
        Assert.Equal((2, true), (armored.Hp, armored.Frozen));
    }

    // 火刑台: 両者のターン終了時、ダメージを受けている相手のユニットだけに1ダメージ。無傷・自分のユニット・禁呪には働かない
    [Fact, Covers(261)]
    public void Stake_BurnsWoundedEnemiesAtBothTurnEnds()
    {
        var g = NewGame();
        var hurt = Put(g, 1, Row.Front, 0, V(4, 1, 5));
        var rear = Put(g, 1, Row.Rear, 0, V(4, 1, 5));
        var fine = Put(g, 1, Row.Front, 1, V(4, 1, 5));
        var ward = Put(g, 1, Row.Front, 2, Get(52));
        var own = Put(g, 0, Row.Front, 3, V(4, 1, 5));
        foreach (var u in new[] { hurt, rear, ward, own }) g.Hurt(u, 1);
        Cast(g, 0, 261, Target.None);
        Assert.Equal(4, hurt.Hp); // 使った時には働かない
        g.EndTurn(0);
        Assert.Equal((3, 3, 5, 7, 4), (hurt.Hp, rear.Hp, fine.Hp, ward.Hp, own.Hp));
        g.Turn = 6;
        g.EndTurn(1); // 相手のターン終了時も
        Assert.Equal((2, 2, 5, 7, 4), (hurt.Hp, rear.Hp, fine.Hp, ward.Hp, own.Hp));
    }

    // 火刑台: 前進より前に働く（倒れた前衛の後ろから、後衛が前進する）。【衰弱】などの-1/-1はダメージに数えない
    [Fact]
    public void Stake_KillsBeforeTheAdvance()
    {
        var g = NewGame(6);
        var front = Put(g, 1, Row.Front, 0, V(2, 1, 2));
        var rear = Put(g, 1, Row.Rear, 0, V(2, 1, 4));
        g.Hurt(front, 1);
        g.Weaken(rear, 1, 1);
        Cast(g, 0, 261, Target.None);
        g.EndTurn(1);
        Assert.Same(rear, g.At(1, Row.Front, 0));
        Assert.Equal((3, 3), (rear.Hp, rear.MaxHp));
    }

    // 呪詛師: 相手の戦闘フェイズ開始時に、相手のユニットすべて（後衛・禁呪も）が-1/-1。残り1のユニットは戦わずに倒れる。ターン終了時に戻る
    [Fact, Covers(262)]
    public void Witch_WeakensEnemiesAtNight()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(262));
        var ally = Put(g, 1, Row.Front, 3, V(2, 2, 2));
        var foe = Put(g, 0, Row.Front, 0, V(3, 3, 4));
        var ward = Put(g, 0, Row.Rear, 1, Get(52)); // 呪禁巨像 4/8
        Put(g, 0, Row.Front, 1, V(1, 5, 1)); // 正面は空き
        Put(g, 0, Row.Front, 2, V(1, 0, 3));
        g.Refresh();
        Assert.Equal((3, 4), (foe.Atk, foe.Hp));
        g.Battle(0);
        Assert.Equal((2, 1, 3), (foe.Atk, foe.Hp, foe.MaxHp)); // 4 − 1 − 2
        Assert.Equal((3, 7), (ward.Atk, ward.Hp));
        Assert.Null(g.At(0, Row.Front, 1));
        Assert.Equal((2, 2, 20), (ally.Atk, ally.Hp, g.Life[1])); // 倒れた 5/1 は攻撃していない
        g.EndTurn(0);
        Assert.Equal((3, 2, 4), (foe.Atk, foe.Hp, foe.MaxHp));
        g.Turn = 6;
        g.Battle(1); // 自分のターンは夜ではない
        Assert.Equal(3, foe.Atk);
    }

    // 呪詛師: 夜の始まりに倒れたユニットの破壊時の効果で決着がつけば、戦闘はしない。凍結の間は働かない
    [Fact]
    public void Witch_DeathsAtNightfallCanEndTheGame()
    {
        var g = NewGame();
        Put(g, 1, Row.Front, 0, Get(262));
        var mush = Put(g, 0, Row.Front, 3, Get(19)); // 爆裂茸
        Put(g, 0, Row.Front, 1, V(5, 5, 5));
        g.Hurt(mush, 2);
        g.Life[1] = 1;
        g.Battle(0);
        Assert.Equal((0, 0), (g.Life[1], g.Winner));

        var h = NewGame();
        Freeze(h, Put(h, 1, Row.Front, 0, Get(262)));
        var foe = Put(h, 0, Row.Front, 1, V(1, 1, 1));
        h.Battle(0);
        Assert.Equal((1, 1), (foe.Atk, foe.Hp));
    }

    // 呪詛師: 夜の始まりに同時に倒れる時は、並びによらない。イベントは戦闘の始まりの後
    [Fact]
    public void Witch_NightfallDeathsAreSimultaneous()
    {
        foreach (int side in new[] { 1, -1 })
        {
            var g = NewGame();
            Put(g, 1, Row.Front, 0, Get(262));
            var s = Put(g, 0, Row.Front, side, Get(87)); // 奸臣 2/4
            Put(g, 0, Row.Front, 2 * side, V(1, 1, 1));
            g.Hurt(s, 3);
            g.Events = [];
            g.Battle(0);
            Assert.Null(g.At(0, Row.Front, side)); // 一緒に倒れるので、育って生き残ることはない
            var e = g.Events.ToList();
            Assert.True(e.FindIndex(x => x is BattleStarted) < e.FindIndex(x => x is UnitDestroyed));
        }
    }

    // 夜の王: 両隣の前衛に蝙蝠トークンを出し、敵味方どちらのユニットが、どう破壊されても +1/+1 する（いつでも）
    [Fact, Covers(263)]
    public void NightKing_BringsBatsAndGrowsOnEveryDeath()
    {
        var g = NewGame();
        var taken = Put(g, 0, Row.Front, 1, V(1, 1, 1));
        Hold(g, 0, Get(263));
        g.Place(0, Get(263), Target.Slot(Row.Front, 0));
        var king = g.At(0, Row.Front, 0)!;
        Assert.Same(CardPool.BatToken, g.At(0, Row.Front, -1)!.Card);
        Assert.Same(taken, g.At(0, Row.Front, 1));
        Assert.Equal((5, 6), (king.Atk, king.Hp));
        Put(g, 1, Row.Front, 3, V(1, 1, 1));
        Cast(g, 0, 59, Target.Slot(Row.Front, 3)); // 相手のユニット
        Assert.Equal((6, 7), (king.Atk, king.Hp));
        g.Kill(new Pos(0, Row.Front, 1)); // 自分のユニット
        Assert.Equal((7, 8), (king.Atk, king.Hp));
        Freeze(g, king);
        g.Kill(new Pos(0, Row.Front, -1));
        Assert.Equal(7, king.Atk);
    }

    // 夜の王: 夜の蝙蝠が倒れ、出たトークンも倒れれば、2回育つ。同じラウンドに自分も倒れるなら育たない
    [Fact]
    public void NightKing_WithBatsAtNight()
    {
        var g = NewGame();
        var king = Put(g, 1, Row.Front, 2, Get(263));
        Put(g, 1, Row.Front, 0, Get(254));
        Put(g, 0, Row.Front, 0, Card.Unit("二段（試験用）", 4, 3, 9, Keyword.DoubleStrike));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal((7, 8), (king.Atk, king.Hp));

        var h = NewGame();
        Put(h, 1, Row.Front, 0, Get(263));
        Put(h, 1, Row.Front, 1, V(1, 1, 1));
        Put(h, 0, Row.Front, 0, V(4, 7, 9));
        Put(h, 0, Row.Front, 1, V(4, 4, 9));
        h.Battle(0);
        Assert.Null(h.At(1, Row.Front, 0));
    }

    // 亡霊: 自分のターンの戦闘では攻撃されない（狙う相手は攻撃せず、ほかを狙い直さない）。相手のターンには攻撃される。効果のダメージは受ける
    [Fact, Covers(264)]
    public void Ghost_IsNotAttackedOnItsOwnTurn()
    {
        foreach (int turn in new[] { 5, 6 })
        {
            var g = NewGame(turn);
            var ghost = Put(g, 0, Row.Front, 0, Get(264));
            var foe = Put(g, 1, Row.Front, 0, V(2, 2, 9));
            var shooter = Put(g, 1, Row.Rear, 0, Card.Unit("射撃（試験用）", 3, 1, 9, Keyword.Shooter));
            g.Battle(g.CurrentPlayer);
            Assert.Equal(7, foe.Hp);
            Assert.Equal(turn == 5 ? 3 : 0, ghost.Hp);
            Assert.Equal((9, 20), (shooter.Hp, g.Life[0]));
        }
        var h = NewGame(); // 【貫通】の余りも、後衛の亡霊で止まる
        Put(h, 0, Row.Front, 0, V(1, 1, 1));
        var rear = Put(h, 0, Row.Rear, 0, Get(264));
        Put(h, 1, Row.Front, 0, Card.Unit("貫通（試験用）", 4, 5, 9, Keyword.Trample));
        h.Battle(0);
        Assert.Equal((3, 20), (rear.Hp, h.Life[0]));
        Cast(h, 1, 59, Target.Slot(Row.Rear, 0));
        Assert.Null(h.At(0, Row.Rear, 0));
    }

    // 夜警: 相手のターン開始時だけ、正面のユニットに1ダメージ（後衛にいても）。倒れれば、相手はそのターンに空いた場所を使える
    [Fact, Covers(265)]
    public void NightWatch_HitsFacingUnitAtEnemyTurnStart()
    {
        var g = NewGame(4);
        StackDeck(g, 0, 5);
        StackDeck(g, 1, 5);
        Put(g, 1, Row.Rear, 0, Get(265));
        Put(g, 1, Row.Front, 1, Get(265));
        var foe = Put(g, 0, Row.Front, 0, V(2, 2, 3));
        Put(g, 0, Row.Front, 1, V(1, 1, 1));
        g.StartTurn(); // ターン5：プレイヤー0（相手）のターン
        Assert.Equal(2, foe.Hp);
        Assert.Null(g.At(0, Row.Front, 1));
        g.StartTurn(); // ターン6：自分のターン
        Assert.Equal(2, foe.Hp);
    }

    // 鎖の狩人: ダメージを与えて生き残った相手を凍らせる。相打ちでも、互いに凍らせ合っても同じ。倒した相手の破壊時の効果は止めない。0ダメージなら凍らない
    [Fact, Covers(266)]
    public void ChainHunter_FreezesWhatItHits()
    {
        var g = NewGame();
        var hunter = Put(g, 0, Row.Front, 0, Get(266));
        var foe = Put(g, 1, Row.Front, 0, V(4, 6, 9));
        g.Battle(0);
        Assert.Null(g.At(0, Row.Front, 0)); // 倒れても働く
        Assert.Equal((8, true), (foe.Hp, foe.Frozen));

        var h = NewGame();
        var a = Put(h, 0, Row.Front, 0, Get(266));
        var b = Put(h, 1, Row.Front, 0, Get(266));
        h.Battle(0);
        Assert.Equal((true, true, 4, 4), (a.Frozen, b.Frozen, a.Hp, b.Hp));
        h.EndTurn(0);
        Assert.Equal((false, true), (a.Frozen, b.Frozen)); // 解けるのは、そのユニットの側のターン終了時

        var k = NewGame();
        Put(k, 0, Row.Front, 0, Get(266));
        Put(k, 1, Row.Front, 0, Get(25)).Hp = 1; // 錬成卵
        Put(k, 0, Row.Front, 1, Get(266));
        var armored = Put(k, 1, Row.Front, 1, Card.Unit("装甲（試験用）", 3, 1, 9, "", new FrontLine.Core.Cards.Abilities.ArmorAbility(1)));
        k.Battle(0);
        Assert.Equal((CardPool.EggBeast, false), (k.At(1, Row.Front, 0)!.Card, k.At(1, Row.Front, 0)!.Frozen));
        Assert.False(armored.Frozen);
    }

    // 鎖の狩人: 先制攻撃で当てれば、相手はその戦闘の攻撃ラウンドで攻撃しない
    [Fact]
    public void ChainHunter_WithFirstStrikeStopsTheAttack()
    {
        var g = NewGame();
        var hunter = Put(g, 0, Row.Front, 0, Get(266));
        g.GrantKeyword(hunter, Keyword.FirstStrike);
        Put(g, 1, Row.Front, 0, V(4, 6, 9));
        g.Battle(0);
        Assert.Equal(5, hunter.Hp);
    }

    // 司祭: 場にいる間、敵味方の修正（永続・常在・戦闘の間・受けたダメージで決まる分）が無効。離れれば、その間に付いた分も含めて戻る
    [Fact, Covers(267)]
    public void Priest_NullifiesAllModifiers()
    {
        var g = NewGame();
        var grown = Put(g, 1, Row.Front, 0, V(2, 2, 3));
        var weak = Put(g, 1, Row.Front, 1, V(2, 5, 5));
        var boar = Put(g, 0, Row.Front, 2, Get(18)); // 突進猪 1/3、自分の戦闘で+4/+0
        g.GrowUnit(grown, 2);
        g.Weaken(weak, 3, 2);
        g.Hurt(grown, 1);
        Assert.Equal((4, 4, 2, 3), (grown.Atk, grown.Hp, weak.Atk, weak.Hp));
        g.Events = [];
        Hold(g, 0, Get(267));
        g.Place(0, Get(267), Target.Slot(Row.Front, 3));
        Assert.Equal((2, 2, 3), (grown.Atk, grown.Hp, grown.MaxHp)); // ダメージは残る
        Assert.Equal((5, 5), (weak.Atk, weak.Hp));
        Assert.Contains(g.Events, e => e is UnitAuraChanged a && a.UnitId == grown.Id && a.HpDelta == -2);
        g.GrowUnit(grown, 1); // 今は効かないが、覚えている
        Assert.Equal((2, 2), (grown.Atk, grown.Hp));
        var c = g.Clone();
        c.Battle(0);
        Assert.Equal(19, c.Life[1]); // 突進猪は1のまま
        c.Kill(new Pos(0, Row.Front, 3));
        c.Refresh();
        Assert.Equal(5, c.At(1, Row.Front, 0)!.Atk);
        g.Kill(new Pos(0, Row.Front, 3));
        g.Refresh();
        Assert.Equal((5, 5, 6), (grown.Atk, grown.Hp, grown.MaxHp));
        Assert.Equal((2, 3), (weak.Atk, weak.Hp));
        _ = boar;
    }

    // 司祭: 受けたダメージが元の耐久力以上になったユニットは、その時に倒れる。【衰弱】の攻撃は何も起こさない。凍結の間は働かない。得たキーワード能力は残る
    [Fact]
    public void Priest_KillsTheOvergrownAndStopsPlague()
    {
        var g = NewGame();
        var grown = Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.GrowUnit(grown, 5);
        g.GrantKeyword(grown, Keyword.Poison);
        g.Hurt(grown, 2);
        var other = g.Clone();
        g.Hurt(grown, 1);
        var priest = Put(g, 0, Row.Front, 3, Get(267));
        g.Refresh();
        Assert.Null(g.At(1, Row.Front, 0));

        var spared = other.At(1, Row.Front, 0)!;
        priest = Put(other, 0, Row.Front, 3, Get(267));
        Put(other, 0, Row.Front, 0, Card.Unit("衰弱（試験用）", 3, 1, 9, Keyword.Plague));
        other.Refresh();
        Assert.True(spared.Has(Keyword.Poison));
        other.Battle(0);
        Assert.Equal((2, 1), (spared.Atk, spared.Hp));
        Freeze(other, priest);
        Assert.Equal((6, 5), (spared.Atk, spared.Hp)); // 2/3 +5/+5、衰弱で-1/-1、ダメージ2
    }

    // 司祭: 【衰弱】の攻撃は何も起こさないので、ほかの攻撃で倒れても「戦闘で破壊した」に数えず（【道連れ】を受けない）、【貫通】の余りも出ない
    [Fact]
    public void Priest_PlagueNeitherKillsNorTramples()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 3, Get(267));
        var cat = Put(g, 0, Row.Front, 0, Get(3)); // 山猫 3/4
        var archer = Put(g, 0, Row.Rear, 0, Get(217)); // 森の狩人 2/2【射撃】【衰弱】
        Put(g, 1, Row.Front, 0, Get(88)); // 死士 3/1【道連れ】
        g.Refresh();
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.PosOf(cat));
        Assert.Equal((2, 2), (archer.Atk, archer.Hp));

        var h = NewGame();
        Put(h, 0, Row.Rear, 3, Get(267));
        Put(h, 0, Row.Rear, 2, Get(187)); // 虚空：全員に【貫通】
        Put(h, 0, Row.Front, 0, Card.Unit("衰弱（試験用）", 3, 9, 9, Keyword.Plague));
        var wall = Put(h, 1, Row.Front, 0, V(1, 1, 2));
        var rear = Put(h, 1, Row.Rear, 0, V(1, 1, 2));
        h.Refresh();
        h.Battle(0);
        Assert.Equal((2, 2, 20), (wall.Hp, rear.Hp, h.Life[1]));
    }

    // 鎖の狩人: 凍らせる夜の王も、同じラウンドの破壊では育つ（破壊と【凍結】は同時）
    [Fact]
    public void ChainHunter_DoesNotStopReactionsToTheSameRound()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 0, Get(266));
        var king = Put(g, 1, Row.Front, 0, Get(263)); // 5/6
        Put(g, 0, Row.Front, 1, V(3, 3, 9));
        Put(g, 1, Row.Front, 1, V(1, 1, 1));
        g.Battle(0); // 狩人と、隣の1/1の2体が倒れる
        Assert.True(king.Frozen);
        Assert.Equal((7, 7), (king.Atk, king.Hp));
    }

    // 司祭: 時間の逆行・「Xになる」と一緒でも、受けたダメージの勘定が合う
    [Fact]
    public void Priest_WithResetAndSetStats()
    {
        var g = NewGame();
        var u = Put(g, 1, Row.Front, 0, V(2, 2, 3));
        g.GrowUnit(u, 2);
        Put(g, 0, Row.Front, 3, Get(267));
        g.Refresh();
        g.Hurt(u, 1);
        g.SetStats(u, 6, 6);
        Assert.Equal((6, 5, 6), (u.Atk, u.Hp, u.MaxHp)); // 「Xになる」は修正ではない
        g.ResetUnit(u);
        Assert.Equal((2, 3, 3), (u.Atk, u.Hp, u.MaxHp));
        g.Kill(new Pos(0, Row.Front, 3));
        g.Refresh();
        Assert.Equal((2, 3, 3), (u.Atk, u.Hp, u.MaxHp));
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
