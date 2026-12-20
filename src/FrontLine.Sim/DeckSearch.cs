using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// 強いデッキを探す。固定の対戦相手一式（ゲントレット）に対する勝率で強さを測り、1〜2枚ずつ入れ替えて上がれば採用する（山登り）。
/// deck-search [1回の山登りの手数=150] [山登りの回数=3] [乱数の種=1] [カードの価値=results/card_value.json]
///
/// - 入れ替えの候補は card-value の結果を手がかりに選ぶ（価値の高いカードほど入れやすく、低いカードほど抜きやすい。確率なので、価値の低いカードも試される）
/// - 対戦相手一式: ランダムなデッキ12個（固定）、通常ユニットだけのデッキ（均等・重め・超重）、
///   殿堂入りのデッキ（山登りの途中で25手ごとに、そのときのデッキを加える。前の山登りのデッキも残る）
/// - 強さ = 固定の相手への平均勝率と、殿堂入りへの平均勝率の平均（殿堂入りがいなければ固定の相手だけ）
/// - 1手ごとに試合の乱数を替え、今のデッキと候補を同じ乱数の試合で比べる
/// - デッキ枚数も1枚ずつ増減を試す（20〜30枚）
/// - 最後に、見つかったデッキを対戦相手一式と多めの試合数で戦わせて確かめる
/// </summary>
internal static class DeckSearch
{
    private const int GamesPerStep = 8;  // 1手で、相手1つあたりの試合数（先手と後手で半分ずつ）
    private const int Neighbors = 3;     // 1手で試す候補の数
    private const int CheckGames = 400;  // 最後の確認の試合数（相手1つあたり）
    private const int OppGames = 40;     // 1手で、--opp の相手1つあたりの試合数（強い相手との差は小さいので多めに）

    /// <summary>
    /// オプション（位置の引数の後ろ）：
    /// --start=ファイル：1回目の山登りをこのデッキから始める（既存のデッキの強化）。
    /// --opp=ファイル1;ファイル2：強い対戦相手（既存のサンプルなど）。強さ＝ふつうの相手一式への勝率と、この相手への平均勝率の半分ずつ（--oppweight で重みを変える）。
    /// --snap=フォルダ：25手ごとに今のデッキを書き出し、探索に使っていない相手（ランダムなデッキ24個＋--opp のデッキ）に多めの試合で測り直して記録する。
    ///   最後に殿堂のデッキも書き出す。止めどきを決めるのに使う（強さの目安は、選んだ分だけ高めに出るので使わない）
    /// </summary>
    public static int Run(string[] all)
    {
        var opts = all.Where(a => a.StartsWith("--")).Select(a => a[2..].Split('=', 2)).ToDictionary(a => a[0], a => a.Length > 1 ? a[1] : "");
        var args = all.Where(a => !a.StartsWith("--")).ToArray();
        int steps = args.Length > 0 ? int.Parse(args[0]) : 150;
        int climbs = args.Length > 1 ? int.Parse(args[1]) : 3;
        long seed = args.Length > 2 ? long.Parse(args[2]) : 1;
        var values = Measure.LoadValues(args.Length > 3 ? args[3] : "results/card_value.json");

        var rng = Rng.FromSeeds(seed, 1);
        var (gauntlet, names) = Gauntlet(withVanilla: true);
        var opps = opts.TryGetValue("opp", out var oppArg) ? oppArg.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList() : [];
        var oppDecks = opps.Select(Deck.Load).ToList();
        double oppWeight = oppDecks.Count == 0 ? 0 : opts.TryGetValue("oppweight", out var ow) ? double.Parse(ow) : 0.5;
        int nFixed = gauntlet.Count;
        List<(double Fit, double Stall)> Score(IReadOnlyList<Deck> ds, long s)
        {
            var b = Measure.Evaluate(ds, gauntlet, s, GamesPerStep, nFixed);
            if (oppDecks.Count == 0) return b;
            var o = Measure.Evaluate(ds, oppDecks, s + 1, OppGames);
            return b.Select((x, i) => ((1 - oppWeight) * x.Fit + oppWeight * o[i].Fit, x.Stall)).ToList();
        }
        string? snap = opts.GetValueOrDefault("snap");
        // 測り直しの相手：探索に使っていないランダムなデッキ24個と、--opp のデッキ
        var holdout = new List<Deck>();
        var hrng = Rng.FromSeeds(777);
        for (int i = 0; i < 24; i++) holdout.Add(Deck.Random(hrng));
        holdout.AddRange(opps.Select(Deck.Load));
        if (snap is not null) Directory.CreateDirectory(snap);
        void Snapshot(Deck d, string tag)
        {
            if (snap is null) return;
            var r = Measure.Evaluate([d], holdout, 4242, 100);
            var vsOpp = opps.Count == 0 ? "" : "  固定の相手 " + string.Join(" ", opps.Select((f, k) => $"{Path.GetFileNameWithoutExtension(f)} {Measure.Evaluate([d], [holdout[24 + k]], 4343, 400)[0].Fit:P0}"));
            var vsRandom = Measure.Evaluate([d], holdout[..24], 4242, 100)[0].Fit;
            Console.WriteLine($"    測り直し[{tag}] ランダム24個 {vsRandom:P1}{vsOpp}  （全体 {r[0].Fit:P1}）");
            d.Save(Path.Combine(snap, tag + ".txt"), $"{tag}：ランダム24個 {vsRandom:P1}{vsOpp}");
        }
        var champions = new List<Deck>();
        for (int climb = 0; climb < climbs; climb++)
        {
            bool fromFile = climb == 0 && opts.ContainsKey("start");
            var cur = Deck.Repair(fromFile ? Deck.Load(opts["start"]) : climb == 0 ? ValueDeck(values) : Deck.Random(rng), rng);
            Console.WriteLine($"## 山登り{climb + 1}（{(fromFile ? opts["start"] + " から" : climb == 0 ? "価値の高いカードから" : "ランダムなデッキから")}、対戦相手 {gauntlet.Count} 個）");
            if (fromFile) Snapshot(cur, $"c{climb + 1}_s000");
            for (int step = 1; step <= steps; step++)
            {
                var cands = Enumerable.Range(0, Neighbors).Select(_ => Mutate(cur, rng, values)).ToList();
                long s = (long)(rng.NextULong() >> 34);
                var scores = Score([cur, .. cands], s);
                int best = Enumerable.Range(0, Neighbors).MaxBy(i => scores[i + 1].Fit);
                if (scores[best + 1].Fit > scores[0].Fit) cur = cands[best];
                if (step % 25 == 0)
                {
                    Console.WriteLine($"  {step}手: {cur.Size}枚 強さの目安 {scores.Max(x => x.Fit):P0} 膠着 {scores[0].Stall:P0}  {cur}");
                    Snapshot(cur, $"c{climb + 1}_s{step:D3}");
                    if (step < steps)
                    {
                        gauntlet.Add(new Deck(cur));
                        names.Add($"途中{climb + 1}-{step}");
                    }
                }
            }
            champions.Add(cur);
            gauntlet.Add(cur);
            names.Add($"殿堂{climb + 1}");
        }

        Console.WriteLine();
        gauntlet.AddRange(oppDecks);
        names.AddRange(opps.Select(Path.GetFileNameWithoutExtension)!);
        Console.WriteLine($"## 見つかったデッキの確認（対戦相手1つあたり {CheckGames} 試合）");
        for (int i = 0; i < champions.Count; i++)
        {
            var d = champions[i];
            var per = new List<(string Name, double Win, double Stall)>();
            for (int j = 0; j < gauntlet.Count; j++)
            {
                if (ReferenceEquals(gauntlet[j], d)) continue;
                var r = Measure.Evaluate([d], [gauntlet[j]], 99 + j, CheckGames)[0];
                per.Add((names[j], r.Fit, r.Stall));
            }
            Console.WriteLine($"- 殿堂{i + 1}（{d.Size}枚）平均勝率 {per.Average(x => x.Win):P0}、膠着 {per.Average(x => x.Stall):P0}: {d}");
            Console.WriteLine("    " + string.Join("  ", per.Select(x => $"{x.Name} {x.Win:P0}")));
        }
        return 0;
    }

    /// <summary>対戦相手一式（ランダムなデッキ12個。withVanilla なら通常ユニットだけのデッキ3つも）</summary>
    public static (List<Deck>, List<string>) Gauntlet(bool withVanilla)
    {
        var grng = Rng.FromSeeds(12345);
        var decks = new List<Deck>();
        var names = new List<string>();
        for (int i = 0; i < 12; i++)
        {
            decks.Add(Deck.Random(grng));
            names.Add($"ランダム{i + 1}");
        }
        if (withVanilla)
            foreach (var (name, shape) in Measure.VanillaShapes)
            {
                decks.Add(Measure.VanillaDeck(shape));
                names.Add($"通常だけ{name}");
            }
        return (decks, names);
    }

    private static Deck Mutate(Deck src, Rng rng, Dictionary<int, double> values)
    {
        // 縛り（--theme）を満たさない候補は作り直す。縛りがなければ1回で通る（前と同じ乱数の使い方）
        for (int tries = 0; ; tries++)
        {
            var d = MutateOnce(src, rng, values);
            if (d.MeetsRule) return d;
            if (tries >= 100) return new Deck(src); // 縛りを満たす候補が作れなければ、元のまま（縛りを破るデッキを返さない）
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

    /// <summary>価値の高いカードから3枚ずつ入れた25枚（山登りの出発点の1つ）</summary>
    private static Deck ValueDeck(Dictionary<int, double> values)
    {
        var d = new Deck();
        foreach (var c in CardPool.InPlay.OrderByDescending(c => Measure.Value(values, c)))
            while (d.Of(c) < 3 && d.Size < 25) d.Inc(c);
        return d;
    }
}

/// <summary>
/// 強いマナカーブ（各コストの採用枚数）を探す。
/// curve-search [1回の山登りの手数=120] [乱数の種=1] [カードの価値=results/card_value.json]
///
/// - デッキを「コストごとの枚数」だけで表す。各コストの中身は、カードの価値が高いカードから詰める
///   （効果つきのカードは3枚まで、通常ユニットは何枚でも）。カードの選び方ではなく、コストの配分だけを比べるため
/// - 山登り: 1手ごとに「あるコストの1枚を別のコストへ移す」「1枚増やす・減らす（20〜30枚）」の候補を試す
/// - 対戦相手一式: ランダムなデッキ12個（固定）と、殿堂入り（40手ごとのカーブのデッキ。半分の重み）
/// - 出発点を「軽め」「均等」「重め」の3つにして、同じところへ行き着くかを見る
/// </summary>
internal static class CurveSearch
{
    private const int GamesPerStep = 8;
    private const int Neighbors = 3;
    private const int CheckGames = 300;

    private static readonly (string Name, Dictionary<int, int> Curve)[] Starts =
    [
        ("軽め", new() { [1] = 6, [2] = 7, [3] = 6, [4] = 3, [5] = 2, [6] = 1 }),
        ("均等", new() { [1] = 3, [2] = 4, [3] = 4, [4] = 4, [5] = 4, [6] = 3, [7] = 2, [8] = 1 }),
        ("重め", new() { [2] = 2, [3] = 3, [4] = 5, [5] = 6, [6] = 5, [7] = 2, [8] = 2 }),
    ];

    public static int Run(string[] args)
    {
        int steps = args.Length > 0 ? int.Parse(args[0]) : 120;
        long seed = args.Length > 1 ? long.Parse(args[1]) : 1;
        var values = Measure.LoadValues(args.Length > 2 ? args[2] : "results/card_value.json");

        var costs = CardPool.InPlay.Select(c => c.Cost).Distinct().Order().ToList();
        var byCost = costs.ToDictionary(c => c, c => CardPool.InPlay.Where(x => x.Cost == c).OrderByDescending(x => Measure.Value(values, x)).ToList());
        int Cap(int c) => byCost[c].Any(x => x.IsVanilla) ? int.MaxValue : 3 * byCost[c].Count;

        Deck Fill(Dictionary<int, int> curve)
        {
            var d = new Deck();
            foreach (var (c, n) in curve)
            {
                int k = n;
                foreach (var card in byCost[c])
                {
                    if (k == 0) break;
                    int take = card.IsVanilla ? k : Math.Min(3, k);
                    d.Inc(card, take);
                    k -= take;
                }
            }
            return d;
        }

        Dictionary<int, int> Mutate(Dictionary<int, int> curve, Rng rng)
        {
            var cur = new Dictionary<int, int>(curve);
            int Of(int c) => cur.TryGetValue(c, out int n) ? n : 0;
            int size = cur.Values.Sum();
            double r = rng.NextDouble();
            if (r < 0.15 && size > 20)
            {
                var c = rng.Choice(costs.Where(c => Of(c) > 0).ToList());
                cur[c] = Of(c) - 1;
            }
            else if (r < 0.3 && size < 30)
            {
                var c = rng.Choice(costs.Where(c => Of(c) < Cap(c)).ToList());
                cur[c] = Of(c) + 1;
            }
            else
            {
                int k = rng.Next(3) == 2 ? 2 : 1;
                for (int i = 0; i < k; i++)
                {
                    var a = rng.Choice(costs.Where(c => Of(c) > 0).ToList());
                    var b = rng.Choice(costs.Where(c => c != a && Of(c) < Cap(c)).ToList());
                    cur[a] = Of(a) - 1;
                    cur[b] = Of(b) + 1;
                }
            }
            foreach (var c in cur.Where(x => x.Value == 0).Select(x => x.Key).ToList()) cur.Remove(c);
            return cur;
        }

        string Show(Dictionary<int, int> curve)
        {
            int total = curve.Values.Sum();
            double avg = curve.Sum(x => x.Key * x.Value) / (double)total;
            return string.Join(" ", costs.Select(c => $"{c}:{(curve.TryGetValue(c, out int n) ? n : 0)}")) + $"（{total}枚、平均 {avg:F2}）";
        }

        var rng = Rng.FromSeeds(seed, 2);
        var (gauntlet, names) = DeckSearch.Gauntlet(withVanilla: false);
        int nFixed = gauntlet.Count;
        var champions = new List<(string Label, Dictionary<int, int> Curve)>();
        foreach (var (label, start) in Starts)
        {
            var cur = new Dictionary<int, int>(start);
            Console.WriteLine($"## 山登り（出発点: {label} {Show(cur)}）");
            for (int step = 1; step <= steps; step++)
            {
                var cands = Enumerable.Range(0, Neighbors).Select(_ => Mutate(cur, rng)).ToList();
                long s = (long)(rng.NextULong() >> 34);
                var scores = Measure.Evaluate([Fill(cur), .. cands.Select(Fill)], gauntlet, s, GamesPerStep, nFixed);
                int best = Enumerable.Range(0, Neighbors).MaxBy(i => scores[i + 1].Fit);
                if (scores[best + 1].Fit > scores[0].Fit) cur = cands[best];
                if (step % 20 == 0)
                {
                    Console.WriteLine($"  {step}手: 強さの目安 {scores.Max(x => x.Fit):P0}  {Show(cur)}");
                    if (step % 40 == 0 && step < steps)
                    {
                        gauntlet.Add(Fill(cur));
                        names.Add($"途中{label}{step}");
                    }
                }
            }
            champions.Add((label, cur));
            gauntlet.Add(Fill(cur));
            names.Add($"殿堂{label}");
        }

        Console.WriteLine();
        Console.WriteLine($"## 見つかったカーブの確認（対戦相手1つあたり {CheckGames} 試合）");
        foreach (var (label, cur) in champions)
        {
            var d = Fill(cur);
            var per = new List<(string Name, double Win)>();
            for (int j = 0; j < gauntlet.Count; j++)
            {
                if (names[j] == $"殿堂{label}") continue;
                per.Add((names[j], Measure.Evaluate([d], [gauntlet[j]], 99 + j, CheckGames)[0].Fit));
            }
            Console.WriteLine($"- 出発点 {label}: {Show(cur)}  ランダム12個に {per.Where(x => x.Name.StartsWith("ランダム")).Average(x => x.Win):P0}");
            Console.WriteLine("    " + string.Join("  ", per.Where(x => !x.Name.StartsWith("ランダム")).Select(x => $"{x.Name} {x.Win:P0}")));
            Console.WriteLine("    中身: " + d);
        }
        return 0;
    }
}
