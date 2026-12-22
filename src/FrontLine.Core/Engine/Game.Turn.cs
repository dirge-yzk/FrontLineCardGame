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
        // 魔力の泉：このターンの開始時に割れるユニット。マナには数えず（自身の +1 もなし）、割れた時のマナを足す。破壊は TurnStarted の後
        var bursting = UnitsOf(p).Where(x => x.Unit.Acting._abilities.Any(ab => ab.DiesAtTurnStart(this, x.Unit))).ToList();
        int burst = bursting.Sum(x => x.Unit.Acting._abilities.Sum(ab => ab.BurstMana));
        int fieldMana = UnitCount() - bursting.Count + Spells.Count;
        int mana = Rules.BaseMana + fieldMana + NextTurnMana[p] + burst;
        NextTurnMana[p] = 0;
        int draws = Rules.DrawPerTurn + bursting.Sum(x => x.Unit.Acting._abilities.Sum(ab => ab.BurstDraw));
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(p, (Row)r, c) is { } u && !bursting.Any(x => x.Unit == u))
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
        foreach (var (pos, u) in bursting)
            if (At(pos) == u) Kill(pos);
        if (bursting.Count > 0) Refresh(); // 孤高の騎士などの「他のユニットがいない間」を割れた後の盤面で計算し直す
        // 自分のターン開始時の効果（氷牢）
        var starting = UnitsOf(p).Where(x => x.Unit.Acting.HasOwnTurnStart).ToList();
        foreach (var (_, u) in starting)
            foreach (var ab in u.Acting._abilities)
                ab.OnOwnTurnStart(this, u);
        if (starting.Count > 0) Refresh();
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
                    if (pos.Player == p && !u.Growth.IsZero) ApplyGrowth(u, u.Growth);
                    foreach (var ab in u.Acting._abilities)
                        ab.OnTurnEnd(this, u, pos, p);
                }
        if (InstallationOf(p) is { } inst) inst.Card.Spell!.Installation!.OnOwnerTurnEnd(this, p); // 修道院
        // 破壊をターン終了時まで待つユニット（共生獣）：ターン終了時の回復などの後で、まだ耐久が0以下なら破壊
        foreach (var (pos, u) in AllUnits().Where(x => x.Unit.Acting.DefersDeath && x.Unit.Hp <= 0).ToList())
            if (At(pos) == u) Kill(pos);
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
        Refresh(); // 場を離れたスペル・期限の切れた効果・引いた後の山札で計算し直す
        ResolveCounters();
        Events?.Add(new TurnEnded(p));
        EmitStats();
    }

    private readonly record struct Buff(Unit Unit, int Amount, int Turn, bool Hold = false);
}
