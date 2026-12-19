using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// 1枚のカードを、プレイした時としなかった時の勝率で見る（ランダムなデッキ同士）。
/// play-rate &lt;No&gt; [試合数=100000] [種=1]
/// 「デッキに入っていた側」を、そのカードを1回以上プレイしたかどうかで分けて勝率を出す（引き分けは除く）。
/// プレイした側の勝率は「出せる展開だった」ことも含むので、カードの強さそのものではない。重いカードが手札で腐っているかを見るのに使う
/// </summary>
internal static class PlayRate
{
    public static int Run(string[] args)
    {
        var card = CardPool.Get(int.Parse(args[0]));
        int games = args.Length > 1 ? int.Parse(args[1]) : 100000;
        long seed = args.Length > 2 ? long.Parse(args[2]) : 1;

        // 側ごと：(デッキに入っていた, プレイした, 最初にプレイしたターン, 勝った, 引き分け)
        var rows = new (bool InDeck, bool Played, int Turn, bool Won, bool Draw)[games * 2];
        // ユニットの行方：[前衛に出た, 後衛に出た, 相手のターンに倒された（前衛に出たもの）, 同（後衛）, 自分のターンに消えた, 試合の終わりまで残った]
        var fate = new long[6];
        Parallel.For(0, games, i =>
        {
            var rng = Rng.FromSeeds(seed, i);
            var a = Deck.Random(rng);
            var b = Deck.Random(rng);
            var g = new Game(Rules.Current, a.ToCards(), b.ToCards(), [Measure.Ai, Measure.Ai], rng) { Events = new() };
            var w = g.Run();
            var first = new int[2];
            foreach (var e in g.Events)
                if (e is CardPlayed cp && cp.Card == card && first[cp.Player] == 0)
                    first[cp.Player] = TurnOf(g.Events, e);
            if (!card.IsSpell)
            {
                var mine = new Dictionary<int, (int Owner, bool Front)>();
                int cur = 0;
                var local = new long[6];
                foreach (var e in g.Events)
                {
                    if (e is TurnStarted ts) cur = ts.Player;
                    else if (e is UnitAppeared ua && ua.Card == card)
                    {
                        mine[ua.UnitId] = (ua.Owner, ua.Pos.Row == Row.Front);
                        local[ua.Pos.Row == Row.Front ? 0 : 1]++;
                    }
                    else if (e is UnitDestroyed ud && mine.Remove(ud.UnitId, out var m))
                    {
                        if (cur != m.Owner) local[m.Front ? 2 : 3]++;
                        else local[4]++;
                    }
                }
                local[5] += mine.Count;
                lock (fate) for (int k = 0; k < 6; k++) fate[k] += local[k];
            }
            for (int p = 0; p < 2; p++)
            {
                bool inDeck = (p == 0 ? a : b).ContainsKey(card);
                rows[i * 2 + p] = (inDeck, first[p] > 0, first[p], w == p, w is null);
            }
        });

        var inDeck = rows.Where(r => r.InDeck && !r.Draw).ToList();
        var played = inDeck.Where(r => r.Played).ToList();
        var notPlayed = inDeck.Where(r => !r.Played).ToList();
        Console.WriteLine($"{card.No} {card.Name}（{card.Cost}コスト）：ランダムなデッキ {games} 試合");
        Console.WriteLine($"- デッキに入っていた側 {inDeck.Count}（勝率 {inDeck.Average(r => r.Won ? 1.0 : 0):P1}）");
        Console.WriteLine($"- そのうちプレイした側 {played.Count}（{(double)played.Count / inDeck.Count:P1}）、勝率 {(played.Count > 0 ? played.Average(r => r.Won ? 1.0 : 0) : 0):P1}、最初にプレイしたターンの平均 {(played.Count > 0 ? played.Average(r => (double)r.Turn) : 0):F1}");
        Console.WriteLine($"- プレイしなかった側 {notPlayed.Count}、勝率 {(notPlayed.Count > 0 ? notPlayed.Average(r => r.Won ? 1.0 : 0) : 0):P1}");
        if (!card.IsSpell && fate[0] + fate[1] > 0)
        {
            long all = fate[0] + fate[1];
            Console.WriteLine($"- 場に出た {all} 体：前衛 {(double)fate[0] / all:P1}、後衛 {(double)fate[1] / all:P1}");
            Console.WriteLine($"    相手のターンに倒された {(double)(fate[2] + fate[3]) / all:P1}（前衛に出たうち {(fate[0] > 0 ? (double)fate[2] / fate[0] : 0):P1}、後衛に出たうち {(fate[1] > 0 ? (double)fate[3] / fate[1] : 0):P1}）");
            Console.WriteLine($"    自分のターンに消えた（魔力の泉なら割れた） {(double)fate[4] / all:P1}、試合の終わりまで残った {(double)fate[5] / all:P1}");
        }
        Console.WriteLine("- プレイしたターン（全体のターン数）ごとの勝率:");
        foreach (var grp in played.GroupBy(r => Math.Min(r.Turn / 5 * 5, 40)).OrderBy(x => x.Key))
            Console.WriteLine($"    ターン {grp.Key}〜{(grp.Key == 40 ? "" : grp.Key + 4)}: {grp.Count()} 回、勝率 {grp.Average(r => r.Won ? 1.0 : 0):P1}");
        return 0;
    }

    private static int TurnOf(List<GameEvent> events, GameEvent target)
    {
        int turn = 0;
        foreach (var e in events)
        {
            if (e is TurnStarted ts) turn = ts.Turn;
            if (ReferenceEquals(e, target)) return turn;
        }
        return turn;
    }
}
