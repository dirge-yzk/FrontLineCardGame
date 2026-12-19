using System.Numerics;
using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

public enum Row { Front = 0, Rear = 1 }

/// <summary>盤面の場所。Player はその場所がある側（ユニットの持ち主とは限らない。奪われたユニットなど）</summary>
public readonly record struct Pos(int Player, Row Row, int Col)
{
    public override string ToString() => $"P{Player}{(Row == Row.Front ? "前衛" : "後衛")}{Col}";
}

public enum TargetKind { None, Slot, Column, Spell }

/// <summary>カードの対象。ユニットなら置く場所（Slot）、スペルなら対象のユニットの場所（Slot）か列（Column）か、なし</summary>
public readonly record struct Target(TargetKind Kind, Row Row, int Col)
{
    public static readonly Target None = new(TargetKind.None, Row.Front, 0);
    public static Target Slot(Row row, int col) => new(TargetKind.Slot, row, col);
    public static Target Column(int col) => new(TargetKind.Column, Row.Front, col);
    /// <summary>場のスペル（<see cref="Game.Spells"/> の index 番目）。複製</summary>
    public static Target Spell(int index) => new(TargetKind.Spell, Row.Front, index);

    public override string ToString() => Kind switch
    {
        TargetKind.None => "なし",
        TargetKind.Column => $"列{Col}",
        TargetKind.Spell => $"場のスペル{Col}",
        _ => $"{(Row == Row.Front ? "前衛" : "後衛")}{Col}",
    };
}

/// <summary>ルールの数値（採用済みのルールが既定値）</summary>
public sealed record Rules
{
    public int Life { get; init; } = 20;
    /// <summary>最初の手札</summary>
    public int HandSize { get; init; } = 5;
    /// <summary>ターン開始時に引く枚数（先手の1ターン目も引く）</summary>
    public int DrawPerTurn { get; init; } = 1;
    /// <summary>マナ = 基本マナ + 盤面の全ユニット数（両者） + 場のスペルの数（両者）</summary>
    public int BaseMana { get; init; } = 3;
    /// <summary>先手の1ターン目だけのマナ（null なら通常どおり）</summary>
    public int? FirstTurnMana { get; init; } = 2;
    /// <summary>このターン数で引き分け</summary>
    public int TurnCap { get; init; } = 200;

    public static readonly Rules Current = new();
}

/// <summary>ユニット1体（場にあるもの）。カードの定義と、ゲーム中に変わる値を持つ</summary>
public sealed class Unit
{
    /// <summary>個体ID（場に最初に出たときにゲームが振る。1から。移動しても、奪われても、AI の先読みの複製でも変わらない）</summary>
    public int Id { get; internal set; }
    public Card Card { get; }
    public int Hp;
    /// <summary>持ち主（墓地と手札の行き先）。場所の側とは違うことがある（魅了で奪われたユニット）</summary>
    public int Owner;
    /// <summary>場に出したターン（召喚酔いの判定）</summary>
    public int Played;
    /// <summary>このターンは本体を攻撃できない（【速攻】でも）。寝返りで奪ったターン</summary>
    public int NoFaceTurn = -1;
    /// <summary>一時的な攻撃の増加（鼓舞など。期限は Game の buff 一覧が管理）</summary>
    public int Bonus;
    /// <summary>ずっと続く +N/+N（見習い魔術師、鍛錬など）</summary>
    public int Grow;
    /// <summary>常在効果による攻撃・耐久の増減（盤面が変わるたびに計算し直す）</summary>
    public int AuraAtk, AuraHp;

    // 常在効果の計算中の作業用
    internal int NextAuraAtk, NextAuraHp;
    // イベントの記録用：最後に取り除いた場所と、最後に UnitStats で出した値
    internal Pos TakenFrom;
    internal int LoggedAtk = -1, LoggedHp = -1, LoggedMaxHp = -1;
    // 複製のときの対応づけ
    internal Unit? CloneTo;
    internal int CloneEpoch;
    // 戦闘中、先制攻撃で攻撃を済ませた印
    internal int StruckStamp;
    /// <summary>一時的に得ているキーワード能力（毒塗り。期限は Game の buff 一覧が管理）</summary>
    public Keyword TempKeywords;
    /// <summary>スペルで得たキーワード能力（毒塗り）。場にある限り続く</summary>
    public Keyword GrantedKeywords;
    /// <summary>攻撃力が、攻撃力と耐久力のうち高い方になる（盾撃）。場にある限り続く</summary>
    public bool HpCombat;
    /// <summary>同時の破壊（焦土）で、これから破壊される印</summary>
    internal bool Doomed;
    /// <summary>後衛にいて、同じ列の自分の前衛が相手のターンに破壊された（次の自分のターンの終了時に消える）。簒奪者</summary>
    public bool FrontLost;
    /// <summary>攻撃できない状態の数（霊薬の凍結。期限は Game の buff 一覧が管理）</summary>
    public int Frozen;
    /// <summary>キーワード能力を持つか（カードの能力と、一時的に得たもの）</summary>
    public bool Has(Keyword k) => Card.Has(k) || ((TempKeywords | GrantedKeywords | AuraKeywords) & k) != 0;
    /// <summary>常在効果で得ているキーワード能力（聖歌隊・甲板長・贖罪者。Game が常在効果の計算のたびに決め直す）</summary>
    public Keyword AuraKeywords;
    internal Keyword NextAuraKeywords;
    /// <summary>常在効果で攻撃できない（大海魔。Game が常在効果の計算のたびに決め直す）</summary>
    public bool AuraHeld;
    internal bool NextAuraHeld;
    /// <summary>常在効果で、攻撃力が耐久力を超えない（深海の王。Game が常在効果の計算のたびに決め直す）</summary>
    public bool AuraCapped;
    internal bool NextAuraCapped;
    /// <summary>除外して預かっているカードと、その持ち主（時空装置。破壊された時に同じ場所へ出す）</summary>
    public Card? Held;
    public int HeldOwner;
    /// <summary>攻撃できない（凍結か、常在効果）。射撃と先制攻撃も。反撃と撃ち返しはする</summary>
    public bool CantAttack => Frozen > 0 || AuraHeld;

    public Unit(Card card, int hp, int owner, int played)
    {
        Card = card;
        Hp = hp;
        Owner = owner;
        Played = played;
    }

    public int Atk
    {
        get
        {
            int a = Card.Atk + Bonus + AuraAtk + Grow;
            if (Card.HasDynamicAtk)
                foreach (var ab in Card._abilities)
                    a += ab.DynamicAtk(this);
            if (HpCombat && Hp > a) a = Hp; // 盾撃：攻撃力と耐久力のうち高い方
            if (AuraCapped && a > Hp) a = Hp; // 深海の王：耐久力（受けているダメージを引いた残り）を超えない
            return Math.Max(0, a);
        }
    }

    public int MaxHp => Card.Hp + Grow + AuraHp;

    /// <summary>常在効果から呼ぶ：このユニットの攻撃・耐久を増減する</summary>
    public void AddAura(int atk, int hp = 0)
    {
        NextAuraAtk += atk;
        NextAuraHp += hp;
    }

    /// <summary>常在効果でキーワード能力を与える（ComputeAuras の中から）</summary>
    public void AddAuraKeywords(Keyword k) => NextAuraKeywords |= k;

    /// <summary>常在効果で攻撃できなくする（ComputeAuras の中から）</summary>
    public void AddAuraHold() => NextAuraHeld = true;

    /// <summary>常在効果で、攻撃力が耐久力を超えないようにする（ComputeAurasの中から）。深海の王</summary>
    public void AddAuraCap() => NextAuraCapped = true;

    internal Unit CopyForClone()
        => new(Card, Hp, Owner, Played) { Id = Id, Bonus = Bonus, Grow = Grow, AuraAtk = AuraAtk, AuraHp = AuraHp, TempKeywords = TempKeywords, GrantedKeywords = GrantedKeywords, HpCombat = HpCombat, AuraKeywords = AuraKeywords, AuraHeld = AuraHeld, NoFaceTurn = NoFaceTurn, Frozen = Frozen, FrontLost = FrontLost, AuraCapped = AuraCapped, Held = Held, HeldOwner = HeldOwner };

    public override string ToString() => $"{Card.Name}({Atk}/{Hp})";
}

/// <summary>乱数（xoshiro256**）。.NET の版によって結果が変わらないように自前で持つ</summary>
public sealed class Rng
{
    private ulong _s0, _s1, _s2, _s3;

    public Rng(ulong seed)
    {
        _s0 = SplitMix(ref seed);
        _s1 = SplitMix(ref seed);
        _s2 = SplitMix(ref seed);
        _s3 = SplitMix(ref seed);
    }

    /// <summary>複数の数から種を作る（測定の i 番目の試合、など）</summary>
    public static Rng FromSeeds(params long[] seeds)
    {
        ulong h = 0x9E3779B97F4A7C15UL;
        foreach (var s in seeds)
        {
            ulong x = h ^ (ulong)s;
            h = SplitMix(ref x);
        }
        return new Rng(h);
    }

    private static ulong SplitMix(ref ulong x)
    {
        ulong z = x += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public ulong NextULong()
    {
        ulong result = BitOperations.RotateLeft(_s1 * 5, 7) * 9;
        ulong t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = BitOperations.RotateLeft(_s3, 45);
        return result;
    }

    /// <summary>[0, 1)</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>[0, n)</summary>
    public int Next(int n)
    {
        if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n));
        return (int)(((NextULong() >> 32) * (ulong)n) >> 32);
    }

    /// <summary>[lo, hi]（両端を含む）</summary>
    public int Range(int lo, int hi) => lo + Next(hi - lo + 1);

    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public T Choice<T>(IReadOnlyList<T> list) => list[Next(list.Count)];
}
