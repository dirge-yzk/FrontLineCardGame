using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

/// <summary>プレイヤーの手を決めるもの（AI、のちに人間の入力も）</summary>
public interface IPlayerAi
{
    /// <summary>手番 p のプレイフェイズ。mana を使い切るか、止めたいところでカードを出すのをやめる</summary>
    void Play(Game g, int p, int mana);
}

public readonly record struct SpellOnField(int Owner, int Turn, Card Card);

/// <summary>
/// ゲームの状態とルールの処理。
///
/// 盤面：各プレイヤーに前衛と後衛の行。列は整数で、横にいくらでも伸びる（負の列もある）。1列につき前衛1・後衛1。
///
/// 走査の順番（同時に起きることの処理順。ルールの決定事項）：
///   プレイヤー0 → プレイヤー1、それぞれ前衛 → 後衛、列は小さいほうから。
///   例：同時に倒れたユニットはこの順番で墓地へ送られ、破壊された時の効果もこの順番で起きる。
///
/// 常在効果と倒れたユニットの片付け（<see cref="Refresh"/>）：盤面が変わるたびに、常在効果をすべて計算し直し、
/// 耐久が0以下のユニットを上の順番で破壊する。破壊でまた盤面が変わるので、倒れるユニットがなくなるまで繰り返す。
/// </summary>
public sealed class Game
{
    public Rules Rules { get; }
    public IPlayerAi[] Ais { get; set; }
    public Rng Rng { get; set; }

    public readonly int[] Life = new int[2];
    /// <summary>山札切れで負けた（山札が0枚の時に引こうとした）</summary>
    public readonly bool[] DeckedOut = new bool[2];
    /// <summary>このターンにマナチャージをした（1ターンに1回。ターン開始時に戻す）</summary>
    public readonly bool[] Charged = new bool[2];
    /// <summary>次の自分のターン開始時に足すマナ（魔力の泉）。そのターンの開始時に使い切る</summary>
    public readonly int[] NextTurnMana = new int[2];
    /// <summary>このターンに増えたマナ（金貨袋）。手番の側（AI・GameSession）が TakeManaGain で受け取って使えるマナに足す</summary>
    public readonly int[] ManaGain = new int[2];
    /// <summary>
    /// 手番のプレイヤーの残りのマナ（金庫番）。StartTurn で決め、Play で使った分を引き、GainMana で足す。ターン終了時に0にする。
    /// 使えるマナそのものは手番の側（AI・GameSession）が持つ。これは盤面の効果が読むための写し
    /// </summary>
    public int ActiveMana;
    /// <summary>設置の上の印の数（大聖堂の祈り・宝の地図の宝）。設置が場を離れると0に戻る</summary>
    public readonly int[] Marks = new int[2];
    public readonly List<Card>[] Deck;
    public readonly List<Card>[] Hand;
    public readonly List<Card>[] Grave;
    /// <summary>場に残っているスペル（出したターンから、相手のターン終了時まで）</summary>
    public readonly List<SpellOnField> Spells;
    public int Turn;
    public GameStats Stats = new();

    /// <summary>起きたことの記録先（UI 用）。null なら記録しない。複製（AI の先読み）には引き継がない</summary>
    public List<GameEvent>? Events;
    /// <summary>手札を捨てる効果（喰札鬼）で捨てるカード。入っていればその順に捨て、空なら <see cref="ChooseDiscard"/> が自動で選ぶ（人が選ぶとき用）</summary>
    public Queue<Card>? PendingDiscards;
    /// <summary>プレイする時に自分のユニットを破壊する効果（大悪魔）で破壊するユニットの個体ID。入っていればそれを、空なら <see cref="ChooseSacrifice"/> が自動で選ぶ（人が選ぶとき用）</summary>
    public Queue<int>? PendingSacrifices;
    private int _lastUnitId;
    // 戦闘で同時に起きるダメージのまとまりの番号（イベント用。戦闘以外は0）
    private int _group;

    private readonly List<Buff> _buffs;

    // 盤面：_zones[プレイヤー*2 + 行][列 + _offset]
    private Unit?[][] _zones;
    private int _offset;
    private int _width;
    private int _minCol = int.MaxValue, _maxCol = int.MinValue;
    private readonly int[] _count = new int[2];

    private int _cloneEpoch;
    private int _battleStamp;
    private readonly List<Hit> _hits = new();

    private const int InitialWidth = 32;

    public Game(Rules rules, IReadOnlyList<Card> deck0, IReadOnlyList<Card> deck1, IPlayerAi[] ais, Rng rng)
    {
        Rules = rules;
        Ais = ais;
        Rng = rng;
        Life[0] = Life[1] = rules.Life;
        Deck = [new List<Card>(deck0), new List<Card>(deck1)];
        foreach (var d in Deck)
            rng.Shuffle(d);
        Hand = [new List<Card>(), new List<Card>()];
        for (int p = 0; p < 2; p++)
            for (int i = 0; i < rules.HandSize && Deck[p].Count > 0; i++)
                Hand[p].Add(Pop(Deck[p]));
        Grave = [new List<Card>(), new List<Card>()];
        Spells = new();
        _buffs = new();
        _width = InitialWidth;
        _offset = InitialWidth / 2;
        _zones = NewZones(_width);
    }

    /// <summary>空の盤面から始める（試験や状態の読み込み用）。デッキは混ぜない</summary>
    public static Game Empty(Rules rules, IPlayerAi[] ais, Rng rng)
        => new(rules, [], [], ais, rng);

    private Game(Game src)
    {
        Rules = src.Rules;
        Ais = src.Ais;
        Rng = src.Rng;
        Array.Copy(src.Life, Life, 2);
        Array.Copy(src.DeckedOut, DeckedOut, 2);
        Array.Copy(src.Charged, Charged, 2);
        Array.Copy(src.NextTurnMana, NextTurnMana, 2);
        Array.Copy(src.ManaGain, ManaGain, 2);
        ActiveMana = src.ActiveMana;
        Array.Copy(src.Marks, Marks, 2);
        _lastUnitId = src._lastUnitId;
        Deck = [new List<Card>(src.Deck[0]), new List<Card>(src.Deck[1])];
        Hand = [new List<Card>(src.Hand[0]), new List<Card>(src.Hand[1])];
        Grave = [new List<Card>(src.Grave[0]), new List<Card>(src.Grave[1])];
        Spells = new List<SpellOnField>(src.Spells);
        Turn = src.Turn;
        _width = src._width;
        _offset = src._offset;
        _minCol = src._minCol;
        _maxCol = src._maxCol;
        _count[0] = src._count[0];
        _count[1] = src._count[1];
        _zones = NewZones(_width);
        int epoch = ++src._cloneEpoch;
        for (int z = 0; z < 4; z++)
        {
            var from = src._zones[z];
            var to = _zones[z];
            for (int c = _minCol; c <= _maxCol; c++)
            {
                var u = from[c + _offset];
                if (u is null) continue;
                var v = u.CopyForClone();
                u.CloneTo = v;
                u.CloneEpoch = epoch;
                to[c + _offset] = v;
            }
        }
        _buffs = new List<Buff>(src._buffs.Count);
        foreach (var b in src._buffs)
            if (b.Unit.CloneEpoch == epoch)
                _buffs.Add(b with { Unit = b.Unit.CloneTo! });
    }

    /// <summary>AIの読み用に盤面を複製する（集計は持ち越さない。乱数とAIは共有）</summary>
    public Game Clone() => new(this);

    // 負けはライフが0以下か、山札切れ（山札が0枚の時に引こうとした）。処理（プレイ1回、戦闘、ターン終了、ターン開始の引き）は、途中で負けが決まっても止めずに最後まで行い、
    // 終わったところで判定する。相手だけが負けなら勝ち、両者とも負けなら引き分け。

    /// <summary>p が負けの条件を満たしている（ライフが0以下か、山札切れ）</summary>
    public bool Lost(int p) => Life[p] <= 0 || DeckedOut[p];
    /// <summary>決着がついたか</summary>
    public bool IsOver => Lost(0) || Lost(1);
    /// <summary>引き分け（両者とも負けの条件を満たした）</summary>
    public bool IsDraw => Lost(0) && Lost(1);
    /// <summary>勝者（決着がついていないとき、引き分けのときは -1）</summary>
    public int Winner => !IsOver || IsDraw ? -1 : (Lost(0) ? 1 : 0);
    public int CurrentPlayer => (Turn - 1) % 2;

    // ====================================================================
    // 盤面
    // ====================================================================

    private static Unit?[][] NewZones(int width) => [new Unit?[width], new Unit?[width], new Unit?[width], new Unit?[width]];

    public int MinCol => _minCol;
    public int MaxCol => _maxCol;

    public Unit? At(int p, Row row, int col)
    {
        int i = col + _offset;
        if ((uint)i >= (uint)_width) return null;
        return _zones[p * 2 + (int)row][i];
    }

    public Unit? At(Pos pos) => At(pos.Player, pos.Row, pos.Col);

    /// <summary>空いている場所にユニットを置く（プレイではない。トークンを出す、奪う、など）</summary>
    public void Put(int p, Row row, int col, Unit u)
    {
        EnsureCol(col);
        ref var slot = ref _zones[p * 2 + (int)row][col + _offset];
        if (slot is not null) throw new InvalidOperationException($"P{p} {row} {col} は空いていない");
        slot = u;
        _count[p]++;
        if (col < _minCol) _minCol = col;
        if (col > _maxCol) _maxCol = col;
        if (u.Id == 0)
        {
            u.Id = ++_lastUnitId;
            Events?.Add(new UnitAppeared(u.Id, u.Card, new Pos(p, row, col), u.Owner, u.Hp));
        }
        else Events?.Add(new UnitMoved(u.Id, u.TakenFrom, new Pos(p, row, col)));
    }

    /// <summary>ユニットを場から取り除く（破壊ではない。破壊は <see cref="Kill"/>）</summary>
    /// <summary>
    /// ユニットを別のトークンに変える（放牧）。破壊ではないので、破壊された時の効果・祈り・【撤退】は働かない。
    /// 元のカードは持ち主の墓地へ。トークンは同じ場所に、同じ持ち主で出る（受けていたダメージや強化はなくなる）
    /// </summary>
    public void Transform(Pos pos, Card token)
    {
        var old = Take(pos.Player, pos.Row, pos.Col);
        Events?.Add(new UnitDestroyed(old.Id, pos, false));
        if (!old.Card.IsToken) Grave[old.Owner].Add(old.Card);
        Put(pos.Player, pos.Row, pos.Col, new Unit(token, token.Hp, old.Owner, old.Played));
        Refresh();
    }

    public Unit Take(int p, Row row, int col)
    {
        ref var slot = ref _zones[p * 2 + (int)row][col + _offset];
        var u = slot ?? throw new InvalidOperationException($"P{p} {row} {col} にユニットがいない");
        slot = null;
        u.TakenFrom = new Pos(p, row, col);
        _count[p]--;
        if (col == _minCol || col == _maxCol) RecomputeBounds();
        return u;
    }

    private void EnsureCol(int col)
    {
        while (col + _offset < 0 || col + _offset >= _width)
        {
            int nw = _width * 2;
            int noff = _offset + _width / 2;
            var nz = NewZones(nw);
            for (int z = 0; z < 4; z++)
                Array.Copy(_zones[z], 0, nz[z], noff - _offset, _width);
            _zones = nz;
            _width = nw;
            _offset = noff;
        }
    }

    private void RecomputeBounds()
    {
        _minCol = int.MaxValue;
        _maxCol = int.MinValue;
        for (int i = 0; i < _width; i++)
        {
            if (_zones[0][i] is null && _zones[1][i] is null && _zones[2][i] is null && _zones[3][i] is null) continue;
            int c = i - _offset;
            if (c < _minCol) _minCol = c;
            _maxCol = c;
        }
    }

    /// <summary>p の側のユニットの数（前衛と後衛）</summary>
    public int CountUnits(int p) => _count[p];
    /// <summary>盤面の全ユニット数（両者）</summary>
    public int UnitCount() => _count[0] + _count[1];

    /// <summary>p の側のユニット（前衛 → 後衛、列は小さいほうから）</summary>
    public IEnumerable<(Pos Pos, Unit Unit)> UnitsOf(int p)
    {
        foreach (var row in new[] { Row.Front, Row.Rear })
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, row, c) is { } u)
                    yield return (new Pos(p, row, c), u);
    }

    /// <summary>すべてのユニット（走査の順番どおり）</summary>
    public IEnumerable<(Pos Pos, Unit Unit)> AllUnits() => UnitsOf(0).Concat(UnitsOf(1));

    /// <summary>カードの効果が言う「隣の列」（c の両隣）。置ける列（<see cref="IsLegalCol"/>）や、移る先には使わない</summary>
    public IEnumerable<int> Neighbors(int c) => [c - 1, c + 1];

    /// <summary>ユニットを置ける列か（いずれかのユニットがいる列か、その隣。盤面が空なら列0だけ）</summary>
    public bool IsLegalCol(int col)
    {
        if (UnitCount() == 0) return col == 0;
        for (int c = col - 1; c <= col + 1; c++)
            for (int z = 0; z < 4; z++)
            {
                int i = c + _offset;
                if ((uint)i < (uint)_width && _zones[z][i] is not null) return true;
            }
        return false;
    }

    /// <summary>ユニットを置ける列（小さいほうから）</summary>
    public List<int> LegalCols()
    {
        var cols = new List<int>();
        if (UnitCount() == 0)
        {
            cols.Add(0);
            return cols;
        }
        for (int c = _minCol - 1; c <= _maxCol + 1; c++)
            if (IsLegalCol(c)) cols.Add(c);
        return cols;
    }

    /// <summary>p がユニットを置ける場所（列ごとに 前衛 → 後衛）</summary>
    public List<Target> LegalSlots(int p)
    {
        int q = 1 - p;
        var res = new List<Target>();
        foreach (int c in LegalCols())
        {
            if (At(p, Row.Front, c) is null) res.Add(Target.Slot(Row.Front, c));
            if (At(p, Row.Rear, c) is null && RearAllowed(p, c)) res.Add(Target.Slot(Row.Rear, c));
        }
        // 【挑発】相手の前衛に挑発がいれば、その正面の前衛（空いているもの）にしか出せない
        var taunt = res.Where(s => s.Row == Row.Front && At(q, Row.Front, s.Col) is { } t && t.Has(Keyword.Taunt)).ToList();
        return taunt.Count > 0 ? taunt : res;
    }

    /// <summary>後衛に出せる列か：相手のユニットがいる列か、自分のユニットの隣（左右の列か、自分の前衛の真後ろ）。2026-12-21</summary>
    bool RearAllowed(int p, int c)
    {
        int q = 1 - p;
        if (At(q, Row.Front, c) is not null || At(q, Row.Rear, c) is not null) return true;
        if (At(p, Row.Front, c) is not null) return true;
        foreach (int n in new[] { c - 1, c + 1 })
            if (At(p, Row.Front, n) is not null || At(p, Row.Rear, n) is not null) return true;
        return false;
    }

    // ====================================================================
    // カードのプレイ
    // ====================================================================

    /// <summary>実際に払うコスト</summary>
    public int CostOf(int p, Card card)
    {
        int c = card.Cost;
        foreach (var ab in card._abilities)
            c += ab.CostDelta(this, p);
        c = Math.Max(0, c);
        if (card.Kind == CardKind.Unit)
        {
            int d = Discount(p, card);
            if (d > 0) c = Math.Min(c, Math.Max(1, c - d)); // 軽減しても1より下げない（もともと0のものは0）
        }
        return c;
    }

    /// <summary>場にある軽減（大市場。スペル・設置・ユニットのどれに付いてもよい）の合計。判定はカードに書かれたコスト。重なる</summary>
    public int Discount(int p, Card unit)
    {
        int d = 0;
        foreach (var s in Spells)
            if (s.Owner == p)
                foreach (var e in s.Card.Spell!._effects)
                    if (e is ICostDiscount cd) d += cd.Discount(unit);
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u)
                    foreach (var ab in u.Card._abilities)
                        if (ab is ICostDiscount cd) d += cd.Discount(unit);
        return d;
    }

    /// <summary>このターンのマナを増やす（金貨袋）</summary>
    public void GainMana(int p, int amount)
    {
        ManaGain[p] += amount;
        ActiveMana += amount;
        RefreshIfManaWatched();
    }

    /// <summary>残りのマナを読むユニット（金庫番）がいれば、常在効果を計算し直す</summary>
    private void RefreshIfManaWatched()
    {
        foreach (var (_, u) in AllUnits())
            if (u.Card._abilities.Any(a => a is Cards.Abilities.VaultKeeper)) { Refresh(); EmitStats(); return; }
    }

    /// <summary>このターンに増えたマナを受け取る（手番の側が、使えるマナに足す）</summary>
    public int TakeManaGain(int p)
    {
        int m = ManaGain[p];
        ManaGain[p] = 0;
        return m;
    }

    /// <summary>永続の -A/-H（衰弱・汚染水）。攻撃力は0で止める（それより下の分は捨てる）</summary>
    public void Weaken(Unit u, int atk, int hp)
    {
        int a = Math.Min(atk, u.Atk);
        GrowUnit(u, -a, -hp);
    }

    /// <summary>p のライフが相手より少ないか（同じでは満たさない）。貧民街</summary>
    public bool Behind(int p) => Life[p] < Life[1 - p];

    /// <summary>コスト以外の条件でプレイできるか</summary>
    public bool CanPlay(int p, Card card)
    {
        foreach (var s in Spells) // 焦土が場にある間は、誰もカードをプレイできない
            if (s.Card.Spell!._effects.Any(e => e is Cards.Effects.NoPlayWhileOnField)) return false;
        foreach (var ab in card._abilities)
            if (!ab.CanPlay(this, p)) return false;
        return true;
    }

    /// <summary>カードの対象の候補（ユニットなら置ける場所）。対象のいらないスペルは [None]。プレイできなければ空</summary>
    public List<Target> Targets(int p, Card card)
    {
        if (!CanPlay(p, card)) return [];
        if (!card.IsSpell) return LegalSlots(p);
        int q = 1 - p;
        var res = new List<Target>();
        switch (card.Spell!.Target)
        {
            case TargetRule.None:
                res.Add(Target.None);
                break;
            case TargetRule.EnemyUnit:
                AddUnitSlots(res, q);
                foreach (var e in card.Spell._effects)
                    if (e is ITargetFilter f)
                        res.RemoveAll(t => At(q, t.Row, t.Col) is not { } u || !f.Allows(u));
                break;
            case TargetRule.EnemyUnitOrFace:
                res.Add(Target.None); // 相手プレイヤー
                AddUnitSlots(res, q);
                break;
            case TargetRule.OwnUnit:
                AddUnitSlots(res, p);
                break;
            case TargetRule.EnemyKeywordUnit:
                for (int r = 0; r < 2; r++)
                    for (int c = _minCol; c <= _maxCol; c++)
                        if (At(q, (Row)r, c) is { } k && k.Card.HasKeywordAbility && !k.Has(Keyword.Untargetable))
                            res.Add(Target.Slot((Row)r, c));
                break;
            case TargetRule.EnemyUnitOrNone:
                for (int r = 0; r < 2; r++)
                    for (int c = _minCol; c <= _maxCol; c++)
                        if (At(q, (Row)r, c) is { } f && !f.Has(Keyword.Untargetable))
                            res.Add(Target.Slot((Row)r, c));
                if (res.Count == 0) res.Add(Target.None); // 相手のユニットがいなければ、凍結なしで使える（霊薬）
                break;
            case TargetRule.OwnEmptyFront:
                foreach (var s in LegalSlots(p))
                    if (s.Row == Row.Front) res.Add(s);
                if (res.Count == 0) res.Add(Target.None); // 空きがなければ、何も出さずに使える
                break;
            case TargetRule.SpellOnField:
                for (int i = 0; i < Spells.Count; i++)
                {
                    var sc = Spells[i].Card;
                    if (sc.Name == card.Name) continue;
                    bool dup = false;
                    for (int j = 0; j < i; j++)
                        if (ReferenceEquals(Spells[j].Card, sc)) { dup = true; break; }
                    if (!dup) res.Add(Target.Spell(i));
                }
                break;
            case TargetRule.EnemyFrontWithEmptyRear:
                for (int c = _minCol; c <= _maxCol; c++)
                    if (At(q, Row.Front, c) is { } e && !e.Has(Keyword.Untargetable) && At(q, Row.Rear, c) is null)
                        res.Add(Target.Slot(Row.Front, c));
                break;
            case TargetRule.EnemyFrontFacingEmpty:
                for (int c = _minCol; c <= _maxCol; c++)
                    if (At(q, Row.Front, c) is { } e && !e.Has(Keyword.Untargetable) && At(p, Row.Front, c) is null)
                        res.Add(Target.Column(c));
                break;
        }
        return res;
    }

    private void AddUnitSlots(List<Target> res, int pl)
    {
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(pl, (Row)r, c) is { } u && !u.Has(Keyword.Untargetable))
                    res.Add(Target.Slot((Row)r, c));
    }

    /// <summary>カードをプレイする（コストの支払いは呼ぶ側。AI がマナを数える）</summary>
    public void Play(int p, Card card, Target target)
    {
        ActiveMana -= CostOf(p, card);
        if (card.IsSpell) Cast(p, card, target);
        else Place(p, card, target);
        RefreshIfManaWatched(); // 使ったマナの分（スペルの効果が Refresh しないこともある）
    }

    /// <summary>ユニットをプレイする</summary>
    public void Place(int p, Card card, Target slot)
    {
        if (slot.Kind != TargetKind.Slot || At(p, slot.Row, slot.Col) is not null || !IsLegalCol(slot.Col))
            throw new InvalidOperationException($"{card} を {slot} には置けない");
        if (!Hand[p].Remove(card)) throw new InvalidOperationException($"{card} が手札にない");
        Events?.Add(new CardPlayed(p, card, slot));
        foreach (var ab in card._abilities)
            ab.BeforePlay(this, p);
        var u = new Unit(card, card.Hp, p, Turn);
        Put(p, slot.Row, slot.Col, u);
        Stats.Placed++;
        var pos = new Pos(p, slot.Row, slot.Col);
        foreach (var ab in card._abilities)
            ab.OnPlay(this, u, pos);
        Refresh();
        EmitStats();
    }

    /// <summary>スペルを使う</summary>
    public void Cast(int p, Card card, Target target)
    {
        if (!Hand[p].Remove(card)) throw new InvalidOperationException($"{card} が手札にない");
        Events?.Add(new CardPlayed(p, card, target));
        if (card.Spell!.Persistent)
        {
            // 設置は場に1枚だけ：自分のも相手のも墓地へ（上書き）
            RemoveInstallation(p);
            RemoveInstallation(1 - p);
        }
        Spells.Add(new SpellOnField(p, Turn, card));
        Stats.Spells++;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u)
                    foreach (var ab in u.Card._abilities)
                        ab.OnControllerCastSpell(this, u);
        foreach (var e in card.Spell!._effects)
            e.Resolve(this, p, target);
        EmitStats();
    }

    // ====================================================================
    // 効果から使う処理
    // ====================================================================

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

    /// <summary>マナチャージができるか（1ターンに1回、手札があれば）</summary>
    public bool CanCharge(int p) => !Charged[p] && Hand[p].Count > 0;

    /// <summary>マナチャージ：手札のカードを1枚墓地へ送り、このターンのマナを+1する（1ターンに1回。捨てる効果とは別で、捨てた時の効果は起きない）</summary>
    public void Charge(int p, Card card)
    {
        if (!CanCharge(p) || !Hand[p].Remove(card)) throw new InvalidOperationException("マナチャージできない");
        Charged[p] = true;
        Grave[p].Add(card);
        Stats.Charges[p]++;
        Events?.Add(new ManaCharged(p, card));
        GainMana(p, 1);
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

    /// <summary>pl の本体のライフを d 減らす（守りの結界は計算ずみの値）。本体のダメージに反応する能力（共生獣）を起こす</summary>
    public void HurtFace(int pl, int d, int? sourceId = null) => HurtFace(pl, d, sourceId, log: true);

    private void HurtFace(int pl, int d, int? sourceId, bool log)
    {
        if (d <= 0) return;
        Life[pl] -= d;
        if (log) Events?.Add(new FaceDamaged(pl, d, sourceId, _group, Life[pl]));
        bool any = false;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(pl, (Row)r, c) is { Card.HasOwnerFaceDamaged: true } u)
                {
                    foreach (var ab in u.Card._abilities)
                        ab.OnOwnerFaceDamaged(this, u, d);
                    any = true;
                }
        if (any) Refresh();
    }

    /// <summary>ユニットにダメージを与え、耐久が0以下なら破壊する。破壊したら true</summary>
    public bool DamageUnit(Pos pos, int amount)
    {
        var u = At(pos) ?? throw new InvalidOperationException($"{pos} にユニットがいない");
        Hurt(u, amount);
        if (u.Hp > 0 || u.Card.DefersDeath) return false;
        Kill(pos);
        return true;
    }

    /// <summary>ユニットに戦闘以外のダメージを与える（破壊は呼び出し元の片付けで）。耐久を減らす処理はすべてここか戦闘を通す（イベントの記録のため）</summary>
    public void Hurt(Unit u, int amount, Unit? source = null)
    {
        amount = Math.Max(0, amount - u.Armor);
        u.Hp -= amount;
        Events?.Add(new UnitDamaged(u.Id, amount, source?.Id, _group, u.Hp));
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
        u.Grow += amount;
        u.Hp += amount;
        Events?.Add(new UnitGrew(u.Id, amount, amount));
    }

    /// <summary>ずっと +atk/+hp（攻撃と耐久で違う量。大悪魔）</summary>
    public void GrowUnit(Unit u, int atk, int hp)
    {
        u.Grow += hp;
        u.Bonus += atk - hp;
        u.Hp += hp;
        Events?.Add(new UnitGrew(u.Id, atk, hp));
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

    /// <summary>ユニットのダメージを取り除き、スペルや能力で付いた修正（攻撃・耐久・キーワード・盾撃・凍結）をすべてなくす。常在効果は残る。時間の逆行</summary>
    public void ResetUnit(Unit u)
    {
        for (int i = _buffs.Count - 1; i >= 0; i--)
            if (_buffs[i].Unit == u) _buffs.RemoveAt(i);
        int atk0 = u.Bonus + u.Grow, hp0 = u.Grow;
        u.Bonus = 0;
        u.Grow = 0;
        u.Hp -= hp0; // 永続の +N/+N を外す（UnitGrew の分。このあとの回復で最大まで戻す）
        u.TempKeywords = Keyword.None;
        u.GrantedKeywords = Keyword.None;
        u.GrantedGrowth = 0;
        u.GrantedArmor = 0;
        u.GrantedRegen = 0;
        u.HpCombat = false;
        u.Frozen = 0;
        if (atk0 != 0 || hp0 != 0) Events?.Add(new UnitGrew(u.Id, -atk0, -hp0));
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

    /// <summary>場のスペルと同じカードを手札に加える（複製）</summary>
    public void CopyToHand(int p, Card card)
    {
        Hand[p].Add(card);
        Events?.Add(new CardCopied(p, card));
    }

    /// <summary>トークンを出す（緊急招集）。出したターン扱い</summary>
    public void Summon(int p, Row row, int col, Card token)
    {
        if (At(p, row, col) is not null || !IsLegalCol(col)) return;
        Put(p, row, col, new Unit(token, token.Hp, p, Turn));
    }

    /// <summary>+N/+N する（N が負なら -N/-N。攻撃力は0で止まる）。【成長】・妖精女王</summary>
    public void ApplyGrowth(Unit u, int n)
    {
        if (n > 0) GrowUnit(u, n);
        else if (n < 0) Weaken(u, -n, -n);
    }

    /// <summary>【成長:N】を与える（場にある限り続く）。森の祝福</summary>
    public void GrantGrowth(Unit u, int n)
    {
        u.GrantedGrowth += n;
        Events?.Add(new UnitStatusAdded(u.Id, "Growth"));
    }

    /// <summary>【再生:N】を与える（場にある限り続く）。籠城・補強</summary>
    public void GrantRegen(Unit u, int n)
    {
        u.GrantedRegen += n;
        Events?.Add(new UnitStatusAdded(u.Id, "Regen"));
    }

    /// <summary>【装甲:N】を与える（場にある限り続く）。補強</summary>
    public void GrantArmor(Unit u, int n)
    {
        u.GrantedArmor += n;
        Events?.Add(new UnitStatusAdded(u.Id, "Armor"));
    }

    /// <summary>一時的にキーワード能力を与える（相手のターン終了時まで）。毒塗り</summary>
    /// <summary>キーワード能力を与える（場にある限り続く）。毒塗り</summary>
    public void GrantKeyword(Unit u, Keyword kw)
    {
        u.GrantedKeywords |= kw;
        Events?.Add(new UnitStatusAdded(u.Id, kw.ToString()));
    }

    public void AddTempKeyword(Unit u, Keyword kw)
    {
        u.TempKeywords |= kw;
        _buffs.Add(new Buff(u, 0, Turn, kw, false));
        Events?.Add(new UnitStatusAdded(u.Id, kw.ToString()));
    }

    /// <summary>一時的に +N/+N する（相手のターン終了時まで）。焼き討ち</summary>
    public void AddTempGrow(Unit u, int n)
    {
        u.Grow += n;
        u.Hp += n;
        _buffs.Add(new Buff(u, 0, Turn, Grow: n));
        Events?.Add(new UnitGrew(u.Id, n, n));
    }

    /// <summary>攻撃できなくする（相手のターン終了時まで。射撃と先制攻撃も。反撃と撃ち返しはする）。霊薬の凍結</summary>
    public void Freeze(Unit u)
    {
        u.Frozen++;
        _buffs.Add(new Buff(u, 0, Turn, Keyword.None, true));
        Events?.Add(new UnitStatusAdded(u.Id, "Frozen"));
    }

    /// <summary>プレイする時に破壊する自分のユニットを選ぶ（大悪魔）。PendingSacrifices があればそれ、なければ盤面の価値（AI の評価）が一番低いもの。いなければ null</summary>
    public Pos? ChooseSacrifice(int p)
    {
        if (PendingSacrifices is { Count: > 0 } q)
        {
            int id = q.Dequeue();
            foreach (var (pos, u) in UnitsOf(p))
                if (u.Id == id) return pos;
        }
        Pos? best = null;
        double bv = 0;
        foreach (var (pos, u) in UnitsOf(p))
        {
            double v = Ai.SearchAi.UnitValue(this, pos, u);
            if (best is null || v < bv) { best = pos; bv = v; }
        }
        return best;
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

    /// <summary>前衛のユニットが今のターンに本体を攻撃できるか（召喚酔いがない、または【速攻】。離反工作で奪ったターンは不可）</summary>
    public bool CanHitFace(Unit u) => (u.Played != Turn || u.Has(Keyword.Charge)) && u.NoFaceTurn != Turn;

    /// <summary>u が戦闘で与えるダメージ（攻撃力。盾撃を受けたユニットは Unit.Atk が耐久力との高い方になっている）</summary>
    public int CombatDamage(Unit u, int side) => u.Atk;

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

    /// <summary>p の場にある設置（なければ null）</summary>
    public SpellOnField? InstallationOf(int p)
    {
        foreach (var s in Spells)
            if (s.Owner == p && s.Card.Spell!.Persistent) return s;
        return null;
    }

    /// <summary>p の設置を墓地に置く（建て替え・焼き討ち・夜襲者・大聖堂の完成）。印もなくなる。なければ何もしない</summary>
    public bool RemoveInstallation(int p)
    {
        for (int i = 0; i < Spells.Count; i++)
        {
            var s = Spells[i];
            if (s.Owner != p || !s.Card.Spell!.Persistent) continue;
            Spells.RemoveAt(i);
            Grave[p].Add(s.Card);
            Marks[p] = 0;
            Events?.Add(new SpellLeft(p, s.Card));
            Refresh(); // 設置の常在効果（鬨の声）が外れる
            return true;
        }
        return false;
    }

    /// <summary>カードを手札に加える（大聖堂の大天使）</summary>
    public void GiveCard(int p, Card card)
    {
        Hand[p].Add(card);
        Events?.Add(new CardCopied(p, card));
    }

    /// <summary>ユニットを破壊する。墓地（撤退なら持ち主の手札、トークンは消える）へ送り、破壊された時の効果を起こす</summary>
    public Unit Kill(Pos pos)
    {
        var u = Take(pos.Player, pos.Row, pos.Col);
        LastKilledPos = pos;
        // トークンは戦場を離れたら消滅する（【撤退】を持っていても手札に戻らない）
        bool toHand = u.Has(Keyword.Retreat) && !u.Card.IsToken;
        Events?.Add(new UnitDestroyed(u.Id, pos, toHand));
        for (int i = _buffs.Count - 1; i >= 0; i--)
            if (_buffs[i].Unit == u) _buffs.RemoveAt(i);
        if (toHand)
            Hand[u.Owner].Add(u.Card);
        else if (!u.Card.IsToken)
            Grave[u.Owner].Add(u.Card);
        // 相手のターンに前衛が破壊されたら、同じ列の後衛に印を付ける（簒奪者）
        if (pos.Row == Row.Front && CurrentPlayer != pos.Player && At(pos.Player, Row.Rear, pos.Col) is { } behind)
            behind.FrontLost = true;
        foreach (var ab in u.Card._abilities)
            ab.OnDeath(this, u, pos);
        // 同じ側の他のユニットが破壊された時（奸臣・黒幕）。破壊待ち（耐久0以下）のユニットは反応しない
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(pos.Player, (Row)r, c) is { Card.HasAllyDeath: true, Hp: > 0, Doomed: false } a)
                    foreach (var ab in a.Card._abilities)
                        ab.OnAllyDeath(this, a, new Pos(pos.Player, (Row)r, c), u);
        // 自分の設置（大聖堂の祈り）
        if (InstallationOf(pos.Player) is { } inst)
            inst.Card.Spell!.Installation!.OnAllyDeath(this, pos.Player, u);
        return u;
    }

    /// <summary>一時的な攻撃の増加（相手のターン終了時まで）</summary>
    public void AddBuff(Unit u, int atk)
    {
        u.Bonus += atk;
        _buffs.Add(new Buff(u, atk, Turn));
    }

    // ====================================================================
    // 常在効果と片付け
    // ====================================================================

    /// <summary>常在効果を計算し直し、耐久が0以下のユニットを破壊する。倒れるユニットがなくなるまで繰り返す</summary>
    public void Refresh()
    {
        var dead = new List<Pos>();
        while (true)
        {
            ComputeAuras();
            for (int z = 0; z < 4; z++)
                for (int c = _minCol; c <= _maxCol; c++)
                    if (_zones[z][c + _offset] is { Hp: <= 0, Card.DefersDeath: false })
                        dead.Add(new Pos(z / 2, (Row)(z % 2), c));
            if (dead.Count == 0) return;
            foreach (var pos in dead)
                if (At(pos) is { Hp: <= 0 })
                    Kill(pos);
            dead.Clear();
        }
    }

    /// <summary>常在効果を計算し直す。効果がほかのユニットの攻撃力を参照する（英雄）ので、値が変わらなくなるまで繰り返す（上限あり）</summary>
    private void ComputeAuras()
    {
        for (int i = 0; i < 8 && ComputeAurasOnce(); i++) { }
    }

    /// <summary>常在効果を1回計算する。どれかの値が変わったら true</summary>
    private bool ComputeAurasOnce()
    {
        bool any = false;
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } u)
                {
                    u.NextAuraAtk = u.NextAuraHp = 0;
                    u.NextAuraKeywords = Keyword.None;
                    u.NextAuraHeld = false;
                    if (u.Card.HasContinuous || u.AuraAtk != 0 || u.AuraHp != 0 || u.AuraKeywords != Keyword.None || u.AuraHeld) any = true;
                }
        foreach (var s in Spells)
            if (s.Card.Spell!.Installation is { HasContinuous: true }) any = true;
        if (!any) return false;
        bool changed = false;
        // 設置の常在効果（鬨の声）。【禁呪】のユニットには効かない（効果の側で見る）
        foreach (var s in Spells)
            if (s.Card.Spell!.Installation is { HasContinuous: true } inst)
                inst.Continuous(this, s.Owner);
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { Card.HasContinuous: true } u)
                {
                    var pos = new Pos(z / 2, (Row)(z % 2), c);
                    foreach (var ab in u.Card._abilities)
                        ab.Continuous(this, u, pos);
                }
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } u)
                {
                    if (u.AuraAtk != u.NextAuraAtk || u.AuraKeywords != u.NextAuraKeywords || u.AuraHeld != u.NextAuraHeld) changed = true;
                    u.AuraAtk = u.NextAuraAtk;
                    u.AuraKeywords = u.NextAuraKeywords;
                    u.AuraHeld = u.NextAuraHeld;
                    if (u.NextAuraHp != u.AuraHp)
                    {
                        u.Hp += u.NextAuraHp - u.AuraHp;
                        Events?.Add(new UnitAuraChanged(u.Id, u.NextAuraHp - u.AuraHp, u.Hp));
                        u.AuraHp = u.NextAuraHp;
                        changed = true;
                    }
                }
        return changed;
    }

    // ====================================================================
    // ターンの進行
    // ====================================================================

    /// <summary>次のターンを始める（ターン数を進め、マナを計算し、引く）。マナを返す。山札切れなどで決着がついたら -1</summary>
    public int StartTurn()
    {
        Turn++;
        int p = CurrentPlayer;
        ManaGain[0] = ManaGain[1] = 0;
        Charged[0] = Charged[1] = false;
        Refresh(); // ターン数で決まる常在効果（時の番人）
        // 魔力の泉：このターンの開始時に割れるユニット。マナには数えず（自身の +1 もなし）、割れた時のマナを足す。破壊は TurnStarted の後
        var bursting = UnitsOf(p).Where(x => x.Unit.Card._abilities.Any(ab => ab.DiesAtTurnStart(this, x.Unit))).ToList();
        int burst = bursting.Sum(x => x.Unit.Card._abilities.Sum(ab => ab.BurstMana));
        int fieldMana = UnitCount() - bursting.Count + Spells.Count;
        int mana = Rules.BaseMana + fieldMana + NextTurnMana[p] + burst;
        NextTurnMana[p] = 0;
        int draws = Rules.DrawPerTurn + bursting.Sum(x => x.Unit.Card._abilities.Sum(ab => ab.BurstDraw));
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u && !bursting.Any(x => x.Unit == u))
                    foreach (var ab in u.Card._abilities)
                    {
                        mana += ab.TurnStartMana(this, u);
                        draws += ab.TurnStartDraw(this, u);
                    }
        if (Turn == 1 && Rules.FirstTurnMana is int m)
            mana = m;
        // 設置のターン開始時（闇市：自分にダメージ、引く、マナ）
        if (InstallationOf(p) is { } inst)
        {
            mana += inst.Card.Spell!.Installation!.OnOwnerTurnStart(this, p);
            draws += inst.Card.Spell!.Installation!.TurnStartDraw;
        }
        mana = Math.Max(0, mana); // 維持コスト・傭兵団でも0より下がらない
        Events?.Add(new TurnStarted(Turn, p, mana) { FieldMana = fieldMana });
        foreach (var (pos, u) in bursting)
            if (At(pos) == u) Kill(pos);
        if (bursting.Count > 0) Refresh(); // 孤高の騎士などの「他のユニットがいない間」を割れた後の盤面で計算し直す
        for (int i = 0; i < draws && !DeckedOut[p]; i++)
            DrawCard(p);
        if (!IsOver)
        {
            ActiveMana = mana;
            if (mana > 0) Refresh(); // 残りのマナで決まる常在効果（金庫番）
        }
        EmitStats();
        return IsOver ? -1 : mana;
    }

    public void PlayTurn()
    {
        int mana = StartTurn();
        if (mana < 0) return;
        int p = CurrentPlayer;
        Ais[p].Play(this, p, mana);
        if (IsOver) return;
        Battle(p);
        if (IsOver) return;
        EndTurn(p);
    }

    /// <summary>決着かターン上限まで進める。勝者を返す（両者のライフが0以下の引き分けと、ターン上限の引き分けは null）</summary>
    public int? Run()
    {
        while (!IsOver && Turn < Rules.TurnCap)
            PlayTurn();
        Stats.Turns = Turn;
        return Winner >= 0 ? Winner : null;
    }

    // ====================================================================
    // 戦闘
    // ====================================================================

    /// <summary>戦闘のダメージ1つ分。Source のないもの（投石機などの効果のダメージ）は道連れ・処刑人・戦争の化身の対象外。
    /// Front は対象が前衛にいるか（作った時点）</summary>
    private readonly record struct Hit(Unit Target, int Damage, Unit? Source, bool Front, Unit? Origin = null);

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、射撃と同時に与えるダメージを足す。前衛のユニットだけを対象にできる</summary>
    public void QueueBattleDamage(Unit target, int damage, Unit? origin = null) => _hits.Add(new Hit(target, damage, null, true, origin));

    /// <summary>戦闘フェイズの初め（<see cref="Ability.OnOwnBattleStart"/>）に、相手の本体へのダメージを足す（戦闘の本体へのダメージと一緒に与える。結界で減る）。鷹匠</summary>
    public void QueueBattleFaceDamage(Unit origin, int damage) => _queuedFace.Add((origin, damage));
    private readonly List<(Unit, int)> _queuedFace = new();

    /// <summary>手番 p の戦闘フェイズ。射撃と先制攻撃 → 前衛同士の戦闘と本体への攻撃（それぞれ同時に解決）</summary>
    public void Battle(int p)
    {
        // 攻撃時+N：この戦闘の間だけ
        List<(Unit, int)>? boosted = null;
        List<Unit>? guarded = null;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u && u.Card.BattleAtkBonus != 0)
                {
                    u.Bonus += u.Card.BattleAtkBonus;
                    (boosted ??= new()).Add((u, u.Card.BattleAtkBonus));
                }
        // 相手ターン+N：相手の戦闘の間だけ
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(1 - p, (Row)r, c) is { } u)
                {
                    if (u.Card.DefendAtkBonus != 0)
                    {
                        u.Bonus += u.Card.DefendAtkBonus;
                        (boosted ??= new()).Add((u, u.Card.DefendAtkBonus));
                    }
                    if (u.Card.DefendKeywords != Keyword.None) // 相手の戦闘の間だけのキーワード能力（前哨の【先制攻撃】）
                    {
                        u.BattleKeywords = u.Card.DefendKeywords;
                        (guarded ??= new()).Add(u);
                    }
                }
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
            if (guarded is not null)
                foreach (var u in guarded)
                    u.BattleKeywords = Keyword.None;
        }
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
            if (At(p, Row.Rear, c) is { Card.HasOwnBattleStart: true } a)
                foreach (var ab in a.Card._abilities)
                    ab.OnOwnBattleStart(this, a, new Pos(p, Row.Rear, c));
        for (int c = _minCol; c <= _maxCol; c++)
            if (At(p, Row.Front, c) is { Card.HasOwnBattleStart: true } a)
                foreach (var ab in a.Card._abilities)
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
            if (u is null) continue;
            var (e, ec, counter) = Opponent(q, c, u);
            if (u.CantAttack) continue; // 霊薬の凍結・大海魔：攻撃しないので、先制攻撃のやり取りも起きない（通常の相手と同じ）
            if (u.Card.Vaults)
            {
                // 軽業師：正面を飛び越えて同じ列の後衛を攻撃する（後衛からは反撃を受ける。正面からは受けない）
                if (At(q, Row.Rear, c) is { } vb)
                {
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
            if (u is null) continue;
            var (e, ec, counter) = Opponent(q, c, u);
            if (u.CantAttack)
            {
                // 霊薬の凍結・大海魔：攻撃しない。正面の相手からの反撃（相手は攻撃しないので、なし）もない
                continue;
            }
            bool canHitFace = CanHitFace(u);
            if (u.Card.Vaults)
            {
                // 軽業師：同じ列の相手の後衛を攻撃する。後衛がいなければ本体
                if (At(q, Row.Rear, c) is { } vb)
                {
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
                foreach (var ab in u.Card._abilities)
                    ab.OnCombatFaceDamage(this, u, p);
        // 攻撃した後（玉乗り・妖刀）。生き残って、まだ p の前衛にいるものだけ
        if (attackers is not null)
            foreach (var u in attackers)
            {
                if (!u.Card.HasAfterAttack || u.Hp <= 0) continue;
                for (int c = _minCol; c <= _maxCol; c++)
                    if (At(p, Row.Front, c) == u)
                    {
                        foreach (var ab in u.Card._abilities)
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
            bool holds = a.CantAttack || (a.Card.HoldsFireOnPlayTurn && a.Played == Turn); // 霊薬の凍結・大海魔
            if (!holds && a.Has(Keyword.FirstStrike) == firstStrike)
            {
                if (a.Has(Keyword.Flank))
                {
                    // 【射撃】【側面攻撃】：正面の前衛、いなければ1つ中央寄りの列の前衛（本体は撃たない）
                    if (FlankCol(q, c) is int k) hits.Add(new Hit(At(q, Row.Front, k)!, Dmg(a, At(q, Row.Front, k)!), a, true));
                }
                else if (a.Has(Keyword.Trample))
                    face += PiercingShot(q, c, a, hits);
                else if (At(q, Row.Front, c) is { } e)
                    hits.Add(new Hit(e, Dmg(a, e), a, true));
            }
            var b = At(q, Row.Rear, c);
            var f = At(p, Row.Front, c);
            if (b is not null && b.Has(Keyword.Shooter) && b.Has(Keyword.FirstStrike) == firstStrike && f is not null)
                hits.Add(new Hit(f, Dmg(b, f), b, true));
        }
        return face;
    }

    /// <summary>【射撃】【貫通】：同じ列の前衛 → 後衛 → 本体の順に、余ったダメージを送る（空いていれば次へ）。本体に入る分を返す</summary>
    private int PiercingShot(int q, int c, Unit a, List<Hit> hits)
    {
        int rest = CombatDamage(a, 1 - q);
        if (At(q, Row.Front, c) is { } e)
        {
            hits.Add(new Hit(e, rest, a, true));
            rest -= Math.Max(0, e.Hp);
            if (rest <= 0) return 0;
        }
        if (At(q, Row.Rear, c) is { } b)
        {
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
        int d = FaceDamage(q, CombatDamage(u, 1 - q));
        if (d > 0 && u.Card.HasCombatFaceDamage) (dealers ??= new()).Add(u);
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
                    bonus += w.Card.FrontCombatDamageBonus;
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
            if (h.Source is null || !h.Source.Card.HasCombatKill || h.Damage <= 0 || h.Target.Hp > 0 || h.Target.Card.DefersDeath || h.Source.Hp <= 0) continue;
            done ??= new();
            if (done.Contains((h.Source, h.Target))) continue;
            done.Add((h.Source, h.Target));
            foreach (var ab in h.Source.Card._abilities)
                ab.OnCombatKill(this, h.Source, h.Target);
        }
        var cols = new List<int>();
        for (int pl = 0; pl < 2; pl++)
            for (int r = 0; r < 2; r++)
            {
                cols.Clear();
                for (int c = _minCol; c <= _maxCol; c++)
                    if (At(pl, (Row)r, c) is { Hp: <= 0, Card.DefersDeath: false }) cols.Add(c);
                foreach (int c in cols)
                    if (At(pl, (Row)r, c) is { Hp: <= 0 })
                        Kill(new Pos(pl, (Row)r, c));
            }
        Refresh();
    }

    // ====================================================================
    // ターン終了
    // ====================================================================

    /// <summary>ターン終了時の処理（ターン終了時の効果 → 前進 → スペルと一時的な効果の期限切れ）</summary>
    public void EndTurn(int p)
    {
        ActiveMana = 0; // 残りのマナはターンの終わりで消える（相手のターンは、その StartTurn で決まる）
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } u)
                {
                    var pos = new Pos(z / 2, (Row)(z % 2), c);
                    foreach (var ab in u.Card._abilities)
                        ab.OnTurnEnd(this, u, pos, p);
                    // スペルで得た【再生:X】：各ターン終了時（両者のターン）
                    if (u.GrantedRegen > 0 && At(pos) == u) Heal(u, u.GrantedRegen);
                    // 【成長:X】：自分のターン終了時（手番の側のユニットだけ）
                    if (pos.Player == p && u.Growth != 0 && At(pos) == u) ApplyGrowth(u, u.Growth);
                }
        if (InstallationOf(p) is { } inst) inst.Card.Spell!.Installation!.OnOwnerTurnEnd(this, p); // 修道院
        // 破壊をターン終了時まで待つユニット（共生獣）：ターン終了時の回復などの後で、まだ耐久が0以下なら破壊
        foreach (var (pos, u) in AllUnits().Where(x => x.Unit.Card.DefersDeath && x.Unit.Hp <= 0).ToList())
            if (At(pos) == u) Kill(pos);
        // ターン終了時の効果（【成長:-1】・妖精女王・吸血蛭）で耐久が0以下になったユニットは、前進の前に破壊する
        Refresh();

        // 前進（手番プレイヤーだけ）：前衛が空いている列の後衛が前へ
        for (int c = _minCol; c <= _maxCol; c++)
        {
            if (At(p, Row.Front, c) is not null || At(p, Row.Rear, c) is not { } r || r.Card.NoAdvance) continue;
            var u = Take(p, Row.Rear, c);
            Put(p, Row.Front, c, u);
            foreach (var ab in u.Card._abilities)
                ab.OnAdvance(this, u);
        }
        foreach (var (_, u) in UnitsOf(p))
            u.FrontLost = false; // 相手のターンに前衛を失った印は、次の自分のターンの終わりまで
        Refresh();

        // 前のターン（相手のターン）に出したスペルが場を離れる。場を離れた時に引く効果（守りの結界）は、全部を片付けてから
        List<SpellOnField>? left = null;
        for (int i = 0; i < Spells.Count;)
        {
            var s = Spells[i];
            if (s.Turn != Turn && !s.Card.Spell!.Persistent) // 設置は残る
            {
                Grave[s.Owner].Add(s.Card);
                Spells.RemoveAt(i);
                Events?.Add(new SpellLeft(s.Owner, s.Card));
                (left ??= new()).Add(s);
            }
            else i++;
        }
        bool growExpired = false;
        if (left is not null)
            foreach (var s in left)
                for (int k = 0; k < s.Card.Spell!.DrawOnLeave; k++)
                    DrawCard(s.Owner);
        for (int i = 0; i < _buffs.Count;)
        {
            var b = _buffs[i];
            if (b.Turn != Turn)
            {
                b.Unit.Bonus -= b.Amount;
                if (b.Freeze) b.Unit.Frozen--;
                if (b.Grow != 0)
                {
                    // 一時的な +N/+N（焼き討ち）が切れる。受けたダメージは残るので、耐久が0以下なら下の片付けで破壊
                    b.Unit.Grow -= b.Grow;
                    b.Unit.Hp -= b.Grow;
                    Events?.Add(new UnitGrew(b.Unit.Id, -b.Grow, -b.Grow)); // 画面の盤面も同じだけ戻す
                    growExpired = true;
                }
                _buffs.RemoveAt(i);
                if (b.Kw != Keyword.None)
                {
                    // 同じユニットに残っている一時的なキーワードから作り直す
                    var kw = Keyword.None;
                    foreach (var o in _buffs)
                        if (o.Unit == b.Unit) kw |= o.Kw;
                    b.Unit.TempKeywords = kw;
                }
            }
            else i++;
        }
        if (growExpired) Refresh();
        Events?.Add(new TurnEnded(p));
        EmitStats();
    }

    private readonly record struct Buff(Unit Unit, int Amount, int Turn, Keyword Kw = Keyword.None, bool Freeze = false, int Grow = 0);

    // ====================================================================
    // 試験と状態の読み込み用
    // ====================================================================

    /// <summary>今ある一時的な効果（試験と状態の比較用）</summary>
    internal IEnumerable<(Unit Unit, int Amount, int Turn)> Buffs => _buffs.Select(b => (b.Unit, b.Amount, b.Turn));

    internal void AddBuffRaw(Unit u, int amount, int turn) => _buffs.Add(new Buff(u, amount, turn));
}

/// <summary>1試合の集計</summary>
public sealed class GameStats
{
    /// <summary>プレイしたユニットの数（0なら、誰もユニットを出さなかった膠着）</summary>
    public int Placed;
    public int Spells;
    public int Turns;
    public readonly int[] FaceDamage = new int[2];
    /// <summary>マナチャージの回数</summary>
    public readonly int[] Charges = new int[2];
}
