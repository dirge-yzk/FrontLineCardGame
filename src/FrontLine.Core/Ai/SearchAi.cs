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
public sealed partial class SearchAi : IPlayerAi
{
    /// <summary>手札1枚の価値</summary>
    public const double CardValue = 1.2;

    /// <summary>同じ評価の手から選ぶための、ごく小さいゆらぎ（0 にすると試験で評価を比べられる）</summary>
    public double Noise { get; init; } = 0.01;

    /// <summary>評価の重み。既定値は測定に使っている AI そのもの（変えると測定の値がすべて変わる）</summary>
    public AiWeights W { get; init; } = AiWeights.Default;

    /// <summary>勝ち切り・負け筋の読み（AiWeights.Lethal）が、貪欲な選び方と違う手を出した回数（ai-duel の確認用）</summary>
    public static long LethalPlays, DefensePlays;

    /// <summary>山札が0枚の評価（次の自分のターン開始時に引けずに負ける。その前に勝つ見込みが少しあるので、決着の評価より小さくする）</summary>
    public const double EmptyDeck = 500;

    public void Play(Game g, int p, int mana)
    {
        if (W.Rollouts > 0) { PlayRollout(g, p, mana); return; }
        while (!g.IsOver)
        {
            double baseScore = Evaluate(g.Clone(), p, W);
            if (W.Lethal && SearchSequence(g, p, mana, baseScore) is { } seq)
            {
                g.Play(p, seq.Card, seq.Target);
                mana -= seq.Cost;
                mana += g.TakeManaGain(p);
                continue;
            }
            Card? bestCard = null;
            Target bestTarget = default;
            Card? chargeFirst = null; // マナチャージしてから出す手なら、墓地へ送るカード
            double best = 0;
            foreach (var (card, target) in Actions(g, p, mana))
            {
                var c = g.Clone();
                int left = mana - g.CostOf(p, card);
                c.Play(p, card, target);
                // このターンのマナが増える手と、コストを下げる手（大市場）は、続けて出す1枚まで読む
                double follow = double.NegativeInfinity;
                if (!c.IsOver && (c.ManaGain[p] > 0 || HasDiscount(card)))
                {
                    left += c.ManaGain[p];
                    foreach (var (c2, t2) in Actions(c, p, left))
                    {
                        var d = c.Clone();
                        d.Play(p, c2, t2);
                        double f = Evaluate(d, p, W);
                        if (c2.IsSpell) foreach (var e in c2.Spell!._effects) f += e.AiValue(c, p, t2);
                        if (f > follow) follow = f;
                    }
                }
                double sc = Math.Max(Evaluate(c, p, W), follow) + g.Rng.NextDouble() * Noise;
                if (card.IsSpell)
                    foreach (var e in card.Spell!._effects)
                        sc += e.AiValue(g, p, target);
                if (W.RemovalHold > 0 && IsRemoval(card)) sc -= RemovalHoldValue(g, card, W.RemovalHold);
                if (bestCard is null || sc > best)
                {
                    best = sc;
                    bestCard = card;
                    bestTarget = target;
                    chargeFirst = null;
                }
            }
            // マナチャージ：チャージで届くカード（ふつうはあと1マナ、金貨袋があればあと2マナまで）だけ、手札を1枚墓地へ送って出す手として試す
            if (g.CanCharge(p))
                foreach (var (card, target) in Actions(g, p, mana + ChargeReach(g, p)))
                {
                    if (g.CostOf(p, card) <= mana || ChargePick(g, p, card, g.CostOf(p, card) - mana) is not { } x) continue;
                    var c = g.Clone();
                    c.Charge(p, x);
                    c.TakeManaGain(p);
                    c.Play(p, card, target);
                    double sc = Evaluate(c, p, W) + g.Rng.NextDouble() * Noise;
                    if (card.IsSpell)
                        foreach (var e in card.Spell!._effects)
                            sc += e.AiValue(g, p, target);
                    if (W.RemovalHold > 0 && IsRemoval(card)) sc -= RemovalHoldValue(g, card, W.RemovalHold);
                    if (bestCard is null || sc > best)
                    {
                        best = sc;
                        bestCard = card;
                        bestTarget = target;
                        chargeFirst = x;
                    }
                }
            if (chargeFirst is not null && best > baseScore + W.Margin)
            {
                int chargedCost = g.CostOf(p, bestCard!);
                g.Charge(p, chargeFirst);
                mana += g.TakeManaGain(p);
                g.Play(p, bestCard!, bestTarget);
                mana -= chargedCost;
                mana += g.TakeManaGain(p);
                continue;
            }
            if (bestCard is not null && best <= baseScore + W.Margin && W.Pairs && TryPair(g, p, mana, baseScore)) continue;
            if (bestCard is null || best <= baseScore + W.Margin) return;
            int cost = g.CostOf(p, bestCard);
            g.Play(p, bestCard, bestTarget);
            mana -= cost;
            mana += g.TakeManaGain(p);
        }
    }

    /// <summary>1枚では評価が上がらないとき、2枚続けて出す組み合わせを試す（AiWeights.Pairs のときだけ）。上がる組があれば1枚目を出して true</summary>
    private bool TryPair(Game g, int p, int mana, double baseScore)
    {
        double best = baseScore + W.Margin;
        Card? first = null;
        Target firstTarget = default;
        foreach (var (c1, t1) in Actions(g, p, mana))
        {
            var g1 = g.Clone();
            int left = mana - g1.CostOf(p, c1);
            g1.Play(p, c1, t1);
            left += g1.TakeManaGain(p);
            if (g1.IsOver) continue;
            foreach (var (c2, t2) in Actions(g1, p, left))
            {
                var g2 = g1.Clone();
                g2.Play(p, c2, t2);
                double sc = Evaluate(g2, p, W) + g.Rng.NextDouble() * Noise;
                if (sc > best) { best = sc; first = c1; firstTarget = t1; }
            }
        }
        if (first is null) return false;
        g.Play(p, first, firstTarget);
        return true;
    }

    /// <summary>勝ち切り・負け筋の読みで試す手の数の上限（1回の判断あたり）</summary>
    public const int SequenceNodeLimit = 3000;

    /// <summary>
    /// 案1（AiWeights.Lethal）。根の手札にあるカードだけで、最大 LethalDepth 枚の出し方を深さ優先で試す。
    /// ・相手のライフが LethalLife 以下なら、このターンの戦闘で勝てる出し方を探す
    /// ・今のままでは相手の次の戦闘で負けるなら、負けない出し方のうち評価が一番高いものを探す
    /// 1枚で足りる場面（1枚で勝てる・1枚で負けを防げる）は、今までの貪欲な選び方に任せて null を返す。
    /// 2枚以上で初めて足りるときだけ1枚目を返す（出した後は次の判断で読み直す）。探索の中で引いたカードは使わない（複製は本物のデッキを写すので、引いた先を読むと山札をのぞくことになる）
    /// </summary>
    private (Card Card, Target Target, int Cost)? SearchSequence(Game g, int p, int mana, double baseScore)
    {
        bool lethal = g.Life[1 - p] <= W.LethalLife;
        bool losing = baseScore <= -1e4;
        if (!lethal && !losing) return null;
        var rootHand = new Dictionary<Card, int>(ReferenceEqualityComparer.Instance);
        foreach (var c in g.Hand[p]) rootHand[c] = rootHand.GetValueOrDefault(c) + 1;
        int nodes = 0;
        (Card, Target, int)? first = null, bestFirst = null;
        double bestScore = double.NegativeInfinity;
        bool won = false, singleWins = false, singleSaves = false;

        void Dfs(Game cur, int left, int depth, int maxDepth)
        {
            foreach (var (card, target) in Actions(cur, p, left))
            {
                if (won || nodes >= SequenceNodeLimit) return;
                if (rootHand.GetValueOrDefault(card) == 0) continue; // 探索の中で引いたカード
                nodes++;
                var next = cur.Clone();
                int cost = next.CostOf(p, card);
                next.Play(p, card, target);
                int l = left - cost + next.TakeManaGain(p);
                if (depth == 0) first = (card, target, cost);
                rootHand[card]--;
                double sc = Evaluate(next.Clone(), p, W);
                if (sc >= 1e6 && lethal)
                {
                    if (depth == 0) singleWins = true;
                    won = true; bestFirst = first;
                }
                else if (losing && sc > -1e4)
                {
                    if (depth == 0) singleSaves = true;
                    if (sc > bestScore) { bestScore = sc; bestFirst = first; }
                }
                if (!won && !next.IsOver && depth + 1 < maxDepth) Dfs(next, l, depth + 1, maxDepth);
                rootHand[card]++;
            }
        }

        Dfs(g, mana, 0, 1); // まず1枚で足りるかを見る（足りれば今までの選び方に任せる）
        if (singleWins || singleSaves) return null;
        bestFirst = null;
        bestScore = double.NegativeInfinity;
        Dfs(g, mana, 0, W.LethalDepth);
        if (bestFirst is not { } f || singleWins || (!won && singleSaves)) return null;
        if (won) Interlocked.Increment(ref LethalPlays); else Interlocked.Increment(ref DefensePlays);
        return f;
    }

    /// <summary>案2（AiWeights.RemovalHold）で温存する、相手のユニットを対象にするスペル</summary>
    public static bool IsRemoval(Card card)
        => card.IsSpell && card.Spell!.Target is TargetRule.EnemyUnit or TargetRule.EnemyUnitOrFace or TargetRule.EnemyKeywordUnit
            or TargetRule.EnemyFrontFacingEmpty or TargetRule.EnemyUnitOrNone or TargetRule.EnemyFrontWithEmptyRear;

    /// <summary>除去スペルを手札に残しておく価値（コスト1につき hold。この先引く枚数が減る終盤ほど小さく、ターン14前後で0）</summary>
    public static double RemovalHoldValue(Game g, Card card, double hold)
        => hold * card.Cost * Math.Clamp((DrawsAhead(g) - 2) / 6.5, 0, 1);

    /// <summary>マナチャージで墓地へ送るカード（play 以外の手札から。捨てる効果と同じく、次のターンのマナの見込みから一番遠いコストのもの。同じなら重いほう）。need は足りないマナで、それだけ増えるカードから選ぶ</summary>
    public static Card? ChargePick(Game g, int p, Card play, int need = 1)
    {
        int expect = g.Rules.BaseMana + g.UnitCount() + 1;
        Card? best = null;
        int bd = 0;
        bool skipped = false;
        foreach (var c in g.Hand[p])
        {
            if (!skipped && ReferenceEquals(c, play)) { skipped = true; continue; }
            if (c.ChargeMana < need) continue;
            int d = c.Cost == 0 && !c.IsSpell ? -1 : Math.Abs(c.Cost - expect); // 0コストのユニット（熾天使・用心棒）はただで出せるので、最後まで残す
            if (best is null || d > bd || (d == bd && c.Cost > best.Cost)) { best = c; bd = d; }
        }
        return best;
    }

    /// <summary>マナチャージで増やせるマナの最大（ふつうは1、手札に金貨袋があれば2）</summary>
    public static int ChargeReach(Game g, int p)
    {
        int n = 1;
        foreach (var c in g.Hand[p]) n = Math.Max(n, c.ChargeMana);
        return n;
    }

    private static bool HasDiscount(Card card)
        => card.IsSpell ? card.Spell!._effects.Any(e => e is ICostDiscount) : card._abilities.Any(ab => ab is ICostDiscount);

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
    public static double Evaluate(Game g, int p) => Evaluate(g, p, AiWeights.Default);

    public static double Evaluate(Game g, int p, AiWeights w)
    {
        int q = 1 - p;
        if (g.IsOver) return Terminal(g, p, -1e6);
        g.Battle(p);
        if (g.IsOver) return Terminal(g, p, -1e6);
        g.EndTurn(p);
        if (g.IsOver) return Terminal(g, p, -1e6); // ターン終了時の決着（人間大砲の前進など）
        g.Turn++;
        g.TurnStartEffects(q, p); // 相手のターン開始時に働く、自分の側の効果（氷雪竜）
        g.Battle(q);
        if (g.IsOver) return Terminal(g, p, -1e5 + g.Life[q]);
        g.EndTurn(q);
        if (g.IsOver) return Terminal(g, p, -1e5 + g.Life[q]);
        return StaticEval(g, p, w);
    }

    /// <summary>引き分けの評価（勝ちと負けの間。盤面の評価の 0 付近は五分の局面）</summary>
    public const double DrawScore = 0;

    private static double Terminal(Game g, int p, double loss)
        => g.IsDraw ? DrawScore : g.Winner == p ? 1e6 : loss;

    private static double LifeValue(int x, AiWeights w) => x + Math.Min(0, x - w.LifeKnee) * w.LowLife; // ライフが少ないほど1点が重い

    public static double StaticEval(Game g, int p) => StaticEval(g, p, AiWeights.Default);

    public static double StaticEval(Game g, int p, AiWeights w)
    {
        int q = 1 - p;
        double v = LifeValue(g.Life[p], w) - LifeValue(g.Life[q], w);
        for (int k = 0; k < 2; k++)
        {
            int pl = k == 0 ? p : q;
            double sign = k == 0 ? 1 : -1;
            for (int r = 0; r < 2; r++)
                for (int c = g.MinCol; c <= g.MaxCol; c++)
                    if (g.At(pl, (Row)r, c) is { } u)
                        v += sign * UnitValue(g, new Pos(pl, (Row)r, c), u, w);
            v += sign * w.Hand * g.Hand[pl].Count;
            v += sign * g.NextTurnMana[pl]; // 次のターンに足すマナ（魔力の泉）。補給兵のマナと同じ重み
            if (g.InstallationOf(pl) is { } inst) v += sign * inst.Card.Spell!.Installation!.AiValue(g, pl); // 設置（盤面に出ない分）
            if (g.Deck[pl].Count == 0)
                v -= sign * EmptyDeck; // 次のターン開始時に引けずに負ける
            v += sign * DeckTokenValue(g, pl, g.Deck[pl].Count, g.Deck[pl].Count(c => c.IsToken)); // デッキの中の用心棒（事前準備）
        }
        return v;
    }

    /// <summary>この先、自分が引く見込みの枚数（平均の決着はターン15前後。全体のターン数の半分が自分のターン。少なくとも2枚）</summary>
    public static double DrawsAhead(Game g) => Math.Max(2, (18 - g.Turn) / 2.0);

    /// <summary>デッキにある0コストのトークン（事前準備の用心棒）1枚が、引かれた時の価値（盤面に 4/5 が無料で出る分を、時間の分だけ割り引く）</summary>
    public const double TokenInDeck = 3.0;

    /// <summary>デッキ（枚数 deck、そのうちトークン tokens 枚）の中のトークンの価値。引かれる見込み（残りのドロー ÷ デッキの枚数）を掛ける。デッキが薄いほど高い</summary>
    public static double DeckTokenValue(Game g, int p, int deck, int tokens)
        => deck <= 0 || tokens <= 0 ? 0 : tokens * TokenInDeck * Math.Min(1, DrawsAhead(g) / deck);

    /// <summary>デッキが deck 枚の時の、デッキ切れの危険（残りのドローに足りない1枚につき1点）。デッキを減らす・入れ替える効果の評価に使う</summary>
    public static double DeckOutRisk(Game g, int deck) => -Math.Max(0, DrawsAhead(g) - deck);

    public static double UnitValue(Game g, Pos pos, Unit u) => UnitValue(g, pos, u, AiWeights.Default);

    /// <summary>【成長】の攻撃・耐久1点ずつの価値（合わせて、この先およそ1.5ターン分の +1/+1）</summary>
    public const double GrowthAtkValue = 1.5, GrowthHpValue = 0.9;
    /// <summary>【装甲】1点の値（ArmorAbility と補強で共通）</summary>
    public const double ArmorValue = 1.2;

    public static double UnitValue(Game g, Pos pos, Unit u, AiWeights w)
    {
        // 攻撃は、カードの値に永続の修正を足したもの（GrowUnit(atk, hp) は攻撃の分を Grow と Bonus に分けて持つ。
        // 期限つきの強化は評価の時点で切れているので、Bonus に残るのは永続の分だけ）。オーラと DynamicAtk は数えない
        int atk = u.PermanentAtk;
        double v = atk * w.Atk + u.Hp * w.Hp;
        if (pos.Row == Row.Rear && u.Has(Keyword.Shooter) && g.At(pos.Player, Row.Front, pos.Col) is not null)
            v += atk * 0.5; // 守られた射撃は次も撃てる
        foreach (var ab in u.Card._abilities)
            v += ab.AiValue(g, u, pos);
        if (!u.Growth.IsZero) v += u.Growth.Atk * GrowthAtkValue + u.Growth.Hp * GrowthHpValue; // 【成長】：この先の数ターンで育つ分
        v += (u.GrantedArmor + u.AuraArmor) * ArmorValue; // スペルや常在効果で得た【装甲】（補強・城主。カードの【装甲】は ArmorAbility.AiValue）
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
            mana += g.TakeManaGain(p);
        }
    }
}

/// <summary>
/// 読みのあるAIの評価の重み。Default が測定に使っている AI（ここを変えると card_value などの測定値がすべて変わる）。
/// 改善を試すときは、値を変えた AiWeights を SearchAi { W = ... } に渡して、ai-duel で今の AI と比べる
/// </summary>
public sealed record AiWeights
{
    public static readonly AiWeights Default = new();
    /// <summary>
    /// 「普通」：人が対戦する相手（NPC）の AI。測定用の AI に、勝ち切り・負け筋の読み（案1）を足したもの。数ターン先までの読みは使わない。
    /// 「強い」に 14.6%（±4.1、240試合。2026-12-23）。3ターン先まで読むと 41.2% で、「強い」との違いが分かりにくいので、読まない形にした
    /// </summary>
    public static readonly AiWeights Npc = Default with { Lethal = true };
    /// <summary>
    /// 「強い」：普通の AI に、9ターン先までの仮想の続きを打たせる読み（SearchAi.Rollout.cs）を足したもの。調整にも使う。
    /// 測定用の AI（Default）の千倍ほど計算するので、何十万試合も回す測定（card-value など）には向かない
    /// </summary>
    public static readonly AiWeights Strong = Npc with { Rollouts = 600, RolloutTurns = 9, RolloutWork = 2_000_000, RolloutParallel = true };
    /// <summary>
    /// 「軽い先読み」：全カードの測定を数時間で終えるための、読みを浅く・試す回数を少なくした AI（対戦相手の一覧には入れない）。
    /// 測定用の AI に 72.2%（±3.3、600試合。2026-12-22）
    /// </summary>
    public static readonly AiWeights Light = Npc with { Rollouts = 80, RolloutTurns = 2, RolloutWork = 1_000_000 };
    /// <summary>対戦相手の強さの一覧（弱い順。画面で選ぶ用。new SearchAi { W = 選んだもの.Weights } で使う）</summary>
    public static readonly IReadOnlyList<(string Name, AiWeights Weights)> Levels = [("普通", Npc), ("強い", Strong)];
    /// <summary>ユニットの攻撃力1の値</summary>
    public double Atk { get; init; } = 1.0;
    /// <summary>ユニットの耐久1の値</summary>
    public double Hp { get; init; } = 0.6;
    /// <summary>手札1枚の値</summary>
    public double Hand { get; init; } = SearchAi.CardValue;
    /// <summary>ライフがこれを下回ると、1点の重みが増える</summary>
    public int LifeKnee { get; init; } = 8;
    /// <summary>LifeKnee を下回った分の、1点あたりの上乗せ</summary>
    public double LowLife { get; init; } = 0.5;
    /// <summary>評価がこれより上がる手だけを出す</summary>
    public double Margin { get; init; } = 0.05;
    /// <summary>1枚では上がらないとき、2枚の組み合わせも試す（遅くなる）</summary>
    public bool Pairs { get; init; }
    /// <summary>案1：複数枚の出し方で、このターンに勝てる手と、次の相手の戦闘で負けない手を探す</summary>
    public bool Lethal { get; init; }
    /// <summary>案1で勝ち切りを探すのは、相手のライフがこれ以下のとき</summary>
    public int LethalLife { get; init; } = 12;
    /// <summary>案1で試す枚数の上限</summary>
    public int LethalDepth { get; init; } = 3;
    /// <summary>案2：除去スペルを出すときに引く、手札に残しておく価値（コスト1あたり。0 なら使わない）</summary>
    public double RemovalHold { get; init; }
    /// <summary>仮想の続きを打たせる読み（SearchAi.Rollout.cs）で、1回の判断に使う試しの数。0 なら使わない</summary>
    public int Rollouts { get; init; }
    /// <summary>続きの読みで試す候補の数（ほかに「やめる」と、漏れたカードごとの一番よい出し方）</summary>
    public int RolloutWidth { get; init; } = 8;
    /// <summary>続きの読みで、この手番の後に進めるターン数（両者の合計。奇数なら相手のターンの終わりで評価する）</summary>
    public int RolloutTurns { get; init; } = 3;
    /// <summary>続きの読みで、盤面の評価を勝つ見込みに直すときの広さ（大きいほどなだらか）</summary>
    public double RolloutScale { get; init; } = 10;
    /// <summary>続きの読みで、一番よい候補との差が誤差のこの倍を超えたら、その候補を試すのをやめる</summary>
    public double RolloutCut { get; init; } = 2.5;
    /// <summary>続きの読みで、1手番に使う計算の量の上限（考える時間の最悪を抑える。1回の判断には、残りの半分までを使う）</summary>
    public long RolloutWork { get; init; } = long.MaxValue;
    /// <summary>続きの読みを並列に行う（対戦の画面用。結果は並列でないときと同じ。測定では試合のほうを並列にするので使わない）</summary>
    public bool RolloutParallel { get; init; }
}
