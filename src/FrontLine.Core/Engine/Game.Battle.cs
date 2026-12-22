using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// 戦闘（2026-12-23）：両者のすべてのユニットが、それぞれ自分で攻撃対象を選んで攻撃する。反撃という処理はない。
// 先制攻撃ラウンド → 攻撃ラウンドの順で、ラウンドごとに、全員の攻撃を計算し終えてから、倒れたユニットをまとめて戦場から取り除く。相手のターンには、本体は攻撃しない（人狼を除く）
public sealed partial class Game
{
    /// <summary>戦闘のダメージ1つ分。Source のないもの（投石機などの効果のダメージ）は道連れ・処刑人の対象外。Killed は、Source が Target を戦闘で破壊した印</summary>
    private readonly record struct Hit(Unit Target, int Damage, Unit? Source, Unit? Origin = null, bool Killed = false);

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、射撃と同時に与えるダメージを足す。前衛のユニットだけを対象にできる</summary>
    public void QueueBattleDamage(Unit target, int damage, Unit? origin = null) => _hits.Add(new Hit(target, damage, null, origin));

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、相手の本体へのダメージを足す（戦闘の本体へのダメージと一緒に与える。結界で減る）。鷹匠</summary>
    public void QueueBattleFaceDamage(Unit origin, int damage) => _queuedFace.Add((origin, damage));
    private readonly List<(Unit, int)> _queuedFace = new();

    /// <summary>戦闘時の効果（<see cref="Ability.OnFight"/>）：このラウンドで攻撃するユニットと攻撃対象の組と、対象の値を先に決めてから起こす</summary>
    private void StartFights(int p, int stamp)
    {
        List<(Unit, Unit, int, int)>? fights = null; // 攻撃するユニット、攻撃対象と、その攻撃力・耐久力
        for (int k = 0; k < 2; k++)
            for (int r = 0; r < 2; r++)
                for (int c = _minCol; c <= _maxCol; c++)
                {
                    int pl = k == 0 ? p : 1 - p;
                    if (At(pl, (Row)r, c) is { Acting.HasFight: true } u && AttacksNow(u, (Row)r, stamp) && ChooseTarget(pl, (Row)r, c, u).Unit is { } e && !Unattackable(e, 1 - pl, p))
                        (fights ??= new()).Add((u, e, e.Atk, e.Hp));
                }
        if (fights is null) return;
        foreach (var (u, e, atk, hp) in fights)
            foreach (var ab in u.Acting._abilities)
                ab.OnFight(this, u, e, atk, hp);
        ComputeAuras();
        EmitStats();
    }

    /// <summary>手番 p の戦闘フェイズ。先制攻撃ラウンド → 攻撃ラウンド（それぞれ同時に解決）</summary>
    public void Battle(int p)
    {
        // 攻撃時+N：この戦闘の間だけ
        List<(Unit, int)>? boosted = null;
        NightFor = 1 - p; // 相手の側の【夜】が始まる（EndTurn の終わりまで）
        bool night = false;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u && u.Acting.BattleAtkBonus != 0)
                {
                    u.Bonus += u.Acting.BattleAtkBonus;
                    (boosted ??= new()).Add((u, u.Acting.BattleAtkBonus));
                }
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(1 - p, (Row)r, c) is { } u) night |= u.AuraNight || u.Acting.WatchesNight;
        Events?.Add(new BattleStarted(p));
        if (boosted is not null || night) RemoveDead(); // ほかのユニットの攻撃力を見る常在効果（腹話術師）と、【夜】。【夜】で耐久力が0以下になったユニット（呪詛師）は、同時に倒れる
        EmitStats(); // 攻撃時+N の分
        try
        {
            if (!IsOver) BattleCore(p); // 【夜】で倒れたユニットの破壊時の効果で、決着がつくことがある
        }
        finally
        {
            _group = 0;
            if (boosted is not null)
                foreach (var (u, n) in boosted)
                    u.Bonus -= n;
        }
        RemoveDead(); // 攻撃した後の効果・戻した攻撃力で計算し直す
        ResolveCounters();
        Events?.Add(new BattleEnded(p));
        EmitStats();
    }

    private void BattleCore(int p)
    {
        int q = 1 - p;
        var hits = _hits;
        hits.Clear();
        List<(Unit Unit, int Player)>? faceDealers = null;
        List<Unit>? attackers = null; // 攻撃したユニット（攻撃した後の効果のため）
        _faceParts?.Clear();
        if (Events is not null) _faceParts ??= new();
        int stamp = ++_battleStamp;

        for (int round = 1; round <= 2; round++)
        {
            _group = round;
            StartFights(p, stamp);
            // 全員の攻撃を計算してから、本体とユニットへのダメージを与え、最後に倒れたユニットをまとめて取り除く
            int face = Attack(p, Row.Rear);
            if (round == 1) face += StartOwnBattle(p);
            face += Attack(p, Row.Front);
            int back = Attack(q, Row.Rear) + Attack(q, Row.Front); // 相手のターンでも本体を攻撃できるユニット（人狼）の分
            HitFaceTogether(p, face);
            HitFaceTogether(q, back);
            _faceParts?.Clear();
            face += back;
            if (face != 0) ComputeAuras(); // ライフで耐久力が決まるユニット（黒死）が倒れるかは、同じラウンドで減ったライフで決める
            if (hits.Count == 0 && face == 0) continue;
            ApplyHits(hits);
            hits.Clear();
            if (round == 1) EmitStats(); // 攻撃ラウンドの前に、先制攻撃ラウンドの結果の値を出す
        }
        // 戦闘で本体にダメージを与えた時（旧 略奪者）。ライフが0以下になっていても、戦闘の処理として最後まで行う
        if (faceDealers is not null)
            foreach (var (u, pl) in faceDealers)
                foreach (var ab in u.Acting._abilities)
                    ab.OnCombatFaceDamage(this, u, pl);
        // 攻撃した後（妖刀・花火鼠）。生き残って、まだ場にいるものだけ
        if (attackers is not null)
            foreach (var u in attackers)
                if (u.Hp > 0 && PosOf(u) is { } pos)
                    foreach (var ab in u.Acting._abilities)
                        ab.OnAfterAttack(this, u, pos);

        // pl の側の段 row のユニットが、このラウンドの攻撃をする。本体に入る分を返す
        int Attack(int pl, Row row)
        {
            int toFace = 0;
            for (int c = _minCol; c <= _maxCol; c++)
            {
                if (At(pl, row, c) is not { } u || !AttacksNow(u, row, stamp)) continue;
                var t = ChooseTarget(pl, row, c, u);
                if (t.Unit is { } e)
                {
                    if (Unattackable(e, 1 - pl, p)) continue; // 攻撃はそこで止まる
                    hits.Add(new Hit(e, u.Atk, u));
                    toFace += Trample(p, pl, t, u, hits);
                }
                else if (MayAttackFace(p, pl, u) && CanHitFace(u)) toFace += HitFace(1 - pl, u, ref faceDealers);
                else continue;
                if (!u.Has(Keyword.DoubleStrike)) u.StruckStamp = stamp;
                if (u.Acting.HasAfterAttack && attackers?.Contains(u) != true) (attackers ??= new()).Add(u);
            }
            return toFace;
        }
    }

    /// <summary>1つのラウンドで p のユニットが相手の本体に与えるダメージを、まとめて与える（記録は与えたユニットごと）</summary>
    private void HitFaceTogether(int p, int face)
    {
        if (face == 0) return;
        int q = 1 - p;
        if (Events is { } ev && _faceParts is not null)
        {
            int life = Life[q];
            foreach (var (src, target, d, grp) in _faceParts)
                if (target == q) ev.Add(new FaceDamaged(q, d, src.Id, grp, life -= d));
        }
        HurtFace(q, face, null, log: false);
        Stats.FaceDamage[p] += face;
    }

    /// <summary>自分の戦闘フェイズの初めの効果（投石機・艦砲・軽業師）。先制攻撃ラウンドと同時に与える。本体に入る分（鷹匠）を返す</summary>
    private int StartOwnBattle(int p)
    {
        for (int r = 1; r >= 0; r--)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { Acting.HasOwnBattleStart: true } a)
                    foreach (var ab in a.Acting._abilities)
                        ab.OnOwnBattleStart(this, a, new Pos(p, (Row)r, c));
        int face = 0;
        foreach (var (src, d0) in _queuedFace)
        {
            int d = FaceDamage(1 - p, d0);
            if (d <= 0) continue;
            face += d;
            src.DealtThisTurn += d;
            _faceParts?.Add((src, 1 - p, d, _group));
        }
        _queuedFace.Clear();
        return face;
    }

    /// <summary>u が本体を攻撃する分（守りの結界で減らした後）。ダメージが入れば、本体へのダメージに反応する能力のために u を覚える</summary>
    private int HitFace(int q, Unit u, ref List<(Unit, int)>? dealers)
    {
        int d = FaceDamage(q, u.Atk);
        if (d > 0 && u.Acting.HasCombatFaceDamage) (dealers ??= new()).Add((u, 1 - q));
        u.DealtThisTurn += d;
        if (d > 0) _faceParts?.Add((u, q, d, _group));
        return d;
    }

    /// <summary>
    /// 貫通：余ったダメージを、攻撃対象の後ろへ。前衛を攻撃したなら同じ列の後衛、後衛も倒して余れば（後衛がいなければそのまま）本体へ。本体に入る分を返す。
    /// 手番 p ではない側（pl）の攻撃は、後衛までで止まる（<see cref="MayAttackFace"/>）
    /// </summary>
    private int Trample(int p, int pl, AttackTarget t, Unit u, List<Hit> hits)
    {
        if (!u.Has(Keyword.Trample)) return 0;
        int excess = u.Atk - Absorbed(u, t.Unit!);
        if (excess <= 0) return 0;
        if (t.Row == Row.Front && At(1 - pl, Row.Rear, t.Col) is { } b)
        {
            if (Unattackable(b, 1 - pl, p)) return 0; // 攻撃はそこで止まる
            hits.Add(new Hit(b, excess, u));
            excess -= Absorbed(u, b); // 後衛も倒せば、さらに余ったダメージを本体へ
            if (excess <= 0) return 0;
        }
        if (!MayAttackFace(p, pl, u)) return 0;
        int f = FaceDamage(1 - pl, excess);
        u.DealtThisTurn += f;
        if (f > 0) _faceParts?.Add((u, 1 - pl, f, _group));
        return f;
    }

    /// <summary>手番 p の戦闘で、pl の側の u が本体を攻撃できる側か：手番の側だけ。相手のターンでも攻撃できるユニット（人狼）は除く</summary>
    private static bool MayAttackFace(int p, int pl, Unit u) => pl == p || u.Acting.AttacksFaceAnyTurn;

    /// <summary>e を破壊するのに使うダメージ：耐久力と【装甲】の分（【衰弱】の攻撃は【装甲】で減らない。修正が無効の相手は【衰弱】では破壊できないので、余らない）</summary>
    private static int Absorbed(Unit u, Unit e)
        => !u.Has(Keyword.Plague) ? Math.Max(0, e.Hp) + e.Armor : e.Unmodified ? int.MaxValue : Math.Max(0, e.Hp);

    // 戦闘で本体に入るダメージの内訳（イベント用）：与えたユニット、受けるプレイヤー、量、同時のまとまり
    private List<(Unit, int, int, int)>? _faceParts;

    private void ApplyHits(List<Hit> hits)
    {
        // 軽減して0になったダメージは「与えなかった」として扱う（道連れ・戦闘で破壊した時の効果は働かない）
        for (int i = 0; i < hits.Count; i++)
        {
            var h = hits[i];
            // 【衰弱】：ダメージの代わりに -d/-d。ダメージではないので、軽減（【装甲】）を受けない（同じラウンドの攻撃は、弱まる前の攻撃力で入る。Hit を先に作っているため）
            bool plague = h.Damage > 0 && h.Source is not null && h.Source.Has(Keyword.Plague);
            int d = plague ? h.Damage : Math.Max(0, h.Damage - h.Target.Armor); // 【装甲】で軽減
            if (plague)
            {
                Weaken(h.Target, d, d);
                if (h.Target.Unmodified) d = 0; // 修正が無効の間（司祭）は何も起こさないので、与えなかったとして扱う
            }
            else
            {
                TakeDamage(h.Target, d);
                if ((h.Source ?? h.Origin) is { } dealer) dealer.DealtThisTurn += d;
                Events?.Add(new UnitDamaged(h.Target.Id, d, (h.Source ?? h.Origin)?.Id, _group, h.Target.Hp));
            }
            hits[i] = h with { Damage = d };
        }
        // 戦闘で破壊したか：このラウンドの戦闘のダメージで倒れた相手だけ。【道連れ】で倒れるのは戦闘ではないので、数えない
        for (int i = 0; i < hits.Count; i++)
            if (hits[i] is { Source: not null, Damage: > 0, Target.Hp: <= 0 }) hits[i] = hits[i] with { Killed = true };
        // 戦闘で破壊したユニットを消滅させる（祓魔師）。相打ちでも働く。消滅するユニットは破壊時の効果が働かないので、【道連れ】より先に決める
        foreach (var h in hits)
            if (h.Killed && h.Source!.Acting.VanishesCombatKills) h.Target.Vanish = true;
        // 道連れ：戦闘で破壊されたら、それにダメージを与えたユニットも破壊する（【道連れ】で破壊されたユニットの【道連れ】は働かない）
        foreach (var h in hits)
            if (h.Killed && h.Target.Has(Keyword.Poison) && !h.Target.Vanishes && h.Source!.Hp > 0)
            {
                Events?.Add(new UnitPoisoned(h.Source.Id, h.Target.Id));
                h.Source.Hp = 0;
            }
        // 戦闘でユニットを破壊した時（処刑人など）。同じ組み合わせは1回だけ
        List<(Unit, Unit)>? done = null;
        foreach (var h in hits)
        {
            if (!h.Killed || !h.Source!.Acting.HasCombatKill || h.Source.Hp <= 0) continue;
            done ??= new();
            if (done.Contains((h.Source, h.Target))) continue;
            done.Add((h.Source, h.Target));
            foreach (var ab in h.Source.Acting._abilities)
                ab.OnCombatKill(this, h.Source, h.Target);
        }
        if (done is not null) ComputeAuras(); // 破壊した時の回復（審問官）の分も
        // 戦闘でダメージを与えたユニットに【凍結】（鎖の狩人）。相打ちでも働く。互いに凍らせ合っても並びで結果が変わらないように、先に全部を決める。
        // 同じラウンドの破壊に反応する効果（夜の王・破壊時の効果）は止めないように、倒れたユニットを取り除いた後で凍らせる
        List<Unit>? frozen = null;
        foreach (var h in hits)
            if (h is { Damage: > 0, Source.Acting.FreezesOnHit: true }) (frozen ??= new()).Add(h.Target);
        RemoveDead();
        if (frozen is null) return;
        foreach (var u in frozen)
            if (PosOf(u) is not null) Freeze(u);
        RemoveDead(); // 止まった常在効果（将軍・司祭・【夜】の修正など）の分
    }

    /// <summary>ユニットが今のターンに本体を攻撃できるか（召喚酔いがない、または【速攻】。離反工作で奪ったターンは不可）</summary>
    public bool CanHitFace(Unit u) => (u.Played != Turn || u.Has(Keyword.Charge)) && u.NoFaceTurn != Turn;

    /// <summary>手番 p の戦闘で、side の側の e は攻撃されないか：【凍結】か、自分のターンの亡霊。場所はふさぐので、e を狙うユニットは攻撃しない（ほかの相手を選び直さない）</summary>
    private static bool Unattackable(Unit e, int side, int p) => e.Frozen || (side == p && e.Acting.SafeOnOwnTurn);

    /// <summary>攻撃対象。Unit が null なら本体</summary>
    private readonly record struct AttackTarget(Unit? Unit, Row Row, int Col);

    /// <summary>段 row にいる u が、戦闘で攻撃するか。後衛は【射撃】だけ。【凍結】と、大海魔・氷牢などで攻撃できない間は攻撃しない</summary>
    private static bool CanAttack(Unit u, Row row) => !u.Frozen && !u.CantAttack && (row == Row.Front || u.Has(Keyword.Shooter));

    /// <summary>u が今のラウンドで攻撃するか：先制攻撃ラウンドは【先制攻撃】と【二段攻撃】、攻撃ラウンドはまだ攻撃していないユニットと【二段攻撃】</summary>
    private bool AttacksNow(Unit u, Row row, int stamp)
        => CanAttack(u, row) && (_group == 1 ? u.Has(Keyword.FirstStrike) || u.Has(Keyword.DoubleStrike) : u.StruckStamp != stamp);

    /// <summary>
    /// 攻撃対象を選ぶ：pl の側の段 from、列 c にいる u が攻撃する相手。両者のターンで同じ決まり。
    /// ふつうは正面の前衛、いなければ本体。前衛の【射撃】は、前衛より先に後衛を見る。
    /// 【側面攻撃】は、その列に攻撃できる相手がいなければ、1つ中央寄りの列を同じように見る（列0には中央寄りの列がない）
    /// </summary>
    private AttackTarget ChooseTarget(int pl, Row from, int c, Unit u)
    {
        int q = 1 - pl;
        bool rearFirst = from == Row.Front && u.Has(Keyword.Shooter);
        int last = u.Has(Keyword.Flank) ? c - Math.Sign(c) : c;
        for (int k = c; ; k = last)
        {
            if (rearFirst && At(q, Row.Rear, k) is { } b) return new(b, Row.Rear, k);
            if (At(q, Row.Front, k) is { } e) return new(e, Row.Front, k);
            if (k == last) return new(null, Row.Front, c);
        }
    }
}
