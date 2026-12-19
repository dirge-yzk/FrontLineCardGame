using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards.Abilities;

// ユニットの能力。1クラス1能力。数値は引数で受け取り、同じ能力を違う数値のカードで使い回せるようにする。
// 戦闘そのものにかかわる能力（射撃・先制攻撃・貫通・速攻・直接攻撃・道連れ・撤退）は Keyword で表す。

// ---------------- プレイ ----------------

/// <summary>プレイした時、カードを N 枚引く（ドロー兵）</summary>
public sealed class DrawOnPlay(int count) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        for (int i = 0; i < count; i++) g.DrawCard(pos.Player);
    }
}

/// <summary>プレイするとき、他の手札を count 枚捨てる（足りなければある分だけ。手札が他になくてもプレイできる）。喰札鬼</summary>
/// <summary>プレイした時、他の手札からランダムに N 枚捨て、捨てた1枚につきずっと +A/+H。喰札鬼</summary>
public sealed class RandomDiscardGrow(int count, int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int n = 0;
        for (; n < count && g.Hand[pos.Player].Count > 0; n++)
            g.Discard(pos.Player, g.Hand[pos.Player][g.Rng.Next(g.Hand[pos.Player].Count)]);
        if (n > 0) g.GrowUnit(self, atk * n, hp * n);
    }
}

public sealed class DiscardOnPlay(int count) : Ability
{
    public int Count => count;

    // 他の手札が足りなければ、ある分だけ捨てる（プレイできない状態は作らない）
    public override void BeforePlay(Game g, int p)
    {
        for (int i = 0; i < count && g.Hand[p].Count > 0; i++)
            g.Discard(p, g.ChooseDiscard(p));
    }
}

/// <summary>プレイした時、隣の列（両方）の相手の前衛すべてに N ダメージ。withSameCol なら同じ列も。散棘蜥</summary>
public sealed class Javelin(int damage, bool withSameCol = false) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int q = 1 - pos.Player;
        foreach (int c in withSameCol ? new[] { pos.Col - 1, pos.Col, pos.Col + 1 } : new[] { pos.Col - 1, pos.Col + 1 })
            if (g.At(q, Row.Front, c) is { } e)
                g.Hurt(e, damage, self); // 倒れたユニットは、このあとの片付けで取り除く
    }
}

/// <summary>他の自分のユニットがいない間、+atk/+hp。孤高の騎士</summary>
public sealed class Lone(int atk, int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.CountUnits(pos.Player) == 1) self.AddAura(atk, hp);
    }
}

// ---------------- 常在効果 ----------------

/// <summary>前衛にいる間、隣の列の自分の前衛の攻撃 +N。隊長</summary>
public sealed class Captain(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        g.At(pos.Player, Row.Front, pos.Col - 1)?.AddAura(amount); // 伍長自身はどこにいてもよい
        g.At(pos.Player, Row.Front, pos.Col + 1)?.AddAura(amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
    {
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

/// <summary>隣の列に自分の前衛がいなければ攻撃 +N（後衛にいても働く）。人狼</summary>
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

/// <summary>正面（同じ列の相手の前衛）の攻撃力が threshold 以上の間、攻撃 +N。英雄</summary>
public sealed class GiantSlayer(int threshold, int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.At(1 - pos.Player, Row.Front, pos.Col) is { } e && e.Atk >= threshold) // 後衛にいても、同じ列の相手の前衛を見る
            self.AddAura(amount);
    }
}

/// <summary>前衛にいる間、隣の列の自分の前衛1体につき +atk/+hp。密集歩兵</summary>
public sealed class Phalanx(int atk, int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        int k = 0; // 隣の列の自分のユニット（前衛・後衛とも）。方陣自身はどこにいてもよい
        for (int r = 0; r < 2; r++)
            k += (g.At(pos.Player, (Row)r, pos.Col - 1) is null ? 0 : 1) + (g.At(pos.Player, (Row)r, pos.Col + 1) is null ? 0 : 1);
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

/// <summary>受けているダメージ1点につき攻撃 +1。狂戦士</summary>
public sealed class Berserk : Ability
{
    public override int DynamicAtk(Unit self) => Math.Max(0, self.MaxHp - self.Hp);
}

/// <summary>相手の戦闘の間だけ攻撃 +N。針鼠</summary>
public sealed class Guard(int amount) : Ability
{
    public override int DefendAtkBonus => amount;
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
        g.GrowUnit(self, amount);
    }
}

/// <summary>場にいる間、自分のターン開始時のマナ +mana、引く枚数 +draw。補給兵</summary>
public sealed class Supply(int mana, int draw = 0) : Ability
{
    public override int TurnStartMana(Game g, Unit self) => mana;
    public override int TurnStartDraw(Game g, Unit self) => draw;
    public override double AiValue(Game g, Unit self, Pos pos) => mana + draw * Ai.SearchAi.CardValue;
}

/// <summary>持ち主のターン開始時に破壊され、そのターンのマナを +N する。delay 回目の自分のターンの開始時に割れる（1 なら次の自分のターン）。魔力の泉</summary>
public sealed class ManaWell(int mana, int delay = 1) : Ability
{
    public override bool DiesAtTurnStart(Game g, Unit self) => g.Turn - self.Played >= 2 * delay;
    public override int BurstMana => mana;
    public override double AiValue(Game g, Unit self, Pos pos) => mana;
}

// ---------------- ターン終了と前進 ----------------

/// <summary>後衛にいる間、自分のターン終了時に、同じ列の自分の前衛のダメージを N 取り除く。軍医</summary>
public sealed class Medic(int amount) : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (pos.Player != active) return;
        // 同じ列の、もう一方の段にいる自分のユニット（どこにいても効く）
        var other = pos.Row == Row.Front ? Row.Rear : Row.Front;
        if (g.At(pos.Player, other, pos.Col) is { } f && f.Hp < f.MaxHp)
            g.Heal(f, amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
        => g.At(pos.Player, pos.Row == Row.Front ? Row.Rear : Row.Front, pos.Col) is not null ? 0.8 : 0;
}

/// <summary>毎ターン終了時（両者のターン）に、ダメージを N 取り除く。粘体（再生）</summary>
public sealed class Regen(int amount) : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
        => g.Heal(self, amount);
}

/// <summary>前進した時、ずっと +N/+N。後詰兵</summary>
public sealed class Reinforce(int amount) : Ability
{
    public override void OnAdvance(Game g, Unit self)
    {
        g.GrowUnit(self, amount);
    }
}

// ---------------- 戦闘と破壊 ----------------

/// <summary>戦闘で相手のユニットを破壊するたび、ずっと +N/+N（自分も倒れたら育たない）。処刑人</summary>
public sealed class Executioner(int amount) : Ability
{
    public override void OnCombatKill(Game g, Unit self, Unit victim)
    {
        g.GrowUnit(self, amount);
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
            g.Hurt(u, damage, self);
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
        if (g.At(1 - pos.Player, Row.Front, pos.Col) is not null) return; // 後衛にプレイしても、同じ列の相手の前衛を見る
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

/// <summary>戦闘で相手の本体にダメージを与えるたび、カードを N 枚引く。旧 略奪者（今は使っていない）</summary>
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
            g.Hurt(e, damage, self); // 倒れたら、このあとの片付けで取り除く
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

/// <summary>後衛にいる間、自分の戦闘フェイズの初めに、同じ列と隣の列の相手の前衛すべてに N ダメージ（射撃と同時。戦闘ダメージではない）。投石機</summary>
public sealed class Mortar(int damage) : Ability
{
    public override void OnOwnBattleStart(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Rear) return;
        int q = 1 - pos.Player;
        foreach (int c in new[] { pos.Col - 1, pos.Col, pos.Col + 1 }) // 同じ列と隣の列（散棘蜥と同じ範囲）
            if (g.At(q, Row.Front, c) is { } e)
                g.QueueBattleDamage(e, damage, self);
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
    // 自分（持ち主）がダメージを受けるたび、このユニットのダメージを同じだけ取り除く。耐久が0以下になっても、ターン終了時に正なら生き残る
    public override void OnOwnerFaceDamaged(Game g, Unit self, int damage) => g.Heal(self, damage);
    public override bool DefersDeath => true;
}

// ---------------- 第7弾 ----------------

/// <summary>プレイした時、ほかのすべてのユニット（自分のも）に N ダメージ。地割れの巨獣</summary>
public sealed class Quake(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits().ToList())
            if (u != self) g.Hurt(u, damage, self);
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

/// <summary>プレイした時、相手のユニットすべてに N ダメージ。withFace なら相手プレイヤーにも N ダメージ。殲滅竜</summary>
public sealed class ScorchEnemies(int damage, bool withFace = false) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.UnitsOf(1 - pos.Player).ToList())
            g.Hurt(u, damage, self);
        if (withFace) g.DamageEnemyFace(pos.Player, damage);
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
                g.GrowUnit(u, amount);
            }
    }
}

// ---------------- 第二弾「陰謀と錬金」 ----------------

/// <summary>後衛にいる間、自分の戦闘フェイズの初めに、相手の本体に N ダメージ（戦闘の本体へのダメージと一緒に与える）。鷹匠</summary>
public sealed class Falconer(int damage) : Ability
{
    public override void OnOwnBattleStart(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Rear) g.QueueBattleFaceDamage(self, damage);
    }
}

/// <summary>前衛にいる間、同じ列の自分の後衛を +0/+N。大盾兵</summary>
public sealed class Bulwark(int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front) g.At(pos.Player, Row.Rear, pos.Col)?.AddAura(0, hp);
    }
}

/// <summary>前進しない。魔術師</summary>
public sealed class Arcanist : Ability
{
    public override bool NoAdvance => true;
}

/// <summary>破壊された時、カードを N 枚引く（場所の側のプレイヤーが引く）。密使</summary>
public sealed class DrawOnDeath(int count) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        for (int i = 0; i < count; i++) g.DrawCard(pos.Player);
    }
}

/// <summary>破壊された時（前衛でも後衛でも）、同じ列の相手の前衛に N ダメージ。死士</summary>
public sealed class DeathBlow(int damage) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        if (g.At(1 - pos.Player, Row.Front, pos.Col) is { } e) // 後衛で破壊されても、同じ列の相手の前衛に
            g.Hurt(e, damage, self); // 倒れたら、呼び出し元の片付けで取り除く
    }
}

/// <summary>同じ側の他のユニットが破壊されるたび、ずっと +N/+N。奸臣</summary>
public sealed class Schemer(int amount) : Ability
{
    public override void OnAllyDeath(Game g, Unit self, Pos pos, Unit victim) => g.GrowUnit(self, amount);
}

/// <summary>同じ側の他のユニットが破壊されるたび、相手の本体に N ダメージ。黒幕</summary>
public sealed class Mastermind(int damage) : Ability
{
    public override void OnAllyDeath(Game g, Unit self, Pos pos, Unit victim) => g.DamageEnemyFace(pos.Player, damage);
}

/// <summary>同じ列の他の自分のユニットが破壊されるたび、ずっと +N/+N。簒奪者</summary>
public sealed class Usurp(int amount) : Ability
{
    public override void OnAllyDeath(Game g, Unit self, Pos pos, Unit victim)
    {
        if (g.LastKilledPos.Col == pos.Col) g.GrowUnit(self, amount);
    }
}

/// <summary>プレイした時、他の自分のユニットすべてを破壊し、その数だけずっと +A/+H。暴君</summary>
public sealed class Tyrant(int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        var others = g.UnitsOf(pos.Player).Where(x => x.Unit != self).Select(x => x.Pos).ToList();
        foreach (var o in others)
            if (g.At(o) is not null) g.Kill(o);
        if (others.Count > 0) g.GrowUnit(self, atk * others.Count, hp * others.Count);
    }
}

// ---------------- 第三弾「信仰と略奪」（docs/expansion-03.md） ----------------

/// <summary>破壊された時、自分のライフを N 回復する。殉教者</summary>
public sealed class HealOnDeath(int amount) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos) => g.HealFace(pos.Player, amount);
}

/// <summary>同じ列のもう一方の段の自分のユニット（前衛にいれば後衛、後衛にいれば前衛）にキーワード能力を与える。聖歌隊（【先制攻撃】）</summary>
public sealed class GrantToColumn(Keyword kw) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        var other = pos.Row == Row.Front ? Row.Rear : Row.Front;
        g.At(pos.Player, other, pos.Col)?.AddAuraKeywords(kw);
    }
}

/// <summary>後衛にいる間、キーワード能力を持つ。弓兵・射手（【先制攻撃】：後衛からの射撃を先に撃つ）</summary>
public sealed class KeywordInRear(Keyword kw) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Rear) self.AddAuraKeywords(kw);
    }
}

/// <summary>戦闘で相手のユニットを破壊するたび（相手のターンの反撃も）、自分のライフを N 回復し、このユニットのダメージを N 取り除く。異端審問官</summary>
public sealed class HealOnCombatKill(int amount) : Ability
{
    public override void OnCombatKill(Game g, Unit self, Unit victim)
    {
        g.HealFace(self.Owner, amount);
        g.Heal(self, amount);
    }
}

/// <summary>自分のライフが相手より少ない間、+N/+0 し、キーワード能力を得る。贖罪者（+2/+0、【貫通】）</summary>
public sealed class WhileBehind(int atk, Keyword kw) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.Life[pos.Player] >= g.Life[1 - pos.Player]) return;
        self.AddAura(atk);
        self.AddAuraKeywords(kw);
    }
}

/// <summary>前衛にプレイした時、相手の設置を墓地に置く。なければ正面のユニットに N ダメージ。夜襲者</summary>
public sealed class RaidOnPlay(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return;
        int q = 1 - pos.Player;
        if (g.RemoveInstallation(q)) return;
        if (g.At(q, Row.Front, pos.Col) is { } e)
            g.Hurt(e, damage, self); // 倒れたら、このあとの片付けで取り除く
    }
}

/// <summary>
/// （前衛・後衛どちらでも）自分の戦闘フェイズの初めに、同じ列の相手の前衛に N ダメージ、
/// その両隣の相手の前衛と、同じ列の相手の後衛に M ダメージ（同じ列の前衛がいなくても、まわりには撃つ）。艦砲
/// </summary>
public sealed class Broadside(int main, int splash) : Ability
{
    public override void OnOwnBattleStart(Game g, Unit self, Pos pos)
    {
        int q = 1 - pos.Player;
        if (g.At(q, Row.Front, pos.Col) is { } t) g.QueueBattleDamage(t, main, self);
        foreach (var (r, c) in new[] { (Row.Front, pos.Col - 1), (Row.Front, pos.Col + 1), (Row.Rear, pos.Col) })
            if (g.At(q, r, c) is { } n) g.QueueBattleDamage(n, splash, self);
    }
}

/// <summary>
/// 前衛にプレイした時、正面の相手の前衛を破壊し、その今の攻撃力と耐久力の分だけ +X/+Y。呑海獣。
/// 正面にいなければ何もしない。【撤退】のユニットでも、破壊する前に数値を読むので奪える
/// </summary>
public sealed class Devour : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return;
        var front = new Pos(1 - pos.Player, Row.Front, pos.Col);
        if (g.At(front) is not { } e) return;
        int atk = e.Atk, hp = Math.Max(0, e.Hp);
        g.Kill(front);
        g.GrowUnit(self, atk, hp);
        g.Refresh();
    }
}

/// <summary>前衛にいる間、隣の列の相手の前衛は攻撃できない（射撃・先制攻撃も。反撃はする）。大海魔</summary>
public sealed class Tentacles : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front) return;
        int q = 1 - pos.Player;
        g.At(q, Row.Front, pos.Col - 1)?.AddAuraHold();
        g.At(q, Row.Front, pos.Col + 1)?.AddAuraHold();
    }
}

// ---------------- 第四弾「遊牧・城塞」（docs/expansion-04.md） ----------------

/// <summary>プレイした時、両隣の列の空いている前衛にトークンを1体ずつ出す。牧童（猟犬）</summary>
public sealed class FlankTokensOnPlay(Card token) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        g.Summon(pos.Player, Row.Front, pos.Col - 1, token);
        g.Summon(pos.Player, Row.Front, pos.Col + 1, token);
    }
}

/// <summary>同じ列に他の自分のユニットがいる間 +N/+0。矢狭間</summary>
public sealed class WhileColumnShared(int atk) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.At(pos.Player, pos.Row == Row.Front ? Row.Rear : Row.Front, pos.Col) is not null) self.AddAura(atk);
    }
}

/// <summary>同じ列（sameCol）と隣の列（adjCols）の、他の自分のユニットを +A/+H。櫓・射楼・石垣・城主</summary>
public sealed class ColumnAura(int atk, int hp, bool sameCol, bool adjCols) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        for (int c = pos.Col - 1; c <= pos.Col + 1; c++)
        {
            if (c == pos.Col ? !sameCol : !adjCols) continue;
            for (int r = 0; r < 2; r++)
                if (g.At(pos.Player, (Row)r, c) is { } u && u != self) u.AddAura(atk, hp);
        }
    }
}

// ---------------- 第五弾「商会・貧民街」（docs/expansion-05.md。候補25枚、数値は測定前の案） ----------------

/// <summary>【維持コストX】自分のターン開始時、そのターンのマナを X 減らす（0より下がらない。Game.StartTurn）。剣客・傭兵頭</summary>
public sealed class Upkeep(int mana) : Ability
{
    public int Mana => mana;
    public override int TurnStartMana(Game g, Unit self) => -mana;
}

/// <summary>プレイした時、次の自分のターン開始時のマナを N 減らす。傭兵団</summary>
public sealed class NextTurnManaOnPlay(int mana) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos) => g.AddNextTurnMana(pos.Player, mana);
}

/// <summary>場にある限り、自分の手札のユニットのコストを N 減らす。問屋</summary>
public sealed class DiscountUnits(int amount) : Ability, ICostDiscount
{
    public int Discount(Card unit) => amount;
}

/// <summary>プレイした時、自分の手札が N 枚になるまで引く。大商人</summary>
public sealed class DrawUpToOnPlay(int hand) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int p = pos.Player;
        for (int n = g.Hand[p].Count; n < hand && !g.IsOver; n++) g.DrawCard(p);
    }
}

/// <summary>自分のライフが相手より少ない間、+A/+H。浮浪者</summary>
public sealed class WhileBehindStats(int atk, int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.Behind(pos.Player)) self.AddAura(atk, hp);
    }
}

/// <summary>プレイした時、自分のライフが相手より少ないなら N 枚引く。掏摸</summary>
public sealed class DrawIfBehindOnPlay(int count) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (!g.Behind(pos.Player)) return;
        for (int i = 0; i < count; i++) g.DrawCard(pos.Player);
    }
}

/// <summary>プレイした時、自分に N ダメージ。暴徒</summary>
public sealed class SelfDamageOnPlay(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        g.HurtFace(pos.Player, g.FaceDamage(pos.Player, damage));
        g.Refresh();
    }
}

/// <summary>自分のターン終了時、自分のライフが相手より少ないなら1枚引く。顔役</summary>
public sealed class DrawAtTurnEndIfBehind : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (active == pos.Player && g.Behind(pos.Player)) g.DrawCard(pos.Player);
    }
}

/// <summary>自分のライフ1点につき -1/-1。疫病神（ライフ20以上なら 0/0 で破壊される）</summary>
public sealed class ShrinkPerOwnLife : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        int l = Math.Max(0, g.Life[pos.Player]);
        if (l > 0) self.AddAura(-l, -l);
    }
}
