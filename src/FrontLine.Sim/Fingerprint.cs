using System.Security.Cryptography;
using System.Text;
using FrontLine.Core.Ai;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// ゲームの動きの指紋。リファクタリングの前と後で同じ値なら、動きは変わっていない。
/// fingerprint [試合数=2000] [種=1]
/// ランダムなデッキ同士の試合で起きたことをすべて（イベントの列と、終わりの状態）1つのハッシュにする。測定用の AI と、NPC の AI（仮想の続きを打たせる読みつき。試合数は100分の1）の両方で出す。
/// カード・ルール・AI を変えれば値は変わる（変わるのが正しい）ので、試験には入れず、整理の前後で見比べて使う
/// </summary>
internal static class Fingerprint
{
    /// <summary>NPC の指紋を取る試合数は、測定用の AI の何分の一か</summary>
    private const int NpcShare = 100;

    public static int Run(string[] args)
    {
        int games = args.Length > 0 ? int.Parse(args[0]) : 2000;
        long seed = args.Length > 1 ? long.Parse(args[1]) : 1;
        Console.WriteLine($"測定用の AI: {Of(games, seed, new SearchAi())}");
        // NPC は1試合が千倍ほど重いので、試合数を減らして取る（1手ごとに両者の仮想の続きを何通りも打つので、少ない試合でも通る処理は多い）
        int few = Math.Max(1, games / NpcShare);
        Console.WriteLine($"先読みの AI: {Of(few, seed, new SearchAi { W = AiWeights.Strong with { RolloutTurns = 3, RolloutWork = 1_000_000, RolloutParallel = false } })}（{few} 試合）");
        return 0;
    }

    private static string Of(int games, long seed, SearchAi ai)
    {
        var hashes = new byte[games][];
        Parallel.For(0, games, i =>
        {
            var rng = Rng.FromSeeds(seed, i);
            var g = new Game(Rules.Current, Deck.Random(rng).ToCards(), Deck.Random(rng).ToCards(), [ai, ai], rng) { Events = new() };
            var winner = g.Run();
            var sb = new StringBuilder();
            foreach (var e in g.Events) sb.Append(e).Append('\n');
            sb.Append($"勝者 {winner} ターン {g.Turn} ライフ {g.Life[0]} {g.Life[1]} プレイ {g.Stats.Placed} {g.Stats.Spells} 本体 {g.Stats.FaceDamage[0]} {g.Stats.FaceDamage[1]}\n");
            for (int p = 0; p < 2; p++)
                sb.Append(string.Join(',', g.Hand[p])).Append('|').Append(string.Join(',', g.Deck[p])).Append('|').Append(string.Join(',', g.Grave[p])).Append('\n');
            hashes[i] = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        });
        return Convert.ToHexString(SHA256.HashData(hashes.SelectMany(h => h).ToArray()))[..16];
    }
}
