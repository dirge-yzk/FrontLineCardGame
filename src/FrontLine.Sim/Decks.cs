using System.Text.Json;
using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>デッキ（カードごとの枚数）と、測定に使う共通の処理</summary>
internal sealed class Deck : Dictionary<Card, int>
{
    public Deck() : base(ReferenceEqualityComparer.Instance) { }
    public Deck(Deck other) : base(other, ReferenceEqualityComparer.Instance) { }

    public int Size => Values.Sum();
    public int Of(Card c) => TryGetValue(c, out int n) ? n : 0;
    public bool CanAdd(Card c) => Of(c) < c.MaxCopies;

    /// <summary>
    /// 探すデッキの縛り（--theme=セット:枚数）：そのセットのカードを、この枚数以上入れる。ThemeSet が 0 なら縛りなし。
    /// 山登りの入れ替えと出発点にだけ効く（対戦相手のランダムなデッキには効かない）
    /// </summary>
    public static int ThemeSet;
    public static int ThemeMin;

    /// <summary>必ず入れるカード（--require=No:枚数,...）。専用のデッキを探す時に使う。山登りの入れ替えと出発点にだけ効く</summary>
    public static Dictionary<int, int> Require = new();

    /// <summary>
    /// コストの縛り（--curve=平均:重さ:枚数）：平均コストを MaxAvgCost 以下、コスト HeavyCost 以上を MaxHeavy 枚以下にする。
    /// 何もできないターンが続く重いデッキを避ける。MaxAvgCost が 0 なら縛りなし。山登りの入れ替えと出発点にだけ効く
    /// </summary>
    public static double MaxAvgCost;
    public static int HeavyCost = 6;
    public static int MaxHeavy = int.MaxValue;

    public double AvgCost => Size == 0 ? 0 : (double)this.Sum(x => x.Key.Cost * x.Value) / Size;
    public int HeavyCount => this.Where(x => x.Key.Cost >= HeavyCost).Sum(x => x.Value);
    private bool MeetsCurve => MaxAvgCost <= 0 || (AvgCost <= MaxAvgCost + 1e-9 && HeavyCount <= MaxHeavy);

    public int ThemeCount => this.Where(x => x.Key.Set == ThemeSet).Sum(x => x.Value);
    private int CountNo(int no) => this.Where(x => x.Key.No == no).Sum(x => x.Value);
    private bool MeetsRequire => Require.All(kv => CountNo(kv.Key) >= kv.Value);
    private bool MeetsTheme => ThemeSet == 0 || ThemeCount >= ThemeMin;
    public bool MeetsRule => MeetsTheme && MeetsRequire && MeetsCurve;

    /// <summary>
    /// 縛りを満たすまで直す。必ず入れるカードが足りなければ、ほかのカードを1枚抜いて入れる。
    /// セットの縛りは、縛りのセット以外のカードを1枚抜いて、縛りのセットのカードを1枚入れる（縛りがなければ何もしない）
    /// </summary>
    public static Deck Repair(Deck d, Rng rng)
    {
        foreach (var (no, n) in Require)
        {
            var card = CardPool.Get(no);
            while (d.CountNo(no) < n)
            {
                var others = d.Keys.Where(c => !Require.ContainsKey(c.No)).ToList();
                if (others.Count > 0 && d.Size >= 20) d.Inc(rng.Choice(others), -1);
                d.Inc(card);
            }
        }
        while (!d.MeetsTheme)
        {
            var adds = CardPool.InPlay.Where(c => c.Set == ThemeSet && d.CanAdd(c)).ToList();
            var others = d.Keys.Where(c => c.Set != ThemeSet && !Require.ContainsKey(c.No)).ToList();
            if (adds.Count == 0) break;
            if (others.Count > 0 && d.Size >= 20) d.Inc(rng.Choice(others), -1);
            d.Inc(rng.Choice(adds));
        }
        // コストの縛り：一番重いカード（必ず入れるカードは除く）を抜き、コスト3以下のカードを入れる。抜いたのが縛りのセットなら、同じセットから
        for (int guard = 0; !d.MeetsCurve && guard < 200; guard++)
        {
            var heavy = d.Keys.Where(c => !Require.ContainsKey(c.No)).OrderByDescending(c => c.Cost).FirstOrDefault();
            if (heavy is null) break;
            d.Inc(heavy, -1);
            var light = CardPool.InPlay.Where(c => c.Cost <= 3 && d.CanAdd(c) && (heavy.Set != ThemeSet || ThemeSet == 0 || c.Set == ThemeSet)).ToList();
            if (light.Count == 0) light = CardPool.InPlay.Where(c => c.Cost <= 3 && d.CanAdd(c)).ToList();
            if (light.Count > 0) d.Inc(rng.Choice(light));
        }
        return d;
    }

    public void Inc(Card c, int n = 1)
    {
        int k = Of(c) + n;
        if (k > 0) this[c] = k;
        else Remove(c);
    }

    /// <summary>カードの並び（プールの順。試合の始めに混ぜる）</summary>
    public List<Card> ToCards()
    {
        var list = new List<Card>();
        foreach (var (c, n) in this.OrderBy(x => Order(x.Key)))
            for (int i = 0; i < n; i++) list.Add(c);
        return list;
    }

    private static int Order(Card c)
    {
        for (int i = 0; i < CardPool.All.Count; i++)
            if (ReferenceEquals(CardPool.All[i], c)) return i;
        return 1000 + c.Cost;
    }

    /// <summary>デッキのファイルを書く（Load で読める形。header の各行は # を付けて先頭に書く）</summary>
    public void Save(string path, params string[] header)
    {
        var lines = header.Select(h => "# " + h).ToList();
        foreach (var (c, n) in this.OrderBy(x => x.Key.Cost).ThenBy(x => x.Key.No))
            lines.Add($"{n} {c.No} {c.Name}");
        File.WriteAllLines(path, lines);
    }

    public override string ToString()
        => string.Join(", ", this.OrderBy(x => x.Key.Cost).ThenBy(x => x.Key.No).Select(x => $"{x.Key.Name}×{x.Value}"));

    /// <summary>ランダムなデッキ（20〜30枚。プールから1枚ずつ、上限を超えないように選ぶ）</summary>
    public static Deck Random(Rng rng)
    {
        int size = rng.Range(20, 30);
        var d = new Deck();
        while (d.Size < size)
        {
            var c = rng.Choice(CardPool.InPlay);
            if (d.CanAdd(c)) d.Inc(c);
        }
        return d;
    }

    /// <summary>デッキのファイルを読む。1行に「枚数 No 名前」（名前は人が読むためのもので、読むときは無視する。# から後ろも無視）</summary>
    public static Deck Load(string path)
    {
        var d = new Deck();
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Split('#')[0].Trim();
            if (line == "") continue;
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            d.Inc(CardPool.Get(int.Parse(parts[1])), int.Parse(parts[0]));
        }
        return d;
    }
}

internal static class Measure
{
    /// <summary>測定に使う AI（既定は AiWeights.Default。--ai=npc でゲームの NPC と同じ AI にする）</summary>
    public static SearchAi Ai = new();

    /// <summary>deck を先手（seat=0）か後手（seat=1）にして n 試合。deck の勝ち数（引き分けは0.5）と、膠着（誰もユニットを出さなかった）の数</summary>
    public static (double Wins, int Stalls) Games(Deck deck, Deck opp, int seat, Rng rng, int n)
    {
        var a = deck.ToCards();
        var b = opp.ToCards();
        double win = 0;
        int stall = 0;
        for (int i = 0; i < n; i++)
        {
            var g = seat == 0
                ? new Game(Rules.Current, a, b, [Ai, Ai], rng)
                : new Game(Rules.Current, b, a, [Ai, Ai], rng);
            var w = g.Run();
            win += w is null ? 0.5 : (w == seat ? 1 : 0);
            if (g.Stats.Placed == 0) stall++;
        }
        return (win, stall);
    }

    /// <summary>
    /// decks それぞれの、対戦相手一式への平均勝率と膠着の割合。どのデッキも同じ乱数の試合で比べる（比べる相手どうしのぶれをそろえる）。
    /// nFixed があれば、前の nFixed 個（固定の相手）と残り（殿堂入り）を半分ずつの重みにする
    /// </summary>
    public static List<(double Fit, double Stall)> Evaluate(IReadOnlyList<Deck> decks, IReadOnlyList<Deck> gauntlet, long seed, int n, int? nFixed = null)
    {
        int per = 2 * gauntlet.Count;
        var res = new (double, int)[decks.Count * per];
        Parallel.For(0, res.Length, t =>
        {
            int i = t / per, j = t % per / 2, seat = t % 2;
            res[t] = Games(decks[i], gauntlet[j], seat, Rng.FromSeeds(seed, j, seat), n / 2);
        });
        var outp = new List<(double, double)>();
        for (int i = 0; i < decks.Count; i++)
        {
            var wins = new double[gauntlet.Count];
            int stalls = 0;
            for (int j = 0; j < gauntlet.Count; j++)
            {
                var (w0, s0) = res[i * per + 2 * j];
                var (w1, s1) = res[i * per + 2 * j + 1];
                wins[j] = w0 + w1;
                stalls += s0 + s1;
            }
            int games = n / 2 * 2;
            double fit = nFixed is int nf && gauntlet.Count > nf
                ? 0.5 * wins[..nf].Sum() / (games * nf) + 0.5 * wins[nf..].Sum() / (games * (gauntlet.Count - nf))
                : wins.Sum() / (games * gauntlet.Count);
            outp.Add((fit, (double)stalls / (games * gauntlet.Count)));
        }
        return outp;
    }

    /// <summary>重みつきで添字を1つ選ぶ</summary>
    public static int Weighted(Rng rng, IReadOnlyList<double> weights)
    {
        double total = weights.Sum();
        double x = rng.NextDouble() * total;
        for (int i = 0; i < weights.Count; i++)
        {
            x -= weights[i];
            if (x < 0) return i;
        }
        return weights.Count - 1;
    }

    /// <summary>測定結果のファイルのキー：「No 名前」（名前は人が読むためのもの。読むときは No だけを見る）</summary>
    public static string Key(Card c) => $"{c.No} {c.Name}";

    /// <summary>キーから No を取り出す</summary>
    public static int KeyNo(string key) => int.Parse(key.Split(' ', 2)[0]);

    /// <summary>card-value が書き出したカードの価値（No → 価値）。なければ空</summary>
    public static Dictionary<int, double> LoadValues(string path)
    {
        if (!File.Exists(path))
        {
            Console.WriteLine($"（{path} がないので、カードの価値をすべて0として扱う。先に card-value を回すとよい）");
            return new();
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("value").EnumerateObject().ToDictionary(p => KeyNo(p.Name), p => p.Value.GetDouble());
    }

    public static double Value(Dictionary<int, double> values, Card c) => values.TryGetValue(c.No, out var v) ? v : 0;

    /// <summary>通常ユニットだけの対戦相手（コストごとの枚数。1〜3コストは 1/2・2/3・3/4、4コスト以上は攻撃型と耐久型を交互）</summary>
    public static Deck VanillaDeck(IReadOnlyDictionary<int, int> shape)
    {
        var low = new Dictionary<int, (int, int)> { [1] = (1, 2), [2] = (2, 3), [3] = (3, 4) };
        var mix = new Dictionary<int, (int, int)[]> { [4] = [(4, 4), (3, 6)], [5] = [(5, 4), (3, 8)], [6] = [(6, 4), (3, 10)] };
        var cache = new Dictionary<(int, int, int), Card>();
        var d = new Deck();
        foreach (var (cost, n) in shape)
            for (int i = 0; i < n; i++)
            {
                var (a, h) = cost <= 3 ? low[cost] : mix[cost][i % mix[cost].Length];
                var key = (cost, a, h);
                if (!cache.TryGetValue(key, out var card))
                    cache[key] = card = CardPool.InPlay.FirstOrDefault(c => c.IsVanilla && c.Cost == cost && c.Atk == a && c.Hp == h) ?? Card.Vanilla(cost, a, h);
                d.Inc(card);
            }
        return d;
    }

    public static readonly (string Name, Dictionary<int, int> Shape)[] VanillaShapes =
    [
        ("均等", new() { [1] = 5, [2] = 5, [3] = 5, [4] = 5, [5] = 5, [6] = 5 }),
        ("重め", new() { [2] = 4, [3] = 5, [4] = 6, [5] = 7, [6] = 8 }),
        ("超重", new() { [4] = 10, [5] = 10, [6] = 10 }),
    ];
}
