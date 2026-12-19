using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>UI 向けの部品（個体ID・イベントの記録・人が操作する窓口・表示名）の試験</summary>
public class SessionTests
{
    private static List<Card> RandomDeck(Rng rng)
    {
        var d = new List<Card>();
        while (d.Count < 25)
        {
            var c = CardPool.All[rng.Next(CardPool.All.Count)];
            if (d.Count(x => x == c) < c.MaxCopies) d.Add(c);
        }
        return d;
    }

    private static GameSession NewSession(long seed, int human = 0)
    {
        var rng = Rng.FromSeeds(seed);
        var g = new Game(Rules.Current, RandomDeck(rng), RandomDeck(rng), [new SearchAi(), new SearchAi()], rng);
        return new GameSession(g, human);
    }

    // ====================================================================
    // イベントだけから盤面を組み立てて、本物と照合する（記録の漏れを見つける）
    // ====================================================================

    /// <summary>イベントだけで追いかける盤面</summary>
    private sealed class Shadow
    {
        public readonly Dictionary<int, (Pos Pos, int Hp, int Owner)> Units = new();
        /// <summary>最後に UnitStats で出た値（攻撃力・耐久・最大の耐久）</summary>
        public readonly Dictionary<int, (int Atk, int Hp, int MaxHp)> Stats = new();
        public readonly int[] Life = new int[2], Hand = new int[2], Deck = new int[2];

        public Shadow(Game g)
        {
            for (int p = 0; p < 2; p++) (Life[p], Hand[p], Deck[p]) = (g.Life[p], g.Hand[p].Count, g.Deck[p].Count);
            foreach (var (pos, u) in g.AllUnits()) Units[u.Id] = (pos, u.Hp, u.Owner);
        }

        public void Apply(GameEvent e)
        {
            switch (e)
            {
                case CardDrawn d: Deck[d.Player]--; Hand[d.Player]++; break;
                case CardDiscarded d: Hand[d.Player]--; break;
                case CardPlayed d: Hand[d.Player]--; break;
                case UnitAppeared a:
                    Assert.False(Units.ContainsKey(a.UnitId), $"ID {a.UnitId} が2回出た");
                    Units[a.UnitId] = (a.Pos, a.Hp, a.Owner);
                    break;
                case UnitMoved m:
                    Assert.Equal(m.From, Units[m.UnitId].Pos);
                    Units[m.UnitId] = Units[m.UnitId] with { Pos = m.To };
                    break;
                case UnitDamaged d: SetHp(d.UnitId, Units[d.UnitId].Hp - d.Amount, d.Hp); break;
                case UnitHealed h: SetHp(h.UnitId, Units[h.UnitId].Hp + h.Amount, h.Hp); break;
                case UnitAuraChanged a: SetHp(a.UnitId, Units[a.UnitId].Hp + a.HpDelta, a.Hp); break;
                case UnitGrew gr: SetHp(gr.UnitId, Units[gr.UnitId].Hp + gr.Hp, null); break;
                case UnitPoisoned po: SetHp(po.UnitId, 0, null); break;
                case UnitStats st: Assert.Equal(Units[st.UnitId].Hp, st.Hp); Stats[st.UnitId] = (st.Atk, st.Hp, st.MaxHp); break;
                case UnitDestroyed d:
                    Assert.Equal(d.Pos, Units[d.UnitId].Pos);
                    if (d.ToHand) Hand[Units[d.UnitId].Owner]++;
                    Units.Remove(d.UnitId);
                    Stats.Remove(d.UnitId);
                    break;
                case FaceDamaged f:
                    Life[f.Player] -= f.Amount;
                    Assert.Equal(Life[f.Player], f.Life);
                    break;
                case FaceHealed f:
                    Life[f.Player] += f.Amount;
                    Assert.Equal(Life[f.Player], f.Life);
                    break;
                case CardCopied c: Hand[c.Player]++; break;
            }
        }

        private void SetHp(int id, int hp, int? expect)
        {
            if (expect is int x) Assert.Equal(x, hp);
            Units[id] = Units[id] with { Hp = hp };
        }

        public void Check(Game g, string where)
        {
            var real = g.AllUnits().ToDictionary(x => x.Unit.Id, x => (x.Pos, x.Unit.Hp, x.Unit.Owner));
            Assert.True(real.Count == Units.Count && real.All(kv => Units.TryGetValue(kv.Key, out var s) && s == kv.Value),
                $"{where}: 盤面が合わない 本物[{string.Join(", ", real.Select(kv => $"{kv.Key}:{kv.Value}"))}] 記録[{string.Join(", ", Units.Select(kv => $"{kv.Key}:{kv.Value}"))}]");
            // 攻撃力・最大の耐久：最後に出た UnitStats が今の値と同じ（各操作の終わりに出るので、操作の区切りでは合っているはず）
            foreach (var (pos, u) in g.AllUnits())
                Assert.True(Stats.TryGetValue(u.Id, out var st) && st == (u.Atk, u.Hp, u.MaxHp),
                    $"{where}: {u} の値 本物({u.Atk},{u.Hp},{u.MaxHp}) 記録{(Stats.TryGetValue(u.Id, out var s2) ? s2.ToString() : "なし")}");
            for (int p = 0; p < 2; p++)
            {
                Assert.True(g.Life[p] == Life[p], $"{where}: P{p} のライフ 本物{g.Life[p]} 記録{Life[p]}");
                Assert.True(g.Hand[p].Count == Hand[p], $"{where}: P{p} の手札 本物{g.Hand[p].Count} 記録{Hand[p]}");
                Assert.True(g.Deck[p].Count == Deck[p], $"{where}: P{p} の山札 本物{g.Deck[p].Count} 記録{Deck[p]}");
            }
        }
    }

    [Fact]
    public void Events_ReplayMatchesRealGame()
    {
        int games = 0, events = 0;
        var played = new HashSet<Card>();
        var kinds = new HashSet<Type>();
        for (int seed = 1; seed <= 150; seed++)
        {
            var s = NewSession(seed, human: seed % 2);
            var sh = new Shadow(s.Game);
            var pick = new Rng((ulong)seed * 7919);
            void Step(string where)
            {
                foreach (var e in s.TakeEvents())
                {
                    sh.Apply(e);
                    events++;
                    kinds.Add(e.GetType());
                    if (e is CardPlayed cp) played.Add(cp.Card);
                }
                sh.Check(s.Game, $"種{seed} ターン{s.Game.Turn} {where}");
            }
            s.Advance();
            Step("開始");
            while (s.Phase == SessionPhase.HumanPlay)
            {
                // 人はプレイできるカードをランダムに出す（捨てる札もランダム）
                while (pick.NextDouble() < 0.85)
                {
                    var playable = Enumerable.Range(0, s.Game.Hand[s.Human].Count).Where(s.CanPlay).ToList();
                    if (playable.Count == 0) break;
                    int i = playable[pick.Next(playable.Count)];
                    var ts = s.TargetsFor(i);
                    var t = ts[pick.Next(ts.Count)];
                    var others = Enumerable.Range(0, s.Game.Hand[s.Human].Count).Where(k => k != i).OrderBy(_ => pick.Next(1000)).Take(s.DiscardsRequired(i)).ToList();
                    Assert.True(s.Play(i, t, others).Ok);
                    Step("プレイ");
                    if (s.Phase != SessionPhase.HumanPlay) break;
                }
                if (s.Phase != SessionPhase.HumanPlay) break;
                s.EndPlay();
                Step("戦闘とCPUの手番");
            }
            Assert.Equal(SessionPhase.Over, s.Phase);
            Assert.IsType<GameOver>(s.AllEvents[^1]);
            games++;
        }
        Assert.Equal(150, games);
        Assert.True(events > 10000, $"イベント {events}");
        // 網羅：プールの全カードがプレイされ、全種類のイベントが出た
        var notPlayed = CardPool.All.Where(c => !played.Contains(c)).Select(c => c.Name).ToList();
        Assert.True(notPlayed.Count == 0, "プレイされなかったカード: " + string.Join(", ", notPlayed));
        var allKinds = typeof(GameEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(GameEvent)) && !t.IsAbstract);
        // デッキ切れ（Fatigued）は、ランダムな試合ではその前に決着するので、Events_PoisonFatigueHealGrowAura で確かめる
        // 次のターンのマナ（NextTurnManaAdded）は、今のカードプールにこれを起こすカードがない（魔力の泉はユニットになった）
        var missing = allKinds.Where(t => !kinds.Contains(t) && t != typeof(Fatigued) && t != typeof(NextTurnManaAdded) && t != typeof(CardCopied)).Select(t => t.Name).ToList();
        Assert.True(missing.Count == 0, "出なかったイベント: " + string.Join(", ", missing));
    }

    // ====================================================================
    // 個体ID
    // ====================================================================

    [Fact]
    public void UnitId_StableThroughAdvanceBreachAndSteal()
    {
        var g = NewGame();
        g.Events = new();
        var rear = Put(g, 1, Row.Rear, 0, V(2, 2, 3));
        var front = Put(g, 1, Row.Front, 0, V(2, 2, 3));
        Assert.NotEqual(0, rear.Id);
        Assert.NotEqual(rear.Id, front.Id);
        int rid = rear.Id, fid = front.Id;

        // 小悪魔：入れ替えてもIDは同じ
        var imp = Hold(g, 0, Get(26));
        g.Place(0, imp, Target.Slot(Row.Front, 0));
        Assert.Equal(rid, g.At(1, Row.Front, 0)!.Id);
        Assert.Equal(fid, g.At(1, Row.Rear, 0)!.Id);
        Assert.Contains(g.Events, e => e is UnitMoved m && m.UnitId == rid && m.To == new Pos(1, Row.Front, 0));

        // 魅了：奪ってもIDは同じ
        g.Kill(new Pos(0, Row.Front, 0));
        Cast(g, 0, 71, Target.Column(0));
        Assert.Equal(rid, g.At(0, Row.Front, 0)!.Id);

        // 前進：IDは同じ
        g.Turn = 6;
        g.Kill(new Pos(0, Row.Front, 0));
        g.EndTurn(1);
        Assert.Equal(fid, g.At(1, Row.Front, 0)!.Id);
    }

    [Fact]
    public void UnitId_TokensGetIdsAndCloneKeepsIdsWithoutEvents()
    {
        var g = NewGame();
        g.Events = new();
        var egg = Put(g, 0, Row.Front, 0, Get(25));
        g.Kill(new Pos(0, Row.Front, 0));
        g.Refresh();
        var token = g.At(0, Row.Front, 0)!;
        Assert.True(token.Id > egg.Id);
        Assert.Contains(g.Events, e => e is UnitAppeared a && a.UnitId == token.Id && a.Card == CardPool.EggBeast);

        var c = g.Clone();
        Assert.Null(c.Events);
        Assert.Equal(token.Id, c.At(0, Row.Front, 0)!.Id);
        int before = g.Events.Count;
        PlaceOn(c, 0, V(1, 1, 2), Row.Front, 1);
        Assert.Equal(before, g.Events.Count); // 複製で起きたことは本物の記録に入らない
        Assert.True(c.At(0, Row.Front, 1)!.Id > token.Id);
    }

    private static void PlaceOn(Game g, int p, Card card, Row row, int col)
    {
        g.Hand[p].Add(card);
        g.Place(p, card, Target.Slot(row, col));
    }

    // ====================================================================
    // イベントの中身
    // ====================================================================

    // 戦闘：射撃・先制と前衛戦はまとまりが別。本体へのダメージは攻撃したユニットごと
    [Fact]
    public void Events_BattleGroupsAndFaceDamagePerAttacker()
    {
        var g = NewGame();
        var a = Put(g, 0, Row.Front, 0, V(3, 3, 4));
        var b = Put(g, 0, Row.Front, 1, V(3, 2, 4));
        var fs = Put(g, 0, Row.Front, 2, Get(17));
        var e = Put(g, 1, Row.Front, 2, V(3, 3, 5));
        g.Events = new();
        g.Battle(0);
        var dmg = g.Events.OfType<UnitDamaged>().ToList();
        Assert.Contains(dmg, d => d.UnitId == e.Id && d.SourceId == fs.Id && d.Group == 1);
        Assert.Contains(dmg, d => d.UnitId == fs.Id && d.SourceId == e.Id && d.Group == 2);
        var face = g.Events.OfType<FaceDamaged>().ToList();
        Assert.Equal([(a.Id, 3, 17), (b.Id, 2, 15)], face.Select(f => (f.SourceId!.Value, f.Amount, f.Life)).ToList());
        Assert.Equal(15, g.Life[1]);
        Assert.IsType<BattleStarted>(g.Events[0]);
        Assert.IsType<BattleEnded>(g.Events.Last(x => x is not UnitStats));
    }

    // 道連れ・デッキ切れ・回復・成長・常在効果の耐久
    [Fact]
    public void Events_PoisonFatigueHealGrowAura()
    {
        var g = NewGame();
        var snake = Put(g, 1, Row.Front, 0, Get(16));
        var big = Put(g, 0, Row.Front, 0, V(5, 5, 9));
        g.Events = new();
        g.Battle(0);
        Assert.Contains(g.Events, e => e is UnitPoisoned p && p.UnitId == big.Id && p.PoisonerId == snake.Id);
        Assert.Contains(g.Events, e => e is UnitDestroyed d && d.UnitId == big.Id);

        g = NewGame();
        g.Events = new();
        g.DrawCard(0);
        Assert.Equal([typeof(Fatigued), typeof(FaceDamaged), typeof(NextTurnManaAdded)], g.Events.Select(e => e.GetType()).ToList()); // 引けなかった分のマナは次の自分のターンに

        g = NewGame();
        var slime = Put(g, 0, Row.Front, 0, Get(30));
        slime.Hp = 1;
        g.Events = new();
        g.EndTurn(0);
        Assert.Contains(g.Events, e => e is UnitHealed h && h.UnitId == slime.Id && h.Amount == 1 && h.Hp == 2);

        g = NewGame();
        var phalanx = Put(g, 0, Row.Front, 0, Get(23));
        g.Events = new();
        Put(g, 0, Row.Front, 1, V(1, 1, 2));
        Assert.Contains(g.Events, e => e is UnitAuraChanged a && a.UnitId == phalanx.Id && a.HpDelta == 2 && a.Hp == 5);
        PlaceOn(g, 0, Get(55), Row.Rear, 0); // 皇帝：ほかの自分のユニットを +2/+2
        Assert.Contains(g.Events, e => e is UnitGrew gr && gr.UnitId == phalanx.Id && gr.Atk == 2 && gr.Hp == 2);
        Assert.Contains(g.Events, e => e is UnitStats st && st.UnitId == phalanx.Id && st.Atk == 5 && st.Hp == 7 && st.MaxHp == 7);
    }

    // ====================================================================
    // 人が操作する窓口
    // ====================================================================

    private static GameSession HumanTurn(Action<Game>? setup = null)
    {
        var g = NewGame(4); // 次はターン5（プレイヤー0）
        StackDeck(g, 0, 10);
        StackDeck(g, 1, 10);
        setup?.Invoke(g);
        var s = new GameSession(g, 0);
        s.Advance();
        Assert.Equal(SessionPhase.HumanPlay, s.Phase);
        return s;
    }

    [Fact]
    public void Session_RejectsIllegalPlaysWithoutChangingAnything()
    {
        var s = HumanTurn(g => { g.Hand[0].Clear(); Hold(g, 0, Get(48)); Hold(g, 0, Get(59)); });
        Assert.Equal(3, s.Mana);
        s.TakeEvents();
        int hand = s.Game.Hand[0].Count;

        Assert.False(s.CanPlay(0)); // 将軍は6コスト
        Assert.False(s.Play(0, Target.Slot(Row.Front, 0)).Ok);
        Assert.False(s.CanPlay(1)); // 雷撃は対象がいない
        Assert.Empty(s.TargetsFor(1));
        Assert.False(s.Play(1, Target.Slot(Row.Front, 0)).Ok);
        Assert.False(s.Play(5, Target.None).Ok);
        Assert.Equal(hand, s.Game.Hand[0].Count);
        Assert.Equal(3, s.Mana);
        Assert.Empty(s.TakeEvents());
    }

    [Fact]
    public void Session_PlaysPaysManaAndRejectsWrongTarget()
    {
        var s = HumanTurn(g => { g.Hand[0].Clear(); Hold(g, 0, V(2, 2, 3)); Hold(g, 0, V(1, 1, 2)); });
        Assert.False(s.Play(0, Target.Slot(Row.Front, 5)).Ok); // 空の盤面では列0にしか置けない
        Assert.True(s.Play(0, Target.Slot(Row.Front, 0)).Ok);
        Assert.Equal(1, s.Mana);
        Assert.True(s.Play(0, Target.Slot(Row.Front, 1)).Ok);
        Assert.Equal(0, s.Mana);
        var played = s.TakeEvents().OfType<CardPlayed>().Select(e => e.Card.Cost).ToList();
        Assert.Equal([2, 1], played);
    }

    // 同じカードが2枚あるとき、選んだ位置のカードを出す（ほかの手札の並びは変わらない）
    [Fact]
    public void Session_PlaysChosenIndexAndKeepsHandOrder()
    {
        var x = V(1, 1, 2);
        var y = V(2, 2, 3);
        var s = HumanTurn(g => { g.Hand[0].Clear(); Hold(g, 0, x); Hold(g, 0, y); Hold(g, 0, x); });
        var drawn = s.Game.Hand[0][^1]; // ターン開始に引いた1枚
        Assert.True(s.Play(2, Target.Slot(Row.Front, 0)).Ok);
        Assert.Equal([x, y, drawn], s.Game.Hand[0]);
    }

    // 大鬼：捨てる手札を人が選ぶ。枚数が違えば拒否。他の手札が足りなければ、ある分だけ（HumanTurn はターン開始に1枚引く）
    [Fact]
    public void Session_OgreDiscardsChosenCards()
    {
        var keep = V(1, 1, 2);
        var drop1 = V(2, 2, 3);
        var drop2 = V(3, 3, 4);
        var s = HumanTurn(g =>
        {
            g.Hand[0].Clear();
            Hold(g, 0, keep); Hold(g, 0, Get(33)); Hold(g, 0, drop1); Hold(g, 0, drop2);
            Put(g, 1, Row.Front, 3, V(1, 1, 2)); // マナを4に
        });
        Assert.Equal(4, s.Mana);
        var drawn = s.Game.Hand[0][^1]; // ターン開始に引いた1枚
        Assert.Equal(2, s.DiscardsRequired(1));
        Assert.False(s.Play(1, Target.Slot(Row.Front, 3), [2]).Ok);
        Assert.False(s.Play(1, Target.Slot(Row.Front, 3), [1, 2]).Ok); // 自分自身は捨てられない
        Assert.True(s.Play(1, Target.Slot(Row.Front, 3), [3, 2]).Ok);
        Assert.Equal([keep, drawn], s.Game.Hand[0]);
        Assert.Equal([drop2, drop1], s.Game.Grave[0]);

        s = HumanTurn(g =>
        {
            g.Hand[0].Clear();
            Hold(g, 0, Get(33)); Hold(g, 0, drop1);
            Put(g, 1, Row.Front, 3, V(1, 1, 2));
        });
        Assert.Equal(2, s.DiscardsRequired(0)); // 他の手札は、置いた1枚と引いた1枚の2枚
        Assert.True(s.Play(0, Target.Slot(Row.Front, 3), [2, 1]).Ok);
        Assert.Empty(s.Game.Hand[0]);

        // 他の手札が1枚しかなければ、1枚だけ選ぶ
        s = HumanTurn(g =>
        {
            g.Hand[0].Clear();
            Hold(g, 0, Get(33));
            Put(g, 1, Row.Front, 3, V(1, 1, 2));
        });
        Assert.Equal(1, s.DiscardsRequired(0));
        Assert.True(s.Play(0, Target.Slot(Row.Front, 3), [1]).Ok);
        Assert.Empty(s.Game.Hand[0]);
    }

    // 戦闘へ：戦闘・ターン終了・CPU の手番を進め、次の人の手番で止まる
    [Fact]
    public void Session_EndPlayRunsBattleAndCpuTurn()
    {
        var s = HumanTurn(g => { g.Hand[0].Clear(); Hold(g, 0, V(2, 2, 3)); });
        Assert.True(s.Play(0, Target.Slot(Row.Front, 0)).Ok);
        s.TakeEvents();
        s.EndPlay();
        var ev = s.TakeEvents();
        Assert.Equal(7, s.Game.Turn);
        Assert.Equal(SessionPhase.HumanPlay, s.Phase);
        var order = ev.Where(e => e is BattleStarted or TurnEnded or TurnStarted).Select(e => e switch
        {
            BattleStarted b => $"戦闘{b.Player}",
            TurnEnded t => $"終了{t.Player}",
            TurnStarted t => $"開始{t.Player}",
            _ => "",
        }).ToList();
        Assert.Equal(["戦闘0", "終了0", "開始1", "戦闘1", "終了1", "開始0"], order);
        Assert.Throws<InvalidOperationException>(() => s.Advance());
    }

    // 人から見える盤面：相手の手札の中身は入らない
    [Fact]
    public void Session_ViewHidesOpponentHand()
    {
        var s = HumanTurn(g => { Hold(g, 1, Get(70)); });
        var v = s.View();
        Assert.Equal(s.Game.Hand[0], v.Hand);
        Assert.Equal(s.Game.Hand[1].Count, v.HandCount[1]);
        Assert.DoesNotContain(Get(70), v.Hand);
        Assert.Equal(s.Mana, v.Mana);
    }

    // ====================================================================
    // カードの No と名前
    // ====================================================================

    // No は1から重ならず、名前も重ならない。名前にコストや数値を入れない（識別子は No）
    [Fact]
    public void CardNos_AreUniqueAndNamesArePlain()
    {
        var cards = CardPool.Everything.Concat(CardPool.Tokens).Append(CardPool.Archangel).ToList();
        Assert.All(cards, c => Assert.True(c.No > 0, c.Name));
        Assert.Equal(cards.Count, cards.Select(c => c.No).Distinct().Count());
        Assert.Equal(cards.Count, cards.Select(c => c.Name).Distinct().Count());
        Assert.All(cards, c => Assert.DoesNotMatch(@"\d", c.Name));
        Assert.All(cards, c => Assert.Same(c, CardPool.Get(c.No)));
        Assert.Throws<KeyNotFoundException>(() => CardPool.Get(9999));
    }
}
