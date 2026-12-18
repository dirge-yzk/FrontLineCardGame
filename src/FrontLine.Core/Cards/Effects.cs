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
                if (g.At(pl, row, c) is not null)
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
        u.Grow += amount;
        u.Hp += amount;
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

/// <summary>対象の列と、その両隣の列の、自分の前衛が空いているところにトークンを出す（選んだ列 → 左 → 右）。軍勢</summary>
public sealed class SummonFrontLine(Card token) : SpellEffect
{
    public Card Token { get; } = token;

    public override void Resolve(Game g, int p, Target t)
    {
        foreach (int c in new[] { t.Col, t.Col - 1, t.Col + 1 })
            if (g.At(p, Row.Front, c) is null && g.IsLegalCol(c))
                g.Put(p, Row.Front, c, new Unit(Token, Token.Hp, p, g.Turn));
        g.Refresh();
    }
}

/// <summary>場にある間（相手のターン終了時まで）、自分の本体が受けるダメージを1回ごとに N 減らす。守りの結界</summary>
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
        u.Grow += amount;
        u.Hp += amount;
        if (u.Card.Cost <= maxCost) g.DrawCard(p);
    }
}

/// <summary>すべてのユニットを同時に破壊する（破壊された時に出るトークンは残る）。天変地異</summary>
public sealed class DestroyAllUnits : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (pos, u) in g.AllUnits().ToList())
            if (g.At(pos) == u) g.Kill(pos);
        g.Refresh();
    }
}
