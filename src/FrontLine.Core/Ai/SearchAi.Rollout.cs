using FrontLine.Core.Cards;
using FrontLine.Core.Cards.Abilities;
using FrontLine.Core.Engine;

namespace FrontLine.Core.Ai;

/// <summary>
/// 仮想の続きを打たせる読み（AiWeights.Rollouts。NPC 用。測定用の AI では使わない）。
///
/// 手の候補を今までの評価で絞り、残った候補ごとに「その手を出す → 残りの手番も、その後の両者の手番も、貪欲な AI が打つ」を
/// 数ターン先まで何通りも試して、勝つ見込みの平均が一番高い手を出す。出した後はもう一度読み直す。
/// 今までの読みとの違い：相手が次のターンに何かを出してくること、2枚を合わせて得になること、手札の中身と次の自分のターンの展開が、試した続きの中で評価に入る。
///
/// 見えない情報は使わない：試す前に <see cref="Determinize"/> で、自分の山札を混ぜ直し、相手の手札と山札を、カードプールから引いた別のカードに差し替える。
/// </summary>
public sealed partial class SearchAi
{
    /// <summary>試す手の1つ。Card が null なら「ここでやめて戦闘へ」。Charge があれば、先にそのカードを墓地へ送ってマナを増やす</summary>
    private readonly record struct Move(Card? Card, Target Target, Card? Charge, double Score);

    /// <summary>続きを打つ AI（両者とも。速さのため、測定用と同じ貪欲な選び方）</summary>
    private static readonly SearchAi RolloutPolicy = new();
    private static readonly IPlayerAi[] RolloutPolicies = [RolloutPolicy, RolloutPolicy];

    private void PlayRollout(Game g, int p, int mana)
    {
        while (!g.IsOver)
        {
            double baseScore = Evaluate(g.Clone(), p, W);
            if (W.Lethal && SearchSequence(g, p, mana, baseScore) is { } seq)
            {
                g.Play(p, seq.Card, seq.Target);
                mana += g.TakeManaGain(p) - seq.Cost;
                continue;
            }
            var moves = Candidates(g, p, mana, baseScore);
            if (moves.Count <= 1) return; // やめる以外の手がない
            var best = moves[BestByRollout(g, p, mana, moves)];
            if (best.Card is null) return;
            mana = Apply(g, p, mana, best);
        }
    }

    /// <summary>手を出して、残りのマナを返す</summary>
    private static int Apply(Game g, int p, int mana, Move m)
    {
        if (m.Charge is not null)
        {
            g.Charge(p, m.Charge);
            mana += g.TakeManaGain(p);
        }
        int cost = g.CostOf(p, m.Card!);
        g.Play(p, m.Card!, m.Target);
        return mana - cost + g.TakeManaGain(p);
    }

    /// <summary>
    /// 試す手の候補：「やめる」と、今までの評価（1枚出した後の盤面）が高い順に RolloutWidth 個。
    /// 評価の順で漏れたカードも、カードごとに一番よい出し方は残す（1枚では得に見えない強化・除去を、続きの中で試すため）
    /// </summary>
    private List<Move> Candidates(Game g, int p, int mana, double baseScore)
    {
        var all = new List<Move>();
        void Add(Card card, Target target, Card? charge)
        {
            var c = g.Clone();
            Apply(c, p, mana, new Move(card, target, charge, 0));
            double sc = Evaluate(c, p, W);
            if (card.IsSpell)
                foreach (var e in card.Spell!._effects) sc += e.AiValue(g, p, target);
            all.Add(new Move(card, target, charge, sc));
        }
        foreach (var (card, target) in Actions(g, p, mana)) Add(card, target, null);
        if (g.CanCharge(p))
            foreach (var (card, target) in Actions(g, p, mana + 1))
                if (g.CostOf(p, card) == mana + 1 && ChargePick(g, p, card) is { } x) Add(card, target, x);

        var res = new List<Move> { new(null, default, null, baseScore) };
        var seen = new HashSet<Card>(ReferenceEqualityComparer.Instance);
        int taken = 0;
        foreach (var m in all.OrderByDescending(m => m.Score))
        {
            bool first = seen.Add(m.Card!);
            if (taken++ < W.RolloutWidth || first) res.Add(m);
        }
        return res;
    }

    /// <summary>候補を同じ仮想の続き（同じ引き・同じ相手の手札）で比べ、悪い半分を落としながら残りを多く試す。一番よい候補の番号を返す</summary>
    private int BestByRollout(Game g, int p, int mana, List<Move> moves)
    {
        ulong seed = g.Rng.NextULong();
        var sum = new double[moves.Count];
        var alive = Enumerable.Range(0, moves.Count).ToList();
        int rounds = Math.Max(1, (int)Math.Ceiling(Math.Log2(moves.Count)));
        int world = 0;
        for (int r = 0; r < rounds && alive.Count > 1; r++)
        {
            int n = Math.Max(1, W.Rollouts / rounds / alive.Count);
            for (int i = 0; i < n; i++, world++)
            {
                ulong s = seed + (ulong)world * 0x9E3779B97F4A7C15UL;
                var root = Determinize(g, p, new Rng(s));
                foreach (int m in alive)
                {
                    var c = root.Clone();
                    c.Rng = new Rng(s ^ 0x5DEECE66DUL); // 候補どうしで乱数もそろえる
                    sum[m] += Rollout(c, p, mana, moves[m]);
                }
            }
            alive = alive.OrderByDescending(m => sum[m]).Take(r == rounds - 1 ? 1 : (alive.Count + 1) / 2).ToList();
        }
        return alive[0];
    }

    /// <summary>手を出した後、手番の残りと RolloutTurns ターン先までを貪欲な AI に打たせて、p の勝つ見込み（0〜1）を返す。c は使い捨て</summary>
    private double Rollout(Game c, int p, int mana, Move move)
    {
        c.Ais = RolloutPolicies;
        if (move.Card is not null)
        {
            mana = Apply(c, p, mana, move);
            if (!c.IsOver) RolloutPolicy.Play(c, p, mana);
        }
        if (!c.IsOver) c.Battle(p);
        if (!c.IsOver) c.EndTurn(p);
        for (int t = 0; t < W.RolloutTurns && !c.IsOver && c.Turn < c.Rules.TurnCap; t++) c.PlayTurn();
        if (c.IsOver) return c.IsDraw ? 0.5 : c.Winner == p ? 1 : 0;
        return 1 / (1 + Math.Exp(-StaticEval(c, p, W) / W.RolloutScale));
    }

    /// <summary>
    /// p から見えない情報を引き直した複製を作る。自分の山札は混ぜ直し（中身は知っている）、相手の手札と山札は、
    /// カードプールから引いたカードに差し替える（枚数だけを使う）。相手の手札のトークンと熾天使は、手札に加わるところが見えているので残す
    /// </summary>
    internal static Game Determinize(Game g, int p, Rng rng)
    {
        int q = 1 - p;
        var c = g.Clone();
        c.Rng = rng;
        rng.Shuffle(c.Deck[p]);
        // 相手がもう使ったカードは、その分だけ残りが少ない
        var used = new Dictionary<Card, int>(ReferenceEqualityComparer.Instance);
        void Use(Card card) => used[card] = used.GetValueOrDefault(card) + 1;
        foreach (var card in g.Grave[q]) Use(card);
        foreach (var s in g.Spells) if (s.Owner == q) Use(s.Card);
        foreach (var (_, u) in g.AllUnits()) if (u.Owner == q) Use(u.Card);
        Card Draw()
        {
            while (true)
            {
                var card = rng.Choice(CardPool.InPlay);
                if (used.GetValueOrDefault(card) >= card.MaxCopies) continue;
                Use(card);
                return card;
            }
        }
        for (int i = 0; i < c.Hand[q].Count; i++)
            if (!KnownInHand(c.Hand[q][i])) c.Hand[q][i] = Draw();
        for (int i = 0; i < c.Deck[q].Count; i++) c.Deck[q][i] = Draw();
        return c;
    }

    /// <summary>手札にあることが相手にも見えているカード（場の効果で手札に加わる、デッキに入れられないカード）</summary>
    private static bool KnownInHand(Card card) => card.IsToken || ReferenceEquals(card, CardPool.Archangel);
}
