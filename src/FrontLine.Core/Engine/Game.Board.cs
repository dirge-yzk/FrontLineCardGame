using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// 盤面：ユニットの置き場所、走査、置ける列と場所
public sealed partial class Game
{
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

    /// <summary>
    /// ユニットを別のトークンに変える（放牧）。破壊ではないので、破壊された時の効果・大聖堂のカウンター・【撤退】は働かない。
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

    /// <summary>ユニットを場から取り除く（破壊ではない。破壊は <see cref="Kill"/>）</summary>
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

    /// <summary>対象を選ばないスペルが効く、p のユニットすべて（【禁呪】を除く）</summary>
    public List<(Pos Pos, Unit Unit)> SpellUnitsOf(int p) => UnitsOf(p).Where(x => !x.Unit.Has(Cards.Keyword.Untargetable)).ToList();

    /// <summary>対象を選ばないスペルが効く、両者のユニットすべて（【禁呪】を除く）</summary>
    public List<(Pos Pos, Unit Unit)> AllSpellUnits() => AllUnits().Where(x => !x.Unit.Has(Cards.Keyword.Untargetable)).ToList();

    /// <summary>場のユニット u の場所（場にいなければ null）</summary>
    public Pos? PosOf(Unit u)
    {
        foreach (var (pos, x) in AllUnits())
            if (x == u) return pos;
        return null;
    }

    /// <summary>正面のユニット（同じ列の相手の前衛。後衛にいても同じ）</summary>
    public Unit? Facing(Pos pos) => At(1 - pos.Player, Row.Front, pos.Col);

    /// <summary>同じ列の、もう一方の段の自分のユニット</summary>
    public Unit? ColumnMate(Pos pos) => At(pos.Player, pos.Row == Row.Front ? Row.Rear : Row.Front, pos.Col);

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
    private bool RearAllowed(int p, int c)
    {
        int q = 1 - p;
        if (At(q, Row.Front, c) is not null || At(q, Row.Rear, c) is not null) return true;
        if (At(p, Row.Front, c) is not null) return true;
        foreach (int n in new[] { c - 1, c + 1 })
            if (At(p, Row.Front, n) is not null || At(p, Row.Rear, n) is not null) return true;
        return false;
    }
}
