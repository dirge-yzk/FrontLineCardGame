using System.Text;
using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// 極端なデッキの定期の確認。ランダムなデッキの測定（balance）では、組み合わせで強くなるデッキを見つけられないので、
/// 手で組んだデッキ（results/theme-decks/*.txt）を、サンプルデッキ（game/decks/*.txt）と、極端なデッキどうしで戦わせる。
/// theme-check [試合数=9000] [種=1] [filter=名前の一部]（filter を付けると、相手ごとの勝率も出す）
///
/// 名前に「大爆発」の付くデッキは、いつもの AI のほかに、決め手を抱える操作役（<see cref="BlastPilot"/>）でも測る。
/// 相手はいつも --ai= の AI（既定は測定用の AI）
/// </summary>
internal static class ThemeCheck
{
    private sealed record Entry(string Name, Deck Deck);

    public static int Run(string[] all)
    {
        string filter = all.FirstOrDefault(a => a.StartsWith("filter="))?["filter=".Length..] ?? "";
        var a = all.Where(x => !x.StartsWith("filter=")).ToArray();
        int games = a.Length > 0 ? int.Parse(a[0]) : 9000;
        long seed = a.Length > 1 ? long.Parse(a[1]) : 1;
        var samples = Load("game/decks");
        var themes = Load("results/theme-decks");
        var detail = new List<string>();
        Console.WriteLine($"1つの行につき {games} 試合ずつ（サンプルデッキ全体・ほかの極端なデッキ全体）。先手と後手は半分ずつ");
        Console.WriteLine();
        Console.WriteLine("| デッキ | 枚数 | 操作 | サンプルに | 勝ち越したサンプル | 一番苦手なサンプル | 極端なデッキに | 勝ったターン（平均） |");
        Console.WriteLine("| --- | ---: | --- | ---: | ---: | --- | ---: | ---: |");
        foreach (var t in themes.Where(t => t.Name.Contains(filter)))
            foreach (bool pilot in t.Name.Contains("大爆発") ? new[] { false, true } : new[] { false })
            {
                var others = themes.Where(x => x != t).ToList();
                var s = Fight(t, samples, pilot, games, seed);
                var o = Fight(t, others, pilot, games, seed + 1);
                int worst = Enumerable.Range(0, samples.Count).MinBy(i => s.Rates[i]);
                Console.WriteLine($"| {t.Name} | {t.Deck.Size} | {(pilot ? "決め手を抱える" : "AI")} | {s.Total:P1} | {s.Rates.Count(x => x > 0.5)}/{samples.Count} | {samples[worst].Name} {s.Rates[worst]:P0} | {o.Total:P1} | {s.WinTurn:F1} |");
                if (filter != "") detail.Add($"{t.Name}（{(pilot ? "決め手を抱える" : "AI")}）: " + string.Join("、", samples.Select((x, i) => $"{x.Name} {s.Rates[i]:P0}")));
            }
        if (detail.Count > 0) Console.WriteLine("\n相手ごとの勝率：\n" + string.Join("\n", detail));
        return 0;
    }

    private static List<Entry> Load(string dir)
        => Directory.GetFiles(dir, "*.txt").Order(StringComparer.Ordinal).Select(f => new Entry(Path.GetFileNameWithoutExtension(f), Deck.Load(f))).ToList();

    private static (double Total, double[] Rates, double WinTurn) Fight(Entry me, List<Entry> foes, bool pilot, int games, long seed)
    {
        var score = new double[games];
        var turn = new int[games];
        Parallel.For(0, games, i =>
        {
            int p = i % 2;
            var foe = foes[i / 2 % foes.Count];
            IPlayerAi ai = pilot ? new BlastPilot(Measure.Ai) : Measure.Ai;
            var g = new Game(Rules.Current, (p == 0 ? me : foe).Deck.ToCards(), (p == 0 ? foe : me).Deck.ToCards(),
                p == 0 ? [ai, Measure.Ai] : [Measure.Ai, ai], Rng.FromSeeds(seed, i / 2));
            var w = g.Run();
            score[i] = w is null ? 0.5 : w == p ? 1 : 0;
            if (w == p) turn[i] = g.Turn;
        });
        var rates = Enumerable.Range(0, foes.Count).Select(f => Enumerable.Range(0, games).Where(i => i / 2 % foes.Count == f).Average(i => score[i])).ToArray();
        return (score.Average(), rates, turn.Where(t => t > 0).DefaultIfEmpty(0).Average());
    }
}

/// <summary>
/// 大爆発を抱え、このターンに勝てる時だけ、手札のスペルを並べてまとめて撃つ操作役。勝てないターンは、大爆発を隠して inner に任せる。
/// 出し方は手札にあるカードだけで決める（途中で引いたカードは使わない）
/// </summary>
internal sealed class BlastPilot(IPlayerAi inner) : IPlayerAi
{
    private const int Blast = 78;

    public void Play(Game g, int p, int mana)
    {
        int blasts = g.Hand[p].Count(c => c.No == Blast);
        for (int b = 1; b <= blasts; b++)
            for (int fill = 0; fill <= g.Hand[p].Count; fill++)
                foreach (bool charge in new[] { false, true })
                {
                    var c = g.Clone();
                    if (!Burst(c, p, mana, fill, b, charge) || c.Life[1 - p] > 0 || c.Life[p] <= 0) continue;
                    Burst(g, p, mana, fill, b, charge);
                    return;
                }
        var held = g.Hand[p].Where(c => c.No == Blast).ToList();
        foreach (var c in held) g.Hand[p].Remove(c);
        inner.Play(g, p, mana);
        g.Hand[p].AddRange(held);
    }

    /// <summary>軽いスペルから fill 枚を使い、大爆発を blasts 枚、相手に撃つ。出しきれなければ false</summary>
    private static bool Burst(Game g, int p, int mana, int fill, int blasts, bool charge)
    {
        var hand = g.Hand[p].ToList();
        var fuel = hand.Where(c => c.IsSpell && c.No != Blast && g.Targets(p, c).Count > 0).OrderBy(c => g.CostOf(p, c)).ToList();
        if (fuel.Count < fill) return false;
        var use = fuel.Take(fill).Concat(hand.Where(c => c.No == Blast).Take(blasts)).ToList();
        if (charge)
        {
            var rest = hand.ToList();
            foreach (var c in use) rest.Remove(c);
            if (!g.CanCharge(p) || rest.Count == 0) return false;
            g.Charge(p, rest.MaxBy(c => c.ChargeMana)!);
            mana += g.TakeManaGain(p);
        }
        foreach (var c in use)
        {
            if (g.IsOver) return true;
            if (!g.Hand[p].Contains(c)) return false; // 前のスペルの効果で捨てられた（物々交換）
            int cost = g.CostOf(p, c);
            var targets = g.Targets(p, c);
            if (cost > mana || targets.Count == 0) return false;
            g.Play(p, c, c.No == Blast ? Target.None : targets[0]);
            mana += g.TakeManaGain(p) - cost;
        }
        return true;
    }
}
