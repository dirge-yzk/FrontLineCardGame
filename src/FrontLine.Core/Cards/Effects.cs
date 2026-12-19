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
                if (g.At(pl, row, c) is { } u && !u.Card.Has(Keyword.Untargetable)) // 【禁呪】には効かない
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
        foreach (var (pos, u) in g.AllUnits().ToList())
            if (g.At(pos) == u && !u.Card.Has(Keyword.Untargetable)) g.Kill(pos); // 【禁呪】には効かない
        g.Refresh();
    }
}
