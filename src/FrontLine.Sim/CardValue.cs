using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// カードの強さを、ランダムなデッキ同士の大量の試合から回帰で推定する。
/// card-value [試合数=40000] [乱数の種=1] [出力=results/card_value.json]
///
/// - 1試合ごとに新しいランダムなデッキ（20〜30枚）を2つ作り、読みのあるAI同士で1試合
/// - ロジスティック回帰: 勝つ確率 = σ( Σ 価値[カード] × (Aの枚数 − Bの枚数)（25枚あたりに換算） + 先手の効果 + 枚数の効果 )
///   基準は「山猫3 3/4」。価値は「25枚のデッキで、山猫3 3/4 を1枚このカードに替えたときの勝率の変化（50%付近）」に直して表示する
/// - 誰もユニットを出さないまま終わった試合（膠着）の割合も出す
/// </summary>
internal static class CardValue
{
    /// <summary>基準のカード（山猫 3コスト 3/4）</summary>
    public static Card Base => CardPool.Get(3);

    /// <summary>1枚の価値と、95%の幅</summary>
    public readonly record struct Row(Card Card, double Value, double Ci);

    /// <summary>1回分の測定の結果。Rows は価値の高い順（基準のカードは 0 の位置に入る）</summary>
    public sealed record Result(int Games, int Decided, double FirstWinRate, double StallRate, double Seconds,
        double FirstEffect, double SizeEffect, double SizeCi, List<Row> Rows);

    public static int Run(string[] args)
    {
        int games = args.Length > 0 ? int.Parse(args[0]) : 40000;
        long seed = args.Length > 1 ? long.Parse(args[1]) : 1;
        string outPath = args.Length > 2 ? args[2] : "results/card_value.json";
        var r = Fit(games, seed);
        PrintSummary(r);
        Console.WriteLine();
        Console.WriteLine($"## カードの価値（25枚のデッキで「{Base.Name}」1枚をそのカードに替えたときの勝率の変化。± は95%の幅）");
        Console.WriteLine("| 順位 | カード | 価値 | ± |");
        Console.WriteLine("|---|---|---|---|");
        for (int i = 0; i < r.Rows.Count; i++)
            Console.WriteLine($"| {i + 1} | {r.Rows[i].Card.Name} | {r.Rows[i].Value:+0.0;-0.0;0.0} | {r.Rows[i].Ci:F1} |");
        WriteJson(r, outPath);
        Console.WriteLine($"\n{outPath} に書き出した");
        return 0;
    }

    public static void PrintSummary(Result r)
    {
        Console.WriteLine($"試合数 {r.Games}（決着 {r.Decided}）、先手の勝率 {r.FirstWinRate:P1}、膠着（誰もユニットを出さなかった試合）{r.StallRate:P1}、{r.Seconds:F0}秒（{r.Games / r.Seconds:F0}試合/秒）");
        Console.WriteLine($"先手の効果: 勝率にして {r.FirstEffect:+0.0;-0.0} ポイント");
        Console.WriteLine($"デッキ枚数の効果: 10枚多いと {r.SizeEffect:+0.0;-0.0} ポイント（±{r.SizeCi:F1}）");
    }

    /// <summary>ランダムなデッキ同士で games 試合を回し、カードの価値を推定する</summary>
    public static Result Fit(int games, long seed)
    {
        var sw = Stopwatch.StartNew();

        var rows = new (Deck A, Deck B, int? Winner, int Placed)[games];
        Parallel.For(0, games, i =>
        {
            var rng = Rng.FromSeeds(seed, i);
            var a = Deck.Random(rng);
            var b = Deck.Random(rng);
            var g = new Game(Rules.Current, a.ToCards(), b.ToCards(), [Measure.Ai, Measure.Ai], rng);
            var w = g.Run();
            rows[i] = (a, b, w, g.Stats.Placed);
        });
        double secs = sw.Elapsed.TotalSeconds;

        var cards = CardPool.InPlay.Where(c => c != Base).ToList();
        var X = new List<double[]>();
        var y = new List<double>();
        int stalls = 0;
        foreach (var (a, b, w, placed) in rows)
        {
            if (placed == 0) stalls++;
            if (w is null) continue;
            X.Add(Features(cards, a, b));
            y.Add(w == 0 ? 1 : 0);
        }
        var (coef, se) = Logistic.Fit(X, y);
        int k = cards.Count;

        var vals = cards.Select((c, i) => new Row(c, 100 * coef[i] / 4, 100 * 2 * se[i] / 4)).OrderByDescending(v => v.Value).ToList();
        int at = vals.FindIndex(v => v.Value < 0);
        vals.Insert(at < 0 ? vals.Count : at, new Row(Base, 0, 0));
        return new Result(games, y.Count, y.Average(), (double)stalls / games, secs,
            100 * (Sigmoid(coef[k]) - 0.5), 100 * coef[k + 1] / 4, 100 * 2 * se[k + 1] / 4, vals);
    }

    private static void WriteJson(Result r, string outPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        var json = new
        {
            @base = Measure.Key(Base),
            games = r.Games,
            value = r.Rows.ToDictionary(v => Measure.Key(v.Card), v => Math.Round(v.Value, 3)),
            ci95 = r.Rows.ToDictionary(v => Measure.Key(v.Card), v => Math.Round(v.Ci, 3)),
        };
        File.WriteAllText(outPath, JsonSerializer.Serialize(json, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }));
    }

    private static double Sigmoid(double x) => 1 / (1 + Math.Exp(-x));

    private static double[] Features(List<Card> cards, Deck a, Deck b)
    {
        double sa = a.Size, sb = b.Size;
        var x = new double[cards.Count + 2];
        for (int i = 0; i < cards.Count; i++)
            x[i] = 25 * (a.Of(cards[i]) / sa - b.Of(cards[i]) / sb);
        x[cards.Count] = 1.0;                // 先手（a が先手）
        x[cards.Count + 1] = (sa - sb) / 10; // 枚数の差（10枚あたり）
        return x;
    }
}

/// <summary>ロジスティック回帰（ニュートン法、リッジつき）</summary>
internal static class Logistic
{
    public static (double[] Coef, double[] Se) Fit(List<double[]> X, List<double> y, double ridge = 1.0, int iters = 50)
    {
        int m = X[0].Length;
        var w = new double[m];
        var H = new double[m, m];
        for (int it = 0; it < iters; it++)
        {
            var grad = new double[m];
            H = new double[m, m];
            for (int i = 0; i < X.Count; i++)
            {
                var x = X[i];
                double z = 0;
                for (int j = 0; j < m; j++) z += x[j] * w[j];
                double p = 1 / (1 + Math.Exp(-z));
                double r = y[i] - p, s = p * (1 - p);
                for (int j = 0; j < m; j++)
                {
                    if (x[j] == 0) continue;
                    grad[j] += x[j] * r;
                    double sxj = s * x[j];
                    for (int l = 0; l < m; l++) H[j, l] += sxj * x[l];
                }
            }
            for (int j = 0; j < m; j++)
            {
                grad[j] -= ridge * w[j];
                H[j, j] += ridge;
            }
            var step = Solve(H, grad);
            double maxStep = 0;
            for (int j = 0; j < m; j++)
            {
                w[j] += step[j];
                maxStep = Math.Max(maxStep, Math.Abs(step[j]));
            }
            if (maxStep < 1e-8) break;
        }
        var inv = Inverse(H);
        var se = new double[m];
        for (int j = 0; j < m; j++) se[j] = Math.Sqrt(inv[j, j]);
        return (w, se);
    }

    /// <summary>対称正定値の行列のコレスキー分解</summary>
    private static double[,] Cholesky(double[,] A)
    {
        int n = A.GetLength(0);
        var L = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j <= i; j++)
            {
                double s = A[i, j];
                for (int k = 0; k < j; k++) s -= L[i, k] * L[j, k];
                L[i, j] = i == j ? Math.Sqrt(s) : s / L[j, j];
            }
        return L;
    }

    private static double[] SolveL(double[,] L, double[] b)
    {
        int n = b.Length;
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = b[i];
            for (int k = 0; k < i; k++) s -= L[i, k] * y[k];
            y[i] = s / L[i, i];
        }
        var x = new double[n];
        for (int i = n - 1; i >= 0; i--)
        {
            double s = y[i];
            for (int k = i + 1; k < n; k++) s -= L[k, i] * x[k];
            x[i] = s / L[i, i];
        }
        return x;
    }

    public static double[] Solve(double[,] A, double[] b) => SolveL(Cholesky(A), b);

    public static double[,] Inverse(double[,] A)
    {
        int n = A.GetLength(0);
        var L = Cholesky(A);
        var inv = new double[n, n];
        for (int j = 0; j < n; j++)
        {
            var e = new double[n];
            e[j] = 1;
            var col = SolveL(L, e);
            for (int i = 0; i < n; i++) inv[i, j] = col[i];
        }
        return inv;
    }
}
