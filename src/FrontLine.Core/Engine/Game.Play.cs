using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

// カードのプレイ：コスト、マナ、対象、プレイの処理
public sealed partial class Game
{
    /// <summary>実際に払うコスト</summary>
    public int CostOf(int p, Card card)
    {
        int c = card.Cost;
        foreach (var ab in card._abilities)
            c += ab.CostDelta(this, p);
        if (card.IsSpell) c += SpellTax(1 - p);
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
                    foreach (var ab in u.Acting._abilities)
                        if (ab is ICostDiscount cd) d += cd.Discount(unit);
        return d;
    }

    /// <summary>owner の場のユニットが、相手のスペルのコストに足す値の合計（蛮族）</summary>
    private int SpellTax(int owner)
    {
        int n = 0;
        for (int r = 0; r < 2; r++)
            for (int c = _minCol; c <= _maxCol; c++)
                if (At(owner, (Row)r, c) is { } u)
                    foreach (var ab in u.Acting._abilities)
                        n += ab.EnemySpellTax;
        return n;
    }

    /// <summary>このターンのマナを増やす（マナチャージ）</summary>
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
            if (u.Acting.WatchesMana) { Refresh(); EmitStats(); return; }
    }

    /// <summary>このターンに増えたマナを受け取る（手番の側が、使えるマナに足す）</summary>
    public int TakeManaGain(int p)
    {
        int m = ManaGain[p];
        ManaGain[p] = 0;
        return m;
    }

    /// <summary>永続の -A/-H（衰弱・汚染水）。攻撃力は0で止まるが、0を下回った分も残る（後のプラスの修正は、先に足したのと同じ結果になる）</summary>
    public void Weaken(Unit u, int atk, int hp)
        => GrowUnit(u, -atk, -hp);

    /// <summary>p のライフが相手より少ないか（同じでは満たさない）。貧民街</summary>
    public bool Behind(int p) => Life[p] < Life[1 - p];

    /// <summary>コスト以外の条件でプレイできるか（今は、だれのどのカードかによらない）</summary>
    public bool CanPlay(int p, Card card)
    {
        foreach (var s in Spells)
            if (s.Card.Spell!.BlocksPlay) return false; // 焦土が場にある間は、誰もカードをプレイできない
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
            case TargetRule.Unplayable:
                break;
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
                        if (At(q, (Row)r, c) is { } k && k.HasKeywordAbility && !k.Has(Keyword.Untargetable))
                            res.Add(Target.Slot((Row)r, c));
                break;
            case TargetRule.EnemyUnitOrNone:
                for (int r = 0; r < 2; r++)
                    for (int c = _minCol; c <= _maxCol; c++)
                        if (At(q, (Row)r, c) is { } f && !f.Has(Keyword.Untargetable))
                            res.Add(Target.Slot((Row)r, c));
                if (res.Count == 0) res.Add(Target.None); // 相手のユニットがいなければ、攻撃を止めずに使える（霊薬）
                break;
            case TargetRule.OwnEmptyFront:
                res.AddRange(LegalSlots(p).Where(s => s.Row == Row.Front));
                if (res.Count == 0) res.Add(Target.None);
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
        int cost = CostOf(p, card);
        if (!Hand[p].Remove(card)) throw new InvalidOperationException($"{card} が手札にない");
        Events?.Add(new CardPlayed(p, card, slot, cost));
        foreach (var ab in card._abilities)
            ab.BeforePlay(this, p);
        int extraBurn = ExtraBurn();
        var u = new Unit(card, card.Hp, p, Turn) { GrantedBurn = extraBurn > 0 };
        Put(p, slot.Row, slot.Col, u);
        Stats.Placed++;
        var pos = new Pos(p, slot.Row, slot.Col);
        if (extraBurn > 0) Burn(p, extraBurn); // 【燃焼】は、ほかのプレイ時の効果より先
        foreach (var ab in card._abilities)
            ab.OnPlay(this, u, pos);
        Refresh();
        ResolveCounters();
        EmitStats();
    }

    /// <summary>スペルを使う</summary>
    public void Cast(int p, Card card, Target target)
    {
        int cost = CostOf(p, card);
        if (!Hand[p].Remove(card)) throw new InvalidOperationException($"{card} が手札にない");
        Events?.Add(new CardPlayed(p, card, target, cost));
        int extraBurn = ExtraBurn(); // この設置の置き換えで火山流が離れても、プレイした時に得た分は燃やす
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
                    foreach (var ab in u.Acting._abilities)
                        ab.OnControllerCastSpell(this, u);
        if (extraBurn > 0) Burn(p, extraBurn);
        foreach (var e in card.Spell!._effects)
            e.Resolve(this, p, target);
        Refresh(); // 効果がすべて終わったら、常在効果を今の盤面（ライフ・山札も）で計算し直す
        ResolveCounters();
        EmitStats();
    }

    /// <summary>プレイするカードが、両者の設置から得る【燃焼】の枚数（火山流。両者が置いていれば足し合わせる）</summary>
    private int ExtraBurn()
    {
        int n = 0;
        for (int q = 0; q < 2; q++)
            if (InstallationOf(q) is { } inst) n += inst.Card.Spell!.Installation!.PlayBurn;
        return n;
    }
}
