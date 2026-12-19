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
        int d = damage + (g.At(pos) is { } u && u.Card.HasKeywordAbility ? extra : 0);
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

/// <summary>対象の自分のユニットの攻撃 +N（場にある限り）。鼓舞</summary>
public sealed class BuffTarget(int atk) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
        => g.GrowUnit(g.At(p, t.Row, t.Col)!, atk, 0);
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
    /// <summary>相手が前衛にユニットをプレイした時（その OnPlay の後）。狡猾な罠</summary>
    public virtual void OnEnemyFrontPlayed(Game g, int owner, Unit u) { }
    /// <summary>持ち主のユニットが破壊された時（大聖堂）</summary>
    public virtual void OnAllyDeath(Game g, int owner, Unit victim) { }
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

/// <summary>対象が相手の設置なら墓地に置く。自分のユニットなら +A/+H（場にある限り）。焼き討ち</summary>
public sealed class BurnInstallationOrGrow(int atk, int hp) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (t.Kind == TargetKind.Spell) g.RemoveInstallation(1 - p);
        else if (g.At(p, t.Row, t.Col) is { } u) g.GrowUnit(u, atk, hp);
        g.Refresh();
    }
}

// ---------------- 第四弾「遊牧と城塞」（docs/expansion-04.md） ----------------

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

/// <summary>自分のユニットすべて（【禁呪】は除く）を +A/+H（場にある限り）。籠城</summary>
public sealed class GrowAllOwn(int atk, int hp) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.UnitsOf(p).ToList())
            if (!u.Has(Keyword.Untargetable)) g.GrowUnit(u, atk, hp);
        g.Refresh();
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

// ---------------- 第五弾「商会・貧民街」（docs/expansion-05.md。候補25枚、数値は測定前の案） ----------------

/// <summary>このターンのマナを N 増やす。金貨袋</summary>
public sealed class GainManaThisTurn(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t) => g.GainMana(p, amount);
}

/// <summary>【設置】自分のコスト min 以上のユニットのコストを N 減らす。大市場</summary>
public sealed class Market(int minCost, int amount) : Installation, ICostDiscount
{
    public int Discount(Card unit) => unit.Cost >= minCost ? amount : 0;

    // 手札で軽減を受けるユニット1枚につき少し（出したターンの分は、AI の続けて出す読みで見る）
    public override double AiValue(Game g, int owner)
        => 0.5 * g.Hand[owner].Count(c => c.Kind == CardKind.Unit && c.Cost >= minCost);
}

/// <summary>対象の相手のユニットを -A/-H（永続。攻撃力は0で止まる）。汚染水</summary>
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

// ---------------- 第六弾「道化と狂気」 ----------------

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

/// <summary>デッキのランダムな位置に、トークンを N 枚加える。事前準備</summary>
public sealed class ShuffleIntoDeck(Card card, int count) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        for (int i = 0; i < count; i++)
            g.Deck[p].Insert(g.Rng.Next(g.Deck[p].Count + 1), card);
        g.Events?.Add(new DeckChanged(p, g.Deck[p].Count));
    }
}

/// <summary>N 枚引き、手札からランダムに M 枚を相手の手札に加える。自分と相手のデッキを入れ替える（デッキ切れの回数は入れ替えない）。仮面舞踏会</summary>
public sealed class Masquerade(int draw, int give) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        int q = 1 - p;
        for (int i = 0; i < draw; i++) g.DrawCard(p);
        for (int i = 0; i < give && g.Hand[p].Count > 0; i++)
        {
            var c = g.Hand[p][g.Rng.Next(g.Hand[p].Count)];
            g.Hand[p].Remove(c);
            g.Events?.Add(new CardDiscarded(p, c));
            g.GiveCard(q, c);
        }
        var mine = g.Deck[p].ToList();
        g.Deck[p].Clear();
        g.Deck[p].AddRange(g.Deck[q]);
        g.Deck[q].Clear();
        g.Deck[q].AddRange(mine);
        g.Events?.Add(new DeckChanged(p, g.Deck[p].Count));
        g.Events?.Add(new DeckChanged(q, g.Deck[q].Count));
    }

    /// <summary>デッキを入れ替える分のデッキ切れの危険（自分の得と相手の損。引いた枚数と渡した枚数は、盤面の評価が手札で数える）</summary>
    public override double AiValue(Game g, int p, Target t)
    {
        int mine = Math.Max(0, g.Deck[p].Count - draw), theirs = g.Deck[1 - p].Count;
        double gain = FrontLine.Core.Ai.SearchAi.DeckOutRisk(g, theirs) - FrontLine.Core.Ai.SearchAi.DeckOutRisk(g, mine);
        return 2 * gain;
    }
}

// ---------------- 第七弾（docs/expansion-07.md。候補） ----------------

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

/// <summary>対象の相手のユニットと、そこから上下左右（同じ列の前衛と後衛、同じ段の隣の列）につながっている相手のユニットすべてに N ダメージ。【禁呪】には効かず、伝わらない。誘導電流</summary>
public sealed class ChainDamage(int damage) : SpellEffect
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
        foreach (var u in hit) g.Hurt(u, damage);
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

/// <summary>【設置】相手が前衛にユニットをプレイした時、そのユニットに N ダメージを与え、墓地に置かれる（【禁呪】のユニットでは働かない）。狡猾な罠</summary>
public sealed class CunningTrap(int damage) : Installation
{
    public override void OnEnemyFrontPlayed(Game g, int owner, Unit u)
    {
        if (u.Has(Keyword.Untargetable)) return;
        g.Hurt(u, damage);
        g.RemoveInstallation(owner);
    }

    public override double AiValue(Game g, int owner) => 2.0;
}

/// <summary>【設置】自分のターン終了時、中央の前衛が空いていれば、そこにトークンを出す。量産工場</summary>
public sealed class Factory(Card token) : Installation
{
    public Card Token { get; } = token;

    public override void OnOwnerTurnEnd(Game g, int owner) => g.Summon(owner, Row.Front, 0, Token);

    public override double AiValue(Game g, int owner) => g.At(owner, Row.Front, 0) is null ? 3.0 : 2.0;
}

/// <summary>対象の自分のユニットを破壊し、その耐久力を X として、このターンのマナを +X し、自分のライフを X 回復する。森へ還す</summary>
public sealed class ReturnToForest : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        var pos = new Pos(p, t.Row, t.Col);
        int x = Math.Max(0, g.At(pos)!.Hp);
        g.Kill(pos);
        g.Refresh();
        g.GainMana(p, x);
        g.HealFace(p, x);
    }
}

/// <summary>すべてのユニットを -N/-N する（【禁呪】には効かない）。蝗害</summary>
public sealed class WeakenAllUnits(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        foreach (var (_, u) in g.AllUnits().ToList())
            if (!u.Has(Keyword.Untargetable)) g.Weaken(u, amount, amount);
        g.Refresh();
    }
}

/// <summary>対象の自分のユニットに【成長:N】を与える。森の祝福</summary>
public sealed class GrantGrowthTarget(int amount) : SpellEffect
{
    public override void Resolve(Game g, int p, Target t)
    {
        if (g.At(p, t.Row, t.Col) is { } u) g.GrantGrowth(u, amount);
    }
}
