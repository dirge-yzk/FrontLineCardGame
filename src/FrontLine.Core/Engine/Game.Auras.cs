using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// 常在効果の計算と、倒れたユニットの片付け
public sealed partial class Game
{
    /// <summary>常在効果を計算し直し、耐久が0以下のユニットを破壊する。倒れるユニットがなくなるまで繰り返す</summary>
    public void Refresh()
    {
        var dead = new List<Pos>();
        while (true)
        {
            ComputeAuras();
            for (int z = 0; z < 4; z++)
                for (int c = _minCol; c <= _maxCol; c++)
                    if (_zones[z][c + _offset] is { Hp: <= 0 })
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
        bool any = false, nullify = false; // nullify：修正を無効にするユニット（司祭）がいる
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { } u)
                {
                    u.NextAuraAtk = u.NextAuraHp = u.NextAuraPlusAtk = u.NextAuraPlusHp = 0;
                    u.NextAuraKeywords = Keyword.None;
                    u.NextAuraHeld = false;
                    u.NextAuraGrowth = default;
                    u.NextAuraArmor = 0;
                    u.NextAuraNight = false;
                    nullify |= u.Acting.NullifiesModifiers;
                    if (u.Acting.HasContinuous || u.Unmodified || u.AuraNight || u.AuraAtk != 0 || u.AuraHp != 0 || u.AuraPlusAtk != 0 || u.AuraPlusHp != 0 || u.AuraKeywords != Keyword.None || u.AuraHeld || !u.AuraGrowth.IsZero || u.AuraArmor != 0) any = true;
                }
        foreach (var s in Spells)
            if (s.Card.Spell!.Installation is { HasContinuous: true }) any = true;
        if (!any && !nullify) return false;
        bool changed = false;
        // 設置の常在効果（鬨の声）。【禁呪】のユニットには効かない（効果の側で見る）
        foreach (var s in Spells)
            if (s.Card.Spell!.Installation is { HasContinuous: true } inst)
                inst.Continuous(this, s.Owner);
        for (int z = 0; z < 4; z++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (_zones[z][c + _offset] is { Acting.HasContinuous: true } u)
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
                    u.AuraPlusAtk = u.NextAuraPlusAtk;
                    u.AuraPlusHp = u.NextAuraPlusHp;
                    u.AuraKeywords = u.NextAuraKeywords;
                    u.AuraHeld = u.NextAuraHeld;
                    u.AuraGrowth = u.NextAuraGrowth;
                    u.AuraArmor = u.NextAuraArmor;
                    u.AuraNight = u.NextAuraNight;
                    if (u.NextAuraHp != u.AuraHp || u.Unmodified != nullify)
                    {
                        int before = u.HpModifier;
                        u.AuraHp = u.NextAuraHp;
                        u.Unmodified = nullify;
                        int delta = u.HpModifier - before;
                        u.Hp += delta;
                        if (delta != 0) Events?.Add(new UnitAuraChanged(u.Id, delta, u.Hp));
                        changed = true;
                    }
                }
        return changed;
    }
}
