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
        foreach (int c in withSameCol ? g.Neighbors(pos.Col).Append(pos.Col) : g.Neighbors(pos.Col))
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
        foreach (int c in g.Neighbors(pos.Col)) // 伍長自身はどこにいてもよい
            g.At(pos.Player, Row.Front, c)?.AddAura(amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
    {
        int n = g.Neighbors(pos.Col).Count(c => g.At(pos.Player, Row.Front, c) is not null);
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
        if (g.Neighbors(pos.Col).All(c => g.At(pos.Player, Row.Front, c) is null))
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
            foreach (int c in g.Neighbors(pos.Col))
                if (g.At(pos.Player, (Row)r, c) is not null) k++;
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
        foreach (int c in g.Neighbors(pos.Col).Append(pos.Col)) // 同じ列と隣の列（散棘蜥と同じ範囲）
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
        foreach (var (r, c) in g.Neighbors(pos.Col).Select(c => (Row.Front, c)).Append((Row.Rear, pos.Col)))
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
        foreach (int c in g.Neighbors(pos.Col))
            g.At(q, Row.Front, c)?.AddAuraHold();
    }
}

// ---------------- 第四弾「遊牧と城塞」（docs/expansion-04.md） ----------------

/// <summary>プレイした時、両隣の列の空いている前衛にトークンを1体ずつ出す。牧童（猟犬）</summary>
public sealed class FlankTokensOnPlay(Card token) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (int c in g.Neighbors(pos.Col))
            g.Summon(pos.Player, Row.Front, c, token);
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
        foreach (int c in g.Neighbors(pos.Col).Append(pos.Col))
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

/// <summary>プレイした時、自分の手札が N 枚になるまで引く。大商人</summary>
public sealed class DrawUpToOnPlay(int hand) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int p = pos.Player;
        for (int n = g.Hand[p].Count; n < hand && !g.IsOver; n++) g.DrawCard(p);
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

/// <summary>自分のライフ1点につき -1/-1。疫病神（ライフ20以上なら 0/0 で破壊される）</summary>
public sealed class ShrinkPerOwnLife : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        int l = Math.Max(0, g.Life[pos.Player]);
        if (l > 0) self.AddAura(-l, -l);
    }

    // SearchAi.UnitValue はオーラの攻撃を数えない（印刷の 20 に見える）ので、縮んだ分の攻撃をここで引く
    public override double AiValue(Game g, Unit self, Pos pos)
        => -(Math.Max(0, self.Card.Atk + self.Grow + self.Bonus) - self.Atk) * Ai.AiWeights.Default.Atk;
}

/// <summary>前衛にプレイした時、正面のユニットを -A/-H する（永続。攻撃力は0で止まる）。吹矢使い</summary>
public sealed class FacingWeakenOnPlay(int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.At(1 - pos.Player, Row.Front, pos.Col) is { } e)
            g.Weaken(e, atk, hp); // 倒れたら、このあとの片付けで取り除く
    }
}

/// <summary>プレイした時、このターンのマナを N 増やす。金庫番</summary>
public sealed class GainManaOnPlay(int amount) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos) => g.GainMana(pos.Player, amount);
}

// ---------------- 第六弾「道化と狂気」 ----------------

/// <summary>前衛にプレイした時、正面の相手の前衛と攻撃力を入れ替える（ずっと）。道化師</summary>
public sealed class SwapAtkWithFacing : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (pos.Row != Row.Front || g.At(1 - pos.Player, Row.Front, pos.Col) is not { } e) return;
        int a = self.Atk, b = e.Atk;
        if (a == b) return;
        g.GrowUnit(self, b - a, 0);
        g.GrowUnit(e, a - b, 0);
    }
}

/// <summary>1つ内側（列0に1つ近い列）の同じ段にいる自分のユニットの攻撃力で戦う。列0にいるか、いなければ0。腹話術師</summary>
public sealed class Ventriloquist : Ability
{
    private static Unit? Puppet(Game g, Unit self, Pos pos)
        => pos.Col == 0 ? null : g.At(pos.Player, pos.Row, pos.Col - Math.Sign(pos.Col)) is { } v && v != self ? v : null;

    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (Puppet(g, self, pos) is { } v) self.AddAura(v.Atk);
    }

    public override double AiValue(Game g, Unit self, Pos pos) => (Puppet(g, self, pos)?.Atk ?? 0) * Ai.AiWeights.Default.Atk;
}

/// <summary>攻撃した後、列0から遠い方の隣の列の同じところへ移る（列0にいるとき、埋まっているときは移らない）。玉乗り</summary>
public sealed class MoveOutwardAfterAttack : Ability
{
    public override void OnAfterAttack(Game g, Unit self, Pos pos)
    {
        if (pos.Col == 0) return;
        int nc = pos.Col + Math.Sign(pos.Col);
        if (g.At(pos.Player, pos.Row, nc) is not null) return;
        g.Put(pos.Player, pos.Row, nc, g.Take(pos.Player, pos.Row, pos.Col));
        g.Refresh();
    }
}

/// <summary>列0から1列離れるごとに +1/+0（最大 +max）。綱渡り</summary>
public sealed class AtkPerColumnDistance(int max) : Ability
{
    private int Bonus(Pos pos) => Math.Min(max, Math.Abs(pos.Col));
    public override void Continuous(Game g, Unit self, Pos pos) => self.AddAura(Bonus(pos));
    public override double AiValue(Game g, Unit self, Pos pos) => Bonus(pos) * Ai.AiWeights.Default.Atk;
}

/// <summary>攻撃した後、正面の相手の前衛が空いていれば、そこへ移り、相手のユニットになる（持ち主は変わらない）。妖刀</summary>
public sealed class DefectAfterAttack : Ability
{
    public override void OnAfterAttack(Game g, Unit self, Pos pos)
    {
        int q = 1 - pos.Player;
        if (g.At(q, Row.Front, pos.Col) is not null) return;
        g.Put(q, Row.Front, pos.Col, g.Take(pos.Player, pos.Row, pos.Col));
        g.Refresh();
    }
}

/// <summary>このユニットが受けたダメージを、今いる側のプレイヤーも受ける。生き人形</summary>
public sealed class LinkedDamage : Ability
{
    public override bool LinksDamageToSide => true;
}

/// <summary>後衛から前衛に移った時、相手プレイヤーに N ダメージを与え、このユニットを破壊する。人間大砲</summary>
public sealed class CannonOnAdvance(int damage) : Ability
{
    public override void OnAdvance(Game g, Unit self)
    {
        foreach (var (pos, u) in g.AllUnits())
            if (u == self)
            {
                g.DamageEnemyFace(pos.Player, damage);
                g.Kill(pos);
                g.Refresh();
                return;
            }
    }

    public override double AiValue(Game g, Unit self, Pos pos) => pos.Row == Row.Rear ? damage * 0.5 : 0;
}

/// <summary>正面の相手の前衛を飛び越えて、同じ列の相手の後衛を攻撃する（いなければ本体）。軽業師</summary>
public sealed class Vault : Ability
{
    public override bool Vaults => true;
}

/// <summary>持ち主の場で破壊された時、相手の同じ列の空いているところ（前衛、埋まっていれば後衛）に出て、相手のユニットになる。不死の棺</summary>
public sealed class DefectOnDeath : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        if (pos.Player != self.Owner) return; // 相手の場で破壊されたときは、そのまま持ち主の墓地へ
        var grave = g.Grave[self.Owner];
        if (grave.Count == 0 || grave[^1] != self.Card) return; // 【撤退】で手札に戻ったときなど
        int q = 1 - pos.Player;
        Row? row = g.At(q, Row.Front, pos.Col) is null ? Row.Front : g.At(q, Row.Rear, pos.Col) is null ? Row.Rear : null;
        if (row is not Row r) return;
        grave.RemoveAt(grave.Count - 1);
        g.Put(q, r, pos.Col, new Unit(self.Card, self.Card.Hp, self.Owner, g.Turn));
    }

    public override double AiValue(Game g, Unit self, Pos pos) => pos.Player == self.Owner ? -2.0 : 0;
}

/// <summary>このゲームのターン数が各しきい値以上なら、それぞれ +1/+1。時の番人</summary>
public sealed class GrowWithTurns(params int[] turns) : Ability
{
    private int N(Game g) => turns.Count(t => g.Turn >= t);
    public override void Continuous(Game g, Unit self, Pos pos) { int n = N(g); if (n > 0) self.AddAura(n, n); }
    public override double AiValue(Game g, Unit self, Pos pos) => N(g) * Ai.AiWeights.Default.Atk;
}

/// <summary>場にいる間、すべてのユニットは【貫通】を持つ。虚空</summary>
public sealed class AllTrample : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits()) u.AddAuraKeywords(Keyword.Trample);
    }
}

/// <summary>ユニットと戦う時、相手の耐久力と同じ攻撃力で戦う。異界の捕食者</summary>
public sealed class MatchHp : Ability
{
    public override bool MatchesHp => true;
    public override double AiValue(Game g, Unit self, Pos pos) => 1.5;
}

/// <summary>プレイした時、攻撃力を場で最も高い攻撃力に、耐久力を場で最も高い耐久力にする（自分のユニットも数える）。落とし子</summary>
public sealed class CopyHighestStats : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int a = self.Atk, h = self.Hp;
        foreach (var (_, u) in g.AllUnits())
        {
            a = Math.Max(a, u.Atk);
            h = Math.Max(h, u.Hp);
        }
        if (a != self.Atk || h != self.Hp) g.GrowUnit(self, a - self.Atk, h - self.Hp);
    }
}

/// <summary>場にいる間、すべてのユニットの攻撃力は耐久力（受けているダメージを引いた残り）を超えない。深海の王</summary>
public sealed class CapAtkByHp : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits()) u.AddAuraCap();
    }

    // AI の UnitValue は上限を見ないので、抑えた分をここで数える（相手のユニットは得、自分のユニットは損）
    public override double AiValue(Game g, Unit self, Pos pos)
    {
        double v = 0;
        foreach (var (p2, u) in g.AllUnits())
        {
            int red = Math.Max(0, Math.Max(0, u.Card.Atk + u.Grow + u.Bonus) - u.Hp);
            v += p2.Player == pos.Player ? -red : red;
        }
        return v * Ai.AiWeights.Default.Atk;
    }
}

/// <summary>場にいる間、カードの効果の「隣の列」「両隣の列」は、すべての列を指す（置ける列・移る先は変わらない）。時空の神</summary>
public sealed class AllColumnsAdjacent : Ability
{
    public override bool MakesAllAdjacent => true;
}

/// <summary>コストがこのゲームのターン数（両者の合計）だけ少ない（最低1）。cost はカードのコスト。眠れる神</summary>
public sealed class CheaperPerTurn(int cost) : Ability
{
    public override int CostDelta(Game g, int p) => -Math.Min(g.Turn, cost - 1);
}

/// <summary>場にいる間、他のユニットすべてを -N/-0。眠れる神</summary>
public sealed class WeakenOthers(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits())
            if (u != self) u.AddAura(-amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
    {
        double v = 0;
        foreach (var (p2, u) in g.AllUnits())
        {
            if (u == self) continue;
            int red = Math.Min(amount, Math.Max(0, u.Card.Atk + u.Grow + u.Bonus));
            v += p2.Player == pos.Player ? -red : red;
        }
        return v * Ai.AiWeights.Default.Atk;
    }
}

/// <summary>ダメージを受けない。持ち主（置かれた側）のターン終了時に破壊され、預かったユニットを同じ場所に出す。時空装置</summary>
public sealed class ChronoDevice : Ability
{
    public override bool TakesNoDamage => true;

    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (active == pos.Player && g.At(pos) == self) g.Kill(pos);
    }

    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        // 戻ったユニットは新しく出たものとして扱う（ダメージ・強化はなくなり、プレイした時の効果は働かない）
        if (self.Held is { } card && g.At(pos) is null)
            g.Put(pos.Player, pos.Row, pos.Col, new Unit(card, card.Hp, self.HeldOwner, g.Turn));
    }
}
