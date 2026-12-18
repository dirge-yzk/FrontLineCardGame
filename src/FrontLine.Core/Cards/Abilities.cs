using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards.Abilities;

// ユニットの能力。1クラス1能力。数値は引数で受け取り、同じ能力を違う数値のカードで使い回せるようにする。
// 戦闘そのものにかかわる能力（射撃・先制攻撃・貫通・速攻・直接攻撃・猛毒・撤退）は Keyword で表す。

// ---------------- プレイ ----------------

/// <summary>プレイした時、カードを N 枚引く（ドロー兵）</summary>
public sealed class DrawOnPlay(int count) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        for (int i = 0; i < count; i++) g.DrawCard(pos.Player);
    }
}

/// <summary>プレイするとき、ほかの手札を1枚捨てる（捨てられないとプレイできない）。狂獣</summary>
public sealed class DiscardOnPlay : Ability
{
    public override bool CanPlay(Game g, int p) => g.Hand[p].Count >= 2;
    public override void BeforePlay(Game g, int p) => g.Discard(p, g.ChooseDiscard(p));
}

/// <summary>プレイした時、隣の列（両方）の相手の前衛すべてに N ダメージ。投槍兵</summary>
public sealed class Javelin(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int q = 1 - pos.Player;
        foreach (int c in new[] { pos.Col - 1, pos.Col + 1 })
            if (g.At(q, Row.Front, c) is { } e)
                e.Hp -= damage; // 倒れたユニットは、このあとの片付けで取り除く
    }
}

/// <summary>相手のユニットが自分より多いとき、コスト -N。伏兵</summary>
public sealed class Ambush(int discount) : Ability
{
    public override int CostDelta(Game g, int p) => g.CountUnits(1 - p) > g.CountUnits(p) ? -discount : 0;
}

/// <summary>自分のユニットがいなければ、コスト -N。孤高の騎士</summary>
public sealed class Lone(int discount) : Ability
{
    public override int CostDelta(Game g, int p) => g.CountUnits(p) == 0 ? -discount : 0;
}

// ---------------- 常在効果 ----------------

/// <summary>前衛にいる間、隣の列の自分の前衛の攻撃 +N。隊長</summary>
public sealed class Captain(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return;
        g.At(pos.Player, Row.Front, pos.Col - 1)?.AddAura(amount);
        g.At(pos.Player, Row.Front, pos.Col + 1)?.AddAura(amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return 0;
        int n = (g.At(pos.Player, Row.Front, pos.Col - 1) is null ? 0 : 1) + (g.At(pos.Player, Row.Front, pos.Col + 1) is null ? 0 : 1);
        return 0.5 * n;
    }
}

/// <summary>前衛にいる間、ほかの自分の前衛すべての攻撃 +N。将軍</summary>
public sealed class General(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return;
        for (int c = g.MinCol; c <= g.MaxCol; c++)
            if (c != pos.Col) g.At(pos.Player, Row.Front, c)?.AddAura(amount);
    }
}

/// <summary>隣の列に自分の前衛がいなければ攻撃 +N（後衛にいても働く）。一匹狼</summary>
public sealed class LoneWolf(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.At(pos.Player, Row.Front, pos.Col - 1) is null && g.At(pos.Player, Row.Front, pos.Col + 1) is null)
            self.AddAura(amount);
    }
}

/// <summary>前衛にいて正面に相手の前衛がいる間、攻撃 +N。破城槌</summary>
public sealed class Ram(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(1 - pos.Player, Row.Front, pos.Col) is not null)
            self.AddAura(amount);
    }
}

/// <summary>前衛にいて、正面の相手の前衛の元の攻撃が threshold 以上なら攻撃 +N。巨人殺し</summary>
public sealed class GiantSlayer(int threshold, int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(1 - pos.Player, Row.Front, pos.Col) is { } e && e.Card.Atk >= threshold)
            self.AddAura(amount);
    }
}

/// <summary>隣の列の自分の前衛1体につき +atk/+hp（後衛にいても働く）。密集歩兵</summary>
public sealed class Phalanx(int atk, int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        int k = (g.At(pos.Player, Row.Front, pos.Col - 1) is null ? 0 : 1) + (g.At(pos.Player, Row.Front, pos.Col + 1) is null ? 0 : 1);
        self.AddAura(atk * k, hp * k);
    }
}

/// <summary>後衛にいる間、同じ列の自分の前衛の攻撃 +N。戦場指揮官</summary>
public sealed class Commander(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Rear) g.At(pos.Player, Row.Front, pos.Col)?.AddAura(amount);
    }
}

/// <summary>前衛にいる間、正面の相手の前衛の攻撃 -N。包囲兵</summary>
public sealed class Siege(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front) g.At(1 - pos.Player, Row.Front, pos.Col)?.AddAura(-amount);
    }
}

/// <summary>受けているダメージ1点につき攻撃 +1。狂戦士</summary>
public sealed class Berserk : Ability
{
    public override int DynamicAtk(Unit self) => Math.Max(0, self.MaxHp - self.Hp);
}

/// <summary>自分の戦闘の間だけ攻撃 +N。攻撃時+N</summary>
public sealed class Assault(int amount) : Ability
{
    public override int BattleAtkBonus => amount;
}

/// <summary>自分がスペルを使うたびに、ずっと +N/+N。見習い魔術師</summary>
public sealed class SpellGrow(int amount) : Ability
{
    public override void OnControllerCastSpell(Game g, Unit self)
    {
        self.Grow += amount;
        self.Hp += amount;
    }
}

/// <summary>場にいる間、自分のターン開始時のマナ +N。補給兵（今のプールにはいない）</summary>
public sealed class Supply(int amount) : Ability
{
    public override int TurnStartMana(Game g, Unit self) => amount;
    public override double AiValue(Game g, Unit self, Pos pos) => 1.0;
}

// ---------------- ターン終了と前進 ----------------

/// <summary>後衛にいる間、自分のターン終了時に、同じ列の自分の前衛のダメージを N 取り除く。軍医</summary>
public sealed class Medic(int amount) : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (pos.Row != Row.Rear || pos.Player != active) return;
        if (g.At(pos.Player, Row.Front, pos.Col) is { } f && f.Hp < f.MaxHp)
            f.Hp = Math.Min(f.MaxHp, f.Hp + amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
        => pos.Row == Row.Rear && g.At(pos.Player, Row.Front, pos.Col) is not null ? 0.8 : 0;
}

/// <summary>毎ターン終了時（両者のターン）に、ダメージを N 取り除く。粘体（再生）</summary>
public sealed class Regen(int amount) : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
        => self.Hp = Math.Min(self.MaxHp, self.Hp + amount);
}

/// <summary>前進した時、ずっと +N/+N。後詰兵</summary>
public sealed class Reinforce(int amount) : Ability
{
    public override void OnAdvance(Game g, Unit self)
    {
        self.Grow += amount;
        self.Hp += amount;
    }
}

// ---------------- 戦闘と破壊 ----------------

/// <summary>戦闘で相手のユニットを破壊するたび、ずっと +N/+N（自分も倒れたら育たない）。処刑獣</summary>
public sealed class Executioner(int amount) : Ability
{
    public override void OnCombatKill(Game g, Unit self, Unit victim)
    {
        self.Grow += amount;
        self.Hp += amount;
    }
}

/// <summary>破壊された時、その場所にトークンを出す（抜け殻：1/1、不滅の卵：3/3の怪物）</summary>
public sealed class LeaveToken(Card token) : Ability
{
    public Card Token { get; } = token;

    public override void OnDeath(Game g, Unit self, Pos pos)
        => g.Put(pos.Player, pos.Row, pos.Col, new Unit(Token, Token.Hp, pos.Player, g.Turn));
}

/// <summary>破壊された時、すべてのユニット（自分のも）に N ダメージ。災厄の獣</summary>
public sealed class Calamity(int damage) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        // 倒れたユニットは、呼び出し元の片付けで取り除く
        foreach (var (_, u) in g.AllUnits().ToList())
            u.Hp -= damage;
    }
}

/// <summary>破壊された時、相手の本体に N ダメージ。置き土産</summary>
public sealed class DeathFace(int damage) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        int pl = pos.Player, q = 1 - pl;
        int d = g.FaceDamage(q, damage);
        g.Life[q] -= d;
        g.Stats.FaceDamage[pl] += d;
        if (g.Life[q] <= 0) g.SetWinnerIfNone(pl);
    }
}
