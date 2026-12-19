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
    public static int Run(string[] args)
    {
        var (va, ca) = Load(args[0]);
        var (vb, cb) = Load(args[1]);
        var cards = va.Keys.Where(vb.ContainsKey).Select(n => CardPool.TryGet(n, out var c) ? c : null).OfType<Card>().Where(c => CardPool.InPlay.Contains(c)).ToList();
        double Val(Card c) => (va[c.No] + vb[c.No]) / 2;
        double Ci(Card c) => Math.Sqrt(ca[c.No] * ca[c.No] + cb[c.No] * cb[c.No]) / 2;

        var best = cards.Where(c => c.IsVanilla).GroupBy(c => c.Cost).ToDictionary(g => g.Key, g => g.Max(Val));
        double hi = best.Where(kv => kv.Key is >= 4 and <= 7).Max(kv => kv.Value);
        double Target(int cost) => cost <= 2 ? 0 : cost >= 8 ? hi : best.TryGetValue(cost, out var v) ? v : hi;

        var sb = new StringBuilder();
        sb.AppendLine("目標: " + string.Join(", ", cards.Select(c => c.Cost).Distinct().Order().Select(c => $"{c}={S(Target(c))}")));
        sb.AppendLine("通常ユニット: " + string.Join(", ", cards.Where(c => c.IsVanilla).OrderByDescending(Val).Select(c => $"{c.Name} {S(Val(c))}")));
        sb.AppendLine();
        sb.AppendLine("| カード | コスト | 価値 | ±(2回平均) | 目標 | 差 | 種1の差 | 種2の差 | 判定 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var c in cards.Where(c => !c.IsVanilla).OrderByDescending(c => Val(c) - Target(c.Cost)))
        {
            double t = Target(c.Cost), d = Val(c) - t, da = va[c.No] - t, db = vb[c.No] - t;
            string flag = da > 2 && db > 2 ? "**強すぎ**" : da < -2 && db < -2 ? "**弱すぎ**" : Math.Abs(d) > 1.5 ? "境目" : "";
            sb.AppendLine($"| {c.Name} | {c.Cost} | {S(Val(c))} | {Ci(c):0.0} | {S(t)} | {S(d)} | {S(da)} | {S(db)} | {flag} |");
        }
        if (args.Length > 2)
        {
            File.WriteAllText(args[2], sb.ToString());
            Console.WriteLine($"{args[2]} に書き出した");
        }
        else Console.Write(sb);
        return 0;
    }

    /// <summary>符号つき小数1桁（-0.0 は +0.0 にする）</summary>
    private static string S(double x)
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
