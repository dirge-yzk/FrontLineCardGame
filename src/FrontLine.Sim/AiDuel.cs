using System.Diagnostics;
using FrontLine.Core.Ai;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// AI の改善案を、今の AI（測定に使っているもの）と対戦させる。
/// ai-duel &lt;案&gt; [組の数=10000] [種=1]
/// 1組 = 同じランダムなデッキ2つで、席（先手・後手）とデッキを入れ替えて2試合。案の側の勝率（引き分けは半分）と、1試合の時間を出す
/// </summary>
internal static class AiDuel
{
    public static readonly Dictionary<string, AiWeights> Variants = new()
    {
        ["今のAI"] = AiWeights.Default,
        ["耐久0.8"] = AiWeights.Default with { Hp = 0.8 },
        ["耐久0.4"] = AiWeights.Default with { Hp = 0.4 },
        ["手札0.8"] = AiWeights.Default with { Hand = 0.8 },
        ["手札1.6"] = AiWeights.Default with { Hand = 1.6 },
        ["ライフ12"] = AiWeights.Default with { LifeKnee = 12 },
        ["ライフ重め"] = AiWeights.Default with { LowLife = 1.0 },
        ["2枚読み"] = AiWeights.Default with { Pairs = true },
        ["勝ち切り読み"] = AiWeights.Default with { Lethal = true },
        ["除去温存0.5"] = AiWeights.Default with { RemovalHold = 0.5 },
        ["除去温存1.0"] = AiWeights.Default with { RemovalHold = 1.0 },
        ["勝ち切り+温存0.5"] = AiWeights.Default with { Lethal = true, RemovalHold = 0.5 },
    };

    public static int Run(string[] args)
    {
        var names = args.Length > 0 && args[0] != "all" ? args[0].Split(',') : Variants.Keys.Where(k => k != "今のAI").ToArray();
        int pairs = args.Length > 1 ? int.Parse(args[1]) : 10000;
        long seed = args.Length > 2 ? long.Parse(args[2]) : 1;
        var baseAi = new SearchAi();
        Console.WriteLine($"| 案 | 勝率（案の側） | ±（95%） | 1試合の時間 |");
        Console.WriteLine($"| --- | --- | --- | --- |");
        foreach (var name in names)
        {
            var ai = new SearchAi { W = Variants[name] };
            SearchAi.LethalPlays = SearchAi.DefensePlays = 0;
            var score = new double[pairs];
            var sw = Stopwatch.StartNew();
            Parallel.For(0, pairs, i =>
            {
                var rng = Rng.FromSeeds(seed, i);
                var a = Deck.Random(rng).ToCards();
                var b = Deck.Random(rng).ToCards();
                double s = 0;
                for (int seat = 0; seat < 2; seat++)
                {
                    // seat 0：案が先手でデッキ a、今のAIが後手でデッキ b。seat 1：今のAIが先手でデッキ a、案が後手でデッキ b
                    // （席もデッキも入れ替わるので、先手の有利とデッキの強さは打ち消し合う）
                    var g = seat == 0
                        ? new Game(Rules.Current, a, b, [ai, baseAi], Rng.FromSeeds(seed + 1000, i))
                        : new Game(Rules.Current, a, b, [baseAi, ai], Rng.FromSeeds(seed + 1000, i));
                    var w = g.Run();
                    int mine = seat == 0 ? 0 : 1;
                    s += w is null ? 0.5 : w == mine ? 1 : 0;
                }
                score[i] = s / 2;
            });
            double mean = score.Average();
            double sd = Math.Sqrt(score.Select(x => (x - mean) * (x - mean)).Sum() / (pairs - 1));
            Console.WriteLine($"| {name} | {mean:P1} | {1.96 * sd / Math.Sqrt(pairs) * 100:F1} | {sw.Elapsed.TotalMilliseconds * Environment.ProcessorCount / (pairs * 2):F2} ms（並列を1本に直した目安） |"
                + (SearchAi.LethalPlays + SearchAi.DefensePlays > 0 ? $" 勝ち切り {SearchAi.LethalPlays}・負け筋 {SearchAi.DefensePlays} 回" : ""));
        }
        return 0;
    }
}
