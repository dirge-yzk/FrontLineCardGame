using FrontLine.Core.Cards;
using FrontLine.Core.Engine;

namespace FrontLine.Core.Ai;

/// <summary>
/// 読みのあるAI。手を1つずつ盤面の複製で試し、
/// 「自分の戦闘 → ターン終了 → 相手が今の盤面のまま殴ってくる戦闘 → 相手のターン終了」まで進めて評価する。
/// 評価が一番上がる手を選び、上がらなくなったら止める。能力の効果はゲームの処理そのもので評価に入る。
/// 相手が次のターンに出すカードは読まない（1手半の読み）。
///
/// 既知の問題（旧Python版から引き継いだもの）：複製は本物のデッキをそのまま写すので、
/// 引く効果を試すと、実際に引くカードが見えてしまう。ただし評価は手札の枚数しか見ないので、今は判断に影響しない
/// （相手の手札を読む・次のターンを読むようにするときは、見えない情報を混ぜ直す必要がある）。
/// </summary>
public sealed class SearchAi : IPlayerAi
{
    /// <summary>手札1枚の価値</summary>
    public const double CardValue = 1.2;

    /// <summary>同じ評価の手から選ぶための、ごく小さいゆらぎ（0 にすると試験で評価を比べられる）</summary>
    public double Noise { get; init; } = 0.01;

    public void Play(Game g, int p, int mana)
    {
        while (!g.IsOver)
        {
            double baseScore = Evaluate(g.Clone(), p);
            Card? bestCard = null;
            Target bestTarget = default;
            double best = 0;
            foreach (var (card, target) in Actions(g, p, mana))
            {
                var c = g.Clone();
                c.Play(p, card, target);
                double sc = Evaluate(c, p) + g.Rng.NextDouble() * Noise;
                if (bestCard is null || sc > best)
                {
                    best = sc;
                    bestCard = card;
                    bestTarget = target;
                }
            }
            if (bestCard is null || best <= baseScore + 0.05) return;
            int cost = g.CostOf(p, bestCard);
            g.Play(p, bestCard, bestTarget);
            mana -= cost;
        }
    }

    /// <summary>今のマナで出せる手（手札の同じカードは1回だけ、手札の並び順）</summary>
    public static IEnumerable<(Card Card, Target Target)> Actions(Game g, int p, int mana)
    {
        var seen = new HashSet<Card>(ReferenceEqualityComparer.Instance);
        foreach (var card in g.Hand[p].ToArray())
        {
            if (!seen.Add(card)) continue;
            if (g.CostOf(p, card) > mana) continue;
            foreach (var t in g.Targets(p, card))
                yield return (card, t);
        }
    }

    /// <summary>g は使い捨ての複製。手番 p の残りのターンと、相手の次の戦闘まで進めて評価する</summary>
    public static double Evaluate(Game g, int p)
    {
        int q = 1 - p;
        if (g.IsOver) return Terminal(g, p, -1e6);
        g.Battle(p);
        if (g.IsOver) return Terminal(g, p, -1e6);
        g.EndTurn(p);
        g.Turn++;
        g.Battle(q);
        if (g.IsOver) return Terminal(g, p, -1e5 + g.Life[q]);
        g.EndTurn(q);
        return StaticEval(g, p);
    }

    /// <summary>引き分けの評価（勝ちと負けの間。盤面の評価の 0 付近は五分の局面）</summary>
    public const double DrawScore = 0;

    private static double Terminal(Game g, int p, double loss)
        => g.IsDraw ? DrawScore : g.Winner == p ? 1e6 : loss;

    private static double LifeValue(int x) => x + Math.Min(0, x - 8) * 0.5; // ライフが少ないほど1点が重い

    public static double StaticEval(Game g, int p)
    {
        int q = 1 - p;
        double v = LifeValue(g.Life[p]) - LifeValue(g.Life[q]);
        for (int k = 0; k < 2; k++)
        {
            int pl = k == 0 ? p : q;
            double sign = k == 0 ? 1 : -1;
            for (int r = 0; r < 2; r++)
                for (int c = g.MinCol; c <= g.MaxCol; c++)
                    if (g.At(pl, (Row)r, c) is { } u)
                        v += sign * UnitValue(g, new Pos(pl, (Row)r, c), u);
            v += sign * CardValue * g.Hand[pl].Count;
            v += sign * g.NextTurnMana[pl]; // 次のターンに足すマナ（魔力の泉）。補給兵のマナと同じ重み
            if (g.Deck[pl].Count == 0)
                v -= sign * (g.Fatigue[pl] + 1) * 1.0; // デッキ切れが近い
        }
        return v;
    }

    public static double UnitValue(Game g, Pos pos, Unit u)
    {
        double v = (u.Card.Atk + u.Grow) * 1.0 + u.Hp * 0.6;
        if (pos.Row == Row.Rear && u.Card.Has(Keyword.Shooter) && g.At(pos.Player, Row.Front, pos.Col) is not null)
            v += u.Card.Atk * 0.5; // 守られた射撃は次も撃てる
        foreach (var ab in u.Card._abilities)
            v += ab.AiValue(g, u, pos);
        return v;
    }
}

/// <summary>ランダムに出すAI（出せる手からランダムに選び、15%の確率でやめる）</summary>
public sealed class RandomAi : IPlayerAi
{
    public void Play(Game g, int p, int mana)
    {
        while (!g.IsOver)
        {
            var opts = SearchAi.Actions(g, p, mana).ToList();
            if (opts.Count == 0 || g.Rng.NextDouble() < 0.15) return;
            var (card, target) = opts[g.Rng.Next(opts.Count)];
            int cost = g.CostOf(p, card);
            g.Play(p, card, target);
            mana -= cost;
        }
    }
}
