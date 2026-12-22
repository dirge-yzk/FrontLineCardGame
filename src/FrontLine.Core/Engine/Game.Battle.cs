using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// 戦闘：射撃と先制攻撃 → 前衛同士の戦闘と本体への攻撃
public sealed partial class Game
{
    /// <summary>戦闘のダメージ1つ分。Source のないもの（投石機などの効果のダメージ）は道連れ・処刑人・戦争の化身の対象外。
    /// Front は対象が前衛にいるか（作った時点）</summary>
    private readonly record struct Hit(Unit Target, int Damage, Unit? Source, bool Front, Unit? Origin = null);

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、射撃と同時に与えるダメージを足す。前衛のユニットだけを対象にできる</summary>
    public void QueueBattleDamage(Unit target, int damage, Unit? origin = null) => _hits.Add(new Hit(target, damage, null, true, origin));

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、相手の本体へのダメージを足す（戦闘の本体へのダメージと一緒に与える。結界で減る）。鷹匠</summary>
    public void QueueBattleFaceDamage(Unit origin, int damage) => _queuedFace.Add((origin, damage));
    private readonly List<(Unit, int)> _queuedFace = new();

    /// <summary>手番 p のプレイフェイズの終わりの効果（両者のユニット。氷雪竜）。同時に起きるので、先に全部を集めてから起こす</summary>
    private void PlayPhaseEnd(int p)
    {
        List<(Pos, Unit)>? list = null;
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { Acting.HasPlayPhaseEnd: true } u)
                    (list ??= new()).Add((new Pos(z / 2, (Row)(z % 2), c), u));
        if (list is null) return;
        foreach (var (pos, u) in list)
            foreach (var ab in u.Card._abilities)
                ab.OnPlayPhaseEnd(this, u, pos, p);
        Refresh();
        EmitStats();
    }

    /// <summary>手番 p の戦闘フェイズ（直前に、プレイフェイズの終わりの効果）。射撃と先制攻撃 → 前衛同士の戦闘と本体への攻撃（それぞれ同時に解決）</summary>
    public void Battle(int p)
    {
        PlayPhaseEnd(p);
        // 攻撃時+N：この戦闘の間だけ
        List<(Unit, int)>? boosted = null;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u && u.Acting.BattleAtkBonus != 0)
                {
                    u.Bonus += u.Acting.BattleAtkBonus;
                    (boosted ??= new()).Add((u, u.Acting.BattleAtkBonus));
                }
        // 相手ターン+N：相手の戦闘の間だけ
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(1 - p, (Row)r, c) is { } u && u.Acting.DefendAtkBonus != 0)
                {
                    u.Bonus += u.Acting.DefendAtkBonus;
                    (boosted ??= new()).Add((u, u.Acting.DefendAtkBonus));
                }
        if (boosted is not null) Refresh(); // 正面の攻撃力を見る効果（英雄）
        Events?.Add(new BattleStarted(p));
        EmitStats(); // 攻撃時+N の分
        try
        {
            BattleCore(p);
        }
        finally
        {
            _group = 0;
            if (boosted is not null)
                foreach (var (u, n) in boosted)
                    u.Bonus -= n;
        }
        Refresh(); // 戦闘で減ったライフ・戻した攻撃力で計算し直す
        ResolveCounters();
        Events?.Add(new BattleEnded(p));
        EmitStats();
    }

    private void BattleCore(int p)
    {
        int q = 1 - p;
        var hits = _hits;
        hits.Clear();
        int face = 0;
        List<Unit>? faceDealers = null;
        _faceParts?.Clear();
        if (Events is not null) _faceParts ??= new();
        int stamp = ++_battleStamp;

        // 射撃のうち【先制攻撃】を持つもの：先制攻撃と同じタイミングで撃つ（持たないものは前衛同士の戦闘と同時）
        face += Shoot(p, hits, firstStrike: true);
        // 自分の戦闘フェイズの初めの効果（投石機）。射撃と同時に与える
        for (int c = _minCol; c <= _maxCol; c++)
            if (At(p, Row.Rear, c) is { Acting.HasOwnBattleStart: true } a)
                foreach (var ab in a.Acting._abilities)
                    ab.OnOwnBattleStart(this, a, new Pos(p, Row.Rear, c));
        for (int c = _minCol; c <= _maxCol; c++)
            if (At(p, Row.Front, c) is { Acting.HasOwnBattleStart: true } a)
                foreach (var ab in a.Acting._abilities)
                    ab.OnOwnBattleStart(this, a, new Pos(p, Row.Front, c));
        // 戦闘フェイズの初めの本体へのダメージ（鷹匠）。戦闘の本体へのダメージと一緒に与える
        foreach (var (src, d0) in _queuedFace)
        {
            int d = FaceDamage(q, d0);
            if (d <= 0) continue;
            face += d;
            _faceParts?.Add((src, d, 1));
        }
        _queuedFace.Clear();
        // 先制攻撃の前衛：射撃と同じタイミングで正面の前衛を攻撃する（両者とも）
        for (int c = _minCol; c <= _maxCol; c++)
        {
            var u = At(p, Row.Front, c);
            if (u is null || u.Frozen) continue; // 【凍結】は戦闘に参加しない
            var (e, ec, counter) = Opponent(q, c, u);
            if (e is { Frozen: true } && !u.Acting.Vaults) continue; // 正面が【凍結】なら、攻撃はそこで止まる（どちらもダメージを受けない）
            if (u.CantAttack) continue; // 霊薬・木霊：攻撃しないので、先制攻撃のやり取りも起きない（通常の相手と同じ）
            if (u.Acting.Vaults)
            {
                // 軽業師：正面を飛び越えて同じ列の後衛を攻撃する（後衛からは反撃を受ける。正面からは受けない）
                if (At(q, Row.Rear, c) is { } vb)
                {
                    if (vb.Frozen) continue; // 【凍結】で攻撃が止まる
                    if (u.Has(Keyword.FirstStrike) || u.Has(Keyword.DoubleStrike))
                    {
                        hits.Add(new Hit(vb, Dmg(u, vb), u, false));
                        if (!u.Has(Keyword.DoubleStrike)) u.StruckStamp = stamp;
                    }
                    if (vb.Has(Keyword.FirstStrike))
                    {
                        hits.Add(new Hit(u, Dmg(vb, u), vb, true));
                        vb.StruckStamp = stamp;
                    }
                }
                else if (u.Has(Keyword.DoubleStrike) && CanHitFace(u))
                    face += HitFace(q, u, ref faceDealers);
                continue;
            }
            if (e is null)
            {
                // 【二段攻撃】の1回目：正面が空いていれば本体を攻撃する（2回目はふつうの戦闘で）
                if (u.Has(Keyword.DoubleStrike) && CanHitFace(u))
                    face += HitFace(q, u, ref faceDealers);
                continue;
            }
            if (u.Has(Keyword.DoubleStrike))
            {
                // 【二段攻撃】の1回目：先制攻撃と同じ（反撃なし）。攻撃済みの印は付けず、ふつうの戦闘でもう一度攻撃する
                hits.Add(new Hit(e, Dmg(u, e), u, true));
                face += Trample(q, ec, u, e, hits);
            }
            else if (u.Has(Keyword.FirstStrike))
            {
                hits.Add(new Hit(e, Dmg(u, e), u, true));
                u.StruckStamp = stamp;
                face += Trample(q, ec, u, e, hits);
            }
            if (counter && e.Has(Keyword.FirstStrike))
            {
                hits.Add(new Hit(u, Dmg(e, u), e, true));
                e.StruckStamp = stamp;
            }
        }
        if (hits.Count > 0)
        {
            _group = 1;
            ApplyHits(hits);
            hits.Clear();
            EmitStats(); // 前衛同士の戦闘の前に、射撃・先制攻撃の結果の値を出す
        }
        _group = 2;

        // 射撃のうち【先制攻撃】を持たないもの：前衛同士の戦闘と同時に撃つ（先制攻撃で倒れた相手は撃たない）
        face += Shoot(p, hits, firstStrike: false);

        // 前衛同士の戦闘と本体への攻撃
        List<Unit>? attackers = null; // 攻撃したユニット（攻撃した後の効果のため）
        for (int c = _minCol; c <= _maxCol; c++)
        {
            var u = At(p, Row.Front, c);
            if (u is null || u.Frozen) continue; // 【凍結】は戦闘に参加しない
            var (e, ec, counter) = Opponent(q, c, u);
            if (e is { Frozen: true } && !u.Acting.Vaults) continue; // 正面が【凍結】なら、攻撃はそこで止まる（どちらもダメージを受けない）
            if (u.CantAttack)
            {
                // 霊薬・木霊：攻撃しない。正面の相手からの反撃（相手は攻撃しないので、なし）もない
                continue;
            }
            bool canHitFace = CanHitFace(u);
            if (u.Acting.Vaults)
            {
                // 軽業師：同じ列の相手の後衛を攻撃する。後衛がいなければ本体
                if (At(q, Row.Rear, c) is { } vb)
                {
                    if (vb.Frozen) continue; // 【凍結】で攻撃が止まる
                    if (u.StruckStamp != stamp) hits.Add(new Hit(vb, Dmg(u, vb), u, false));
                    if (vb.StruckStamp != stamp) hits.Add(new Hit(u, Dmg(vb, u), vb, true));
                    (attackers ??= new()).Add(u);
                }
                else if (u.StruckStamp != stamp && canHitFace)
                {
                    face += HitFace(q, u, ref faceDealers);
                    (attackers ??= new()).Add(u);
                }
                continue;
            }
            if (e is not null)
            {
                if (u.StruckStamp != stamp)
                {
                    hits.Add(new Hit(e, Dmg(u, e), u, true));
                    face += Trample(q, ec, u, e, hits);
                }
                if (counter && e.StruckStamp != stamp)
                    hits.Add(new Hit(u, Dmg(e, u), e, true));
                (attackers ??= new()).Add(u);
            }
            else if (u.StruckStamp != stamp && canHitFace)
            {
                face += HitFace(q, u, ref faceDealers);
                (attackers ??= new()).Add(u);
            }
            else if (u.StruckStamp == stamp)
                (attackers ??= new()).Add(u);
        }
        ApplyHits(hits);
        hits.Clear();
        if (face != 0)
        {
            // 記録は攻撃したユニットごと（ライフは合計を1回で減らす）
            if (Events is { } ev && _faceParts is not null)
            {
                int life = Life[q];
                foreach (var (src, d, grp) in _faceParts)
                    ev.Add(new FaceDamaged(q, d, src.Id, grp, life -= d));
            }
            HurtFace(q, face, null, log: false);
            Stats.FaceDamage[p] += face;
        }
        // 戦闘で本体にダメージを与えた時（旧 略奪者）。ライフが0以下になっていても、戦闘の処理として最後まで行う
        if (faceDealers is not null)
            foreach (var u in faceDealers)
                foreach (var ab in u.Acting._abilities)
                    ab.OnCombatFaceDamage(this, u, p);
        // 攻撃した後（玉乗り・妖刀）。生き残って、まだ p の前衛にいるものだけ
        if (attackers is not null)
            foreach (var u in attackers)
            {
                if (!u.Acting.HasAfterAttack || u.Hp <= 0) continue;
                for (int c = _minCol; c <= _maxCol; c++)
                    if (At(p, Row.Front, c) == u)
                    {
                        foreach (var ab in u.Acting._abilities)
                            ab.OnAfterAttack(this, u, new Pos(p, Row.Front, c));
                        break;
                    }
            }
    }

    /// <summary>
    /// 射撃：後衛の射撃は同じ列の相手の前衛を撃つ。相手も同じ列の後衛に射撃がいれば撃ち返す。
    /// firstStrike なら【先制攻撃】を持つ射撃だけ、そうでなければ持たない射撃だけ（撃ち返しも、撃ち返す側の【先制攻撃】で決まる）
    /// </summary>
    private int Shoot(int p, List<Hit> hits, bool firstStrike)
    {
        int q = 1 - p;
        int face = 0;
        for (int c = _minCol; c <= _maxCol; c++)
        {
            var a = At(p, Row.Rear, c);
            if (a is null || !a.Has(Keyword.Shooter)) continue;
            if (!a.CantAttack && // 霊薬・木霊
                a.Has(Keyword.FirstStrike) == firstStrike)
            {
                if (a.Has(Keyword.Flank))
                {
                    // 【射撃】【側面攻撃】：正面の前衛、いなければ1つ中央寄りの列の前衛（本体は撃たない）
                    if (FlankCol(q, c) is int k && At(q, Row.Front, k) is { Frozen: false } fe) hits.Add(new Hit(fe, Dmg(a, fe), a, true));
                }
                else if (a.Has(Keyword.Trample))
                    face += PiercingShot(q, c, a, hits);
                else if (At(q, Row.Front, c) is { Frozen: false } e)
                    hits.Add(new Hit(e, Dmg(a, e), a, true));
            }
            var b = At(q, Row.Rear, c);
            var f = At(p, Row.Front, c);
            if (b is not null && b.Has(Keyword.Shooter) && b.Has(Keyword.FirstStrike) == firstStrike && f is { Frozen: false })
                hits.Add(new Hit(f, Dmg(b, f), b, true));
        }
        return face;
    }

    /// <summary>【射撃】【貫通】：同じ列の前衛 → 後衛 → 本体の順に、余ったダメージを送る（空いていれば次へ）。本体に入る分を返す</summary>
    private int PiercingShot(int q, int c, Unit a, List<Hit> hits)
    {
        int rest = a.Atk;
        if (At(q, Row.Front, c) is { } e)
        {
            if (e.Frozen) return 0; // 【凍結】で攻撃が止まる
            hits.Add(new Hit(e, rest, a, true));
            rest -= Math.Max(0, e.Hp);
            if (rest <= 0) return 0;
        }
        if (At(q, Row.Rear, c) is { } b)
        {
            if (b.Frozen) return 0; // 【凍結】で攻撃が止まる
            hits.Add(new Hit(b, rest, a, false));
            rest -= Math.Max(0, b.Hp);
            if (rest <= 0) return 0;
        }
        int f = FaceDamage(q, rest);
        if (f > 0) _faceParts?.Add((a, f, _group == 0 ? 1 : _group));
        return f;
    }

    /// <summary>前衛 u が本体を攻撃する分（守りの結界で減らした後）。ダメージが入れば、本体へのダメージに反応する能力のために u を覚える</summary>
    private int HitFace(int q, Unit u, ref List<Unit>? dealers)
    {
        int d = FaceDamage(q, u.Atk);
        if (d > 0 && u.Acting.HasCombatFaceDamage) (dealers ??= new()).Add(u);
        if (d > 0) _faceParts?.Add((u, d, 2));
        return d;
    }

    /// <summary>貫通：余ったダメージを同じ列の後衛へ。後衛も倒して余れば（後衛がいなければそのまま）本体へ。本体に入る分を返す</summary>
    private int Trample(int q, int col, Unit u, Unit e, List<Hit> hits)
    {
        if (!u.Has(Keyword.Trample)) return 0;
        int excess = Dmg(u, e) - Math.Max(0, e.Hp);
        if (excess <= 0) return 0;
        if (At(q, Row.Rear, col) is { } b)
        {
            if (b.Frozen) return 0; // 【凍結】で攻撃が止まる
            hits.Add(new Hit(b, excess, u, false));
            excess -= Math.Max(0, b.Hp); // 後衛も倒せば、さらに余ったダメージを本体へ
            if (excess <= 0) return 0;
        }
        int f = FaceDamage(q, excess);
        if (f > 0) _faceParts?.Add((u, f, _group == 0 ? 1 : _group));
        return f;
    }

    // 戦闘で本体に入るダメージの内訳（イベント用）：与えたユニット、量、同時のまとまり
    private List<(Unit, int, int)>? _faceParts;

    private void ApplyHits(List<Hit> hits)
    {
        // 戦争の化身：すべての前衛が受ける戦闘ダメージ +N（体数だけ重なる。0ダメージと、効果のダメージには足さない）
        int bonus = 0;
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } w)
                    bonus += w.Acting.FrontCombatDamageBonus;
        if (bonus != 0)
            for (int i = 0; i < hits.Count; i++)
                if (hits[i] is { Source: not null, Front: true, Damage: > 0 } h)
                    hits[i] = h with { Damage = h.Damage + bonus };
        // 軽減して0になったダメージは「与えなかった」として扱う（道連れ・戦闘で破壊した時の効果は働かない）
        for (int i = 0; i < hits.Count; i++)
        {
            var h = hits[i];
            // 【衰弱】：ダメージの代わりに -d/-d。ダメージではないので、軽減（【装甲】）を受けない（受ける前の攻撃力で反撃するのは、Hit を先に作っているため）
            bool plague = h.Damage > 0 && h.Source is not null && h.Source.Has(Keyword.Plague);
            int d = plague ? h.Damage : Math.Max(0, h.Damage - h.Target.Armor); // 【装甲】で軽減
            if (plague)
                Weaken(h.Target, d, d);
            else
            {
                h.Target.Hp -= d;
                Events?.Add(new UnitDamaged(h.Target.Id, d, (h.Source ?? h.Origin)?.Id, _group, h.Target.Hp));
            }
            hits[i] = h with { Damage = d };
        }
        // 道連れ：戦闘で破壊されたら、それにダメージを与えたユニットも破壊する
        foreach (var h in hits)
            if (h.Source is not null && h.Damage > 0 && h.Target.Hp <= 0 && h.Target.Has(Keyword.Poison) && h.Source.Hp > 0)
            {
                Events?.Add(new UnitPoisoned(h.Source.Id, h.Target.Id));
                h.Source.Hp = 0;
            }
        // 戦闘でユニットを破壊した時（処刑人など）。同じ組み合わせは1回だけ
        List<(Unit, Unit)>? done = null;
        foreach (var h in hits)
        {
            if (h.Source is null || !h.Source.Acting.HasCombatKill || h.Damage <= 0 || h.Target.Hp > 0 || h.Target.Acting.DefersDeath || h.Source.Hp <= 0) continue;
            done ??= new();
            if (done.Contains((h.Source, h.Target))) continue;
            done.Add((h.Source, h.Target));
            foreach (var ab in h.Source.Acting._abilities)
                ab.OnCombatKill(this, h.Source, h.Target);
        }
        var cols = new List<int>();
        for (int pl = 0; pl < 2; pl++)
            for (int r = 0; r < 2; r++)
            {
                cols.Clear();
                for (int c = _minCol; c <= _maxCol; c++)
                    if (At(pl, (Row)r, c) is { Hp: <= 0, Acting.DefersDeath: false }) cols.Add(c);
                foreach (int c in cols)
                    if (At(pl, (Row)r, c) is { Hp: <= 0 })
                        Kill(new Pos(pl, (Row)r, c));
            }
        Refresh();
    }

    /// <summary>前衛のユニットが今のターンに本体を攻撃できるか（召喚酔いがない、または【速攻】。離反工作で奪ったターンは不可）</summary>
    public bool CanHitFace(Unit u) => (u.Played != Turn || u.Has(Keyword.Charge)) && u.NoFaceTurn != Turn;

    /// <summary>u がユニット e と戦う時に与えるダメージ。頂点捕食者は e の耐久力（受けているダメージを引いた残り）</summary>
    public static int Dmg(Unit u, Unit e) => u.Card.MatchesHp ? Math.Max(0, e.Hp) : u.Atk;

    /// <summary>
    /// 【側面攻撃】で攻撃する相手の列：正面（同じ列）の相手 q の前衛。いなければ、1つ中央寄り（列0に近い側）の列の前衛。
    /// 外側の列は攻撃しない。どちらもいなければ null（本体）。列0は中央寄りの列がないので、正面だけ
    /// </summary>
    public int? FlankCol(int q, int c)
    {
        if (At(q, Row.Front, c) is not null) return c;
        if (c == 0) return null;
        int inner = c - Math.Sign(c);
        return At(q, Row.Front, inner) is not null ? inner : null;
    }

    /// <summary>前衛 u（列 c）が攻撃する相手と、その列と、反撃を受けるか。【側面攻撃】でなければ正面（反撃あり）</summary>
    private (Unit? E, int Col, bool Counter) Opponent(int q, int c, Unit u)
    {
        if (!u.Has(Keyword.Flank)) return (At(q, Row.Front, c), c, true);
        if (FlankCol(q, c) is not int k) return (null, c, true);
        var e = At(q, Row.Front, k)!;
        return (e, k, k == c || e.Has(Keyword.Flank));
    }
}
