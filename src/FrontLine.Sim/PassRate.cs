using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// pass-rate &lt;試合数&gt; &lt;デッキ1&gt; &lt;デッキ2&gt; …：デッキの総当たりで、勝率と「1枚も出さなかった自分のターン」の割合を測る。
/// 重いデッキで、何もできないターンが続いていないかを見る（全体と、ターン10まで）
/// </summary>
internal static class PassRate
{
    public static int Run(string[] a)
    {
        int n = int.Parse(a[0]);
        var paths = a[1..];
        var decks = paths.Select(Deck.Load).ToList();
        int k = decks.Count;
        // [i,j]：i が j と戦ったときの、i の勝ち・自分のターン数・出さなかったターン数・ターン10までの同じもの
        var wins = new double[k, k];
        var turns = new long[k, k]; var pass = new long[k, k];
        var eTurns = new long[k, k]; var ePass = new long[k, k];
        // [i]：i のマナチャージの回数、山札切れで負けた試合数、試合のターン数の合計
        var charges = new long[k]; var deckOuts = new long[k]; var gameTurns = new long[k];
        var pairs = new List<(int, int)>();
        for (int i = 0; i < k; i++)
            for (int j = i + 1; j < k; j++) pairs.Add((i, j));
        var locks = new object();
        Parallel.For(0, pairs.Count * n, t =>
        {
            var (i, j) = pairs[t / n];
            int g0 = t % n;
            var rng = Rng.FromSeeds(17, i * 100 + j, g0);
            bool iFirst = g0 % 2 == 0;
            var g = iFirst
                ? new Game(Rules.Current, decks[i].ToCards(), decks[j].ToCards(), [Measure.Ai, Measure.Ai], rng)
                : new Game(Rules.Current, decks[j].ToCards(), decks[i].ToCards(), [Measure.Ai, Measure.Ai], rng);
            int seatI = iFirst ? 0 : 1;
            var tt = new long[2]; var pp = new long[2]; var et = new long[2]; var ep = new long[2];
            while (!g.IsOver && g.Turn < g.Rules.TurnCap)
            {
                int before = g.Stats.Placed + g.Stats.Spells;
                int p = g.Turn % 2; // 次のターンの手番（CurrentPlayer は (Turn-1)%2）
                g.PlayTurn();
                bool none = g.Stats.Placed + g.Stats.Spells == before;
                tt[p]++; if (none) pp[p]++;
                if (g.Turn <= 10) { et[p]++; if (none) ep[p]++; }
            }
            var w = g.Winner >= 0 ? (int?)g.Winner : null;
            double wi = w is null ? 0.5 : (w == seatI ? 1 : 0);
            lock (locks)
            {
                charges[i] += g.Stats.Charges[seatI]; charges[j] += g.Stats.Charges[1 - seatI];
                if (g.DeckedOut[seatI]) deckOuts[i]++;
                if (g.DeckedOut[1 - seatI]) deckOuts[j]++;
                gameTurns[i] += g.Turn; gameTurns[j] += g.Turn;
                wins[i, j] += wi; wins[j, i] += 1 - wi;
                turns[i, j] += tt[seatI]; pass[i, j] += pp[seatI]; eTurns[i, j] += et[seatI]; ePass[i, j] += ep[seatI];
                turns[j, i] += tt[1 - seatI]; pass[j, i] += pp[1 - seatI]; eTurns[j, i] += et[1 - seatI]; ePass[j, i] += ep[1 - seatI];
            }
        });
        Console.WriteLine($"総当たり（1組 {n} 試合、先手・後手半分ずつ）");
        Console.WriteLine("| デッキ | 枚数 | 平均コスト | 6以上 | 平均勝率 | 出さなかったターン | ターン10まで | チャージ/試合 | 山札切れの負け | 平均ターン | " + string.Join(" | ", Enumerable.Range(0, k).Select(j => $"対{j + 1}")) + " |");
        Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|" + string.Concat(Enumerable.Repeat("---:|", k)));
        for (int i = 0; i < k; i++)
        {
            double wsum = 0; long ts = 0, ps = 0, ets = 0, eps = 0;
            for (int j = 0; j < k; j++)
            {
                if (i == j) continue;
                wsum += wins[i, j] / n; ts += turns[i, j]; ps += pass[i, j]; ets += eTurns[i, j]; eps += ePass[i, j];
            }
            var cells = Enumerable.Range(0, k).Select(j => i == j ? "—" : $"{wins[i, j] / n:P0}");
            var d = decks[i];
            Console.WriteLine($"| {i + 1}. {Path.GetFileNameWithoutExtension(paths[i])} | {d.Size} | {d.AvgCost:F2} | {d.Where(x => x.Key.Cost >= 6).Sum(x => x.Value)} | {wsum / (k - 1):P1} | {(double)ps / ts:P1} | {(double)eps / Math.Max(1, ets):P1} | {(double)charges[i] / (n * (k - 1)):F2} | {(double)deckOuts[i] / (n * (k - 1)):P1} | {(double)gameTurns[i] / (n * (k - 1)):F1} | {string.Join(" | ", cells)} |");
        }
        return 0;
    }
}
