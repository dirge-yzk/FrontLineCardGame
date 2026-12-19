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

/// <summary>対象のユニットに N ダメージ</summary>
/// <summary>対象の相手のユニットに N ダメージ。キーワード能力を持つなら、さらに extra ダメージ（合わせて1回のダメージ）。火花</summary>
public sealed class DamageTargetKeywordBonus(int damage, int extra) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(1 - p, t.Row, t.Col);
        int d = damage + (g.At(pos) is { } u && u.Card.Keywords != Keyword.None ? extra : 0);
        g.DamageUnit(pos, d);
        g.Refresh();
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

/// <summary>相手のユニットすべてに N ダメージ（前衛 → 後衛、列の小さいほうから。倒れたらすぐ破壊）</summary>
public sealed class DamageEnemyUnits(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        DamageAll(g, 1 - p, damage);
        g.Refresh();
    }

    internal static void DamageAll(Game g, int pl, int damage)
    {
        foreach (var row in new[] { Row.Front, Row.Rear })
        {
            var cols = new List<int>();
            for (int c = g.MinCol; c <= g.MaxCol; c++)
                if (g.At(pl, row, c) is not null) cols.Add(c);
            foreach (int c in cols)
                if (g.At(pl, row, c) is { } u && !u.Has(Keyword.Untargetable)) // 【禁呪】には効かない
                    g.DamageUnit(new Pos(pl, row, c), damage);
        }
    }
}

/// <summary>すべてのユニット（自分のも）に N ダメージ。業火</summary>
public sealed class DamageAllUnits(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        DamageEnemyUnits.DamageAll(g, 0, damage);
        DamageEnemyUnits.DamageAll(g, 1, damage);
        g.Refresh();
    }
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

/// <summary>対象の自分のユニットを破壊する。生贄</summary>
public sealed class SacrificeTarget : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        g.Kill(new Pos(p, t.Row, t.Col));
        g.Refresh();
    }
}

/// <summary>対象の自分のユニットを破壊する。その後、その正面のユニットに、その攻撃力（破壊する直前の、修正を含めた値）と同じダメージ。
/// その後、同じ枚数を引く。後衛のユニットには正面がないので、ダメージはなく引くだけ。生贄</summary>
public sealed class SacrificeForPower : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(p, t.Row, t.Col);
        int atk = g.At(pos)!.Atk;
        g.Kill(pos);
        g.Refresh();
        var facing = new Pos(1 - p, Row.Front, t.Col);
        if (t.Row == Row.Front && atk > 0 && g.At(facing) is not null)
        {
            g.DamageUnit(facing, atk);
            g.Refresh();
        }
        for (int i = 0; i < atk; i++)
            g.DrawCard(p);
    }
}

/// <summary>次の自分のターン開始時のマナ +N。魔力の泉</summary>
public sealed class GainNextTurnMana(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.AddNextTurnMana(p, amount);
}

/// <summary>このスペルが場を離れた時（相手のターン終了時）、持ち主がカードを N 枚引く。解決のときは何もしない。守りの結界</summary>
public sealed class DrawOnLeave(int count) : SpellEffect
{
    public int Count { get; } = count;
    public override void Resolve(Game g, int p, Target t) { }
}

/// <summary>対象の自分のユニットの攻撃 +N（相手のターン終了時まで）。鼓舞</summary>
public sealed class BuffTarget(int atk) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
        => g.AddBuff(g.At(p, t.Row, t.Col)!, atk);
}

/// <summary>対象の自分のユニットを、ずっと +N/+N。鍛錬</summary>
public sealed class GrowTarget(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.At(p, t.Row, t.Col)!;
        g.GrowUnit(u, amount);
    }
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

/// <summary>場にある間（相手のターン終了時まで）、自分の本体が受けるダメージを1回ごとに N 減らす。守りの結界</summary>
/// <summary>場にある間、自分のユニットが受けるダメージを1回ごとに N 減らす（処理は Game.Hurt と戦闘のダメージ）</summary>
public sealed class ShieldUnitsWhileOnField(int amount) : SpellEffect
{
    public int Amount => amount;
    public override void Resolve(Game g, int p, Target t) { }
}

public sealed class ShieldWhileOnField(int amount) : SpellEffect
{
    public int Amount { get; } = amount;
    public override void Resolve(Game g, int p, Target t) { }
}

/// <summary>自分のユニット1体をずっと +N/+N。それの元のコストが maxCost 以下なら、カードを1枚引く。特訓</summary>
public sealed class DrillTarget(int amount, int maxCost) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.At(p, t.Row, t.Col)!;
        g.GrowUnit(u, amount);
        if (u.Card.Cost <= maxCost) g.DrawCard(p);
    }
}

/// <summary>すべてのユニットを同時に破壊する（破壊された時に出るトークンは残る）。天変地異</summary>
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

// ---------------- 第二弾「陰謀と錬金」 ----------------

/// <summary>相手の本体に N ダメージ。自分の場に他のスペル1枚につき、さらに per ダメージ（合わせて1回）。大爆成</summary>
public sealed class FacePerOwnSpell(int damage, int per) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int n = damage + per * (g.OwnSpellsOnField(p) - 1);
        if (t.Kind == TargetKind.Slot) { g.DamageUnit(new Pos(1 - p, t.Row, t.Col), n); g.Refresh(); } // 相手のユニット
        else g.DamageEnemyFace(p, n);
    }
}

/// <summary>対象の相手のユニットに N ダメージ。自分の場に他のスペルが1枚以上あるなら、代わりに boosted ダメージ。腐食液</summary>
public sealed class DamageIfOwnSpell(int damage, int boosted) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        g.DamageUnit(new Pos(1 - p, t.Row, t.Col), g.OwnSpellsOnField(p) > 1 ? boosted : damage);
        g.Refresh();
    }
}

/// <summary>対象の相手のユニットに N ダメージ。自分の場に他のスペルが1枚以上あるなら、代わりに破壊する。腐食液</summary>
public sealed class DamageOrDestroyIfOwnSpell(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(1 - p, t.Row, t.Col);
        if (g.OwnSpellsOnField(p) > 1) g.Kill(pos);
        else g.DamageUnit(pos, damage);
        g.Refresh();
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

/// <summary>対象の相手の前衛は、相手のターン終了時まで攻撃できない（射撃と先制攻撃も。反撃はする）。霊薬の凍結</summary>
public sealed class FreezeTarget : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind == TargetKind.Slot && g.At(1 - p, t.Row, t.Col) is { } u) g.Freeze(u); // 相手の前衛がいなければ凍結はなし
    }
}

/// <summary>自分のライフを N 回復する（初期ライフまで）。霊薬</summary>
public sealed class HealOwnFace(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.HealFace(p, amount);
}

/// <summary>対象の自分のユニットのダメージをすべて取り除く。旧 膏薬（今は使っていない）</summary>
public sealed class HealTargetFully : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.At(p, t.Row, t.Col)!;
        g.Heal(u, u.MaxHp);
    }
}

/// <summary>対象の相手のユニットに N ダメージ。実際に減らした耐久（0未満にはしない）と同じだけ、自分のライフを回復する。吸魂</summary>
public sealed class Drain(int damage) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(1 - p, t.Row, t.Col);
        var u = g.At(pos)!;
        int before = Math.Max(0, u.Hp);
        g.Hurt(u, damage);
        int dealt = before - Math.Max(0, u.Hp);
        g.Refresh();
        g.HealFace(p, dealt);
    }
}

/// <summary>対象の場のスペルと同じカードを1枚、手札に加える。複製</summary>
public sealed class CopySpell : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.CopyToHand(p, g.Spells[t.Col].Card);

    /// <summary>今の評価は手札の枚数しか見ないので、複製は差し引き0で使われない。コピーするカードのコストで少しだけ価値を足す</summary>
    public override double AiValue(Game g, int p, Target t)
        => t.Kind == TargetKind.Spell && t.Col < g.Spells.Count ? 0.25 * g.Spells[t.Col].Card.Cost : 0;
}

/// <summary>対象の自分のユニットを、相手のターン終了時まで +atk/+0 し、キーワード能力を与える。毒塗り</summary>
public sealed class CoatTarget(int atk, Keyword keyword) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var u = g.At(p, t.Row, t.Col)!;
        if (atk != 0) g.AddBuff(u, atk);
        g.AddTempKeyword(u, keyword);
    }
}

/// <summary>対象の自分の空いている前衛にトークンを出す（対象なしなら何もしない）。緊急招集</summary>
public sealed class SummonToken(Card token) : SpellEffect
{
    public Card Token => token;

    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind != TargetKind.Slot) return;
        g.Summon(p, t.Row, t.Col, token);
        g.Refresh();
    }
}

// ---------------- 第三弾「信仰と略奪」（docs/expansion-03.md） ----------------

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
    /// <summary>常在効果（鬨の声）。ComputeAuras の中から呼ぶ</summary>
    public virtual void Continuous(Game g, int owner) { }
    public bool HasContinuous => GetType().GetMethod(nameof(Continuous))!.DeclaringType != typeof(Installation);
    /// <summary>読みのあるAIの盤面の評価に足す、この設置の価値（盤面に出ない分）</summary>
    public virtual double AiValue(Game g, int owner) => 0;
}

/// <summary>自分のターン終了時、手札が N 枚以下ならカードを1枚引く。修道院</summary>
public sealed class Monastery(int maxHand) : Installation
{
    public override void OnOwnerTurnEnd(Game g, int owner)
    {
        if (g.Hand[owner].Count <= maxHand) g.DrawCard(owner);
    }

    public override double AiValue(Game g, int owner) => 3.0; // この先の数ターンで引く分（手札1枚は 1.2）
}

/// <summary>自分のユニットが破壊されるたび祈りを1つ。N 個になったら、手札にカードを加えて、この設置を墓地に置く。大聖堂</summary>
public sealed class Cathedral(int need, Card reward) : Installation
{
    public Card Reward { get; } = reward;

    public override void OnAllyDeath(Game g, int owner, Unit victim)
    {
        if (++g.Marks[owner] < need) return;
        g.GiveCard(owner, Reward);
        g.RemoveInstallation(owner);
    }

    public override double AiValue(Game g, int owner) => 2.0 + 1.5 * g.Marks[owner]; // 大天使に近づくほど高い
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

/// <summary>すべてのユニットをずっと +1/+0 してから、それぞれの攻撃力と同じダメージ（同時。【禁呪】には効かない）。最後の審判</summary>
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

/// <summary>対象が相手の設置なら墓地に置く。自分のユニットなら、相手のターン終了時まで +N/+N。焼き討ち</summary>
public sealed class BurnInstallationOrGrow(int grow) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind == TargetKind.Spell) g.RemoveInstallation(1 - p);
        else if (g.At(p, t.Row, t.Col) is { } u) g.AddTempGrow(u, grow);
        g.Refresh();
    }
}

// ---------------- 第四弾「遊牧・城塞」（docs/expansion-04.md。候補23枚、数値は測定前の案） ----------------

/// <summary>対象の自分の前衛の両隣の列の空いている前衛に、トークンを1体ずつ出す。遠征（猟犬）</summary>
public sealed class FlankTokensAroundTarget(Card token) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind != TargetKind.Slot) return;
        g.Summon(p, Row.Front, t.Col - 1, token);
        g.Summon(p, Row.Front, t.Col + 1, token);
        g.Refresh();
    }
}

/// <summary>対象の相手のユニットを、トークンに変える（破壊ではない）。放牧（羊）</summary>
public sealed class TransformTarget(Card token) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.Transform(new Pos(1 - p, t.Row, t.Col), token);
}

/// <summary>手札をすべて捨て、捨てた枚数と同じだけ引く。荷下ろし</summary>
public sealed class DiscardHandRedraw : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int n = g.Hand[p].Count;
        foreach (var c in g.Hand[p].ToList()) g.Discard(p, c);
        for (int i = 0; i < n; i++) g.DrawCard(p);
    }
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

/// <summary>対象の自分のユニットを +A/+H（期限なし）。補強</summary>
public sealed class GrowOwnTarget(int atk, int hp) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.At(p, t.Row, t.Col) is { } u) g.GrowUnit(u, atk, hp);
        g.Refresh();
    }
}

/// <summary>このターン、自分のユニットは戦闘で攻撃力ではなく今の耐久力と同じダメージを与える（処理は Game.CombatDamage）。体当たり</summary>
public sealed class HpCombatThisTurn : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.HpCombatTurn[p] = g.Turn;

    // 評価は戦闘を読まないので、このターンに増える戦闘のダメージ（耐久が攻撃を上回る分）を足す。すでに使ったターンは0
    public override double AiValue(Game g, int p, Target t)
        => g.HpCombatTurn[p] == g.Turn ? 0
         : 0.5 * g.AllUnits().Where(x => x.Pos.Player == p && !x.Unit.Has(Keyword.Untargetable)).Sum(x => Math.Max(0, x.Unit.Hp - x.Unit.Atk)) - 1.0;
}
