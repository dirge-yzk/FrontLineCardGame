using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// カードの効果から使う処理：引く・捨てる・ダメージ・回復・修正・設置・破壊
public sealed partial class Game
{
    /// <summary>1枚引く。山札が0枚なら山札切れで負け（ターン開始時でも、効果で引く時でも）</summary>
    public void DrawCard(int p)
    {
        if (Deck[p].Count > 0)
        {
            var c = Pop(Deck[p]);
            Hand[p].Add(c);
            Events?.Add(new CardDrawn(p, c));
            return;
        }
        if (DeckedOut[p]) return;
        DeckedOut[p] = true;
        Events?.Add(new DeckedOutEvent(p));
    }

    /// <summary>N 枚引く</summary>
    public void DrawCards(int p, int n)
    {
        for (int i = 0; i < n; i++) DrawCard(p);
    }

    /// <summary>手札からランダムに N 枚捨てる（足りなければある分だけ）。捨てた枚数を返す。喰札鬼・物々交換</summary>
    public int DiscardRandom(int p, int n)
    {
        int k = 0;
        for (; k < n && Hand[p].Count > 0; k++)
            Discard(p, Hand[p][Rng.Next(Hand[p].Count)]);
        return k;
    }

    /// <summary>マナチャージができるか（1ターンに1回、手札があれば）</summary>
    public bool CanCharge(int p) => !Charged[p] && Hand[p].Count > 0;

    /// <summary>マナチャージ：手札のカードを1枚墓地へ送り、このターンのマナを+1（金貨袋は+2）する（1ターンに1回。捨てる効果とは別で、捨てた時の効果は起きない）</summary>
    public void Charge(int p, Card card)
    {
        if (!CanCharge(p) || !Hand[p].Remove(card)) throw new InvalidOperationException("マナチャージできない");
        Charged[p] = true;
        Grave[p].Add(card);
        Stats.Charges[p]++;
        Events?.Add(new ManaCharged(p, card));
        GainMana(p, card.ChargeMana);
    }

    private static Card Pop(List<Card> list)
    {
        var c = list[^1];
        list.RemoveAt(list.Count - 1);
        return c;
    }

    public void Discard(int p, Card card)
    {
        Hand[p].Remove(card);
        Grave[p].Add(card);
        Events?.Add(new CardDiscarded(p, card));
    }

    /// <summary>捨てるカードを選ぶ（簡易）：次のターンのマナの見込みから一番遠いコストのカード。同じなら重いほう、それも同じなら手札の先のほう</summary>
    public Card ChooseDiscard(int p)
    {
        if (PendingDiscards is { Count: > 0 } q && Hand[p].Contains(q.Peek())) return q.Dequeue();
        int expect = Rules.BaseMana + UnitCount() + 1;
        Card? best = null;
        int bd = 0, bc = 0;
        foreach (var c in Hand[p])
        {
            int d = Math.Abs(c.Cost - expect);
            if (best is null || d > bd || (d == bd && c.Cost > bc))
            {
                best = c;
                bd = d;
                bc = c.Cost;
            }
        }
        return best ?? throw new InvalidOperationException("捨てる手札がない");
    }

    /// <summary>【燃焼:N】山札の上から N 枚を墓地に置く（足りなければある分だけ。引くのではないので、負けにはならない）</summary>
    public void Burn(int p, int n)
    {
        n = Math.Min(n, Deck[p].Count);
        if (n <= 0) return;
        for (int i = 0; i < n; i++)
            Grave[p].Add(Pop(Deck[p]));
        Events?.Add(new DeckChanged(p, Deck[p].Count));
    }

    /// <summary>設置のカウンターが溜まっていれば、設置を破壊してから、その効果を起こす（大聖堂。カウンターを使う設置に共通）。
    /// 途中では起こさず、処理の区切りで1回だけ見る：カード1枚の効果をすべて解決した後、ターン開始時の破壊の後、戦闘の後、ターン終了時の処理の後</summary>
    private void ResolveCounters()
    {
        for (int p = 0; p < 2; p++)
        {
            if (InstallationOf(p) is not { } inst) continue;
            var e = inst.Card.Spell!.Installation!;
            if (e.CounterGoal == 0 || Counters[p] < e.CounterGoal) continue;
            RemoveInstallation(p);
            e.OnCountersFull(this, p);
        }
    }

    /// <summary>p の設置の上に、カウンターを1個置く（溜まった時の処理は <see cref="ResolveCounters"/>）</summary>
    public void AddCounter(int p)
    {
        int n = ++Counters[p];
        Events?.Add(new CountersChanged(p, n));
    }

    /// <summary>pl の本体が受ける1回分のダメージ（守りの結界で減る）</summary>
    public int FaceDamage(int pl, int amount)
    {
        if (amount <= 0) return 0;
        int shield = 0;
        foreach (var s in Spells)
            if (s.Owner == pl) shield += s.Card.Spell!.Shield;
        return Math.Max(0, amount - shield);
    }

    /// <summary>attacker が相手の本体にダメージを与える（スペルや破壊された時の効果など。戦闘のダメージはまとめて与える）</summary>
    public void DamageEnemyFace(int attacker, int amount)
    {
        int q = 1 - attacker;
        int d = FaceDamage(q, amount);
        HurtFace(q, d);
        Stats.FaceDamage[attacker] += d;
    }

    /// <summary>pl の本体のライフを d 減らす（守りの結界は計算ずみの値）</summary>
    public void HurtFace(int pl, int d, int? sourceId = null) => HurtFace(pl, d, sourceId, log: true);

    private void HurtFace(int pl, int d, int? sourceId, bool log)
    {
        if (d <= 0) return;
        Life[pl] -= d;
        if (log) Events?.Add(new FaceDamaged(pl, d, sourceId, _group, Life[pl]));
    }

    /// <summary>ユニットにダメージを与え、耐久が0以下なら破壊する。破壊したら true</summary>
    public bool DamageUnit(Pos pos, int amount)
    {
        var u = At(pos) ?? throw new InvalidOperationException($"{pos} にユニットがいない");
        Hurt(u, amount);
        if (u.Hp > 0) return false;
        Kill(pos);
        return true;
    }

    /// <summary>ユニットに戦闘以外のダメージを与える（破壊は呼び出し元の片付けで）。耐久を減らす処理はすべてここか戦闘を通す（イベントの記録のため）</summary>
    public void Hurt(Unit u, int amount, Unit? source = null)
    {
        amount = Math.Max(0, amount - u.Armor);
        TakeDamage(u, amount);
        if (source is not null) source.DealtThisTurn += amount;
        Events?.Add(new UnitDamaged(u.Id, amount, source?.Id, _group, u.Hp));
    }

    /// <summary>ダメージで耐久力を減らす（軽減ずみの値。戦闘も効果もここを通す）</summary>
    private static void TakeDamage(Unit u, int amount)
    {
        u.Hp -= amount;
        u.DamagedThisTurn += amount;
    }

    /// <summary>ユニットすべてに同時に N ダメージ（破壊は呼び出し元の片付けで）。全体ダメージはすべてここを通す</summary>
    public void HurtAll(IEnumerable<(Pos Pos, Unit Unit)> units, int amount, Unit? source = null)
    {
        foreach (var (_, u) in units.ToList()) Hurt(u, amount, source);
    }

    /// <summary>ダメージを N 取り除く（最大の耐久まで）</summary>
    public void Heal(Unit u, int amount)
    {
        int h = Math.Min(u.MaxHp, u.Hp + amount) - u.Hp;
        if (h <= 0) return;
        u.Hp += h;
        Events?.Add(new UnitHealed(u.Id, h, u.Hp));
    }

    /// <summary>ずっと続く +N/+N</summary>
    public void GrowUnit(Unit u, int amount)
    {
        GrowUnit(u, amount, amount);
    }

    /// <summary>ずっと +atk/+hp（攻撃と耐久で違う量。大悪魔）</summary>
    public void GrowUnit(Unit u, int atk, int hp)
    {
        int before = u.Atk;
        u.Grow += hp;
        u.Bonus += atk - hp;
        u.PlusAtk += Math.Max(0, atk);
        u.PlusHp += Math.Max(0, hp);
        if (u.Unmodified) return; // 修正が無効の間は、覚えておくだけ（司祭）
        u.Hp += hp;
        Events?.Add(new UnitGrew(u.Id, u.Atk - before, hp));
    }

    /// <summary>攻撃力・耐久力が「Xになる」（null は変えない）。元の値を決めるだけで、付いているプラスとマイナスの修正はその上に足す。受けたダメージは残る。氷牢・落とし子</summary>
    public void SetStats(Unit u, int? atk, int? hp)
    {
        int before = u.Atk, d = (hp ?? u.BaseHp) - u.BaseHp;
        u.SetAtk = atk ?? u.SetAtk;
        u.SetHp = hp ?? u.SetHp;
        u.Hp += d;
        if (u.Atk != before || d != 0) Events?.Add(new UnitGrew(u.Id, u.Atk - before, d));
    }

    /// <summary>付いているプラスの修正（常在効果の分も）をすべて、同じ大きさのマイナスにする。マイナスの修正はそのまま。
    /// 常在効果の分は、その場の大きさを永続の修正で引く（同じ分を2度は引かない）。没落</summary>
    public void InvertBuffs(Unit u)
    {
        int auraAtk = u.AuraPlusAtk;
        foreach (var ab in u.Acting._abilities) auraAtk += Math.Max(0, ab.DynamicAtk(u));
        int newAuraAtk = Math.Max(0, auraAtk - u.InvertedAuraAtk), newAuraHp = Math.Max(0, u.AuraPlusHp - u.InvertedAuraHp);
        int atk = u.PlusAtk + newAuraAtk, hp = u.PlusHp + newAuraHp;
        u.PlusAtk = u.PlusHp = 0;
        u.InvertedAuraAtk += newAuraAtk;
        u.InvertedAuraHp += newAuraHp;
        if (atk > 0 || hp > 0) Weaken(u, atk * 2, hp * 2);
    }

    /// <summary>両プレイヤーのライフを入れ替える（ダメージでも回復でもない。魂の天秤）</summary>
    public void SwapLife()
    {
        int a = Life[0], b = Life[1];
        if (a == b) return;
        (Life[0], Life[1]) = (b, a);
        int lo = a < b ? 0 : 1, hi = 1 - lo, d = Math.Abs(a - b);
        Events?.Add(new FaceHealed(lo, d, Life[lo]));
        Events?.Add(new FaceDamaged(hi, d, null, _group, Life[hi]));
    }

    /// <summary>ユニットのダメージを取り除き、スペルや能力で付いた修正（攻撃・耐久・キーワード・「Xになる」・霊薬・【凍結】）をすべてなくす。常在効果は残る。時間の逆行</summary>
    public void ResetUnit(Unit u)
    {
        for (int i = _buffs.Count - 1; i >= 0; i--)
            if (_buffs[i].Unit == u) _buffs.RemoveAt(i);
        int before = u.Atk, hp0 = (u.Unmodified ? 0 : u.Grow) + u.BaseHp - u.Card.Hp;
        u.Bonus = 0;
        u.Grow = 0;
        u.SetAtk = u.SetHp = null;
        u.PlusAtk = u.PlusHp = u.InvertedAuraAtk = u.InvertedAuraHp = 0;
        u.Hp -= hp0; // 永続の +N/+N を外す（UnitGrew の分。このあとの回復で最大まで戻す）
        u.GrantedKeywords = Keyword.None;
        u.GrantedGrowth = default;
        u.GrantedArmor = 0;
        u.GrantedBurn = false;
        u.Held = 0;
        u.Vanish = false;
        u.Frozen = false;
        if (u.Atk != before || hp0 != 0) Events?.Add(new UnitGrew(u.Id, u.Atk - before, -hp0));
        int heal = u.MaxHp - u.Hp;
        u.Hp = u.MaxHp;
        if (heal != 0) Events?.Add(new UnitHealed(u.Id, heal, u.Hp));
    }

    /// <summary>次の自分のターン開始時のマナ +N（魔力の泉）</summary>
    public void AddNextTurnMana(int p, int amount)
    {
        NextTurnMana[p] += amount;
        Events?.Add(new NextTurnManaAdded(p, amount, NextTurnMana[p]));
    }

    /// <summary>pl の本体のライフを N 回復する（上限なし。初期ライフを超えてもよい）。実際に増えた分を返す</summary>
    public int HealFace(int pl, int amount)
    {
        int h = amount;
        if (h <= 0) return 0;
        Life[pl] += h;
        Events?.Add(new FaceHealed(pl, h, Life[pl]));
        return h;
    }

    /// <summary>p の場にある、自分のスペルの数（使っている途中のスペル自身も含む）</summary>
    public int OwnSpellsOnField(int p)
    {
        int n = 0;
        foreach (var s in Spells)
            if (s.Owner == p) n++;
        return n;
    }

    /// <summary>トークンを出す。出したターン扱い。置けない場所なら何もしない</summary>
    public void Summon(int p, Row row, int col, Card token)
    {
        if (At(p, row, col) is not null || !IsLegalCol(col)) return;
        PutToken(p, row, col, token);
    }

    /// <summary>空いている場所にトークンを出す。置ける列かどうかは見ない（破壊された場所の隣など、列の決まりによらず出す能力のため）。埋まっていれば何もしない</summary>
    public void PutToken(int p, Row row, int col, Card token)
    {
        if (At(p, row, col) is null) Put(p, row, col, new Unit(token, token.Hp, p, Turn));
    }

    /// <summary>pl の前衛を、同じ列の後衛に動かす。前衛がいないか、後衛が埋まっていれば何もせず false。突風・滑降風</summary>
    public bool PushToRear(int pl, int col)
    {
        if (At(pl, Row.Front, col) is null || At(pl, Row.Rear, col) is not null) return false;
        Put(pl, Row.Rear, col, Take(pl, Row.Front, col));
        return true;
    }

    /// <summary>【成長】の分だけ、ずっと +A/+H する（負なら減る。攻撃力は0で止まる）。【成長】・妖精女王・軍医</summary>
    public void ApplyGrowth(Unit u, Growth n)
    {
        if (n.IsZero) return;
        if (n.Atk >= 0) GrowUnit(u, n.Atk, n.Hp);
        else Weaken(u, -n.Atk, -n.Hp);
    }

    /// <summary>【成長:+A/+H】を与える（場にある限り続く）。森の祝福・補強・籠城</summary>
    public void GrantGrowth(Unit u, Growth n)
    {
        u.GrantedGrowth += n;
        Events?.Add(new UnitStatusAdded(u.Id, "Growth"));
    }

    /// <summary>【装甲:N】を与える（場にある限り続く）。補強</summary>
    public void GrantArmor(Unit u, int n)
    {
        u.GrantedArmor += n;
        Events?.Add(new UnitStatusAdded(u.Id, "Armor"));
    }

    /// <summary>キーワード能力を与える（場にある限り続く）。毒塗り</summary>
    public void GrantKeyword(Unit u, Keyword kw)
    {
        u.GrantedKeywords |= kw;
        Events?.Add(new UnitStatusAdded(u.Id, kw.ToString()));
    }

    /// <summary>「破壊された場合、消滅する」を与える（場にある限り続く）。聖火</summary>
    public void GrantVanish(Unit u)
    {
        u.Vanish = true;
        Events?.Add(new UnitStatusAdded(u.Id, "Vanish"));
    }

    /// <summary>攻撃できなくする（相手のターン終了時まで。両者の戦闘フェイズで）。今は使うカードがない（2026-12-23 までの霊薬）</summary>
    public void HoldAttack(Unit u)
    {
        u.Held++;
        _buffs.Add(new Buff(u, 0, Turn, Hold: true));
        Events?.Add(new UnitStatusAdded(u.Id, "Held"));
    }

    /// <summary>【凍結】を付与する。戦闘で攻撃せず、戦闘ダメージも受けず、効果は無効になる。そのユニットの側のターン終了時に解ける。
    /// ほかのユニットへの常在効果も止まるので、呼んだ後に <see cref="Refresh"/> が要る</summary>
    public void Freeze(Unit u)
    {
        if (u.Frozen) return;
        u.Frozen = true;
        Events?.Add(new UnitStatusAdded(u.Id, "Frozen"));
    }

    /// <summary>攻撃力・耐久が前に出した値から変わったユニットの今の値を記録する（各操作の終わり）</summary>
    private void EmitStats()
    {
        if (Events is not { } ev) return;
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } u)
                {
                    int a = u.Atk, h = u.Hp, m = u.MaxHp;
                    if (a == u.LoggedAtk && h == u.LoggedHp && m == u.LoggedMaxHp) continue;
                    (u.LoggedAtk, u.LoggedHp, u.LoggedMaxHp) = (a, h, m);
                    ev.Add(new UnitStats(u.Id, a, h, m));
                }
    }

    /// <summary>最後に破壊されたユニットの場所（破壊された時に反応する能力が見る。簒奪者）</summary>
    public Pos LastKilledPos { get; private set; }

    /// <summary>p の場にある設置（なければ null）</summary>
    public SpellOnField? InstallationOf(int p)
    {
        foreach (var s in Spells)
            if (s.Owner == p && s.Card.Spell!.Persistent) return s;
        return null;
    }

    /// <summary>p の設置を墓地に置く（建て替え・焼き討ち・夜襲者・大聖堂の完成）。カウンターもなくなる。なければ何もしない</summary>
    public bool RemoveInstallation(int p)
    {
        for (int i = 0; i < Spells.Count; i++)
        {
            var s = Spells[i];
            if (s.Owner != p || !s.Card.Spell!.Persistent) continue;
            Spells.RemoveAt(i);
            Grave[p].Add(s.Card);
            Counters[p] = 0;
            Events?.Add(new SpellLeft(p, s.Card));
            Refresh(); // 設置の常在効果（鬨の声）が外れる
            return true;
        }
        return false;
    }

    /// <summary>一番新しいスペル（使っている途中のもの）のほかの、場のスペルすべて（両者。設置も）を破壊する。場を離れた時に引く効果（結界）は、全部を片付けてから。焦土</summary>
    public void DestroySpellsExceptNewest()
    {
        if (Spells.Count <= 1) return;
        var gone = Spells.GetRange(0, Spells.Count - 1);
        Spells.RemoveRange(0, gone.Count);
        foreach (var s in gone)
        {
            Grave[s.Owner].Add(s.Card);
            if (s.Card.Spell!.Persistent) Counters[s.Owner] = 0;
            Events?.Add(new SpellLeft(s.Owner, s.Card));
        }
        Refresh();
        foreach (var s in gone)
            DrawCards(s.Owner, s.Card.Spell!.DrawOnLeave);
    }

    /// <summary>カードを手札に加える（大聖堂の熾天使）</summary>
    public void GiveCard(int p, Card card)
    {
        Hand[p].Add(card);
        Events?.Add(new CardCopied(p, card));
    }

    /// <summary>ユニットすべてを同時に破壊する：先に全員に印を付けてから壊すので、一緒に破壊される「他のユニットが破壊されるたび」（奸臣・黒幕）は反応しない。
    /// 片付け（<see cref="Refresh"/>）は呼び出し元で。焦土・破砕・薄氷・大悪魔</summary>
    public void KillTogether(List<(Pos Pos, Unit Unit)> units)
    {
        foreach (var (_, u) in units) u.Doomed = true;
        foreach (var (pos, u) in units)
            if (At(pos) == u) Kill(pos);
    }

    /// <summary>ユニットを破壊する。墓地（撤退なら持ち主の手札、トークンと消滅するユニットは消える）へ送り、破壊された時の効果を起こす（消滅するなら起こさない）</summary>
    public Unit Kill(Pos pos)
    {
        var u = Remove(pos);
        if (!u.Vanishes)
            foreach (var ab in u.Acting._abilities)
                ab.OnDeath(this, u, pos);
        OnUnitDeaths(u, pos);
        return u;
    }

    /// <summary>
    /// 戦闘のラウンドの計算がすべて終わった後、耐久力が0以下のユニットを、まとめて戦場から取り除く。その効果や、なくなった常在効果でさらに倒れれば、それもまとめて繰り返す。
    /// 全員を取り除いてから、「他のユニットが破壊されるたび」→ 破壊時（<see cref="DeathStep"/> の順）を起こすので、列やプレイヤーの順番で結果が変わらない
    /// </summary>
    private void RemoveDead()
    {
        while (true)
        {
            var dead = CollectDead();
            if (dead is null)
            {
                ComputeAuras();
                dead = CollectDead();
                if (dead is null) return;
            }
            foreach (var (pos, _) in dead) Remove(pos);
            ComputeAuras(); // 取り除いたユニットの常在効果（【撤退】・【装甲】を与えるものなど）は、この後の効果には働かない
            foreach (var (pos, u) in dead) OnUnitDeaths(u, pos);
            foreach (var step in DeathSteps)
                foreach (var (pos, u) in dead)
                    if (!u.Vanishes)
                        foreach (var ab in u.Acting._abilities)
                            if (ab.DeathStep == step) ab.OnDeath(this, u, pos);
            ComputeAuras(); // 破壊時の回復・ダメージで変わったライフの分
        }
    }

    private static readonly DeathStep[] DeathSteps = Enum.GetValues<DeathStep>();

    /// <summary>耐久力が0以下のユニット（いなければ null）</summary>
    private List<(Pos Pos, Unit Unit)>? CollectDead()
    {
        List<(Pos, Unit)>? dead = null;
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { Hp: <= 0 } u)
                    (dead ??= new()).Add((new Pos(z / 2, (Row)(z % 2), c), u));
        return dead;
    }

    /// <summary>破壊されたユニットを戦場から取り除き、墓地（撤退なら持ち主の手札、トークンと消滅するユニットは消える）へ送る。破壊された時の効果は、まだ起こさない</summary>
    private Unit Remove(Pos pos)
    {
        var u = Take(pos.Player, pos.Row, pos.Col);
        // トークンは戦場を離れたら消滅する（【撤退】を持っていても手札に戻らない）
        bool gone = u.Card.IsToken || u.Vanishes;
        bool toHand = u.Has(Keyword.Retreat) && !gone;
        Events?.Add(new UnitDestroyed(u.Id, pos, toHand));
        for (int i = _buffs.Count - 1; i >= 0; i--)
            if (_buffs[i].Unit == u) _buffs.RemoveAt(i);
        if (toHand)
            Hand[u.Owner].Add(u.Card);
        else if (!gone)
            Grave[u.Owner].Add(u.Card);
        // 相手のターンに前衛が破壊されたら、同じ列の後衛に印を付ける（簒奪者）
        if (pos.Row == Row.Front && CurrentPlayer != pos.Player && At(pos.Player, Row.Rear, pos.Col) is { } behind)
            behind.FrontLost = true;
        return u;
    }

    /// <summary>ユニット u が pos で破壊された時の、他のユニットと設置の効果</summary>
    private void OnUnitDeaths(Unit u, Pos pos)
    {
        LastKilledPos = pos;
        // 同じ側の他のユニットが破壊された時（奸臣・黒幕）。破壊待ち（耐久0以下）のユニットは反応しない
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(pos.Player, (Row)r, c) is { Acting.HasAllyDeath: true, Hp: > 0, Doomed: false } a)
                    foreach (var ab in a.Card._abilities)
                        ab.OnAllyDeath(this, a, new Pos(pos.Player, (Row)r, c), u);
        // どちらの側のユニットが破壊されても（夜の王）
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { Acting.HasUnitDeath: true, Hp: > 0, Doomed: false } a)
                    foreach (var ab in a.Card._abilities)
                        ab.OnUnitDeath(this, a, new Pos(z / 2, (Row)(z % 2), c), u);
        // 自分の設置（大聖堂）
        if (InstallationOf(pos.Player) is { } inst)
            inst.Card.Spell!.Installation!.OnAllyDeath(this, pos.Player, u);
    }

    /// <summary>一時的な攻撃の増加（相手のターン終了時まで）</summary>
    public void AddBuff(Unit u, int atk)
    {
        u.Bonus += atk;
        _buffs.Add(new Buff(u, atk, Turn));
    }
}
