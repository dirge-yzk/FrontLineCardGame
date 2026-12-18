using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Sim;

/// <summary>
/// Python版が書き出した状態遷移（状態 → 操作 → 次の状態）を、C#版で1つずつ再現して突き合わせる（移植の確認用）。
/// あわせて、読みのあるAIの評価値（手ごとの evaluate）と、手の候補の並びも比べる。
/// 書き出しは simulator/pydump.py。
/// </summary>
internal static class DiffCheck
{
    public static int Run(string path, int maxReport)
    {
        var lines = File.ReadAllLines(path);
        var mismatches = new ConcurrentBag<string>();
        var played = new ConcurrentDictionary<string, int>();
        long transitions = 0, decisions = 0, evals = 0;
        var byOp = new ConcurrentDictionary<string, int>();

        Parallel.For(0, lines.Length, gi =>
        {
            var game = JsonNode.Parse(lines[gi])!;
            var states = game["states"]!.AsArray();
            var ops = game["ops"]!.AsArray();
            for (int i = 0; i < ops.Count; i++)
            {
                var op = ops[i]!.AsArray();
                string kind = op[0]!.GetValue<string>();
                var g = Load(states[i]!);
                int p = g.Turn == 0 ? 0 : g.CurrentPlayer;
                string extra = "";
                try
                {
                    switch (kind)
                    {
                        case "start":
                            int mana = g.StartTurn();
                            int want = op[1]!.GetValue<int>();
                            if (mana != want) extra = $" マナ C#={mana} Python={want}";
                            break;
                        case "play":
                            var card = CardPool.Get(op[1]!.GetValue<string>());
                            played.AddOrUpdate(card.Name, 1, (_, n) => n + 1);
                            g.Play(p, card, ParseTarget(op, 2));
                            break;
                        case "battle":
                            g.Battle(p);
                            break;
                        case "end":
                            g.EndTurn(p);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    extra += $" 例外 {ex.GetType().Name}: {ex.Message}";
                }
                Interlocked.Increment(ref transitions);
                var got = Serialize(g);
                var expect = states[i + 1]!;
                if (extra != "" || !JsonNode.DeepEquals(got, expect))
                {
                    byOp.AddOrUpdate(kind, 1, (_, n) => n + 1);
                    mismatches.Add($"試合{gi} 手{i} 操作 {op.ToJsonString()}{extra}\n  前:     {states[i]!.ToJsonString()}\n  Python: {expect.ToJsonString()}\n  C#:     {got.ToJsonString()}\n  差: {Diff(expect, got)}");
                }
            }

            foreach (var d in game["decisions"]!.AsArray())
            {
                Interlocked.Increment(ref decisions);
                var g = Load(states[d!["i"]!.GetValue<int>()]!);
                int p = d["p"]!.GetValue<int>();
                int mana = d["mana"]!.GetValue<int>();
                var acts = SearchAi.Actions(g, p, mana).ToList();
                var want = d["actions"]!.AsArray();
                var gotActs = new JsonArray(acts.Select(a => (JsonNode)EncodeAction(a.Card, a.Target)).ToArray());
                if (!JsonNode.DeepEquals(gotActs, want))
                {
                    byOp.AddOrUpdate("actions", 1, (_, n) => n + 1);
                    mismatches.Add($"試合{gi} 判断@{d["i"]} 手の候補が違う\n  Python: {want.ToJsonString()}\n  C#:     {gotActs.ToJsonString()}");
                    continue;
                }
                var wantEvals = d["evals"]!.AsArray();
                for (int k = 0; k < acts.Count; k++)
                {
                    Interlocked.Increment(ref evals);
                    var c = g.Clone();
                    c.Play(p, acts[k].Card, acts[k].Target);
                    double v = SearchAi.Evaluate(c, p);
                    double w = wantEvals[k]!.GetValue<double>();
                    if (Math.Abs(v - w) > 1e-9 * Math.Max(1, Math.Abs(w)))
                    {
                        byOp.AddOrUpdate("eval", 1, (_, n) => n + 1);
                        mismatches.Add($"試合{gi} 判断@{d["i"]} 評価が違う {want[k]!.ToJsonString()} Python={w} C#={v}");
                    }
                }
                double b = SearchAi.Evaluate(g.Clone(), p);
                double wb = d["base"]!.GetValue<double>();
                if (Math.Abs(b - wb) > 1e-9 * Math.Max(1, Math.Abs(wb)))
                {
                    byOp.AddOrUpdate("base", 1, (_, n) => n + 1);
                    mismatches.Add($"試合{gi} 判断@{d["i"]} 何もしないときの評価が違う Python={wb} C#={b}");
                }
            }
        });

        Console.WriteLine($"試合 {lines.Length}、遷移 {transitions}、判断 {decisions}、評価 {evals}");
        Console.WriteLine($"不一致 {mismatches.Count}" + (byOp.IsEmpty ? "" : "（" + string.Join("、", byOp.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}")) + "）"));
        var notPlayed = CardPool.All.Where(c => !played.ContainsKey(c.Name)).Select(c => c.Name).ToList();
        Console.WriteLine($"プレイされたカード {played.Count}/{CardPool.All.Count} 種" + (notPlayed.Count > 0 ? $"、プレイされなかった: {string.Join(", ", notPlayed)}" : ""));
        Console.WriteLine($"プレイ回数の少ないカード: {string.Join(", ", played.OrderBy(x => x.Value).Take(8).Select(x => $"{x.Key} {x.Value}"))}");
        foreach (var m in mismatches.Take(maxReport))
            Console.WriteLine(m);
        return mismatches.IsEmpty ? 0 : 1;
    }

    private static Target ParseTarget(JsonArray a, int at)
    {
        string kind = a[at]!.GetValue<string>();
        int row = a[at + 1]!.GetValue<int>(), col = a[at + 2]!.GetValue<int>();
        return kind switch
        {
            "none" => Target.None,
            "col" => Target.Column(col),
            _ => Target.Slot((Row)row, col),
        };
    }

    private static JsonArray EncodeAction(Card card, Target t) => t.Kind switch
    {
        TargetKind.None => [card.Name, "none", 0, 0],
        TargetKind.Column => [card.Name, "col", 0, t.Col],
        _ => [card.Name, "slot", (int)t.Row, t.Col],
    };

    private static Game Load(JsonNode s)
    {
        var g = Game.Empty(Rules.Current, [new RandomAi(), new RandomAi()], new Rng(1));
        g.Turn = s["turn"]!.GetValue<int>();
        g.Winner = s["winner"]!.GetValue<int>();
        for (int p = 0; p < 2; p++)
        {
            g.Life[p] = s["life"]![p]!.GetValue<int>();
            g.Fatigue[p] = s["fatigue"]![p]!.GetValue<int>();
            g.Deck[p].AddRange(Names(s["deck"]![p]!));
            g.Hand[p].AddRange(Names(s["hand"]![p]!));
            g.Grave[p].AddRange(Names(s["grave"]![p]!));
        }
        foreach (var sp in s["spells"]!.AsArray())
            g.Spells.Add(new SpellOnField(sp![0]!.GetValue<int>(), sp[1]!.GetValue<int>(), CardPool.Get(sp[2]!.GetValue<string>())));
        foreach (var x in s["units"]!.AsArray())
        {
            var a = x!.AsArray();
            int I(int k) => a[k]!.GetValue<int>();
            var u = new Unit(CardPool.Get(a[3]!.GetValue<string>()), I(4), I(5), I(6))
            {
                Bonus = I(7), Grow = I(8), AuraAtk = I(9), AuraHp = I(10),
            };
            g.Put(I(0), (Row)I(1), I(2), u);
        }
        foreach (var x in s["buffs"]!.AsArray())
        {
            var a = x!.AsArray();
            int I(int k) => a[k]!.GetValue<int>();
            g.AddBuffRaw(g.At(I(0), (Row)I(1), I(2))!, I(3), I(4));
        }
        return g;
    }

    private static IEnumerable<Card> Names(JsonNode arr) => arr.AsArray().Select(n => CardPool.Get(n!.GetValue<string>()));

    private static JsonArray NameArr(IEnumerable<Card> cards) => new(cards.Select(c => (JsonNode)JsonValue.Create(c.Name)!).ToArray());

    private static JsonNode Serialize(Game g)
    {
        var units = new JsonArray();
        var loc = new Dictionary<Unit, (int, int, int)>(ReferenceEqualityComparer.Instance);
        foreach (var (pos, u) in g.AllUnits())
        {
            units.Add(new JsonArray(pos.Player, (int)pos.Row, pos.Col, u.Card.Name, u.Hp, u.Owner, u.Played, u.Bonus, u.Grow, u.AuraAtk, u.AuraHp));
            loc[u] = (pos.Player, (int)pos.Row, pos.Col);
        }
        var buffs = g.Buffs.Where(b => loc.ContainsKey(b.Unit))
            .Select(b => { var (p, r, c) = loc[b.Unit]; return new[] { p, r, c, b.Amount, b.Turn }; })
            .OrderBy(x => x, Comparer<int[]>.Create((x, y) => x.Zip(y).Select(t => t.First.CompareTo(t.Second)).FirstOrDefault(v => v != 0)))
            .Select(x => (JsonNode)new JsonArray(x.Select(v => (JsonNode)v).ToArray()));
        return new JsonObject
        {
            ["turn"] = g.Turn,
            ["winner"] = g.Winner,
            ["life"] = new JsonArray(g.Life[0], g.Life[1]),
            ["fatigue"] = new JsonArray(g.Fatigue[0], g.Fatigue[1]),
            ["deck"] = new JsonArray(NameArr(g.Deck[0]), NameArr(g.Deck[1])),
            ["hand"] = new JsonArray(NameArr(g.Hand[0]), NameArr(g.Hand[1])),
            ["grave"] = new JsonArray(NameArr(g.Grave[0]), NameArr(g.Grave[1])),
            ["spells"] = new JsonArray(g.Spells.Select(s => (JsonNode)new JsonArray(s.Owner, s.Turn, s.Card.Name)).ToArray()),
            ["units"] = units,
            ["buffs"] = new JsonArray(buffs.ToArray()),
        };
    }

    private static string Diff(JsonNode want, JsonNode got)
    {
        var parts = new List<string>();
        foreach (var (k, v) in want.AsObject())
            if (!JsonNode.DeepEquals(v, got[k]))
                parts.Add($"{k}: Python={v?.ToJsonString()} C#={got[k]?.ToJsonString()}");
        return string.Join(" / ", parts);
    }
}
