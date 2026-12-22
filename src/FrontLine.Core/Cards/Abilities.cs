using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards.Abilities;

// ユニットの能力。1クラス1能力。数値は引数で受け取り、同じ能力を違う数値のカードで使い回せるようにする。
// 戦闘そのものにかかわる能力（射撃・先制攻撃・貫通・速攻・道連れ・撤退）は Keyword で表す。

// ---------------- プレイ ----------------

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
        foreach (int c in g.Neighbors(pos.Col)) // 切り込み隊長自身はどこにいてもよい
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

/// <summary>
/// 正面（同じ列の相手の前衛）の攻撃力が、このユニットの攻撃力以上の間、攻撃 +N。英雄。
/// 比べる自分の攻撃力は、今の攻撃力から、この能力の +N だけを除いた値（+N を数えると、付いたり外れたりを繰り返すため）
/// </summary>
public sealed class GiantSlayer(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.At(1 - pos.Player, Row.Front, pos.Col) is { } e && e.Atk >= self.AtkWithoutSelfAura) // 後衛にいても、同じ列の相手の前衛を見る
            self.AddSelfAura(amount);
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

/// <summary>持ち主のターン開始時に破壊され、そのターンのマナを +N し、draw 枚引く。delay 回目の自分のターンの開始時に割れる（1 なら次の自分のターン）。魔力の泉</summary>
public sealed class ManaWell(int mana, int draw = 0, int delay = 1) : Ability
{
    public override bool DiesAtTurnStart(Game g, Unit self) => g.Turn - self.Played >= 2 * delay;
    public override int BurstMana => mana;
    public override int BurstDraw => draw;
    public override double AiValue(Game g, Unit self, Pos pos) => mana + draw * Ai.SearchAi.CardValue;
}

// ---------------- ターン終了と前進 ----------------

/// <summary>同じ列の他の自分のユニット（もう一方の段）は【成長:+0/+N】を持つ。軍医自身がどちらの段にいても効く。軍医</summary>
public sealed class Medic(int amount) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
        => g.At(pos.Player, pos.Row == Row.Front ? Row.Rear : Row.Front, pos.Col)?.AddAuraGrowth(new Growth(0, amount));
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

/// <summary>前進した時、ずっと +N/+N。後詰兵</summary>
public sealed class Reinforce(int amount) : Ability
{
    public override void OnAdvance(Game g, Unit self)
    {
        g.GrowUnit(self, amount);
    }
}

/// <summary>前進時、+N/+0 する。破城槌・滑走嘴</summary>
public sealed class ChargeOnAdvance(int atk) : Ability
{
    public override void OnAdvance(Game g, Unit self) => g.GrowUnit(self, atk, 0);
}

/// <summary>【凍結】を持って場に出る（プレイした時、自分を凍結する。自分のターン終了時に解ける）。氷牢</summary>
public sealed class FrozenOnPlay : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        g.Freeze(self);
        g.Refresh();
    }
}

/// <summary>自分のターン開始時、自分を凍結する。今の耐久力が limit 以下なら、代わりに攻撃力が atk になる（ほかの修正はその上に足す）。氷牢</summary>
public sealed class RefreezeOrRage(int limit, int atk) : Ability
{
    public override void OnOwnTurnStart(Game g, Unit self)
    {
        if (self.Hp <= limit) g.SetStats(self, atk, null);
        else g.Freeze(self);
    }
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
        => g.At(1 - pos.Player, Row.Front, pos.Col)?.AddAura(-amount);

    // 盤面の評価はオーラを数えないので、減らした分をここで数える
    public override double AiValue(Game g, Unit self, Pos pos)
        => g.At(1 - pos.Player, Row.Front, pos.Col) is { } e
            ? Math.Min(amount, Math.Max(0, e.BaseAtk + e.Grow + e.Bonus)) * Ai.AiWeights.Default.Atk : 0;
}

/// <summary>プレイした時、同じ列の後衛が空いていれば、そこにトークンを出す（後衛に出したなら、自分がいるので出ない）。弩手部隊</summary>
public sealed class RearToken(Card token) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (g.At(pos.Player, Row.Rear, pos.Col) is null)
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

/// <summary>プレイした時、すべてのユニット（自分のも、このユニット自身も）に N ダメージ。崩地蟲</summary>
public sealed class Quake(int damage) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        foreach (var (_, u) in g.AllUnits().ToList())
            g.Hurt(u, damage, self);
    }
}

/// <summary>戦場のカード（両者のユニットとスペル）1枚につきコスト -1。焦土（スペル）</summary>
public sealed class DiscountPerCardOnField(int per = 1) : Ability
{
    public override int CostDelta(Game g, int p) => -per * (g.UnitCount() + g.Spells.Count);
}

/// <summary>プレイした時、（withFace なら相手プレイヤーと、）相手のユニットすべてに N ダメージ。殲滅竜・炎の踊り子</summary>
public sealed class ScorchEnemies(int damage, bool withFace = false) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (withFace) g.DamageEnemyFace(pos.Player, damage);
        foreach (var (_, u) in g.UnitsOf(1 - pos.Player).ToList())
            g.Hurt(u, damage, self);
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

/// <summary>自分の戦場にスペルがある間（【設置】も数える）、+N/+0。魔術師</summary>
public sealed class WhileOwnSpellOnField(int atk) : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (g.OwnSpellsOnField(pos.Player) > 0) self.AddAura(atk);
    }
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
        foreach (var (_, u) in others) u.Doomed = true;
        foreach (var (at, u) in others)
            if (g.At(at) == u) g.Kill(at);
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
        if (g.At(pos.Player, pos.Row == Row.Front ? Row.Rear : Row.Front, pos.Col) is not null) self.AddAura(atk);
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
        => -(Math.Max(0, self.BaseAtk + self.Grow + self.Bonus) - self.Atk) * Ai.AiWeights.Default.Atk;
}

/// <summary>プレイした時（後衛でもよい）、正面のユニットを -A/-H する（永続。攻撃力は0で止まる）。吹矢使い</summary>
public sealed class FacingWeakenOnPlay(int atk, int hp) : Ability
{
    public override void OnPlay(Game g, Unit self, Pos pos)
    {
        if (g.At(1 - pos.Player, Row.Front, pos.Col) is { } e)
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
        if (g.At(1 - pos.Player, Row.Front, pos.Col) is not { } e) return;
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

/// <summary>攻撃した後、破壊される。攻撃しなかったターン（出したターンに正面が空いている時など）は残る。花火鼠</summary>
public sealed class DieAfterAttack : Ability
{
    public override void OnAfterAttack(Game g, Unit self, Pos pos)
    {
        g.Kill(pos);
        g.Refresh();
    }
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

/// <summary>後衛から前衛に移った時、相手プレイヤーに N ダメージを与える。人間大砲</summary>
public sealed class CannonOnAdvance(int damage) : Ability
{
    public override void OnAdvance(Game g, Unit self)
    {
        foreach (var (pos, u) in g.AllUnits())
            if (u == self)
            {
                g.DamageEnemyFace(pos.Player, damage);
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

/// <summary>持ち主の場で破壊された時、相手の同じ列の空いているところ（前衛、埋まっていれば後衛）に出て、相手のユニットになる。復活の棺</summary>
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

/// <summary>ユニットと戦う時、相手の耐久力と同じ攻撃力で戦う。頂点捕食者</summary>
public sealed class MatchHp : Ability
{
    public override bool MatchesHp => true;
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
            int red = Math.Min(amount, Math.Max(0, u.BaseAtk + u.Grow + u.Bonus));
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
        => g.At(1 - pos.Player, Row.Front, pos.Col)?.AddAuraKeywords(Keyword.Retreat);
}

/// <summary>前衛にいる間、正面のユニットは攻撃できない。木霊</summary>
public sealed class HoldFacing : Ability
{
    public override void Continuous(Game g, Unit self, Pos pos)
    {
        if (pos.Row == Row.Front) g.At(1 - pos.Player, Row.Front, pos.Col)?.AddAuraHold();
    }
}

/// <summary>破壊時、両隣の列の空いている前衛にトークンを1体ずつ出す。母蜘蛛</summary>
public sealed class FlankTokensOnDeath(Card token) : Ability
{
    public Card Token { get; } = token;

    public override void OnDeath(Game g, Unit self, Pos pos)
    {
        // 自分は取り除かれた後なので、置ける列の判定（隣にユニットがいるか）は使わず、破壊された列の隣に直接出す
        foreach (int c in g.Neighbors(pos.Col))
            if (g.At(pos.Player, Row.Front, c) is null)
                g.Put(pos.Player, Row.Front, c, new Unit(Token, Token.Hp, pos.Player, g.Turn));
    }

    public override double AiValue(Game g, Unit self, Pos pos) => 1.5;
}

/// <summary>自分のターン終了時、正面（同じ列の相手の前衛）にユニットがいれば、それを -A/-H し、自分を +A/+H する。吸血蛭</summary>
public sealed class Leech(int atk, int hp) : Ability
{
    public override void OnTurnEnd(Game g, Unit self, Pos pos, int active)
    {
        if (active != pos.Player || g.At(1 - pos.Player, Row.Front, pos.Col) is not { } e) return;
        g.Weaken(e, atk, hp);
        g.GrowUnit(self, atk, hp);
    }

    public override double AiValue(Game g, Unit self, Pos pos)
        => g.At(1 - pos.Player, Row.Front, pos.Col) is not null ? 2.0 : 0.5;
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

// ---------------- 拡張7「氷と炎（仮）」 ----------------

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

/// <summary>プレイ時、自分の山札が limit 枚以下なら、相手に N ダメージ（燃やした後の枚数で見るので、<see cref="Burn"/> より後に並べる）。炎の踊り子</summary>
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

/// <summary>相手のプレイフェイズの終わりに、他の列の相手のユニットすべてに【凍結】を付与する。氷雪竜</summary>
public sealed class FreezeOtherColumns : Ability
{
    public override void OnPlayPhaseEnd(Game g, Unit self, Pos pos, int active)
    {
        if (active == pos.Player) return;
        foreach (var (at, u) in g.UnitsOf(active).ToList())
            if (at.Col != pos.Col) g.Freeze(u);
    }
}
