using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards.Abilities;

// ユニットの能力。1クラス1能力。数値は引数で受け取り、同じ能力を違う数値のカードで使い回せるようにする。
// 戦闘そのものにかかわる能力（射撃・先制攻撃・貫通・速攻・道連れ・撤退）は Keyword で表す。

// ---------------- プレイ ----------------

/// <summary>プレイした時、他の手札からランダムに N 枚捨て、捨てた1枚につきずっと +A/+H。喰札鬼</summary>
public sealed class RandomDiscardGrow(int count, int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int n = g.DiscardRandom(pos.Player, count);
        if (n > 0) g.GrowUnit(self, atk * n, hp * n);
    }
}

/// <summary>プレイするとき、他の手札を count 枚選んで捨てる（足りなければある分だけ。手札が他になくてもプレイできる）</summary>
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
        foreach (int c in g.Neighbors(pos.Col)) // 切込隊長自身はどこにいてもよい
            g.At(pos.Player, Row.Front, c)?.AddAura(amount);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
    {
        int n = g.Neighbors(pos.Col).Count(c => g.At(pos.Player, Row.Front, c) is not null);
        return 0.5 * n;
    }
}

/// <summary>自分のユニットすべて（このユニット自身も含む）を +A/+H。将軍</summary>
public sealed class General(int atk, int hp) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        for (int r = 0; r < 2; r++)
            for (int c = g.MinCol; c <= g.MaxCol; c++)
                g.At(pos.Player, (Row)r, c)?.AddAura(atk, hp);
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

/// <summary>戦闘時、戦う相手の攻撃力が、このユニットの今の攻撃力（自分の強化も数える）以上なら、+N/+0（ずっと）。英雄</summary>
public sealed class GrowAgainstStronger(int amount) : Ability
{
    public override void OnFight(Game g, Unit self, Unit enemy, int atk, int hp)
    {
        if (atk >= self.Atk) g.GrowUnit(self, amount, 0);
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

/// <summary>自分のターン開始時、破壊される（マナと引く枚数は <see cref="Supply"/> で足す）。魔力の泉</summary>
public sealed class DieAtTurnStart : Ability
{
    public override void OnTurnStart(Game g, Unit self, Pos pos, int active)
    {
        if (active == pos.Player) g.Kill(pos);
    }
}

// ---------------- ターン終了と前進 ----------------

/// <summary>同じ列の他の自分のユニット（もう一方の段）は【成長:+0/+N】を持つ。軍医自身がどちらの段にいても効く。軍医</summary>
public sealed class Medic(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
        => g.ColumnMate(pos)?.AddAuraGrowth(new Growth(0, amount));
}

/// <summary>同じ列と隣の列（前衛・後衛）の、他の自分のユニットは【装甲:N】を持つ。城主</summary>
public sealed class ArmorAround(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (at, u) in g.UnitsOf(pos.Player))
            if (u != self && Math.Abs(at.Col - pos.Col) <= 1) u.AddAuraArmor(amount);
    }
}

/// <summary>前進時、+A/+H する。旗持ち・破城槌・滑走嘴</summary>
public sealed class GrowOnAdvance(int atk, int hp) : Ability
{
    public override void OnAdvance(Game g, Unit self) => g.GrowUnit(self, atk, hp);
}

/// <summary>今の耐久力が limit より大きい間、攻撃できない。limit 以下の間、+N/+0 し、キーワード能力を持つ（耐久力が戻れば、また攻撃できない）。氷牢</summary>
public sealed class SealedUntilHurt(int limit, int atk, Keyword keyword) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (self.Hp > limit) { self.AddAuraHold(); return; }
        self.AddAura(atk);
        self.AddAuraKeywords(keyword);
    }

    // 盤面の評価は常在効果の攻撃を数えないので、割れている分をここで足す
    public override double AiValue(Game g, Unit self, Pos pos) => self.Hp > limit ? 0 : atk * Ai.AiWeights.Default.Atk;
}

/// <summary>前進時、キーワード能力を得る。滑走嘴</summary>
public sealed class KeywordOnAdvance(Keyword keyword) : Ability
{
    public override void OnAdvance(Game g, Unit self) => g.GrantKeyword(self, keyword);
}

/// <summary>プレイ時、相手の設置を破壊する。破壊しなかった場合、【貫通】を得る。破城槌</summary>
public sealed class BreachOnPlay : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (!g.RemoveInstallation(1 - pos.Player)) g.GrantKeyword(self, Keyword.Trample);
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
    public override DeathStep DeathStep => DeathStep.SamePlace;
    public Card Token { get; } = token;

    public override void OnDeath(Game g, Unit self, Pos pos)
        => g.PutToken(pos.Player, pos.Row, pos.Col, Token);
}

/// <summary>破壊された時、すべてのユニット（自分のも）に N ダメージ。災厄の獣</summary>
public sealed class Calamity(int damage) : Ability
{
    public override DeathStep DeathStep => DeathStep.Damage;
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        // 倒れたユニットは、呼び出し元の片付けで取り除く
        g.HurtAll(g.AllUnits(), damage, self);
    }
}

/// <summary>破壊された時、相手の本体に N ダメージ。爆裂茸</summary>
public sealed class DeathFace(int damage) : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos) => g.DamageEnemyFace(pos.Player, damage);
}

// ---------------- 第6弾 ----------------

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

/// <summary>正面（同じ列の相手の前衛）のユニットを -N/-0（場にいる間）。鉄喰虫</summary>
public sealed class FacingWeakened(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
        => g.Facing(pos)?.AddAura(-amount);

    // 盤面の評価はオーラを数えないので、減らした分をここで数える
    public override double AiValue(Game g, Unit self, Pos pos)
        => g.Facing(pos) is { } e
            ? Math.Min(amount, e.PermanentAtk) * Ai.AiWeights.Default.Atk : 0;
}

/// <summary>プレイした時、同じ列の後衛が空いていれば、そこにトークンを出す（後衛に出したなら、自分がいるので出ない）。弩手部隊</summary>
public sealed class RearToken(Card token) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        g.PutToken(pos.Player, Row.Rear, pos.Col, token);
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

/// <summary>すべての前衛（両者。このユニット自身も含む）を +N/+0。戦鬼</summary>
public sealed class RallyFronts(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (at, u) in g.AllUnits())
            if (at.Row == Row.Front) u.AddAura(amount);
    }

    // 盤面の評価は常在効果を数えないので、前衛の数の差をここで数える
    public override double AiValue(Game g, Unit self, Pos pos)
        => amount * Ai.AiWeights.Default.Atk * g.AllUnits().Where(x => x.Pos.Row == Row.Front).Sum(x => x.Pos.Player == pos.Player ? 1 : -1);
}

/// <summary>前衛にいて、正面に相手の前衛がいない間、攻撃 +N。破陣騎士</summary>
public sealed class Breaker(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front && g.Facing(pos) is null)
            self.AddAura(amount);
    }
}

/// <summary>【成長:+0/+X】X は、このターンにこのユニットが受けたダメージ。共生獣</summary>
public sealed class GrowthByDamage : Ability
{
    public override Growth DynamicGrowth(Unit self) => new(0, self.DamagedThisTurn);
}

// ---------------- 第7弾 ----------------

/// <summary>プレイした時、すべてのユニット（自分のも、このユニット自身も）に N ダメージ。崩地蟲</summary>
public sealed class Quake(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        g.HurtAll(g.AllUnits(), damage, self);
    }
}

/// <summary>戦場のカード（両者のユニットとスペル）1枚につきコスト -1。焦土（スペル）</summary>
public sealed class DiscountPerCardOnField(int per = 1) : Ability
{
    public override int CostDelta(Game g, int p) => -per * (g.UnitCount() + g.Spells.Count);
}

/// <summary>プレイした時、（withFace なら相手プレイヤーと、）相手のユニットすべてに N ダメージ。殲滅竜・炎の踊子</summary>
public sealed class ScorchEnemies(int damage, bool withFace = false) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (withFace) g.DamageEnemyFace(pos.Player, damage);
        g.HurtAll(g.UnitsOf(1 - pos.Player), damage, self);
    }
}

/// <summary>プレイした時、自分のユニットすべて（このユニット自身も含む）をずっと +N/+N。皇帝</summary>
public sealed class RallyAll(int amount) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.UnitsOf(pos.Player).ToList())
            g.GrowUnit(u, amount);
    }
}

// ---------------- 拡張1「陰謀と錬金」 ----------------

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
        g.DrawCards(pos.Player, count);
    }
}

/// <summary>破壊された時（前衛でも後衛でも）、同じ列の相手の前衛に N ダメージ。死士</summary>
public sealed class DeathBlow(int damage) : Ability
{
    public override DeathStep DeathStep => DeathStep.Damage;
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        if (g.Facing(pos) is { } e) // 後衛で破壊されても、同じ列の相手の前衛に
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

/// <summary>同じ列の他の自分のユニットが破壊されるたび、ずっと +A/+H。簒奪者</summary>
public sealed class Usurp(int atk, int hp) : Ability
{
    public override void OnAllyDeath(Game g, Unit self, Pos pos, Unit victim)
    {
        if (g.LastKilledPos.Col == pos.Col) g.GrowUnit(self, atk, hp);
    }
}

/// <summary>プレイした時、他の自分のユニットすべてを同時に破壊し、その数だけずっと +A/+H。大悪魔</summary>
public sealed class Tyrant(int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        var others = g.UnitsOf(pos.Player).Where(x => x.Unit != self).ToList();
        g.KillTogether(others);
        if (others.Count > 0) g.GrowUnit(self, atk * others.Count, hp * others.Count);
    }
}

// ---------------- 拡張2「信仰と略奪」（docs/expansion-03.md） ----------------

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
        g.ColumnMate(pos)?.AddAuraKeywords(kw);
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

/// <summary>戦闘で相手のユニットを破壊するたび（相手のターンでも）、自分のライフを N 回復し、このユニットのダメージを N 取り除く。審問官</summary>
public sealed class HealOnCombatKill(int amount) : Ability
{
    public override void OnCombatKill(Game g, Unit self, Unit victim)
    {
        if (g.PosOf(self) is { } pos) g.HealFace(pos.Player, amount); // 奪われていれば、今いる側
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

/// <summary>プレイした時（後衛でもよい）、相手の設置を墓地に置く。なければ正面のユニットに N ダメージ。夜襲者</summary>
public sealed class RaidOnPlay(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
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
/// プレイした時（後衛でもよい）、正面の相手の前衛を破壊し、その今の攻撃力の分だけ +X/+0。海中の恐怖。
/// 正面にいなければ何もしない。【撤退】のユニットでも、破壊する前に数値を読むので奪える
/// </summary>
public sealed class Devour : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        var front = new Pos(1 - pos.Player, Row.Front, pos.Col);
        if (g.At(front) is not { } e) return;
        int atk = e.Atk;
        g.Kill(front);
        g.GrowUnit(self, atk, 0);
        g.Refresh();
    }
}

/// <summary>前衛にいる間、隣の列の相手の前衛は攻撃できない（両者のターンで）。大海魔</summary>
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

// ---------------- 拡張3「城塞と遊牧」（docs/expansion-04.md） ----------------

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
        if (g.ColumnMate(pos) is not null) self.AddAura(atk);
    }
}

/// <summary>同じ列（sameCol）と隣の列（adjCols）の、自分のユニット（このユニット自身も含む）を +A/+H。櫓</summary>
public sealed class ColumnAura(int atk, int hp, bool sameCol, bool adjCols) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (int c in g.Neighbors(pos.Col).Append(pos.Col))
        {
            if (c == pos.Col ? !sameCol : !adjCols) continue;
            for (int r = 0; r < 2; r++)
                g.At(pos.Player, (Row)r, c)?.AddAura(atk, hp); // 自分自身も含む
        }
    }
}

// ---------------- 拡張4「商会・貧民街」（docs/expansion-05.md。候補25枚、数値は測定前の案） ----------------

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

/// <summary>自分のライフ1点につき -1/-1。黒死（ライフ20以上なら 0/0 で破壊される）</summary>
public sealed class ShrinkPerOwnLife : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        int l = Math.Max(0, g.Life[pos.Player]);
        if (l > 0) self.AddAura(-l, -l);
    }

    // SearchAi.UnitValue はオーラの攻撃を数えない（印刷の 20 に見える）ので、縮んだ分の攻撃をここで引く
    public override double AiValue(Game g, Unit self, Pos pos)
        => -(self.PermanentAtk - self.Atk) * Ai.AiWeights.Default.Atk;
}

/// <summary>プレイした時（後衛でもよい）、正面のユニットを -A/-H する（永続。攻撃力は0で止まる）。吹矢使い</summary>
public sealed class FacingWeakenOnPlay(int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (g.Facing(pos) is { } e)
            g.Weaken(e, atk, hp); // 倒れたら、このあとの片付けで取り除く
    }
}

/// <summary>そのターンのプレイヤー（自分か相手）の残りのマナ1につき +1/+0（Game.ActiveMana。自分のターン終了時に0になる）。金庫番</summary>
public sealed class VaultKeeper : Ability
{
    public override bool WatchesMana => true;
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.ActiveMana > 0) self.AddAura(g.ActiveMana);
    }
}

// ---------------- 拡張5「狂気と道化」 ----------------

/// <summary>プレイした時（後衛でもよい）、正面の相手の前衛と攻撃力を入れ替える（ずっと）。道化師</summary>
public sealed class SwapAtkWithFacing : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (g.Facing(pos) is not { } e) return;
        int a = self.Atk, b = e.Atk;
        if (a == b) return;
        g.GrowUnit(self, b - self.UnclampedAtk, 0);
        g.GrowUnit(e, a - e.UnclampedAtk, 0);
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

/// <summary>自分のターン終了時、列0から遠い方の隣の列の同じところへ移る（列0にいるとき、埋まっているときは移らない）。玉乗り</summary>
public sealed class MoveOutwardAtTurnEnd : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (active == pos.Player) g.QueueMoveOutward(self);
    }
}

/// <summary>列0から1列離れるごとに +1/+0（最大 +max）。綱渡り</summary>
public sealed class AtkPerColumnDistance(int max) : Ability
{
    private int Bonus(Pos pos) => Math.Min(max, Math.Abs(pos.Col));
    public override void Continuous(Game g, Unit self, Pos pos) => self.AddAura(Bonus(pos));
    public override double AiValue(Game g, Unit self, Pos pos) => Bonus(pos) * Ai.AiWeights.Default.Atk;
}

/// <summary>攻撃した後、破壊される。攻撃しなかったターン（出したターンに正面が空いている時など）は残る。花火鼠</summary>
public sealed class DieAfterAttack : Ability
{
    // 攻撃後の効果は同時に起きるので、ここでは取り除かない（妖刀からは、まだそこにいるように見える）。戦闘の終わりにまとめて取り除く
    public override void OnAfterAttack(Game g, Unit self, Pos pos) => self.Hp = 0;
}

/// <summary>攻撃した後、正面の相手の前衛が空いていれば、そこへ移り、相手のユニットになる（持ち主は変わらない）。妖刀</summary>
public sealed class DefectAfterAttack : Ability
{
    public override void OnAfterAttack(Game g, Unit self, Pos pos)
    {
        int q = 1 - pos.Player;
        if (g.At(q, Row.Front, pos.Col) is not null) return;
        g.Put(q, Row.Front, pos.Col, g.Take(pos.Player, pos.Row, pos.Col));
    }
}

/// <summary>後衛から前衛に移った時、相手プレイヤーに N ダメージを与える。人間大砲</summary>
public sealed class CannonOnAdvance(int damage) : Ability
{
    public override void OnAdvance(Game g, Unit self)
    {
        if (g.PosOf(self) is not { } pos) return;
        g.DamageEnemyFace(pos.Player, damage);
        g.Refresh();
    }

    public override double AiValue(Game g, Unit self, Pos pos) => pos.Row == Row.Rear ? damage * 0.5 : 0;
}

/// <summary>自分の戦闘フェイズ開始時（前衛・後衛どちらでも）、同じ列の相手の後衛に N ダメージ（射撃と同時）。軽業師</summary>
public sealed class StrikeRear(int damage) : Ability
{
    public override void OnOwnBattleStart(Game g, Unit self, Pos pos)
    {
        if (g.At(1 - pos.Player, Row.Rear, pos.Col) is { } e) g.QueueBattleDamage(e, damage, self);
    }
}

/// <summary>破壊された時、相手（破壊された場所の側から見て）の手札に、このカードを1枚加える。復活の棺</summary>
public sealed class GiveCopyOnDeath : Ability
{
    public override void OnDeath(Game g, Unit self, Pos pos) => g.GiveCard(1 - pos.Player, self.Card);
    public override double AiValue(Game g, Unit self, Pos pos) => -1.0;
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

/// <summary>戦闘時、攻撃力が、戦う相手の今の耐久力と同じ値になる（元の値を決めるだけで、修正はその上に足す。次に戦うまでそのまま）。頂点捕食者</summary>
public sealed class AtkBecomesEnemyHp : Ability
{
    public override void OnFight(Game g, Unit self, Unit enemy, int atk, int hp) => g.SetStats(self, Math.Max(0, hp), null);
    public override double AiValue(Game g, Unit self, Pos pos) => 1.5;
}

/// <summary>プレイした時、攻撃力を場で最も高い攻撃力に、耐久力を場で最も高い耐久力にする（自分のユニットも数える。このユニット自身は元の値で数える）。付いているほかの修正はその上に足す。落とし子</summary>
public sealed class CopyHighestStats : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        int a = self.BaseAtk, h = self.BaseHp;
        foreach (var (_, u) in g.AllUnits())
        {
            if (u == self) continue;
            a = Math.Max(a, u.Atk);
            h = Math.Max(h, u.Hp);
        }
        g.SetStats(self, a, h);
    }
}

/// <summary>コストがこのゲームのターン数（両者の合計）だけ少ない（最低1）。cost はカードのコスト。眠れる神</summary>
public sealed class CheaperPerTurn(int cost) : Ability
{
    public override int CostDelta(Game g, int p) => -Math.Min(g.Turn, cost - 1);
}

/// <summary>場にいる間、すべてのユニット（このユニット自身も含む）を -N/-0。眠れる神</summary>
public sealed class WeakenAll(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits())
            u.AddAura(-amount); // 自分自身も含む
    }

    public override double AiValue(Game g, Unit self, Pos pos)
    {
        double v = 0;
        foreach (var (p2, u) in g.AllUnits())
        {
            int red = Math.Min(amount, u.PermanentAtk);
            v += p2.Player == pos.Player ? -red : red;
        }
        return v * Ai.AiWeights.Default.Atk;
    }
}


// ---------------- 拡張6（docs/expansion-07.md。候補） ----------------

/// <summary>【装甲:X】受けるダメージを X 軽減する（Game.Hurt と戦闘のダメージ）。巡回機・部品</summary>
public sealed class ArmorAbility(int amount) : Ability
{
    public override int Armor => amount;
    public override double AiValue(Game g, Unit self, Pos pos) => amount * FrontLine.Core.Ai.SearchAi.ArmorValue;
}

/// <summary>【成長:+A/+H】自分のターン終了時、+A/+H する（負なら減る）。処理は Game.EndTurn。幼虫・蜉蝣・仔熊・子蜘蛛・再生体</summary>
public sealed class GrowthAbility(int atk, int hp) : Ability
{
    public override Growth Growth => new(atk, hp);
}

/// <summary>正面（同じ列の相手の前衛）のユニットは【撤退】を持つ。排除装置</summary>
public sealed class FacingRetreats : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
        => g.Facing(pos)?.AddAuraKeywords(Keyword.Retreat);
}

/// <summary>自分のターン終了時、正面（同じ列の相手の前衛）にユニットがいれば、それを -A/-H し、自分を +A/+H する。吸血蛭</summary>
public sealed class Leech(int atk, int hp) : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (active != pos.Player || g.Facing(pos) is not { } e) return;
        g.Weaken(e, atk, hp);
        g.GrowUnit(self, atk, hp);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
        => g.Facing(pos) is not null ? 2.0 : 0.5;
}

/// <summary>自分のユニットすべては【成長:+N/+N】を、相手のユニットすべては【成長:-N/-N】を持つ（それぞれの側のターン終了時に働く）。妖精女王</summary>
public sealed class FairyQueen(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        foreach (var (at, u) in g.AllUnits())
        {
            int n = at.Player == pos.Player ? amount : -amount;
            u.AddAuraGrowth(new Growth(n, n));
        }
    }
}

// ---------------- 拡張7「灼熱と氷結」 ----------------

/// <summary>【燃焼:N】プレイ時、山札の上から N 枚を墓地に置く。ほかのプレイ時の効果より先に燃やす（山札の枚数を見る能力は、燃やした後の枚数で見る）ので、最初に並べる</summary>
public sealed class Burn(int count) : Ability
{
    public int Count => count;
    public override void OnPlay(Game g, Unit self, Pos pos) => g.Burn(pos.Player, count);

    // 燃やした後の盤面で呼ばれるので、今の山札に、燃やした分を足した枚数と比べる
    public override double AiValue(Game g, Unit self, Pos pos) => BurnLoss(g, g.Deck[pos.Player].Count + count, count);

    /// <summary>山札 deck 枚から count 枚を燃やす損（0以下）。この先に引く見込みの枚数を割り込んだ1枚につき Weight 点。
    /// 山札切れの負けは2ターン先より後に来るので、AI の読みには出ない。これがないと、AI が燃やしすぎて負ける</summary>
    internal static double BurnLoss(Game g, int deck, int count)
    {
        double need = Math.Max(Floor, (Horizon - g.Turn) / 2.0);
        double Short(int d) => Math.Max(0, need - d);
        return -Weight * (Short(Math.Max(0, deck - count)) - Short(deck));
    }
    private const double Weight = 4, Horizon = 30, Floor = 5; // 何通りか試して、燃焼のカードを入れた側の勝率が一番高かった組（2026-12-22）
}

/// <summary>プレイ時、自分の山札が limit 枚以下なら、相手に N ダメージ（燃やした後の枚数で見るので、<see cref="Burn"/> より後に並べる）。炎の踊子</summary>
public sealed class FaceDamageIfThinDeck(int damage, int limit) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (g.Deck[pos.Player].Count <= limit) g.DamageEnemyFace(pos.Player, damage);
    }
}

/// <summary>自分の山札が limit 枚以下の間、キーワード能力を持つ（後から減れば得て、増えれば失う）。不死鳥</summary>
public sealed class KeywordWhileThinDeck(int limit, Keyword keyword) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.Deck[pos.Player].Count <= limit) self.AddAuraKeywords(keyword);
    }
}

/// <summary>プレイ時、他のユニットすべて（両者）に【凍結】を付与し、1体につき、ずっと +N/+N。雪女</summary>
public sealed class FreezeOthersOnPlay(int grow) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        var others = g.AllUnits().Select(x => x.Unit).Where(u => u != self).ToList();
        foreach (var u in others) g.Freeze(u);
        if (others.Count > 0) g.GrowUnit(self, grow * others.Count);
    }
}

/// <summary>相手のターン開始時、隣の列の相手の前衛に【凍結】を付与する。氷雪竜</summary>
public sealed class FreezeAdjacentFronts : Ability
{
    public override void OnTurnStart(Game g, Unit self, Pos pos, int active)
    {
        if (active == pos.Player) return;
        foreach (int c in g.Neighbors(pos.Col))
            if (g.At(active, Row.Front, c) is { } u) g.Freeze(u);
    }
}

/// <summary>マナチャージに使うと、マナが N 増える。金貨袋</summary>
public sealed class ChargeFor(int mana) : Ability
{
    public override int ChargeMana => mana;
}

/// <summary>場にいる間、相手のスペルのコストを +N する（重なる）。蛮族</summary>
public sealed class EnemySpellTaxed(int n) : Ability
{
    public override int EnemySpellTax => n;
}

// ---------------- 拡張8「闇夜と狩人」（docs/expansion-09.md） ----------------

/// <summary>【夜(…)】を持たせる能力の印。Inside はテキストの括弧の中</summary>
public interface INightAbility
{
    string Inside { get; }
}

/// <summary>【夜(キーワード能力 +N/+0)】夜の間（<see cref="Game.IsNight"/>）、+N/+0 し、キーワード能力を持つ。狼憑き・針鼠・毒蛇</summary>
public sealed class AtNight(int atk, Keyword keyword = Keyword.None) : Ability, INightAbility
{
    public string Inside => string.Join(' ', KeywordHelp.All.Where(k => k.Flag != Keyword.None && keyword.HasFlag(k.Flag)).Select(k => k.Name).Concat(atk != 0 ? [$"+{atk}/+0"] : []));
    public override bool WatchesNight => true;
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (!g.IsNight(pos.Player)) return;
        self.AddAura(atk);
        self.AddAuraKeywords(keyword);
    }
}

/// <summary>【夜(破壊時、同じ場所にトークンを出す)】夜の間に破壊された時だけ。蝙蝠</summary>
public sealed class LeaveTokenAtNight(Card token) : Ability, INightAbility
{
    public string Inside => $"破壊時、同じ場所に{token.Atk}/{token.Hp}の{token.Name}を出す";
    public override DeathStep DeathStep => DeathStep.SamePlace;
    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        if (g.IsNight(pos.Player)) g.PutToken(pos.Player, pos.Row, pos.Col, token);
    }
}

/// <summary>相手のターンでも、プレイヤーに攻撃できる（攻撃対象の選び方は自分のターンと同じ。攻撃する相手のユニットがいなければプレイヤー）。人狼</summary>
public sealed class FaceAttackAnyTurn : Ability
{
    public override bool AttacksFaceAnyTurn => true;
}

/// <summary>【成長:+0/+X】X は、このターンにこのユニットが与えたダメージ（ユニットとプレイヤー）。吸血鬼</summary>
public sealed class GrowthByDamageDealt : Ability
{
    public override Growth DynamicGrowth(Unit self) => new(0, self.DealtThisTurn);
}

/// <summary>戦闘で破壊したユニットを消滅させる（相打ちでも。破壊時の効果も【道連れ】【撤退】も働かない）。祓魔師</summary>
public sealed class VanishCombatKills : Ability
{
    public override bool VanishesCombatKills => true;
}

/// <summary>戦闘で相手のユニットを破壊するたび（相手のターンでも）、カードを N 枚引く。熟練の狩人</summary>
public sealed class DrawOnCombatKill(int count) : Ability
{
    public override void OnCombatKill(Game g, Unit self, Unit victim)
    {
        if (g.PosOf(self) is { } pos) g.DrawCards(pos.Player, count);
    }
}

/// <summary>【夜(相手のユニットすべてを-N/-Nする)】夜の間だけ。夜が終われば元に戻る（受けたダメージは残る）。呪詛師</summary>
public sealed class WeakenEnemiesAtNight(int amount) : Ability, INightAbility
{
    public string Inside => $"相手のユニットすべてを-{amount}/-{amount}する";
    public override bool WatchesNight => true;
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (!g.IsNight(pos.Player)) return;
        foreach (var (_, u) in g.UnitsOf(1 - pos.Player)) u.AddAura(-amount, -amount);
    }
}

/// <summary>他のユニット（両者の）が破壊されるたび、+N/+N する。夜の王</summary>
public sealed class GrowOnAnyDeath(int amount) : Ability
{
    public override void OnUnitDeath(Game g, Unit self, Pos pos, Unit victim) => g.GrowUnit(self, amount);
}

/// <summary>自分のターンの間、攻撃されない。亡霊</summary>
public sealed class SafeOnOwnTurnAbility : Ability
{
    public override bool SafeOnOwnTurn => true;
}

/// <summary>相手のターン開始時、正面のユニットに N ダメージ。夜警</summary>
public sealed class HitFacingOnEnemyTurnStart(int damage) : Ability
{
    public override void OnTurnStart(Game g, Unit self, Pos pos, int active)
    {
        if (active != pos.Player && g.Facing(pos) is { } e) g.Hurt(e, damage, self);
    }
}

/// <summary>戦闘でダメージを与えたユニットに【凍結】を付与する（両者のターンで。相打ちでも）。鎖の狩人</summary>
public sealed class FreezeOnHit : Ability
{
    public override bool FreezesOnHit => true;
}

/// <summary>すべてのユニットの修正は無効になる（場にいる間。キーワード能力と「Xになる」は残る）。司祭</summary>
public sealed class NullifyModifiers : Ability
{
    public override bool NullifiesModifiers => true;
}
