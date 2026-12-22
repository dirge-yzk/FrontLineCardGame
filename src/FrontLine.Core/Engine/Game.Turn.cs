using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// ターンの進行：ターン開始、1ターン、ターン終了
public sealed partial class Game
{
    /// <summary>次のターンを始める（ターン数を進め、マナを計算し、引く）。マナを返す。山札切れなどで決着がついたら -1</summary>
    public int StartTurn()
    {
        Turn++;
        int p = CurrentPlayer;
        ManaGain[0] = ManaGain[1] = 0;
        Charged[0] = Charged[1] = false;
        Refresh(); // ターン数で決まる常在効果（時の番人）
        int fieldMana = UnitCount() + Spells.Count;
        int mana = Rules.BaseMana + fieldMana + NextTurnMana[p];
        NextTurnMana[p] = 0;
        int draws = Rules.DrawPerTurn;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u)
                    foreach (var ab in u.Acting._abilities)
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
        TurnStartEffects(p, p);
        TurnStartEffects(p, 1 - p);
        ResolveCounters();
        for (int i = 0; i < draws && !DeckedOut[p]; i++)
            DrawCard(p);
        if (!IsOver)
        {
            ActiveMana = mana;
            Refresh(); // 残りのマナ（金庫番）・ライフ・山札の枚数で決まる常在効果
        }
        EmitStats();
        return IsOver ? -1 : mana;
    }

    /// <summary>手番 active のターン開始時の効果のうち、side の側のユニットの分（<see cref="Ability.OnTurnStart"/>）。AI の先読みは、読む側の分だけを呼ぶ</summary>
    internal void TurnStartEffects(int active, int side)
    {
        var units = UnitsOf(side).Where(x => x.Unit.Acting.HasTurnStart).ToList();
        if (units.Count == 0) return;
        foreach (var (pos, u) in units)
            if (At(pos) == u)
                foreach (var ab in u.Acting._abilities)
                    ab.OnTurnStart(this, u, pos, active);
        Refresh();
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

    /// <summary>ターン終了時の効果（<see cref="Ability.OnTurnEnd"/>）で、外側へ1列移るユニットを覚える。全員の効果の後、列0から遠い順に移る（並んでいれば一緒に移る）。玉乗り</summary>
    public void QueueMoveOutward(Unit u) => _outward.Add(u);
    private readonly List<Unit> _outward = new();

    private void MoveQueuedOutward()
    {
        if (_outward.Count == 0) return;
        foreach (var (pos, u) in _outward.Select(u => (Pos: PosOf(u), Unit: u)).Where(x => x.Pos is not null).Select(x => (x.Pos!.Value, x.Unit)).OrderByDescending(x => Math.Abs(x.Value.Col)).ToList())
        {
            int to = pos.Col + Math.Sign(pos.Col);
            if (to != pos.Col && At(pos.Player, pos.Row, to) is null)
                Put(pos.Player, pos.Row, to, Take(pos.Player, pos.Row, pos.Col));
        }
        _outward.Clear();
    }

    /// <summary>ターン終了時の処理（ターン終了時の効果 → 前進 → スペルと一時的な効果の期限切れ）</summary>
    public void EndTurn(int p)
    {
        ActiveMana = 0; // 残りのマナはターンの終わりで消える（相手のターンは、その StartTurn で決まる）
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } u)
                {
                    var pos = new Pos(z / 2, (Row)(z % 2), c);
                    // 【成長:+A/+H】：自分のターン終了時（手番の側のユニットだけ）。キーワード能力なので、ほかのターン終了時の効果より先
                    if (pos.Player == p && u.TurnEndGrowth is { IsZero: false } growth) ApplyGrowth(u, growth);
                    foreach (var ab in u.Acting._abilities)
                        ab.OnTurnEnd(this, u, pos, p);
                }
        MoveQueuedOutward();
        for (int k = 0; k < 2; k++) // 設置（修道院・火刑台）。手番の側が先
        {
            int owner = k == 0 ? p : 1 - p;
            if (InstallationOf(owner) is { } inst) inst.Card.Spell!.Installation!.OnTurnEnd(this, owner, p);
        }
        // ターン終了時の効果（【成長:-1/-1】・妖精女王・吸血蛭）で耐久が0以下になったユニットは、前進の前に破壊する
        Refresh();
        // 【凍結】は、そのユニットの側のターン終了時に解ける（ターン終了時の効果の後、前進の前）
        bool thawed = false;
        foreach (var (_, u) in UnitsOf(p))
            if (u.Frozen)
            {
                u.Frozen = false;
                thawed = true;
            }
        if (thawed) Refresh();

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
        foreach (var (_, u) in AllUnits()) u.DamagedThisTurn = u.DealtThisTurn = 0;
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
                if (b.Hold) b.Unit.Held--;
                _buffs.RemoveAt(i);
            }
            else i++;
        }
        NightFor = -1; // 【夜】の終わり
        RemoveDead(); // 場を離れたスペル・期限の切れた効果・引いた後の山札・【夜】の終わりで計算し直す。【夜(+1/+1)】（満月）がなくなって耐久力が0以下になったユニットは、同時に倒れる
        ResolveCounters();
        Events?.Add(new TurnEnded(p));
        EmitStats();
    }

    private readonly record struct Buff(Unit Unit, int Amount, int Turn, bool Hold = false);
}
