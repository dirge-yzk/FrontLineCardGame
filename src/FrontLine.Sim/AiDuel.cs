using System.Diagnostics;
using System.Globalization;
using FrontLine.Core.Ai;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// AI の改善案を、ほかの AI（既定は測定に使っている今の AI）と対戦させる。
/// ai-duel &lt;案,案…&gt; [組の数=10000] [種=1] [vs=相手の案] [decks=フォルダー] [threads=並列の数]
/// 1組 = 同じデッキ2つで、席（先手・後手）とデッキを入れ替えて2試合。案の側の勝率（引き分けは半分）と、案の側の1手番の考える時間を出す。
/// 案は Variants の名前。後ろに +項目=値 を付けると、AiWeights のその項目だけを変えて試せる（例：標準+RolloutTurns=2）。
/// decks= を付けると、ランダムなデッキの代わりに、フォルダーのデッキ（*.txt）から2つ選んで戦わせる。
/// 考える時間を正しく測るときは threads=1 にする（並列だと CPU を取り合って長く出る）
/// </summary>
internal static class AiDuel
{
    public static readonly Dictionary<string, AiWeights> Variants = new()
    {
        ["今のAI"] = AiWeights.Default,
        ["標準"] = AiWeights.Npc,
        ["強い"] = AiWeights.Strong,
        ["耐久0.8"] = AiWeights.Default with { Hp = 0.8 },
        ["耐久0.4"] = AiWeights.Default with { Hp = 0.4 },
        ["手札0.8"] = AiWeights.Default with { Hand = 0.8 },
        ["手札1.6"] = AiWeights.Default with { Hand = 1.6 },
        ["ライフ12"] = AiWeights.Default with { LifeKnee = 12 },
        ["ライフ重め"] = AiWeights.Default with { LowLife = 1.0 },
        ["2枚読み"] = AiWeights.Default with { Pairs = true },
        ["勝ち切り読み"] = AiWeights.Default with { Lethal = true }, // 2026-12-22 までの NPC
        ["除去温存0.5"] = AiWeights.Default with { RemovalHold = 0.5 },
        ["除去温存1.0"] = AiWeights.Default with { RemovalHold = 1.0 },
        ["勝ち切り+温存0.5"] = AiWeights.Default with { Lethal = true, RemovalHold = 0.5 },
    };

    /// <summary>案の名前（と、後ろに付けた +項目=値）から重みを作る</summary>
    private static AiWeights Parse(string spec)
    {
        if (Variants.TryGetValue(spec, out var exact)) return exact;
        var parts = spec.Split('+');
        var w = Variants[parts[0]] with { };
        foreach (var part in parts[1..])
        {
            var kv = part.Split('=');
            var prop = typeof(AiWeights).GetProperty(kv[0]) ?? throw new ArgumentException($"AiWeights に {kv[0]} はない");
            prop.SetValue(w, Convert.ChangeType(kv[1], prop.PropertyType, CultureInfo.InvariantCulture));
        }
        return w;
    }

    /// <summary>1手番の考える時間を測る包み（中の AI の動きは変えない）</summary>
    private sealed class Timed(IPlayerAi inner) : IPlayerAi
    {
        private readonly List<double> _ms = new();

        public void Play(Game g, int p, int mana)
        {
            long t = Stopwatch.GetTimestamp();
            inner.Play(g, p, mana);
            double ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            lock (_ms) _ms.Add(ms);
        }

        public string Summary()
        {
            _ms.Sort();
            double At(double q) => _ms[(int)Math.Min(_ms.Count - 1, q * _ms.Count)];
            return $"{_ms.Average():F1} / {At(0.5):F1} / {At(0.99):F1} / {_ms[^1]:F1}";
        }
    }

    public static int Run(string[] args)
    {
        string? Option(string key) => args.FirstOrDefault(a => a.StartsWith(key + "="))?[(key.Length + 1)..];
        var pos = args.Where(a => !a.StartsWith("vs=") && !a.StartsWith("decks=") && !a.StartsWith("threads=")).ToArray();
        var names = pos.Length > 0 && pos[0] != "all" ? pos[0].Split(',') : Variants.Keys.Where(k => k is not ("今のAI" or "標準" or "強い")).ToArray();
        int pairs = pos.Length > 1 ? int.Parse(pos[1]) : 10000;
        long seed = pos.Length > 2 ? long.Parse(pos[2]) : 1;
        string vs = Option("vs") ?? "今のAI";
        var decks = Option("decks") is { } dir ? Directory.GetFiles(dir, "*.txt").Order(StringComparer.Ordinal).Select(Deck.Load).ToArray() : null;
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = Option("threads") is { } th ? int.Parse(th) : -1 };
        var baseAi = new SearchAi { W = Parse(vs) };
        Console.WriteLine($"相手：{vs}、デッキ：{(decks is null ? "ランダム" : $"{decks.Length} 個から2つ")}、{pairs} 組、種 {seed}");
        Console.WriteLine($"| 案 | 勝率（案の側） | ±（95%） | 1手番の時間 ms（平均 / 中央 / 99% / 最悪） |");
        Console.WriteLine($"| --- | --- | --- | --- |");
        foreach (var name in names)
        {
            var ai = new Timed(new SearchAi { W = Parse(name) });
            SearchAi.LethalPlays = SearchAi.DefensePlays = 0;
            var score = new double[pairs];
            Parallel.For(0, pairs, parallel, i =>
            {
                var rng = Rng.FromSeeds(seed, i);
                var da = decks is null ? Deck.Random(rng) : rng.Choice(decks);
                var db = decks is null ? Deck.Random(rng) : rng.Choice(decks);
                var a = da.ToCards();
                var b = db.ToCards();
                double s = 0;
                for (int seat = 0; seat < 2; seat++)
                {
                    // seat 0：案が先手でデッキ a、相手が後手でデッキ b。seat 1：相手が先手でデッキ a、案が後手でデッキ b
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
            Console.WriteLine($"| {name} | {mean * 100:F1}% | {1.96 * sd / Math.Sqrt(pairs) * 100:F1} | {ai.Summary()} |"
                + (SearchAi.LethalPlays + SearchAi.DefensePlays > 0 ? $" 勝ち切り {SearchAi.LethalPlays}・負け筋 {SearchAi.DefensePlays} 回" : ""));
        }
        return 0;
    }
}
