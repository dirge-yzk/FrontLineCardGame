using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// 戦闘（2026-12-23）：両者のすべてのユニットが、それぞれ自分で攻撃対象を選んで攻撃する。反撃という処理はない。
// 先制攻撃ラウンド → 攻撃ラウンドの順で、ラウンドの中は同時。相手のターンには、本体は攻撃しない
public sealed partial class Game
{
    /// <summary>戦闘のダメージ1つ分。Source のないもの（投石機などの効果のダメージ）は道連れ・処刑人の対象外</summary>
    private readonly record struct Hit(Unit Target, int Damage, Unit? Source, Unit? Origin = null);

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、射撃と同時に与えるダメージを足す。前衛のユニットだけを対象にできる</summary>
    public void QueueBattleDamage(Unit target, int damage, Unit? origin = null) => _hits.Add(new Hit(target, damage, null, origin));

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、相手の本体へのダメージを足す（戦闘の本体へのダメージと一緒に与える。結界で減る）。鷹匠</summary>
    public void QueueBattleFaceDamage(Unit origin, int damage) => _queuedFace.Add((origin, damage));
    private readonly List<(Unit, int)> _queuedFace = new();

    /// <summary>戦闘時の効果（<see cref="Ability.OnFight"/>）：攻撃するユニットと攻撃対象の組を先に決めてから、手番の側を先に、1体ずつ起こす</summary>
    private void StartFights(int p)
    {
        List<(Unit, Unit)>? fights = null;
        for (int k = 0; k < 2; k++)
            for (int r = 0; r < 2; r++)
                for (int c = _minCol; c <= _maxCol; c++)
                {
                    int pl = k == 0 ? p : 1 - p;
                    if (At(pl, (Row)r, c) is { Acting.HasFight: true } u && CanAttack(u, (Row)r) && ChooseTarget(pl, (Row)r, c, u).Unit is { Frozen: false } e)
                        (fights ??= new()).Add((u, e));
                }
        if (fights is null) return;
        foreach (var (u, e) in fights)
            foreach (var ab in u.Acting._abilities)
                ab.OnFight(this, u, e);
        Refresh();
        EmitStats();
    }

    /// <summary>手番 p の戦闘フェイズ。先制攻撃ラウンド → 攻撃ラウンド（それぞれ同時に解決）</summary>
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
        List<Unit>? attackers = null; // 攻撃したユニット（攻撃した後の効果のため）
        _faceParts?.Clear();
        if (Events is not null) _faceParts ??= new();
        int stamp = ++_battleStamp;

        for (int round = 1; round <= 2; round++)
        {
            _group = round;
            face += Attack(p, Row.Rear);
            if (round == 1) face += StartOwnBattle(p);
            face += Attack(p, Row.Front);
            Attack(q, Row.Rear);
            Attack(q, Row.Front);
            if (hits.Count == 0) continue;
            ApplyHits(hits);
            hits.Clear();
            if (round == 1) EmitStats(); // 攻撃ラウンドの前に、先制攻撃ラウンドの結果の値を出す
        }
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
        // 攻撃した後（玉乗り・妖刀・花火鼠）。生き残って、まだ場にいるものだけ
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
                if (At(pl, row, c) is not { } u || !CanAttack(u, row)) continue;
                bool twice = u.Has(Keyword.DoubleStrike);
                if (_group == 1 ? !twice && !u.Has(Keyword.FirstStrike) : u.StruckStamp == stamp) continue;
                var t = ChooseTarget(pl, row, c, u);
                if (t.Unit is { } e)
                {
                    if (e.Frozen) continue; // 【凍結】なら、攻撃はそこで止まる
                    hits.Add(new Hit(e, u.Atk, u));
                    toFace += Trample(p, pl, t, u, hits);
                }
                else if (pl == p && CanHitFace(u)) toFace += HitFace(q, u, ref faceDealers);
                else continue;
                if (!twice) u.StruckStamp = stamp;
                if (u.Acting.HasAfterAttack && attackers?.Contains(u) != true) (attackers ??= new()).Add(u);
            }
            return toFace;
        }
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
            _faceParts?.Add((src, d, _group));
        }
        _queuedFace.Clear();
        return face;
    }

    /// <summary>u が本体を攻撃する分（守りの結界で減らした後）。ダメージが入れば、本体へのダメージに反応する能力のために u を覚える</summary>
    private int HitFace(int q, Unit u, ref List<Unit>? dealers)
    {
        int d = FaceDamage(q, u.Atk);
        if (d > 0 && u.Acting.HasCombatFaceDamage) (dealers ??= new()).Add(u);
        if (d > 0) _faceParts?.Add((u, d, _group));
        return d;
    }

    /// <summary>
    /// 貫通：余ったダメージを、攻撃対象の後ろへ。前衛を攻撃したなら同じ列の後衛、後衛も倒して余れば（後衛がいなければそのまま）本体へ。本体に入る分を返す。
    /// 手番 p ではない側（pl）の攻撃は、後衛までで止まる（相手のターンには、本体は攻撃しない）
    /// </summary>
    private int Trample(int p, int pl, AttackTarget t, Unit u, List<Hit> hits)
    {
        if (!u.Has(Keyword.Trample)) return 0;
        int excess = u.Atk - Math.Max(0, t.Unit!.Hp);
        if (excess <= 0) return 0;
        if (t.Row == Row.Front && At(1 - pl, Row.Rear, t.Col) is { } b)
        {
            if (b.Frozen) return 0; // 【凍結】で攻撃が止まる
            hits.Add(new Hit(b, excess, u));
            excess -= Math.Max(0, b.Hp); // 後衛も倒せば、さらに余ったダメージを本体へ
            if (excess <= 0) return 0;
        }
        if (pl != p) return 0;
        int f = FaceDamage(1 - pl, excess);
        if (f > 0) _faceParts?.Add((u, f, _group));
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
            // 【衰弱】：ダメージの代わりに -d/-d。ダメージではないので、軽減（【装甲】）を受けない（同じラウンドの攻撃は、弱まる前の攻撃力で入る。Hit を先に作っているため）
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

    /// <summary>攻撃対象。Unit が null なら本体</summary>
    private readonly record struct AttackTarget(Unit? Unit, Row Row, int Col);

    /// <summary>段 row にいる u が、戦闘で攻撃するか。後衛は【射撃】だけ。【凍結】と、霊薬・木霊などで攻撃できない間は攻撃しない</summary>
    private static bool CanAttack(Unit u, Row row) => !u.Frozen && !u.CantAttack && (row == Row.Front || u.Has(Keyword.Shooter));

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
