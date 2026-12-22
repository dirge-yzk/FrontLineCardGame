using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// 戦闘：射撃と先制攻撃 → 前衛同士の戦闘と本体への攻撃
public sealed partial class Game
{
    /// <summary>戦闘のダメージ1つ分。Source のないもの（投石機などの効果のダメージ）は道連れ・処刑人の対象外</summary>
    private readonly record struct Hit(Unit Target, int Damage, Unit? Source, Unit? Origin = null);

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、射撃と同時に与えるダメージを足す。前衛のユニットだけを対象にできる</summary>
    public void QueueBattleDamage(Unit target, int damage, Unit? origin = null) => _hits.Add(new Hit(target, damage, null, origin));

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、相手の本体へのダメージを足す（戦闘の本体へのダメージと一緒に与える。結界で減る）。鷹匠</summary>
    public void QueueBattleFaceDamage(Unit origin, int damage) => _queuedFace.Add((origin, damage));
    private readonly List<(Unit, int)> _queuedFace = new();

    /// <summary>戦闘時の効果（<see cref="Ability.OnFight"/>）：この戦闘で戦う前衛の組を先に決めてから、手番の側を先に、1体ずつ起こす</summary>
    private void StartFights(int p)
    {
        List<(Unit, Unit)>? fights = null;
        for (int c = _minCol; c <= _maxCol; c++)
        {
            if (At(p, Row.Front, c) is not { Frozen: false, CantAttack: false } u) continue;
            var (e, _, _, counter) = Opponent(1 - p, Row.Front, c, u);
            if (e is not { Frozen: false }) continue;
            if (u.Acting.HasFight) (fights ??= new()).Add((u, e));
            if (counter && e.Acting.HasFight) (fights ??= new()).Add((e, u));
        }
        if (fights is null) return;
        foreach (var (u, e) in fights)
            foreach (var ab in u.Acting._abilities)
                ab.OnFight(this, u, e);
        Refresh();
        EmitStats();
    }

    /// <summary>手番 p の戦闘フェイズ。射撃と先制攻撃 → 前衛同士の戦闘と本体への攻撃（それぞれ同時に解決）</summary>
    public void Battle(int p)
    {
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
        if (boosted is not null) Refresh(); // ほかのユニットの攻撃力を見る常在効果（腹話術師）
        Events?.Add(new BattleStarted(p));
        EmitStats(); // 攻撃時+N の分
        try
        {
            StartFights(p);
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
        face += Shoot(p, hits, firstStrike: true, ref faceDealers);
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
            var (e, er, ec, counter) = Opponent(q, Row.Front, c, u);
            if (e is { Frozen: true }) continue; // 正面が【凍結】なら、攻撃はそこで止まる（どちらもダメージを受けない）
            if (u.CantAttack) continue; // 霊薬・木霊：攻撃しないので、先制攻撃のやり取りも起きない（通常の相手と同じ）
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
                hits.Add(new Hit(e, u.Atk, u));
                face += Trample(q, er, ec, u, e, hits);
            }
            else if (u.Has(Keyword.FirstStrike))
            {
                hits.Add(new Hit(e, u.Atk, u));
                u.StruckStamp = stamp;
                u.StruckId = e.Id;
                face += Trample(q, er, ec, u, e, hits);
            }
            if (counter && e.Has(Keyword.FirstStrike))
            {
                hits.Add(new Hit(u, e.Atk, e));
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
        face += Shoot(p, hits, firstStrike: false, ref faceDealers);

        // 前衛同士の戦闘と本体への攻撃
        List<Unit>? attackers = null; // 攻撃したユニット（攻撃した後の効果のため）
        for (int c = _minCol; c <= _maxCol; c++)
        {
            var u = At(p, Row.Front, c);
            if (u is null || u.Frozen) continue; // 【凍結】は戦闘に参加しない
            var (e, er, ec, counter) = Opponent(q, Row.Front, c, u);
            if (e is { Frozen: true }) continue; // 正面が【凍結】なら、攻撃はそこで止まる（どちらもダメージを受けない）
            if (u.CantAttack)
            {
                // 霊薬・木霊：攻撃しない。正面の相手からの反撃（相手は攻撃しないので、なし）もない
                continue;
            }
            bool canHitFace = CanHitFace(u);
            if (e is not null)
            {
                if (u.StruckStamp != stamp)
                {
                    hits.Add(new Hit(e, u.Atk, u));
                    face += Trample(q, er, ec, u, e, hits);
                }
                // 先制攻撃で相手を倒して、狙いが別のユニットに移っただけなら、攻撃していないので反撃は受けない
                if (counter && e.StruckStamp != stamp && (u.StruckStamp != stamp || u.StruckId == e.Id))
                    hits.Add(new Hit(u, e.Atk, e));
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
    /// 後衛の【射撃】：同じ列の相手の前衛を攻撃する。いなければ本体を攻撃する（後衛が残っていても。出したターンは【速攻】がなければ攻撃しない）。本体に入る分を返す。
    /// 相手も同じ列の後衛に【射撃】がいれば、自分の前衛を撃ち返す。前衛の【射撃】は、ふつうの前衛と同じ所で <see cref="Opponent"/> が相手を決める。
    /// firstStrike なら【先制攻撃】を持つ射撃だけ、そうでなければ持たない射撃だけ（撃ち返しも、撃ち返す側の【先制攻撃】で決まる）
    /// </summary>
    private int Shoot(int p, List<Hit> hits, bool firstStrike, ref List<Unit>? faceDealers)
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
                var (e, er, ec, _) = Opponent(q, Row.Rear, c, a);
                if (e is null)
                {
                    if (CanHitFace(a)) face += HitFace(q, a, ref faceDealers);
                }
                else if (!e.Frozen) // 【凍結】なら、攻撃はそこで止まる
                {
                    hits.Add(new Hit(e, a.Atk, a));
                    face += Trample(q, er, ec, a, e, hits);
                }
            }
            var b = At(q, Row.Rear, c);
            var f = At(p, Row.Front, c);
            if (b is not null && b.Has(Keyword.Shooter) && b.Has(Keyword.FirstStrike) == firstStrike && f is { Frozen: false }
                && (f.CantAttack || Opponent(q, Row.Front, c, f).E != b)) // f が b を攻撃するなら、b はその反撃で撃つ（二重に撃たない）
                hits.Add(new Hit(f, b.Atk, b));
        }
        return face;
    }

    /// <summary>u が本体を攻撃する分（守りの結界で減らした後）。ダメージが入れば、本体へのダメージに反応する能力のために u を覚える</summary>
    private int HitFace(int q, Unit u, ref List<Unit>? dealers)
    {
        int d = FaceDamage(q, u.Atk);
        if (d > 0 && u.Acting.HasCombatFaceDamage) (dealers ??= new()).Add(u);
        if (d > 0) _faceParts?.Add((u, d, 2));
        return d;
    }

    /// <summary>貫通：余ったダメージを、攻撃した相手 e（段 row、列 col）の後ろへ。前衛を攻撃したなら同じ列の後衛、後衛も倒して余れば（後衛がいなければそのまま）本体へ。本体に入る分を返す</summary>
    private int Trample(int q, Row row, int col, Unit u, Unit e, List<Hit> hits)
    {
        if (!u.Has(Keyword.Trample)) return 0;
        int excess = u.Atk - Math.Max(0, e.Hp);
        if (excess <= 0) return 0;
        if (row == Row.Front && At(q, Row.Rear, col) is { } b)
        {
            if (b.Frozen) return 0; // 【凍結】で攻撃が止まる
            hits.Add(new Hit(b, excess, u));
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
                TakeDamage(h.Target, d);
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
            if (h.Source is null || !h.Source.Acting.HasCombatKill || h.Damage <= 0 || h.Target.Hp > 0 || h.Source.Hp <= 0) continue;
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
                    if (At(pl, (Row)r, c) is { Hp: <= 0 }) cols.Add(c);
                foreach (int c in cols)
                    if (At(pl, (Row)r, c) is { Hp: <= 0 })
                        Kill(new Pos(pl, (Row)r, c));
            }
        Refresh();
    }

    /// <summary>ユニットが今のターンに本体を攻撃できるか（召喚酔いがない、または【速攻】。離反工作で奪ったターンは不可）</summary>
    public bool CanHitFace(Unit u) => (u.Played != Turn || u.Has(Keyword.Charge)) && u.NoFaceTurn != Turn;

    /// <summary>
    /// ユニット u（自分の段 from、列 c）が攻撃する相手と、その段と列と、反撃を受けるか。相手がいなければ E は null（本体）。
    /// 前衛はふつう正面の前衛を攻撃し、反撃を受ける。【射撃】は1つ先を攻撃する：後衛からは相手の前衛、前衛からは相手の後衛（いなければ前衛）。
    /// 【側面攻撃】は、正面の列に攻撃できる相手がいなければ、1つ中央寄りの列を同じように見る。
    /// 後衛への攻撃は、相手も【射撃】（後衛から前衛に届く）なら反撃を受ける。違う列への攻撃は、相手も【側面攻撃】なら反撃を受ける
    /// </summary>
    private (Unit? E, Row Row, int Col, bool Counter) Opponent(int q, Row from, int c, Unit u)
    {
        bool overFront = from == Row.Front && u.Has(Keyword.Shooter);
        for (int k = c; ; k -= Math.Sign(k))
        {
            bool sideOk(Unit e) => k == c || e.Has(Keyword.Flank);
            if (overFront && At(q, Row.Rear, k) is { } b) return (b, Row.Rear, k, b.Has(Keyword.Shooter) && sideOk(b));
            if (At(q, Row.Front, k) is { } e) return (e, Row.Front, k, sideOk(e));
            if (k != c || k == 0 || !u.Has(Keyword.Flank)) return (null, Row.Front, c, true);
        }
    }
}
