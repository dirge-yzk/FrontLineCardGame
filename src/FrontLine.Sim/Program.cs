using System.Diagnostics;
using FrontLine.Core.Engine;
using FrontLine.Sim;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// --sets=1 や --sets=1,2：測定に使うセットを絞る（既定はすべて。1 = 基本1 栄光と暗黒、2 = 拡張1 陰謀と錬金、3 = 拡張2 信仰と略奪、4 = 拡張3 城塞と遊牧、5 = 拡張4 繁栄と没落、6 = 拡張5 狂気と道化）
if (args.FirstOrDefault(x => x.StartsWith("--sets=")) is { } setArg)
{
    FrontLine.Core.Cards.CardPool.UseSets(setArg["--sets=".Length..].Split(',').Select(int.Parse).ToList());
    args = args.Where(x => x != setArg).ToArray();
}
// --exclude=78,79：測定に使うカードから、指定した No を外す（--sets のあとに効く。テーマだけのプールを作る）
if (args.FirstOrDefault(x => x.StartsWith("--exclude=")) is { } exArg)
{
    FrontLine.Core.Cards.CardPool.Exclude(exArg["--exclude=".Length..].Split(',').Select(int.Parse).ToList());
    args = args.Where(x => x != exArg).ToArray();
}

// --theme=2:15：山登りで探すデッキに、セット2のカードを15枚以上入れる（deck-search と meta に効く）
if (args.FirstOrDefault(x => x.StartsWith("--theme=")) is { } themeArg)
{
    var t = themeArg["--theme=".Length..].Split(':');
    Deck.ThemeSet = int.Parse(t[0]);
    Deck.ThemeMin = int.Parse(t[1]);
    args = args.Where(x => x != themeArg).ToArray();
}

// --require=195:3,197:2：山登りで探すデッキに、そのカードを必ずその枚数入れる（専用のデッキを探す。deck-search と meta に効く）
if (args.FirstOrDefault(x => x.StartsWith("--require=")) is { } reqArg)
{
    foreach (var part in reqArg["--require=".Length..].Split(','))
    {
        var kv = part.Split(':');
        Deck.Require[int.Parse(kv[0])] = int.Parse(kv[1]);
    }
    args = args.Where(x => x != reqArg).ToArray();
}

// --curve=3.8:6:4：山登りで探すデッキの平均コストを3.8以下、コスト6以上を4枚以下にする（deck-search と meta に効く）
if (args.FirstOrDefault(x => x.StartsWith("--curve=")) is { } curveArg)
{
    var t = curveArg["--curve=".Length..].Split(':');
    Deck.MaxAvgCost = double.Parse(t[0], System.Globalization.CultureInfo.InvariantCulture);
    Deck.HeavyCost = int.Parse(t[1]);
    Deck.MaxHeavy = int.Parse(t[2]);
    args = args.Where(x => x != curveArg).ToArray();
}

// --ai=light：軽い先読み（全カードの測定を数時間で回す用）
// --ai=npc / --ai=strong：測定の AI を、ゲームの「標準」（人間対戦用）か「強い」（調整用）にする。どちらも既定の AI の千倍ほど遅いので、試合数を減らして使う。既定は測定用の AI
if (args.FirstOrDefault(x => x.StartsWith("--ai=")) is { } aiArg)
{
    Measure.Ai = aiArg["--ai=".Length..] switch
    {
        "npc" => new FrontLine.Core.Ai.SearchAi { W = FrontLine.Core.Ai.AiWeights.Npc with { RolloutParallel = false } }, // 試合のほうを並列にする
        "strong" => new FrontLine.Core.Ai.SearchAi { W = FrontLine.Core.Ai.AiWeights.Strong with { RolloutParallel = false } },
        "light" => new FrontLine.Core.Ai.SearchAi { W = FrontLine.Core.Ai.AiWeights.Light },
        "default" => new FrontLine.Core.Ai.SearchAi(),
        var x => throw new ArgumentException($"--ai={x} は分からない（light か npc か strong か default）"),
    };
    args = args.Where(x => x != aiArg).ToArray();
}

return args.Length == 0 ? Usage() : args[0] switch
{
    "balance" => Balance.Run(args[1..]),
    "theme-check" => ThemeCheck.Run(args[1..]),
    "card-value" => CardValue.Run(args[1..]),
    "card-lens" => CardLens.Run(args[1..]),
    "deck-search" => DeckSearch.Run(args[1..]),
    "deck-rank" => DeckRank.Run(args[1..]),
    "curve-search" => CurveSearch.Run(args[1..]),
    "meta" => Meta.Run(args[1..]),
    "match" => Match(args[1..]),
    "pass-rate" => PassRate.Run(args[1..]),
    "bench" => Bench(args[1..]),
    "cards" => Cards(),
    "play-rate" => PlayRate.Run(args[1..]),
    "ai-duel" => AiDuel.Run(args[1..]),
    "fingerprint" => Fingerprint.Run(args[1..]),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("""
        使い方: dotnet run -c Release --project src/FrontLine.Sim -- <コマンド> [引数]

          balance [出力.md] [試合数=200000] [前回.json]
              カードの強さの測定を1回で済ませる（約5分）：card-value を2回 → 判定 → テキストと評価の表 → 前回との比べ → AI が使っていないカード。
              出力を省くと、一番新しい results/balance-* の card_lens_N.md の続きの番号に書く
          card-value [試合数=40000] [種=1] [出力=results/card_value.json]
              ランダムなデッキ同士の試合から、カード1枚あたりの価値を回帰で推定する
          card-lens <種1.json> <種2.json> [出力.md]
              card-value の2回分から「価値 − 目標」を出し、強すぎ・弱すぎを判定する
          deck-search [手数=150] [山登りの回数=3] [種=1] [価値=results/card_value.json]
              強いデッキを山登りで探す
          curve-search [手数=120] [種=1] [価値=results/card_value.json]
              強いマナカーブ（コストごとの枚数）を山登りで探す
          meta [山登りの数=24] [手数=150] [種=1] [価値=results/card_value.json] [出力フォルダ=results/meta]
              強いデッキをたくさん探し、測り直し・総当たり・カードの採用と抜いたときの影響をまとめる
          theme-check [試合数=9000] [種=1] [filter=名前の一部]
              手で組んだ極端なデッキ（results/theme-decks）を、サンプルデッキと戦わせる（約3分）。カードを直した後の定期の確認に使う
          match <デッキA> <デッキB> [試合数=2000] [種=1]
              2つのデッキを先手・後手半分ずつで戦わせる（デッキのファイルは1行に「枚数 No 名前」。名前は読まない）
          bench [試合数=2000]
              速さを測る（読みのあるAI同士、ランダムなデッキ）
          ai-duel <案,案…|all> [組の数=10000] [種=1]
              AI の改善案を今の AI と対戦させる（席とデッキを入れ替えた2試合で1組）。案は AiDuel.cs の Variants
          fingerprint [試合数=2000] [種=1]
              ゲームの動きの指紋。リファクタリングの前と後で同じ値なら、動きは変わっていない
          play-rate <No> [試合数=100000] [種=1]
              そのカードをプレイした側・しなかった側の勝率と、プレイしたターン（重いカードが手札で腐っていないか）
          pass-rate <試合数> <デッキ1> <デッキ2> …
              デッキの総当たり（先手・後手半分ずつ）で、勝率と、1枚も出さなかった自分のターンの割合（全体・ターン10まで）、平均コスト、マナチャージの回数、山札切れで負けた割合
          --curve=3.8:6:4（deck-search と meta に付けられる）
              探すデッキの平均コストを3.8以下、コスト6以上を4枚以下にする
          --sets=1,2（どのコマンドにも付けられる）
              測定に使うセットを絞る（1 = 基本1 栄光と暗黒、2 = 拡張1 陰謀と錬金、3 = 拡張2 信仰と略奪、4 = 拡張3 城塞と遊牧、5 = 拡張4 繁栄と没落、6 = 拡張5 狂気と道化。既定はすべて）
          --exclude=78,79（どのコマンドにも付けられる）
              測定に使うカードから、指定した No を外す（例：陰謀だけを足すなら錬金術の No を外す）
          --theme=2:15（deck-search と meta に付けられる）
              探すデッキに、そのセットのカードを指定の枚数以上入れる（テーマのサンプルデッキを作るとき）
          cards
              今のカードプールの一覧（No・名前・種類・コスト・攻撃/耐久・テキスト）を表で出す
        """);
    return 1;
}

static int Match(string[] a)
{
    var da = Deck.Load(a[0]);
    var db = Deck.Load(a[1]);
    int n = a.Length > 2 ? int.Parse(a[2]) : 2000;
    long seed = a.Length > 3 ? long.Parse(a[3]) : 1;
    var sw = Stopwatch.StartNew();
    var r = Measure.Evaluate([da], [db], seed, n)[0];
    Console.WriteLine($"A（{da.Size}枚）の勝率 {r.Fit:P1}（{n}試合、先手・後手半分ずつ、±{1.96 * Math.Sqrt(r.Fit * (1 - r.Fit) / n):P1}）、膠着 {r.Stall:P1}、{sw.Elapsed.TotalSeconds:F1}秒");
    return 0;
}

static int Bench(string[] a)
{
    int n = a.Length > 0 ? int.Parse(a[0]) : 2000;
    long turns = 0;
    var sw = Stopwatch.StartNew();
    for (int i = 0; i < n / 10; i++)
    {
        var rng = Rng.FromSeeds(7, i);
        var g = new Game(Rules.Current, Deck.Random(rng).ToCards(), Deck.Random(rng).ToCards(), [Measure.Ai, Measure.Ai], rng);
        g.Run();
        turns += g.Turn;
    }
    double single = sw.Elapsed.TotalMilliseconds / (n / 10);
    sw.Restart();
    Parallel.For(0, n, i =>
    {
        var rng = Rng.FromSeeds(7, i);
        new Game(Rules.Current, Deck.Random(rng).ToCards(), Deck.Random(rng).ToCards(), [Measure.Ai, Measure.Ai], rng).Run();
    });
    double secs = sw.Elapsed.TotalSeconds;
    Console.WriteLine($"1スレッド: 1試合 {single:F2}ms（平均 {(double)turns / (n / 10):F1} ターン）");
    Console.WriteLine($"並列（{Environment.ProcessorCount}スレッド）: {n}試合 {secs:F1}秒、{n / secs:F0}試合/秒");
    return 0;
}

static int Cards()
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    Console.WriteLine("| No | 名前 | 種類 | コスト | 攻撃/耐久 | テキスト |");
    Console.WriteLine("| --- | --- | --- | --- | --- | --- |");
    foreach (var c in FrontLine.Core.Cards.CardPool.All.OrderBy(c => c.No))
        Console.WriteLine($"| {c.No} | {c.Name} | {(c.IsSpell ? "スペル" : c.IsVanilla ? "通常" : "ユニット")} | {c.Cost} | {(c.IsSpell ? "" : $"{c.Atk}/{c.Hp}")} | {c.Text} |");
    foreach (var c in FrontLine.Core.Cards.CardPool.Tokens)
        Console.WriteLine($"| {c.No} | {c.Name} | トークン | — | {c.Atk}/{c.Hp} | {c.Text} |");
    return 0;
}
