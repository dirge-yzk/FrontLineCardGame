using System.Text;
using System.Text.Json;
using FrontLine.Core.Cards;

namespace FrontLine.Sim;

/// <summary>
/// card-value の2回分（乱数の種違い）から「価値 − 目標」を出す。
/// card-lens &lt;a.json&gt; &lt;b.json&gt; [出力.md]
/// 目標（rules.md の決め方）：1〜2コストは0、3〜7コストは同じコストの一番強い通常ユニット、8コスト以上は4〜7コストで一番強い通常ユニット。
/// 判定：両方の種で +2 を超えれば強すぎ、−2 を下回れば弱すぎ、平均の差が ±1.5 を超えれば境目。
/// カードのコストは今のプールから取る（プールにないカードは飛ばす）
/// </summary>
internal static class CardLens
{
    public const string TooStrong = "強すぎ", TooWeak = "弱すぎ", Borderline = "境目";

    /// <summary>1枚の判定。Value は2回の平均、DiffA・DiffB はそれぞれの種の「価値 − 目標」</summary>
    public readonly record struct Row(Card Card, double Value, double Ci, double Target, double DiffA, double DiffB)
    {
        public double Diff => Value - Target;
        public string Flag => DiffA > 2 && DiffB > 2 ? TooStrong : DiffA < -2 && DiffB < -2 ? TooWeak : Math.Abs(Diff) > 1.5 ? Borderline : "";
    }

    /// <summary>判定の表。Rows は通常ユニット以外（差の大きい順）、Vanillas は通常ユニット（価値の高い順）</summary>
    public sealed record Table(List<Row> Rows, List<Row> Vanillas, SortedDictionary<int, double> Targets);

    /// <summary>種の違う2回分の価値と幅（No → 値）から、目標と判定を出す</summary>
    public static Table Judge(Dictionary<int, double> va, Dictionary<int, double> ca, Dictionary<int, double> vb, Dictionary<int, double> cb)
    {
        var cards = va.Keys.Where(vb.ContainsKey).Select(n => CardPool.TryGet(n, out var c) ? c : null).OfType<Card>().Where(c => CardPool.InPlay.Contains(c)).ToList();
        double Val(Card c) => (va[c.No] + vb[c.No]) / 2;

        var best = cards.Where(c => c.IsVanilla).GroupBy(c => c.Cost).ToDictionary(g => g.Key, g => g.Max(Val));
        double hi = best.Where(kv => kv.Key is >= 4 and <= 7).Max(kv => kv.Value);
        double Target(int cost) => cost <= 2 ? 0 : cost >= 8 ? hi : best.TryGetValue(cost, out var v) ? v : hi;

        var rows = cards.Select(c => new Row(c, Val(c), Math.Sqrt(ca[c.No] * ca[c.No] + cb[c.No] * cb[c.No]) / 2,
            Target(c.Cost), va[c.No] - Target(c.Cost), vb[c.No] - Target(c.Cost))).ToList();
        return new Table(
            rows.Where(r => !r.Card.IsVanilla).OrderByDescending(r => r.Diff).ToList(),
            rows.Where(r => r.Card.IsVanilla).OrderByDescending(r => r.Value).ToList(),
            new(cards.Select(c => c.Cost).Distinct().ToDictionary(c => c, Target)));
    }

    /// <summary>全カードの表（markdown）</summary>
    public static string Render(Table t)
    {
        var sb = new StringBuilder();
        sb.AppendLine("目標: " + string.Join(", ", t.Targets.Select(kv => $"{kv.Key}={S(kv.Value)}")));
        sb.AppendLine("通常ユニット: " + string.Join(", ", t.Vanillas.Select(r => $"{r.Card.Name} {S(r.Value)}")));
        sb.AppendLine();
        sb.AppendLine("| カード | コスト | 価値 | ±(2回平均) | 目標 | 差 | 種1の差 | 種2の差 | 判定 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var r in t.Rows)
            sb.AppendLine($"| {r.Card.Name} | {r.Card.Cost} | {S(r.Value)} | {r.Ci:0.0} | {S(r.Target)} | {S(r.Diff)} | {S(r.DiffA)} | {S(r.DiffB)} | {(r.Flag is TooStrong or TooWeak ? $"**{r.Flag}**" : r.Flag)} |");
        return sb.ToString();
    }

    public static int Run(string[] args)
    {
        var (va, ca) = Load(args[0]);
        var (vb, cb) = Load(args[1]);
        var text = Render(Judge(va, ca, vb, cb));
        if (args.Length > 2)
        {
            File.WriteAllText(args[2], text);
            Console.WriteLine($"{args[2]} に書き出した");
        }
        else Console.Write(text);
        return 0;
    }

    /// <summary>符号つき小数1桁（-0.0 は +0.0 にする）</summary>
    public static string S(double x)
    {
        double r = Math.Round(x, 1);
        return (r == 0 ? 0 : r).ToString("+0.0;-0.0");
    }

    private static (Dictionary<int, double> Value, Dictionary<int, double> Ci) Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Dictionary<int, double> Read(string key)
            => doc.RootElement.GetProperty(key).EnumerateObject().ToDictionary(p => Measure.KeyNo(p.Name), p => p.Value.GetDouble());
        return (Read("value"), Read("ci95"));
    }
}
