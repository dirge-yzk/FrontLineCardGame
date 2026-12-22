using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards.Effects;

// スペルの効果。スペルは効果を並べた順に解決する。対象は SpellDef.Target で選んだもの。
// 効果のあとは、盤面が変わっていれば Refresh（常在効果の計算と、倒れたユニットの片付け）を呼ぶ。

/// <summary>カードを N 枚引く（途中でライフが0以下になっても最後まで引く）</summary>
public sealed class Draw(int count) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        for (int i = 0; i < count; i++)
            g.DrawCard(p);
    }
}

public sealed class DamageTarget(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        g.DamageUnit(new Pos(1 - p, t.Row, t.Col), damage);
        g.Refresh();
    }
}

/// <summary>対象の相手のユニットに、そのユニットの元の攻撃力と同じダメージ。反逆</summary>
public sealed class DamageTargetByItsAtk : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(1 - p, t.Row, t.Col);
        g.DamageUnit(pos, g.At(pos)!.Atk);
        g.Refresh();
    }
}

/// <summary>相手の本体に N ダメージ</summary>
public sealed class DamageEnemyFace(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.DamageEnemyFace(p, damage);
}

/// <summary>相手のユニットすべてに、同時に N ダメージ。掃射</summary>
public sealed class DamageEnemyUnits(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => DamageAll(g, g.UnitsOf(1 - p), damage);

    // 先に全員にダメージを与えてから、まとめて片付ける（途中で盤面を見直さない）
    internal static void DamageAll(Game g, IEnumerable<(Pos Pos, Unit Unit)> units, int damage)
    {
        foreach (var (_, u) in units.Where(x => !x.Unit.Has(Keyword.Untargetable)).ToList()) // 【禁呪】には効かない
            g.Hurt(u, damage);
        g.Refresh();
    }
}

/// <summary>すべてのユニット（自分のも）に、同時に N ダメージ。業火</summary>
public sealed class DamageAllUnits(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => DamageEnemyUnits.DamageAll(g, g.AllUnits(), damage);
}

/// <summary>対象の相手のユニットを破壊する。抹消</summary>
public sealed class DestroyTarget : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        g.Kill(new Pos(1 - p, t.Row, t.Col));
        g.Refresh();
    }
}

/// <summary>このスペルが場を離れた時（相手のターン終了時）、持ち主がカードを N 枚引く。解決のときは何もしない。守りの結界</summary>
public sealed class DrawOnLeave(int count) : SpellEffect
{
    public int Count { get; } = count;
    public override void Resolve(Game g, int p, Target t) { }
}

/// <summary>対象の自分のユニットの攻撃 +N（場にある限り）。鼓舞</summary>
public sealed class BuffTarget(int atk) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
        => g.GrowUnit(g.At(p, t.Row, t.Col)!, atk, 0);
}

/// <summary>対象の列の相手の前衛を奪い、自分の同じ列の前衛に置く（出したターン扱い）。魅了</summary>
public sealed class StealFront : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.Take(1 - p, Row.Front, t.Col);
        u.Played = g.Turn;
        u.NoFaceTurn = g.Turn; // 奪ったターンは、【速攻】でも本体を攻撃できない
        g.Put(p, Row.Front, t.Col, u);
        g.Refresh();
    }
}

/// <summary>場にある間、誰もカードをプレイできない。焦土</summary>
public sealed class NoPlayWhileOnField : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) { }
}

/// <summary>対象の自分の空いている前衛にトークンを出す（対象なしなら何もしない）。緊急招集</summary>
public sealed class SummonToken(Card token) : SpellEffect
{
    public Card Token => token;

    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind == TargetKind.Slot) g.Summon(p, t.Row, t.Col, token);
    }
}

/// <summary>【鉄壁:N】場にある間（相手のターン終了時まで）、自分の本体が受けるダメージを1回ごとに N 減らす。結界</summary>
public sealed class ShieldWhileOnField(int amount) : SpellEffect
{
    public int Amount { get; } = amount;
    public override void Resolve(Game g, int p, Target t) { }
}

/// <summary>すべてのユニットを同時に破壊する（破壊された時に出るトークンは残る）。焦土</summary>
public sealed class DestroyAllUnits : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        // 同時に破壊する：先に全員に印を付けてから壊すので、一緒に破壊される「他のユニットが破壊されるたび」（奸臣・黒幕）は反応しない
        var doomed = g.AllUnits().Where(x => !x.Unit.Has(Keyword.Untargetable)).ToList(); // 【禁呪】には効かない
        foreach (var (_, u) in doomed) u.Doomed = true;
        foreach (var (pos, u) in doomed)
            if (g.At(pos) == u) g.Kill(pos);
        g.Refresh();
    }
}

/// <summary>このカードのほかの、場のスペルすべて（両者。【設置】も）を破壊する。焦土</summary>
public sealed class DestroyOtherSpells : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.DestroySpellsExceptNewest();
}

// ---------------- 拡張1「陰謀と錬金」 ----------------

/// <summary>相手の本体に N ダメージ。自分の場に他のスペル1枚につき、さらに per ダメージ（合わせて1回）。大爆発</summary>
public sealed class FacePerOwnSpell(int damage, int per) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int n = damage + per * (g.OwnSpellsOnField(p) - 1);
        if (t.Kind == TargetKind.Slot) { g.DamageUnit(new Pos(1 - p, t.Row, t.Col), n); g.Refresh(); } // 相手のユニット
        else g.DamageEnemyFace(p, n);
    }
}

/// <summary>対象の自分のユニットを破壊し、その耐久（破壊する直前の値）と同じダメージを相手の本体に与える。火だるま</summary>
public sealed class Immolate : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(p, t.Row, t.Col);
        int hp = Math.Max(0, g.At(pos)!.Hp);
        g.Kill(pos);
        g.Refresh();
        g.DamageEnemyFace(p, hp);
    }
}

/// <summary>対象の相手のユニットは、相手のターン終了時まで攻撃できない（射撃と先制攻撃も。反撃はする）。対象がなければ何もしない。霊薬</summary>
public sealed class HoldTarget : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind == TargetKind.Slot && g.At(1 - p, t.Row, t.Col) is { } u) g.HoldAttack(u);
    }
}

/// <summary>対象の相手のユニットに【凍結】を付与する。雪女の息吹</summary>
public sealed class FreezeTarget : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        g.Freeze(g.At(1 - p, t.Row, t.Col)!);
        g.Refresh(); // 止まった常在効果の分
    }
}

/// <summary>自分のライフを N 回復する（初期ライフまで）。霊薬</summary>
public sealed class HealOwnFace(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.HealFace(p, amount);
}

/// <summary>対象の自分のユニットを +atk/+0 し、キーワード能力を与える（場にある限り）。毒塗り</summary>
public sealed class CoatTarget(int atk, Keyword keyword) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.At(p, t.Row, t.Col)!;
        if (atk != 0) g.GrowUnit(u, atk, 0);
        g.GrantKeyword(u, keyword);
    }
}

// ---------------- 拡張2「信仰と略奪」（docs/expansion-03.md） ----------------

/// <summary>
/// 【設置】の効果。相手のターン終了時に消えず、場を離れるまで残る（1人1枚。Game.Cast が古いものを墓地へ）。
/// 場にある間の効果は、下の入り口を Game が呼ぶ
/// </summary>
public abstract class Installation : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.Refresh();
    /// <summary>持ち主のターン終了時（修道院）</summary>
    public virtual void OnOwnerTurnEnd(Game g, int owner) { }
    /// <summary>持ち主のユニットが破壊された時（大聖堂）</summary>
    public virtual void OnAllyDeath(Game g, int owner, Unit victim) { }
    /// <summary>カウンターがこの数になったら、この設置を破壊して <see cref="OnCountersFull"/> を起こす（0ならカウンターを使わない）。大聖堂</summary>
    public virtual int CounterGoal => 0;
    /// <summary>カウンターが溜まり、この設置を破壊した後。いつ呼ばれるかは Game.ResolveCounters</summary>
    public virtual void OnCountersFull(Game g, int owner) { }
    /// <summary>両者のプレイするカードが得る【燃焼】の枚数。火山流</summary>
    public virtual int PlayBurn => 0;
    /// <summary>常在効果（鬨の声）。ComputeAuras の中から呼ぶ</summary>
    public virtual void Continuous(Game g, int owner) { }
    public bool HasContinuous => GetType().GetMethod(nameof(Continuous))!.DeclaringType != typeof(Installation);
    /// <summary>読みのあるAIの盤面の評価に足す、この設置の価値（盤面に出ない分）</summary>
    public virtual double AiValue(Game g, int owner) => 0;
    /// <summary>持ち主のターン開始時（闇市）。マナの増減を返す</summary>
    public virtual int OnOwnerTurnStart(Game g, int owner) => 0;
    /// <summary>持ち主のターン開始時に、ふだんに足して引く枚数（闇市）</summary>
    public virtual int TurnStartDraw => 0;
}

/// <summary>自分のターン終了時、手札が N 枚以下ならカードを1枚引き、ライフを heal 回復する。修道院</summary>
public sealed class Monastery(int maxHand, int heal = 0) : Installation
{
    public override void OnOwnerTurnEnd(Game g, int owner)
    {
        if (g.Hand[owner].Count > maxHand) return;
        g.DrawCard(owner);
        if (heal > 0) g.HealFace(owner, heal);
    }

    public override double AiValue(Game g, int owner) => 3.0 + heal; // この先の数ターンで引く分（手札1枚は 1.2）と回復の分
}

/// <summary>自分のユニットが破壊されるたびカウンターを1個。need 個になったら、この設置を破壊し、手札にカードを加える。大聖堂</summary>
public sealed class Cathedral(int need, Card reward) : Installation
{
    public Card Reward { get; } = reward;

    public override int CounterGoal => need;
    public override void OnAllyDeath(Game g, int owner, Unit victim) => g.AddCounter(owner);
    public override void OnCountersFull(Game g, int owner) => g.GiveCard(owner, Reward);

    public override double AiValue(Game g, int owner) => 2.0 + 1.5 * g.Counters[owner]; // 大天使に近づくほど高い
}

/// <summary>自分の前衛すべてを +N/+0。【禁呪】のユニットには効かない。鬨の声</summary>
public sealed class WarCry(int amount) : Installation
{
    public override void Continuous(Game g, int owner)
    {
        for (int c = g.MinCol; c <= g.MaxCol; c++)
            if (g.At(owner, Row.Front, c) is { } u && !u.Has(Keyword.Untargetable))
                u.AddAura(amount);
    }

    public override double AiValue(Game g, int owner) => 1.5; // これから出す前衛にも効く分（今の前衛の分は盤面の評価に出る）
}

/// <summary>対象の相手のユニットを破壊する。その持ち主は、そのユニットの攻撃力と同じだけライフを回復する。昇天</summary>
public sealed class DestroyTargetOwnerHeals : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(1 - p, t.Row, t.Col);
        int atk = g.At(pos)!.Atk;
        g.Kill(pos);
        g.HealFace(1 - p, atk);
        g.Refresh();
    }
}

/// <summary>すべてのユニットをずっと +1/+0 してから、それぞれの攻撃力と同じダメージ（同時。【禁呪】には効かない）。黙示録</summary>
public sealed class DamageAllByOwnAtk : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.AllUnits().ToList())
            if (!u.Has(Keyword.Untargetable)) u.Bonus += 1;
        g.Refresh();
        var hits = g.AllUnits().Where(x => !x.Unit.Has(Keyword.Untargetable)).Select(x => (x.Unit, x.Unit.Atk)).ToList();
        foreach (var (u, d) in hits)
            g.Hurt(u, d);
        g.Refresh();
    }
}

/// <summary>相手の設置があれば墓地に置き、なければ相手に N ダメージ（自分の設置は数えない）。焼き討ち</summary>
public sealed class BurnInstallationOrFace(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (!g.RemoveInstallation(1 - p)) g.DamageEnemyFace(p, damage);
        g.Refresh();
    }
}

// ---------------- 拡張3「城塞と遊牧」（docs/expansion-04.md） ----------------

/// <summary>対象の相手のユニットを、トークンに変える（破壊ではない）。放牧（羊）</summary>
public sealed class TransformTarget(Card token, int maxAtk = int.MaxValue) : SpellEffect, ITargetFilter
{
    public override void Resolve(Game g, int p, Target t) => g.Transform(new Pos(1 - p, t.Row, t.Col), token);
    /// <summary>攻撃力 maxAtk 以下のユニットだけを対象にできる（放牧は3）</summary>
    public bool Allows(Unit u) => u.Atk <= maxAtk;
}

/// <summary>手札からランダムに N 枚捨てる（足りなければある分だけ）。物々交換</summary>
public sealed class DiscardRandom(int count) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        for (int i = 0; i < count && g.Hand[p].Count > 0; i++)
            g.Discard(p, g.Hand[p][g.Rng.Next(g.Hand[p].Count)]);
    }
}

/// <summary>自分のユニットすべてに【成長:+0/+N】を与える（場にある限り。【禁呪】には効かない）。籠城</summary>
public sealed class GrantHpGrowthAllOwn(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.UnitsOf(p).ToList())
            if (!u.Has(Keyword.Untargetable)) g.GrantGrowth(u, new Growth(0, amount));
    }
}

/// <summary>対象の自分のユニットに【装甲:A】と【成長:+0/+H】を与える（場にある限り）。補強</summary>
public sealed class GrantArmorGrowthTarget(int armor, int hp) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.At(p, t.Row, t.Col) is not { } u) return;
        g.GrantArmor(u, armor);
        g.GrantGrowth(u, new Growth(0, hp));
    }
}

/// <summary>今いる自分のユニット（【禁呪】は除く）の攻撃力を、攻撃力と耐久力のうち高い方にする（場にある限り）。盾撃</summary>
public sealed class GrantHpCombat : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.UnitsOf(p))
            if (!u.Has(Keyword.Untargetable)) u.HpCombat = true;
    }
    // AI の価値は、盤面の評価（SearchAi.UnitValue）が攻撃の値を耐久力で数えることで決まる
}

// ---------------- 拡張4「商会・貧民街」（docs/expansion-05.md。候補25枚、数値は測定前の案） ----------------

/// <summary>このターンのマナを N 増やす。金貨袋</summary>
public sealed class GainManaThisTurn(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.GainMana(p, amount);
}

/// <summary>対象の相手のユニットを -A/-H（永続。攻撃力は0で止まる）。汚染水・腐食液</summary>
public sealed class WeakenTarget(int atk, int hp) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.At(1 - p, t.Row, t.Col) is { } u) g.Weaken(u, atk, hp);
        g.Refresh();
    }
}

/// <summary>自分のライフが相手より少ないなら、その差と同じダメージを相手に与える。一揆</summary>
public sealed class Uprising : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.Behind(p)) g.DamageEnemyFace(p, g.Life[1 - p] - g.Life[p]);
        g.Refresh();
    }
}

/// <summary>【設置】自分のターン開始時、自分に N ダメージ、1枚引き、そのターンのマナ +1。闇市</summary>
public sealed class BlackMarket(int damage) : Installation
{
    public override int OnOwnerTurnStart(Game g, int owner)
    {
        g.HurtFace(owner, g.FaceDamage(owner, damage));
        return 1;
    }
    public override int TurnStartDraw => 1;
    // 評価は相手の戦闘までしか読まないので、この先の数ターンで引く分とマナの分を足す（修道院の 3.0 に、マナの分を上乗せ）
    public override double AiValue(Game g, int owner) => 3.5;
}

// ---------------- 拡張5「狂気と道化」 ----------------

/// <summary>対象の相手の前衛と同じ攻撃力と耐久力の鏡像（能力なし）を、その正面（自分の空いている前衛）に出す。写し鏡</summary>
public sealed class MirrorFacing : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.At(1 - p, Row.Front, t.Col) is not { } e || g.At(p, Row.Front, t.Col) is not null) return;
        var token = Card.Token(CardPool.MirrorImage.Name, e.Atk, Math.Max(1, e.Hp)).Numbered(CardPool.MirrorImage.No).InSet(6);
        g.Summon(p, Row.Front, t.Col, token);
        g.Refresh();
    }
}

/// <summary>両プレイヤーのライフを入れ替える。魂の天秤</summary>
public sealed class SwapLife : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.SwapLife();
}

/// <summary>すべてのユニット（【禁呪】を除く）のダメージを取り除き、強化と弱体化をすべてなくす。時間の逆行</summary>
public sealed class RewindAll : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.AllUnits().ToList())
            if (!u.Has(Keyword.Untargetable)) g.ResetUnit(u);
        g.Refresh();
    }
}

// ---------------- EX1弾（docs/expansion-ex1.md。候補。数値はユーザーの案のまま） ----------------

// ---------------- 拡張6（docs/expansion-07.md。候補） ----------------

/// <summary>対象の相手の前衛を、同じ列の（空いている）後衛に動かす。突風</summary>
public sealed class PushToRear : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int q = 1 - p;
        if (g.At(q, Row.Rear, t.Col) is not null) return;
        g.Put(q, Row.Rear, t.Col, g.Take(q, Row.Front, t.Col));
        g.Refresh();
    }
}

/// <summary>両者の、同じ列の後衛が空いている前衛すべてを、その後衛に動かす（【禁呪】には効かない）。前進は、ふつうどおりそれぞれのターン終了時。
/// 動かした自分のユニット1体につき、カードを draw 枚引く。滑降風</summary>
public sealed class PushAllToRear(int draw) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int own = 0;
        foreach (var (pos, u) in g.AllUnits().ToList())
        {
            if (pos.Row != Row.Front || u.Has(Keyword.Untargetable) || g.At(pos.Player, Row.Rear, pos.Col) is not null) continue;
            g.Put(pos.Player, Row.Rear, pos.Col, g.Take(pos.Player, Row.Front, pos.Col));
            if (pos.Player == p) own++;
        }
        g.Refresh();
        for (int i = 0; i < own * draw; i++) g.DrawCard(p);
    }
}

/// <summary>対象の相手のユニットと、そこから上下左右（同じ列の前衛と後衛、同じ段の隣の列）につながっている相手のユニットすべてに N ダメージ。【禁呪】には効かず、伝わらない。誘導電流</summary>
public sealed class ChainDamage(int damage, int chainDamage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int q = 1 - p;
        var seen = new HashSet<(Row, int)>();
        var stack = new Stack<(Row, int)>();
        stack.Push((t.Row, t.Col));
        var hit = new List<Unit>();
        while (stack.Count > 0)
        {
            var (r, c) = stack.Pop();
            if (!seen.Add((r, c)) || g.At(q, r, c) is not { } u || u.Has(Keyword.Untargetable)) continue;
            hit.Add(u);
            stack.Push((r == Row.Front ? Row.Rear : Row.Front, c));
            stack.Push((r, c - 1));
            stack.Push((r, c + 1));
        }
        // 先につながりを決めてから、まとめてダメージ（途中で破壊して出たトークンには当たらない）
        for (int i = 0; i < hit.Count; i++) g.Hurt(hit[i], i == 0 ? damage : chainDamage);
        g.Refresh();
    }
}

/// <summary>自分のユニットすべてに、キーワード能力を与える（【禁呪】には効かない）。脱出口</summary>
public sealed class GrantKeywordToOwnUnits(Keyword kw) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.UnitsOf(p).ToList())
            if (!u.Has(Keyword.Untargetable)) g.GrantKeyword(u, kw);
    }
}

/// <summary>【設置】自分のターン終了時、中央の前衛が空いていれば、そこにトークンを出す。量産工場</summary>
public sealed class Factory(Card token) : Installation
{
    public Card Token { get; } = token;

    public override void OnOwnerTurnEnd(Game g, int owner) => g.Summon(owner, Row.Front, 0, Token);

    public override double AiValue(Game g, int owner) => g.At(owner, Row.Front, 0) is null ? 3.0 : 2.0;
}

/// <summary>対象の自分のユニットに【成長:+N/+N】を与える。森の祝福</summary>
public sealed class GrantGrowthTarget(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.At(p, t.Row, t.Col) is { } u) g.GrantGrowth(u, new Growth(amount, amount));
    }
}

// ---------------- 拡張7「氷と炎（仮）」 ----------------

/// <summary>【燃焼:N】山札の上から N 枚を墓地に置く。ほかの効果より先に燃やすので、最初に並べる</summary>
public sealed class BurnDeck(int count) : SpellEffect
{
    public int Count => count;
    public override void Resolve(Game g, int p, Target t) => g.Burn(p, count);
    public override double AiValue(Game g, int p, Target t) => Abilities.Burn.BurnLoss(g, g.Deck[p].Count, count);
}

/// <summary>対象の相手のユニット1体に N ダメージ。自分の山札が limit 枚以下なら、相手にも N ダメージ。
/// 山札は燃やした後の枚数で見るので、<see cref="BurnDeck"/> より後に並べる。焔の矢</summary>
public sealed class FlameArrow(int damage, int limit) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int q = 1 - p;
        g.Hurt(g.At(q, t.Row, t.Col)!, damage);
        if (g.Deck[p].Count <= limit) g.DamageEnemyFace(p, damage);
        g.Refresh();
    }
}

/// <summary>相手の【設置】と、【キーワード能力】を持つ相手のユニットすべてを、同時に破壊する（【禁呪】には効かない）。破砕</summary>
public sealed class Shatter : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        // 設置の常在効果で得ているキーワードも数えるので、先にユニットを決める
        var doomed = g.UnitsOf(1 - p).Where(x => x.Unit.HasKeywordAbility && !x.Unit.Has(Keyword.Untargetable)).ToList();
        foreach (var (_, u) in doomed) u.Doomed = true;
        g.RemoveInstallation(1 - p);
        foreach (var (pos, u) in doomed)
            if (g.At(pos) == u) g.Kill(pos);
        g.Refresh();
    }
}

/// <summary>【設置】両者のプレイするカードは【燃焼:burn】を得る（この設置自身は得ない）。火山流</summary>
public sealed class Volcano(int burn) : Installation
{
    private const int Expected = 10; // この先にそれぞれがプレイする見込みの枚数
    public override int PlayBurn => burn;

    // 相手の山札が、この先に燃やす分で足りなくなるほど高く、自分の山札が足りなくなるほど低い
    public override double AiValue(Game g, int owner)
        => 2.0 + Loss(g, 1 - owner) - Loss(g, owner);
    private double Loss(Game g, int p) => Math.Min(6, -0.5 * Abilities.Burn.BurnLoss(g, g.Deck[p].Count, burn * Expected));
}

/// <summary>対象の相手のユニットに N ダメージ。【キーワード能力】を持つなら、さらに extra（合わせて1回）。獄炎</summary>
public sealed class DamageTargetKeywordBonus(int damage, int extra) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(1 - p, t.Row, t.Col);
        g.DamageUnit(pos, damage + (g.At(pos)!.HasKeywordAbility ? extra : 0));
        g.Refresh();
    }
}

/// <summary>対象の相手のユニットの、今付いているプラスの修正（攻撃力と耐久力を別々に、合計で見る。常在効果の分も）を、同じ大きさのマイナスにする。
/// 常在効果の分も、その場で数えて永続の修正で引く。後で常在効果がなくなれば、その分さらに下がる。
/// これで耐久力が0以下になって破壊した場合、カードを draw 枚引く。没落</summary>
public sealed class InvertBuffs(int draw) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.At(1 - p, t.Row, t.Col)!;
        int atk = Math.Max(0, u.Atk - u.Card.Atk), hp = Math.Max(0, u.MaxHp - u.Card.Hp);
        if (atk > 0 || hp > 0) g.Weaken(u, atk * 2, hp * 2);
        bool destroyed = u.Hp <= 0;
        g.Refresh();
        if (destroyed)
            for (int i = 0; i < draw; i++) g.DrawCard(p);
    }
}

/// <summary>今の耐久力（受けたダメージを引いた後）が最も高いユニット（両者。同じ値ならすべて）を同時に破壊し、破壊した自分のユニットの数だけカードを引く。
/// 【禁呪】も最も高い値には数えるが、破壊されない。薄氷</summary>
public sealed class DestroyHighestHpAndDraw : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var all = g.AllUnits().ToList();
        if (all.Count == 0) return;
        int max = all.Max(x => x.Unit.Hp);
        var doomed = all.Where(x => x.Unit.Hp == max && !x.Unit.Has(Keyword.Untargetable)).ToList();
        foreach (var (_, u) in doomed) u.Doomed = true;
        foreach (var (pos, u) in doomed)
            if (g.At(pos) == u) g.Kill(pos);
        g.Refresh();
        int own = doomed.Count(x => x.Pos.Player == p);
        for (int i = 0; i < own; i++) g.DrawCard(p);
    }
}

/// <summary>自分のユニットすべてをずっと +N/+N する（【禁呪】には効かない）。火祭り</summary>
public sealed class GrowOwnUnits(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.UnitsOf(p).ToList())
            if (!u.Has(Keyword.Untargetable)) g.GrowUnit(u, amount);
        g.Refresh();
    }
}

/// <summary>中央とその両隣の、空いている自分の前衛にトークンを1体ずつ出す。火牛の計</summary>
public sealed class SummonCenterThree(Card token) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        g.Summon(p, Row.Front, 0, token);
        foreach (int c in g.Neighbors(0))
            g.Summon(p, Row.Front, c, token);
        g.Refresh();
    }
}
