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

    private void PlayRollout(Game g, int p, int mana)
    {
        long work = 0;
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
            var best = moves[BestByRollout(g, p, mana, moves, ref work)];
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
            foreach (var (card, target) in Actions(g, p, mana + ChargeReach(g, p)))
                if (g.CostOf(p, card) > mana && ChargePick(g, p, card, g.CostOf(p, card) - mana) is { } x) Add(card, target, x);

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

    /// <summary>落とすかを決めるまでに、少なくとも試す回数</summary>
    private const int MinWorlds = 16;
    /// <summary>一度に試す回数（この区切りごとに、候補を落とすかと、打ち切るかを見る）</summary>
    private const int WorldBatch = 8;

    /// <summary>
    /// 候補を同じ仮想の続き（同じ引き・同じ相手の手札）で比べ、一番よい候補の番号を返す。悪い候補は途中で落とし、残りを多く試す：
    /// ・予算（Rollouts）の使った割合に合わせて、残す候補を半分ずつに減らす
    /// ・一番よい候補との差が誤差をはっきり超えた候補は、その前でも落とす（1つに決まれば、予算を残して終わる）
    /// work は、この手番で使った計算の量（<see cref="GreedyTurn"/>）。RolloutWork を超えないように、
    /// 1回の判断では残りの半分までを使い、そこまでの結果で決める。何も試せないほど残りが少なければ、今までの評価で一番よい手にする
    /// </summary>
    private int BestByRollout(Game g, int p, int mana, List<Move> moves, ref long work)
    {
        ulong seed = g.Rng.NextULong();
        long limit = work + (W.RolloutWork - work) / 2;
        int k = moves.Count;
        int maxWorlds = W.Rollouts / 2 + WorldBatch;
        var val = new double[maxWorlds][];
        var sum = new double[k];
        var alive = Enumerable.Range(0, k).ToList();
        int rounds = Math.Max(1, (int)Math.Ceiling(Math.Log2(k)));
        int worlds = 0, used = 0;
        while (alive.Count > 1 && used < W.Rollouts && worlds + WorldBatch <= maxWorlds && work < limit)
        {
            // 複製の作業は元の盤面に印を付けるので、仮想の盤面づくりは順番に行う
            var roots = new Game[WorldBatch];
            for (int i = 0; i < WorldBatch; i++) roots[i] = Determinize(g, p, new Rng(seed + (ulong)(worlds + i) * 0x9E3779B97F4A7C15UL));
            int from = worlds;
            var live = alive;
            var spent = new long[WorldBatch];
            void One(int i)
            {
                var v = new double[k];
                foreach (int m in live)
                {
                    var c = roots[i].Clone();
                    c.Rng = new Rng(seed ^ (ulong)(from + i) * 0xD1342543DE82EF95UL); // 候補どうしで乱数もそろえる
                    v[m] = Rollout(c, p, mana, moves[m], ref spent[i]);
                }
                val[from + i] = v;
            }
            if (W.RolloutParallel) Parallel.For(0, WorldBatch, One);
            else for (int i = 0; i < WorldBatch; i++) One(i);
            for (int i = 0; i < WorldBatch; i++)
            {
                work += spent[i];
                foreach (int m in alive) sum[m] += val[from + i][m];
            }
            worlds += WorldBatch;
            used += WorldBatch * alive.Count;

            if (worlds < MinWorlds) continue;
            alive = alive.OrderByDescending(m => sum[m]).ThenBy(m => m).ToList();
            int keep = Math.Max(2, (int)Math.Ceiling(k / Math.Pow(2, Math.Floor((double)used / W.Rollouts * rounds))));
            if (alive.Count > keep) alive.RemoveRange(keep, alive.Count - keep);
            int top = alive[0];
            alive.RemoveAll(m => m != top && ClearlyWorse(m, top));
        }
        if (worlds == 0) return moves[1].Score > moves[0].Score + W.Margin ? 1 : 0; // moves は 0 がやめる、1 が評価の一番高い手
        return alive.OrderByDescending(m => sum[m]).ThenBy(m => m).First();

        // 同じ仮想の続きどうしの差の平均が、差の誤差の RolloutCut 倍を超えているか（ずっと同じ結果の候補も、比べる意味がないので落とす）
        bool ClearlyWorse(int m, int top)
        {
            double d = (sum[top] - sum[m]) / worlds, sq = 0;
            for (int i = 0; i < worlds; i++)
            {
                double x = val[i][top] - val[i][m] - d;
                sq += x * x;
            }
            return d >= W.RolloutCut * Math.Sqrt(sq / (worlds - 1) / worlds);
        }
    }

    /// <summary>手を出した後、手番の残りと RolloutTurns ターン先までを貪欲な AI に打たせて、p の勝つ見込み（0〜1）を返す。c は使い捨て</summary>
    private double Rollout(Game c, int p, int mana, Move move, ref long work)
    {
        if (move.Card is not null)
        {
            mana = Apply(c, p, mana, move);
            GreedyTurn(c, p, mana, ref work);
        }
        if (!c.IsOver) c.Battle(p);
        if (!c.IsOver) c.EndTurn(p);
        for (int t = 0; t < W.RolloutTurns && !c.IsOver && c.Turn < c.Rules.TurnCap; t++)
        {
            int m = c.StartTurn();
            if (m < 0) break;
            int cur = c.CurrentPlayer;
            GreedyTurn(c, cur, m, ref work);
            if (!c.IsOver) c.Battle(cur);
            if (!c.IsOver) c.EndTurn(cur);
        }
        if (c.IsOver) return c.IsDraw ? 0.5 : c.Winner == p ? 1 : 0;
        return 1 / (1 + Math.Exp(-StaticEval(c, p, W) / W.RolloutScale));
    }

    /// <summary>
    /// 続きを打つ AI のプレイフェイズ。測定用の AI（<see cref="Play"/>）と同じ選び方の、速い版（同じ評価のゆらぎと、前の手の評価の計算し直しを省く）。
    /// work に計算の量（試した手ごとに、盤面のユニットの数に応じた分）を足す
    /// </summary>
    private static void GreedyTurn(Game g, int p, int mana, ref long work)
    {
        var w = AiWeights.Default;
        double baseScore = double.NaN;
        while (!g.IsOver)
        {
            Move best = default;
            double bestScore = double.NegativeInfinity, bestBoard = 0;
            int unit = 4 + g.UnitCount();
            foreach (var (card, target) in Actions(g, p, mana)) Try(card, target, null, ref work);
            if (g.CanCharge(p))
                foreach (var (card, target) in Actions(g, p, mana + ChargeReach(g, p)))
                    if (g.CostOf(p, card) > mana && ChargePick(g, p, card, g.CostOf(p, card) - mana) is { } x) Try(card, target, x, ref work);
            if (best.Card is null) return;
            if (double.IsNaN(baseScore)) baseScore = Evaluate(g.Clone(), p, w);
            if (bestScore <= baseScore + w.Margin) return;
            mana = Apply(g, p, mana, best);
            baseScore = bestBoard;

            void Try(Card card, Target target, Card? charge, ref long work)
            {
                work += unit;
                var c = g.Clone();
                int left = Apply(c, p, mana, new Move(card, target, charge, 0));
                double follow = double.NegativeInfinity;
                // このターンのマナが増える手と、コストを下げる手（大市場）は、続けて出す1枚まで読む
                if (charge is null && !c.IsOver && (left > mana - g.CostOf(p, card) || HasDiscount(card)))
                    foreach (var (c2, t2) in Actions(c, p, left))
                    {
                        work += unit;
                        var d = c.Clone();
                        d.Play(p, c2, t2);
                        double f = Evaluate(d, p, w);
                        if (c2.IsSpell) foreach (var e in c2.Spell!._effects) f += e.AiValue(c, p, t2);
                        if (f > follow) follow = f;
                    }
                double board = Evaluate(c, p, w);
                double sc = Math.Max(board, follow);
                if (card.IsSpell)
                    foreach (var e in card.Spell!._effects) sc += e.AiValue(g, p, target);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestBoard = board;
                    best = new Move(card, target, charge, sc);
                }
            }
        }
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
        c.Deck[p].Sort((a, b) => a.No.CompareTo(b.No)); // 本当の並びが結果に残らないように、そろえてから混ぜる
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
