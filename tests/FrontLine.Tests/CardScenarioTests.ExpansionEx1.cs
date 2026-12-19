using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// EX1弾（候補4枚：調和・事前準備・魂の花・仮面舞踏会）のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。
/// </summary>
public partial class CardScenarioTests
{
    private static void SetDeck(Game g, int p, params Card[] cards)
    {
        g.Deck[p].Clear();
        g.Deck[p].AddRange(cards);
    }

    // 調和: 手札とデッキのコストが奇数のカードを消滅させ（墓地に置かない）、手札から消した枚数だけ引く。調和自身は数えない
    [Fact, Covers(195)]
    public void Harmony_ExilesOddCostAndDrawsForHand()
    {
        var g = NewGame();
        Hold(g, 0, V(1, 1, 1));
        Hold(g, 0, V(2, 2, 2));
        Hold(g, 0, V(3, 3, 3));
        SetDeck(g, 0, V(2, 2, 2), V(4, 4, 4), V(1, 1, 1), V(3, 3, 3), V(2, 2, 2));
        Cast(g, 0, 195, Target.None);
        Assert.Equal(3, g.Hand[0].Count); // 2コスト1枚が残り、消した2枚の分を引く
        Assert.All(g.Hand[0], c => Assert.Equal(0, c.Cost % 2));
        Assert.Single(g.Deck[0]);
        Assert.Equal(0, g.Deck[0][0].Cost % 2);
        Assert.DoesNotContain(g.Grave[0], c => c.Cost % 2 == 1); // 墓地にも置かない
        Assert.Contains(Get(195), g.Grave[0].Concat(g.Spells.Select(s => s.Card)));
    }

    // 事前準備: デッキに0コスト 4/5【先制攻撃】の用心棒を3枚加え、1枚引く。用心棒は手札から0マナで出せる
    [Fact, Covers(196)]
    public void Preparation_ShufflesBodyguardsAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        Cast(g, 0, 196, Target.None);
        Assert.Equal(7, g.Deck[0].Count);
        Assert.Single(g.Hand[0]);
        Assert.Equal(3, g.Deck[0].Concat(g.Hand[0]).Count(c => c == CardPool.Bodyguard));

        var guard = Hold(g, 0, CardPool.Bodyguard);
        Assert.Equal(0, g.CostOf(0, guard));
        var slot = g.Targets(0, guard).First();
        g.Play(0, guard, slot);
        var u = g.At(0, slot.Row, slot.Col)!;
        Assert.Equal((4, 5, true), (u.Atk, u.Hp, u.Has(Keyword.FirstStrike)));
    }

    // 魂の花: 敗北の代わりに、花を墓地に置き、ライフを1にし、ターンを終える。自分の次のターン終了時に敗北する（回復しても助からない）
    [Fact, Covers(197)]
    public void SoulFlower_DelaysDefeatByOneOwnTurn()
    {
        var g = NewGame(turn: 6); // プレイヤー1の手番
        g.Spells.Add(new SpellOnField(0, 5, Get(197)));
        g.Life[0] = 3;
        Put(g, 1, Row.Front, 0, V(5, 5, 5));
        Put(g, 1, Row.Front, 1, V(5, 5, 5));
        g.Battle(1);
        Assert.False(g.IsOver);
        Assert.Equal(1, g.Life[0]);
        Assert.Null(g.InstallationOf(0));
        Assert.Contains(Get(197), g.Grave[0]);
        Assert.True(g.TurnCut);
        Assert.Equal(7, g.DoomTurn[0]);

        // ターンは終わったので、もう戦闘は起きない
        g.Battle(1);
        Assert.Equal(1, g.Life[0]);
        g.EndTurn(1);
        Assert.False(g.TurnCut);
        Assert.False(g.IsOver);

        // 最後の自分のターン：回復しても、終了時に敗北する
        g.Turn = 7;
        g.Life[0] = 10;
        g.EndTurn(0);
        Assert.True(g.IsOver);
        Assert.Equal(1, g.Winner);
        Assert.Equal(0, g.DoomTurn[0]);
    }

    // 魂の花: 自分のターン中に0以下になった時は、相手のターンを挟んで、自分の次のターンの終了時に敗北する。複製にも予約が写る
    [Fact, Covers(197)]
    public void SoulFlower_OnOwnTurn_DoomsAtNextOwnTurn()
    {
        var g = NewGame();
        g.Spells.Add(new SpellOnField(0, 4, Get(197)));
        g.Life[0] = 0;
        g.CheckSoulFlower();
        Assert.Equal((1, 7, true), (g.Life[0], g.DoomTurn[0], g.TurnCut));
        var c = g.Clone();
        Assert.Equal((7, true), (c.DoomTurn[0], c.TurnCut));

        // 花がなければふつうに負ける。両方0以下なら、花のある方だけが助かる
        g = NewGame();
        g.Spells.Add(new SpellOnField(1, 4, Get(197)));
        g.Life[0] = g.Life[1] = -1;
        g.CheckSoulFlower();
        Assert.Equal(1, g.Winner);
    }

    // 魂の花: AI は、負ける読みの時に魂の花を出す（相手の次の戦闘で負けない方を選ぶ）
    [Fact, Covers(197)]
    public void SoulFlower_AiPlaysItWhenLosing()
    {
        var g = NewGame();
        g.Life[0] = 3;
        Put(g, 1, Row.Front, 0, V(5, 5, 5));
        Put(g, 1, Row.Front, 1, V(5, 5, 5));
        var flower = Hold(g, 0, Get(197));
        var ai = new SearchAi { Noise = 0 };
        ai.Play(g, 0, 3);
        Assert.DoesNotContain(flower, g.Hand[0]);
        Assert.NotNull(g.InstallationOf(0));
    }

    // 仮面舞踏会: 6枚引き、手札からランダムに2枚を相手の手札に加え、デッキを入れ替える。デッキ切れの回数は入れ替えない
    [Fact, Covers(198)]
    public void Masquerade_DrawsGivesAndSwapsDecks()
    {
        var g = NewGame();
        StackDeck(g, 0, 10);
        SetDeck(g, 1, V(9, 9, 9), V(9, 9, 9), V(9, 9, 9));
        g.Fatigue[1] = 2;
        Cast(g, 0, 198, Target.None);
        Assert.Equal((4, 2), (g.Hand[0].Count, g.Hand[1].Count));
        Assert.Equal(3, g.Deck[0].Count);
        Assert.All(g.Deck[0], c => Assert.Equal(9, c.Atk));
        Assert.Equal(4, g.Deck[1].Count);
        Assert.Equal((0, 2), (g.Fatigue[0], g.Fatigue[1]));

        // 手札が2枚より少なければ、ある分だけ渡す（引けない分はデッキ切れのダメージ）
        g = NewGame();
        SetDeck(g, 0, V(1, 1, 1));
        Cast(g, 0, 198, Target.None);
        Assert.Equal((0, 1), (g.Hand[0].Count, g.Hand[1].Count));
        Assert.Equal(5, g.Fatigue[0]);
    }

    // AI：デッキの中の用心棒を、引かれる見込みで数える。デッキが薄いほど事前準備の価値が高く、薄いデッキなら事前準備を出す
    [Fact, Covers(196)]
    public void Ai_ValuesBodyguardsInDeckMoreWhenDeckIsThin()
    {
        var g = NewGame();
        double thick = SearchAi.DeckTokenValue(g, 0, 30, 3), thin = SearchAi.DeckTokenValue(g, 0, 6, 3);
        Assert.True(thin > thick * 2, $"薄い {thin} 厚い {thick}");
        Assert.Equal(0, SearchAi.DeckTokenValue(g, 0, 20, 0));

        double ValueOfPreparation(int deck)
        {
            var g = NewGame();
            StackDeck(g, 0, deck);
            var before = SearchAi.StaticEval(g, 0);
            Cast(g, 0, 196, Target.None);
            return SearchAi.StaticEval(g, 0) - before;
        }
        Assert.True(ValueOfPreparation(5) > ValueOfPreparation(30) + 2);

        var h = NewGame();
        StackDeck(h, 0, 6);
        var prep = Hold(h, 0, Get(196));
        new SearchAi { Noise = 0 }.Play(h, 0, 2);
        Assert.DoesNotContain(prep, h.Hand[0]);
    }

    // AI：調和でデッキの奇数のカードを消すと、用心棒が引きやすくなる分を数えて出す。デッキ切れになるほど削る時は数えて控える
    [Fact, Covers(195)]
    public void Ai_PlaysHarmonyToThinTowardBodyguards()
    {
        var g = NewGame();
        SetDeck(g, 0, [.. Enumerable.Range(0, 12).Select(_ => V(3, 3, 3)), CardPool.Bodyguard, CardPool.Bodyguard, CardPool.Bodyguard, V(2, 2, 2), V(2, 2, 2), V(2, 2, 2)]);
        var harmony = Hold(g, 0, Get(195));
        new SearchAi { Noise = 0 }.Play(g, 0, 1);
        Assert.DoesNotContain(harmony, g.Hand[0]);

        g = NewGame();
        SetDeck(g, 0, [.. Enumerable.Range(0, 10).Select(_ => V(3, 3, 3)), V(2, 2, 2)]);
        Assert.True(Get(195).Spell!._effects[0].AiValue(g, 0, Target.None) < 0);
    }

    // AI：仮面舞踏会は、相手のデッキが薄いと（自分がそれを受け取るので）価値が下がる
    [Fact, Covers(198)]
    public void Ai_MasqueradeFearsThinOpponentDeck()
    {
        var g = NewGame();
        StackDeck(g, 0, 20);
        StackDeck(g, 1, 2);
        var e = Get(198).Spell!._effects[0];
        double thinTheirs = e.AiValue(g, 0, Target.None);
        StackDeck(g, 1, 20);
        Assert.True(thinTheirs < e.AiValue(g, 0, Target.None));
    }

    // EX1弾を入れたデッキ同士で、AI同士と人の窓口（GameSession）の両方で、例外なく決着まで進む
    [Fact]
    public void ExpansionEx1_RandomGamesFinish()
    {
        static List<Card> Deck(Rng rng)
        {
            var d = CardPool.ExpansionEx1.SelectMany(c => new[] { c, c }).ToList();
            while (d.Count < 25)
            {
                var c = CardPool.All[rng.Next(CardPool.All.Count)];
                if (d.Count(x => x == c) < c.MaxCopies) d.Add(c);
            }
            return d;
        }
        int saved = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var rng = Rng.FromSeeds(seed);
            var g = new Game(Rules.Current, Deck(rng), Deck(rng), [new SearchAi(), new SearchAi()], rng);
            g.Events = new List<GameEvent>();
            g.Run();
            saved += g.Events.OfType<SpellLeft>().Count(e => e.Card.No == 197);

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
        Assert.True(saved > 0, "魂の花が一度も働かなかった");
    }
}
