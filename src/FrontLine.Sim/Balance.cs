using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// カードの強さの測定を1回で済ませる（約5分）。
/// balance [出力.md] [試合数=200000] [前回.json]
/// 1. card-value を種1と種2で回し、card-lens で判定する
/// 2. カードごとのプレイ率を測り、AI がほとんど使っていないカードを挙げる（使われないカードの値は、カードの強さではない）
/// 3. 前回の結果と比べ、直したカード・大きく動いたカードを挙げる
/// 結果は、カードのテキストと評価を同じ表に並べた報告と、全カードの表を1つの md に書く。同じ名前の json は、次の回が前回と比べるためのもの。
/// 出力を省くと、一番新しい results/balance-* フォルダーの card_lens_N.md の続きの番号にする。前回は、出力と同じフォルダーで番号が1つ前の json
/// </summary>
internal static partial class Balance
{
    /// <summary>前回と比べるための記録。カードの中身も残し、直したカードを見つけるのに使う</summary>
    public sealed record Entry(int No, string Name, int Cost, int Atk, int Hp, string Text, double Value, double Diff, string Flag, double PlayRate);
    public sealed record Snapshot(int Games, double FirstEffect, double SizeEffect, List<Entry> Cards);

    /// <summary>これより低いプレイ率（デッキに入れた側が、1試合に1回以上プレイした割合）のカードは、AI が使えていない疑いがある</summary>
    private const double LowPlayRate = 0.10;
    /// <summary>前回からこれ以上動いたカードを、動いたカードとして挙げる</summary>
    private const double Moved = 1.0;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [GeneratedRegex(@"^card_lens_(\d+)\.(md|json)$")]
    private static partial Regex Numbered();

    public static int Run(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : NextPath();
        int games = args.Length > 1 ? int.Parse(args[1]) : 200000;
        string? prevPath = args.Length > 2 ? args[2] : PreviousPath(outPath);
        if (prevPath is not null && !File.Exists(prevPath)) throw new FileNotFoundException("前回の結果がない", prevPath);
        // 5分かけたあとで書けないことが分からないように、先に確かめる
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        if (File.Exists(outPath)) throw new IOException($"{outPath} はもうある（上書きしない）");

        var runs = new[] { CardValue.Fit(games, 1), CardValue.Fit(games, 2) };
        foreach (var r in runs) CardValue.PrintSummary(r);
        // 値は小数3桁（card-value が json に書く桁）にそろえる。card-value → card-lens と同じ結果になる
        Dictionary<int, double> Values(CardValue.Result r) => r.Rows.ToDictionary(x => x.Card.No, x => Math.Round(x.Value, 3));
        Dictionary<int, double> Cis(CardValue.Result r) => r.Rows.ToDictionary(x => x.Card.No, x => Math.Round(x.Ci, 3));
        var table = CardLens.Judge(Values(runs[0]), Cis(runs[0]), Values(runs[1]), Cis(runs[1]));
        var rates = PlayRates(Math.Max(1000, games / 10), 1);

        var now = new Snapshot(games, runs.Average(r => r.FirstEffect), runs.Average(r => r.SizeEffect),
            table.Rows.Concat(table.Vanillas).OrderBy(r => r.Card.No).Select(r => new Entry(r.Card.No, r.Card.Name, r.Card.Cost, r.Card.Atk, r.Card.Hp, r.Card.Text,
                Math.Round(r.Value, 3), Math.Round(r.Diff, 3), r.Flag, Math.Round(rates.GetValueOrDefault(r.Card), 4))).ToList());
        var prev = prevPath is null ? null : JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(prevPath));

        string report = Report(now, prev, prevPath);
        File.WriteAllText(outPath, report + "\n## すべてのカード\n\n" + CardLens.Render(table));
        File.WriteAllText(Path.ChangeExtension(outPath, ".json"), JsonSerializer.Serialize(now, Json));
        Console.WriteLine();
        Console.Write(report);
        Console.WriteLine($"\n{outPath} に書き出した");
        return 0;
    }

    /// <summary>報告（カードのテキストと評価を同じ表に並べる）</summary>
    public static string Report(Snapshot now, Snapshot? prev, string? prevPath)
    {
        var before = prev?.Cards.ToDictionary(c => c.No) ?? new();
        var sb = new StringBuilder();
        string Diff(Entry c) => before.TryGetValue(c.No, out var b) ? CardLens.S(b.Diff) : "";
        void Section(string title, IEnumerable<Entry> cards)
        {
            var list = cards.ToList();
            sb.Append($"\n## {title}（{list.Count}枚）\n\n");
            if (list.Count == 0) { sb.Append("なし\n"); return; }
            sb.Append($"| カード | コスト | 攻/耐 | テキスト |{(prev is null ? "" : " 前回の差 |")} 差 | 判定 | プレイ率 |\n|---|---:|---|---|{(prev is null ? "" : "---:|")}---:|---|---:|\n");
            foreach (var c in list)
                sb.Append($"| {c.Name} | {c.Cost} | {Stats(c)} | {c.Text} |{(prev is null ? "" : $" {Diff(c)} |")} {CardLens.S(c.Diff)} | {c.Flag} | {c.PlayRate:P1} |\n");
        }

        sb.Append("差は「価値 − そのコストの目標」。＋は強すぎ、−は弱すぎ。プレイ率は、デッキに入れた側が1試合に1回以上プレイした割合\n\n");
        sb.Append($"- 試合数 {now.Games} × 2（種1・種2）\n");
        sb.Append($"- 先手の効果 {CardLens.S(now.FirstEffect)} ポイント、デッキ枚数の効果 10枚多いと {CardLens.S(now.SizeEffect)} ポイント\n");
        if (prev is not null)
        {
            sb.Append($"- 前回：{Path.GetFileName(prevPath)}（先手 {CardLens.S(prev.FirstEffect)}、枚数 {CardLens.S(prev.SizeEffect)}）\n");
            var changed = now.Cards.Where(c => before.TryGetValue(c.No, out var b) && Definition(b) != Definition(c)).ToList();
            var changedNos = changed.Select(c => c.No).ToHashSet();
            Section("直したカード", changed);
            if (changed.Count > 0)
            {
                sb.Append("\n直す前：\n");
                foreach (var b in changed.Select(c => before[c.No])) sb.Append($"- {Definition(b)}\n");
            }
            Section("新しいカード", now.Cards.Where(c => !before.ContainsKey(c.No)));
            Section($"直していないのに {Moved:0.0} 以上動いたカード", now.Cards.Where(c => !changedNos.Contains(c.No) && before.TryGetValue(c.No, out var b) && Math.Abs(c.Diff - b.Diff) >= Moved));
            var gone = prev.Cards.Where(b => now.Cards.All(c => c.No != b.No)).ToList();
            if (gone.Count > 0) sb.Append($"\n前回から消えたカード：{string.Join("、", gone.Select(c => c.Name))}\n");
        }
        foreach (var flag in new[] { CardLens.TooStrong, CardLens.TooWeak, CardLens.Borderline })
            Section(flag, now.Cards.Where(c => c.Flag == flag).OrderByDescending(c => Math.Abs(c.Diff)));
        Section($"AI がほとんど使っていない（プレイ率 {LowPlayRate:P0} 未満）。値はカードの強さではないかもしれない", now.Cards.Where(c => c.PlayRate < LowPlayRate).OrderBy(c => c.PlayRate));
        return sb.ToString();
    }

    private static string Stats(Entry c) => c.Hp == 0 ? "—" : $"{c.Atk}/{c.Hp}"; // スペルは耐久0
    private static string Definition(Entry c) => $"{c.Name} {c.Cost}コスト {Stats(c)} {c.Text}";

    /// <summary>カードごとのプレイ率：デッキに入れた側のうち、1試合に1回以上プレイした側の割合</summary>
    private static Dictionary<Card, double> PlayRates(int games, long seed)
    {
        var seen = new (Deck Deck, HashSet<Card> Played)[games * 2];
        Parallel.For(0, games, i =>
        {
            var rng = Rng.FromSeeds(seed, i);
            Deck[] decks = [Deck.Random(rng), Deck.Random(rng)];
            var g = new Game(Rules.Current, decks[0].ToCards(), decks[1].ToCards(), [Measure.Ai, Measure.Ai], rng) { Events = new() };
            g.Run();
            for (int p = 0; p < 2; p++)
                seen[i * 2 + p] = (decks[p], g.Events.OfType<CardPlayed>().Where(e => e.Player == p).Select(e => e.Card).ToHashSet());
        });
        var count = new Dictionary<Card, (int InDeck, int Played)>();
        foreach (var (deck, played) in seen)
            foreach (var c in deck.Keys)
            {
                var (d, n) = count.GetValueOrDefault(c);
                count[c] = (d + 1, n + (played.Contains(c) ? 1 : 0));
            }
        return count.ToDictionary(x => x.Key, x => (double)x.Value.Played / x.Value.InDeck);
    }

    private static string NextPath()
    {
        var dir = Directory.Exists("results") ? Directory.GetDirectories("results", "balance-*").Order(StringComparer.Ordinal).LastOrDefault() : null;
        dir ??= Path.Combine("results", $"balance-{DateTime.Now:yyyy-MM-dd}");
        return Path.Combine(dir, $"card_lens_{(Directory.Exists(dir) ? Directory.GetFiles(dir).Select(Number).DefaultIfEmpty().Max() : 0) + 1}.md");
    }

    private static string? PreviousPath(string outPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath))!;
        int own = Number(outPath) is var n and > 0 ? n : int.MaxValue;
        return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json").Where(f => Number(f) is > 0 and var k && k < own).MaxBy(Number) : null;
    }

    /// <summary>card_lens_N の N（その形でなければ 0）</summary>
    private static int Number(string path) => Numbered().Match(Path.GetFileName(path)) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
}
