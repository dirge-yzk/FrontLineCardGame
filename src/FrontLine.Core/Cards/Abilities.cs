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
    // 他の手札がなければ、何も捨てずにプレイできる（プレイできない状態は作らない）
    public override void BeforePlay(Game g, int p)
    {
        if (g.Hand[p].Count > 0) g.Discard(p, g.ChooseDiscard(p));
    }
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

/// <summary>前衛にいて、正面の相手の前衛の攻撃力が threshold 以上の間、攻撃 +N。巨人殺し</summary>
public sealed class GiantSlayer(int threshold, int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(1 - pos.Player, Row.Front, pos.Col) is { } e && e.Atk >= threshold)
            self.AddAura(amount);
    }
}

/// <summary>前衛にいる間、隣の列の自分の前衛1体につき +atk/+hp。密集歩兵</summary>
public sealed class Phalanx(int atk, int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return;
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

/// <summary>場にいる間、自分のターン開始時のマナ +N。補給兵・魔力炉</summary>
public sealed class Supply(int amount) : Ability
{
    public override int TurnStartMana(Game g, Unit self) => amount;
    public override double AiValue(Game g, Unit self, Pos pos) => amount;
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

/// <summary>破壊された時、その場所にトークンを出す（脱皮獣：1/1の抜け殻、不滅の卵：3/3の怪物）</summary>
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

/// <summary>破壊された時、相手の本体に N ダメージ。爆裂茸</summary>
public sealed class DeathFace(int damage) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos) => g.DamageEnemyFace(pos.Player, damage);
}

// ---------------- 第6弾 ----------------

/// <summary>正面が空いている前衛に出した時、カードを N 枚引く。先遣隊</summary>
public sealed class ScoutDraw(int count) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front || g.At(1 - pos.Player, Row.Front, pos.Col) is not null) return;
        for (int i = 0; i < count; i++) g.DrawCard(pos.Player);
    }
}

/// <summary>プレイした時、同じ列の相手の前衛と後衛を入れ替える（片方だけなら、もう一方の場所へ動かす）。小悪魔</summary>
public sealed class Breach : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int q = 1 - pos.Player, c = pos.Col;
        var f = g.At(q, Row.Front, c) is null ? null : g.Take(q, Row.Front, c);
        var b = g.At(q, Row.Rear, c) is null ? null : g.Take(q, Row.Rear, c);
        if (b is not null) g.Put(q, Row.Front, c, b);
        if (f is not null) g.Put(q, Row.Rear, c, f);
    }
}

/// <summary>戦闘で相手の本体にダメージを与えるたび、カードを N 枚引く。略奪者</summary>
public sealed class Plunder(int count) : Ability
{
    public override void OnCombatFaceDamage(Game g, Unit self, int controller)
    {
        for (int i = 0; i < count; i++) g.DrawCard(controller);
    }
}

/// <summary>前衛にプレイした時、正面のユニットに N ダメージ。鎧喰らい</summary>
public sealed class FacingDamageOnPlay(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(1 - pos.Player, Row.Front, pos.Col) is { } e)
            e.Hp -= damage; // 倒れたら、このあとの片付けで取り除く
    }
}

/// <summary>前衛に出した時、同じ列の後衛が空いていれば、そこにトークンを出す。弩兵隊</summary>
public sealed class RearToken(Card token) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(pos.Player, Row.Rear, pos.Col) is null)
            g.Put(pos.Player, Row.Rear, pos.Col, new Unit(token, token.Hp, pos.Player, g.Turn));
    }
}

/// <summary>後衛にいる間、自分の戦闘フェイズの初めに、隣の列の相手の前衛すべてに N ダメージ（射撃と同時。戦闘ダメージではない）。曲射兵</summary>
public sealed class Mortar(int damage) : Ability
{
    public override void OnOwnBattleStart(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Rear) return;
        int q = 1 - pos.Player;
        foreach (int c in new[] { pos.Col - 1, pos.Col + 1 })
            if (g.At(q, Row.Front, c) is { } e)
                g.QueueBattleDamage(e, damage);
    }
}

/// <summary>場にいる間、すべての前衛（両者）が受ける戦闘ダメージ +N。戦争の化身</summary>
public sealed class WarBeast(int amount) : Ability
{
    public override int FrontCombatDamageBonus => amount;
}

/// <summary>前衛にいて、正面に相手の前衛がいない間、攻撃 +N。破陣騎士</summary>
public sealed class Breaker(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(1 - pos.Player, Row.Front, pos.Col) is null)
            self.AddAura(amount);
    }
}

/// <summary>自分の本体がダメージを受けるたび、同じダメージを受ける。共生獣</summary>
public sealed class Symbiote : Ability
{
    public override void OnOwnerFaceDamaged(Game g, Unit self, int damage) => self.Hp -= damage;
}

// ---------------- 第7弾 ----------------

/// <summary>プレイした時、ほかのすべてのユニット（自分のも）に N ダメージ。地割れの巨獣</summary>
public sealed class Quake(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits().ToList())
            if (u != self) u.Hp -= damage;
    }
}

/// <summary>相手のユニット1体につきコスト -1。終焉の竜</summary>
public sealed class DiscountPerEnemyUnit : Ability
{
    public override int CostDelta(Game g, int p) => -g.CountUnits(1 - p);
}

/// <summary>自分のユニット1体につきコスト -1。英雄王</summary>
public sealed class DiscountPerOwnUnit : Ability
{
    public override int CostDelta(Game g, int p) => -g.CountUnits(p);
}

/// <summary>戦場のユニット（両者）1体につきコスト -1。天変地異（スペル）</summary>
public sealed class DiscountPerAnyUnit : Ability
{
    public override int CostDelta(Game g, int p) => -g.UnitCount();
}

/// <summary>プレイした時、相手のユニットすべてに N ダメージ。終焉の竜</summary>
public sealed class ScorchEnemies(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.UnitsOf(1 - pos.Player).ToList())
            u.Hp -= damage;
    }
}

/// <summary>プレイした時、ほかの自分のユニットすべてをずっと +N/+N。英雄王</summary>
public sealed class RallyAll(int amount) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.UnitsOf(pos.Player).ToList())
            if (u != self)
            {
                u.Grow += amount;
                u.Hp += amount;
            }
    }
}
