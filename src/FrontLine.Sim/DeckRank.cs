using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// デッキの候補をまとめて比べる（山登りの途中のデッキから、採るものを選ぶ）。
/// deck-rank ファイル1 ファイル2 … [--games=400] [--random=100]
///
/// - ランダム：探索に使っていないランダムなデッキ24個（今のプール）への平均勝率（相手1つあたり --random 試合）
/// - 総当たり：ほかの候補すべてへの平均勝率（1組 --games 試合）
/// - 点 = ランダムと総当たりの半分ずつ。1つ目のファイル（元のデッキなど）への勝率も出す
/// </summary>
internal static class DeckRank
{
    public static int Run(string[] all)
    {
        var opts = all.Where(a => a.StartsWith("--")).Select(a => a[2..].Split('=', 2)).ToDictionary(a => a[0], a => a.Length > 1 ? a[1] : "");
        var files = all.Where(a => !a.StartsWith("--")).ToList();
        int games = opts.TryGetValue("games", out var g) ? int.Parse(g) : 400;
        int rgames = opts.TryGetValue("random", out var rg) ? int.Parse(rg) : 100;
        var decks = files.Select(Deck.Load).ToList();
        var hrng = Rng.FromSeeds(777);
        var randoms = Enumerable.Range(0, 24).Select(_ => Deck.Random(hrng)).ToList();
        var vsRandom = Measure.Evaluate(decks, randoms, 4242, rgames).Select(x => x.Fit).ToList();
        int n = decks.Count;
        var rr = new double[n, n];
        var pairs = (from i in Enumerable.Range(0, n) from j in Enumerable.Range(0, n) where i < j select (i, j)).ToList();
        Parallel.ForEach(pairs, p =>
        {
            double w = Measure.Evaluate([decks[p.i]], [decks[p.j]], 5151 + p.i * 100 + p.j, games)[0].Fit;
            rr[p.i, p.j] = w;
            rr[p.j, p.i] = 1 - w;
        });
        Console.WriteLine("| ファイル | 枚数 | ランダム24個 | 総当たり | 点 | 1つ目への勝率 |");
        Console.WriteLine("| --- | ---: | ---: | ---: | ---: | ---: |");
        var rows = Enumerable.Range(0, n).Select(i =>
        {
            double avg = n > 1 ? Enumerable.Range(0, n).Where(j => j != i).Average(j => rr[i, j]) : 0;
            return (i, avg, score: 0.5 * vsRandom[i] + 0.5 * avg);
        }).OrderByDescending(x => x.score).ToList();
        foreach (var (i, avg, score) in rows)
            Console.WriteLine($"| {files[i]} | {decks[i].Size} | {vsRandom[i]:P1} | {avg:P1} | {score:P1} | {(i == 0 ? "—" : rr[i, 0].ToString("P0"))} |");
        return 0;
    }
}
