using System.Diagnostics;
using System.Text;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// 環境の分析：強いデッキをたくさん探し、その中でのカードの使われ方と、デッキどうしの相性を調べる。
/// meta [山登りの数=24] [1回の手数=150] [乱数の種=1] [カードの価値=results/card_value.json] [出力フォルダ=results/meta]
///
/// 1. 山登り（deck-search と同じ入れ替え）を、出発点を変えて何度も行う。3回に分け、後の回は前の回で見つかったデッキも対戦相手に入れる
///    （強いデッキに強いデッキを探す）。出発点: ランダム・軽いカードだけ・重いカードとマナ加速・価値の高いカード
/// 2. 見つかったデッキを、探索に使っていない新しい対戦相手（ランダムなデッキ40個と通常ユニットだけのデッキ3つ）と、
///    見つかったデッキどうしの総当たりで、測り直す（山登りの勝率は、選ばれた分だけ高めに出るため）
/// 3. カードの集計: 見つかったデッキの上位半分での採用枚数と、抜いたときの勝率の下がり方
///    （上位8デッキで、そのカードを全部「同じコスト以下で一番強い通常ユニット」に替えて比べる）
/// 結果は 出力フォルダ/meta.md と、デッキのファイル（decks/）
/// </summary>
internal static class Meta
{
    private const int GamesPerStep = 8;
    private const int Neighbors = 3;
    private const int Rounds = 3;
    private const int FreshDecks = 40;
    private const int CheckGames = 200;   // 測り直しの、相手1つあたりの試合数
    private const int RoundRobinGames = 400;
    private const int CutDecks = 8;
    private const int CutGames = 100;

    private enum Start { Random, Light, Heavy, Value }

    public static int Run(string[] args)
    {
        int climbs = args.Length > 0 ? int.Parse(args[0]) : 24;
        int steps = args.Length > 1 ? int.Parse(args[1]) : 150;
        long seed = args.Length > 2 ? long.Parse(args[2]) : 1;
        var values = Measure.LoadValues(args.Length > 3 ? args[3] : "results/card_value.json");
        string outDir = args.Length > 4 ? args[4] : "results/meta";
        Directory.CreateDirectory(Path.Combine(outDir, "decks"));
        var sw = Stopwatch.StartNew();
        var md = new StringBuilder();
        void Log(string s)
        {
            Console.WriteLine(s);
            md.AppendLine(s);
        }

        // ---------------- 1. 山登り ----------------
        var (gauntlet, _) = DeckSearch.Gauntlet(withVanilla: true);
        int nFixed = gauntlet.Count;
        var champs = new List<(string Name, Start From, Deck Deck)>();
        var rng = Rng.FromSeeds(seed, 7);
        int perRound = (climbs + Rounds - 1) / Rounds;
        var starts = Enum.GetValues<Start>();
        for (int round = 0; round < Rounds; round++)
        {
            var found = new List<(string, Start, Deck)>();
            for (int k = 0; k < perRound && champs.Count + found.Count < climbs; k++)
            {
                var from = starts[(round * perRound + k) % starts.Length];
                var cur = Deck.Repair(StartDeck(from, rng, values), rng);
                for (int step = 1; step <= steps; step++)
                {
                    var cands = Enumerable.Range(0, Neighbors).Select(_ => Mutate(cur, rng, values)).ToList();
                    long s = (long)(rng.NextULong() >> 34);
                    var scores = Measure.Evaluate([cur, .. cands], gauntlet, s, GamesPerStep, nFixed);
                    int best = Enumerable.Range(0, Neighbors).MaxBy(i => scores[i + 1].Fit);
                    if (scores[best + 1].Fit > scores[0].Fit) cur = cands[best];
                }
                string name = $"D{champs.Count + found.Count + 1:00}";
                found.Add((name, from, cur));
                Console.WriteLine($"  {name}（{Label(from)}から、{sw.Elapsed.TotalMinutes:F1}分）{cur.Size}枚: {cur}");
            }
            champs.AddRange(found);
            gauntlet.AddRange(found.Select(f => f.Item3));
        }

        // ---------------- 2. 測り直し ----------------
        var frng = Rng.FromSeeds(seed, 99991);
        var fresh = Enumerable.Range(0, FreshDecks).Select(_ => Deck.Random(frng)).ToList();
        fresh.AddRange(Measure.VanillaShapes.Select(v => Measure.VanillaDeck(v.Shape)));
        int n = champs.Count;
        var vsFresh = new double[n];
        var stall = new double[n];
        for (int i = 0; i < n; i++)
        {
            var r = Measure.Evaluate([champs[i].Deck], fresh, seed * 31 + 5, CheckGames)[0];
            vsFresh[i] = r.Fit;
            stall[i] = r.Stall;
        }
        var rr = new double[n, n];
        var rrStall = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            rr[i, i] = 0.5;
            for (int j = i + 1; j < n; j++)
            {
                var (w, st) = Measure.Evaluate([champs[i].Deck], [champs[j].Deck], seed * 131 + i * 1000 + j, RoundRobinGames)[0];
                rr[i, j] = w;
                rr[j, i] = 1 - w;
                rrStall[i, j] = rrStall[j, i] = st;
            }
        }
        var vsChamps = Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Where(j => j != i).Average(j => rr[i, j])).ToArray();
        var score = Enumerable.Range(0, n).Select(i => 0.5 * vsFresh[i] + 0.5 * vsChamps[i]).ToArray();
        var order = Enumerable.Range(0, n).OrderByDescending(i => score[i]).ToList();

        Log($"# 環境の分析（山登り {n} 回 × {steps} 手、乱数の種 {seed}、{sw.Elapsed.TotalMinutes:F0}分）");
        Log("");
        Log($"強さ = 新しい相手（ランダム{FreshDecks}個＋通常だけ3個、{CheckGames}試合ずつ）への勝率と、見つかったデッキどうしの総当たり（{RoundRobinGames}試合ずつ）の勝率の平均");
        Log("");
        Log("## 見つかったデッキ（強い順）");
        Log("膠着 = 新しい相手との試合のうち、どちらもユニットを出さずに終わった割合。序盤 = 空の盤面の3マナで出せるユニットの枚数");
        Log("| 順位 | デッキ | 出発点 | 枚数 | 平均コスト | 序盤 | 強さ | 新しい相手に | 総当たり | 膠着 | 総当たりの膠着 |");
        Log("|---|---|---|---|---|---|---|---|---|---|---|");
        for (int r = 0; r < n; r++)
        {
            int i = order[r];
            var d = champs[i].Deck;
            double rs = Enumerable.Range(0, n).Where(j => j != i).Average(j => rrStall[i, j]);
            Log($"| {r + 1} | {champs[i].Name} | {Label(champs[i].From)} | {d.Size} | {AvgCost(d):F2} | {Opening(d)} | {score[i]:P1} | {vsFresh[i]:P1} | {vsChamps[i]:P1} | {stall[i]:P1} | {rs:P1} |");
            File.WriteAllText(Path.Combine(outDir, "decks", $"{champs[i].Name}.txt"),
                $"# {champs[i].Name} 順位{r + 1} 強さ {score[i]:P1}（新しい相手に {vsFresh[i]:P1}、総当たり {vsChamps[i]:P1}）\n" +
                string.Join("\n", d.OrderBy(x => x.Key.Cost).ThenBy(x => x.Key.No).Select(x => $"{x.Value} {Measure.Key(x.Key)}")) + "\n");
        }
        Log("");
        Log("## デッキの中身（強い順）");
        foreach (int i in order)
            Log($"- {champs[i].Name}（{champs[i].Deck.Size}枚、平均コスト {AvgCost(champs[i].Deck):F2}）: {champs[i].Deck}");
        Log("");
        Log("## 総当たりの勝率（行のデッキから見た勝率。強い順。* は半分以上の試合が膠着＝どちらもユニットを出さずに終わった組）");
        Log("| | " + string.Join(" | ", order.Select(i => champs[i].Name)) + " |");
        Log("|---|" + string.Concat(order.Select(_ => "---|")));
        foreach (int i in order)
            Log($"| {champs[i].Name} | " + string.Join(" | ", order.Select(j => i == j ? "—" : $"{100 * rr[i, j]:F0}" + (rrStall[i, j] >= 0.5 ? "*" : ""))) + " |");

        // ---------------- 3. カードの集計 ----------------
        var top = order.Take(Math.Max(1, n / 2)).ToList();
        Log("");
        Log($"## カードの採用（上位{top.Count}デッキ）");
        Log("| カード | コスト | 採用したデッキ | 平均枚数 |");
        Log("|---|---|---|---|");
        foreach (var c in CardPool.InPlay
                     .Select(c => (Card: c, Decks: top.Count(i => champs[i].Deck.Of(c) > 0), Avg: top.Average(i => (double)champs[i].Deck.Of(c))))
                     .OrderByDescending(x => x.Avg).ThenBy(x => x.Card.Cost))
            Log($"| {c.Card.Name} | {c.Card.Cost} | {c.Decks}/{top.Count} | {c.Avg:F2} |");

        // 抜いたときの勝率の下がり方
        var opps = new List<Deck>(fresh);
        opps.AddRange(champs.Select(c => c.Deck));
        var cut = new Dictionary<Card, List<double>>(ReferenceEqualityComparer.Instance);
        foreach (int i in order.Take(CutDecks))
        {
            var d = champs[i].Deck;
            var keys = d.Keys.Where(c => !c.IsVanilla).OrderBy(c => c.Cost).ToList();
            var variants = new List<Deck> { d };
            foreach (var c in keys)
            {
                var v = new Deck(d);
                int k = v[c];
                v.Remove(c);
                v.Inc(Replacement(c, values), k);
                variants.Add(v);
            }
            var res = Measure.Evaluate(variants, opps.Where(o => !ReferenceEquals(o, d)).ToList(), seed * 7 + i, CutGames);
            for (int t = 0; t < keys.Count; t++)
            {
                if (!cut.TryGetValue(keys[t], out var list)) cut[keys[t]] = list = new();
                list.Add((res[0].Fit - res[t + 1].Fit) / d[keys[t]]);
            }
            Console.WriteLine($"  抜く比較 {champs[i].Name} 済み（{sw.Elapsed.TotalMinutes:F1}分）");
        }
        Log("");
        Log($"## 抜いたときの勝率の下がり方（上位{CutDecks}デッキで、そのカードを全部「同じコスト以下で一番強い通常ユニット」に替えた。1枚あたり、ポイント）");
        Log("大きいほど、強いデッキの中で役に立っている。マイナスは、通常ユニットのほうがよい");
        Log("| カード | コスト | 調べたデッキ | 1枚あたり | 最小 | 最大 |");
        Log("|---|---|---|---|---|---|");
        foreach (var (c, list) in cut.OrderByDescending(x => x.Value.Average()))
            Log($"| {c.Name} | {c.Cost} | {list.Count} | {100 * list.Average():+0.0;-0.0} | {100 * list.Min():+0.0;-0.0} | {100 * list.Max():+0.0;-0.0} |");

        Log("");
        Log($"（{sw.Elapsed.TotalMinutes:F0}分）");
        File.WriteAllText(Path.Combine(outDir, "meta.md"), md.ToString());
        Console.WriteLine($"\n{Path.Combine(outDir, "meta.md")} に書き出した");
        return 0;
    }

    private static string Label(Start s) => s switch
    {
        Start.Random => "ランダム",
        Start.Light => "軽い",
        Start.Heavy => "重い",
        _ => "価値",
    };

    /// <summary>空の盤面（自分も相手もユニットなし）の基本マナで出せるユニットの枚数</summary>
    private static int Opening(Deck d)
    {
        var g = Game.Empty(Rules.Current, [Measure.Ai, Measure.Ai], new Rng(1));
        g.Turn = 3;
        return d.Where(x => !x.Key.IsSpell && g.CostOf(0, x.Key) <= Rules.Current.BaseMana).Sum(x => x.Value);
    }

    private static double AvgCost(Deck d) => d.Sum(x => x.Key.Cost * x.Value) / (double)d.Size;

    /// <summary>同じコスト以下で一番価値の高い通常ユニット（抜く比較の替え）。1コストの通常ユニットはないので、1コストのカードは2コスト以下と比べる</summary>
    // 通常ユニットは3コストから。それより安いカードは、一番安い通常ユニットのコストまでの中から選ぶ
    private static Card Replacement(Card c, Dictionary<int, double> values)
    {
        int floor = CardPool.InPlay.Where(x => x.IsVanilla).Min(x => x.Cost);
        return CardPool.InPlay.Where(x => x.IsVanilla && x.Cost <= Math.Max(floor, c.Cost)).MaxBy(x => (Measure.Value(values, x), x.Cost))!;
    }

    private static Deck StartDeck(Start from, Rng rng, Dictionary<int, double> values)
    {
        if (from == Start.Value)
        {
            // 価値の高いカードから3枚ずつ（同じ価値なら順不同になるよう少し揺らす）
            var d = new Deck();
            foreach (var c in CardPool.InPlay.OrderByDescending(c => Measure.Value(values, c) + rng.NextDouble()))
                while (d.Of(c) < 3 && d.Size < 25) d.Inc(c);
            return d;
        }
        Func<Card, bool> ok = from switch
        {
            Start.Light => c => c.Cost <= 3,
            Start.Heavy => c => c.Cost >= 5 || c.Abilities.Any(a => a is FrontLine.Core.Cards.Abilities.Supply),
            _ => _ => true,
        };
        var pool = CardPool.InPlay.Where(ok).ToList();
        int size = rng.Range(22, 28);
        var deck = new Deck();
        while (deck.Size < size)
        {
            var c = rng.Choice(pool);
            if (deck.CanAdd(c)) deck.Inc(c);
        }
        return deck;
    }

    /// <summary>deck-search と同じ入れ替え（価値の高いカードほど入れやすく、低いカードほど抜きやすい）</summary>
    private static Deck Mutate(Deck src, Rng rng, Dictionary<int, double> values)
    {
        // 縛り（--theme）を満たさない候補は作り直す。縛りがなければ1回で通る（前と同じ乱数の使い方）
        for (int tries = 0; ; tries++)
        {
            var d = MutateOnce(src, rng, values);
            if (d.MeetsRule || tries >= 100) return d;
        }
    }

    private static Deck MutateOnce(Deck src, Rng rng, Dictionary<int, double> values)
    {
        var d = new Deck(src);
        int size = d.Size;
        double r = rng.NextDouble();

        void Remove()
        {
            var cs = d.Keys.ToList();
            var c = cs[Measure.Weighted(rng, cs.Select(x => Math.Exp(-Measure.Value(values, x) / 3) * d[x]).ToList())];
            d.Inc(c, -1);
        }

        void AddOne()
        {
            var cs = CardPool.InPlay.Where(d.CanAdd).ToList();
            d.Inc(cs[Measure.Weighted(rng, cs.Select(x => Math.Exp(Measure.Value(values, x) / 3)).ToList())]);
        }

        if (r < 0.15 && size > 20) Remove();
        else if (r < 0.3 && size < 30) AddOne();
        else
        {
            int k = rng.Next(3) == 2 ? 2 : 1;
            for (int i = 0; i < k; i++)
            {
                Remove();
                AddOne();
            }
        }
        return d;
    }
}
