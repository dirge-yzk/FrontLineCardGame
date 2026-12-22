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

/// <summary>【成長:+A/+H】の値：自分のターン終了時に、攻撃と耐久に足す量（負なら減る）</summary>
public readonly record struct Growth(int Atk, int Hp)
{
    public static Growth operator +(Growth a, Growth b) => new(a.Atk + b.Atk, a.Hp + b.Hp);
    public bool IsZero => Atk == 0 && Hp == 0;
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
    /// <summary>このターンは本体を攻撃できない（【速攻】でも）。離反工作で奪ったターン</summary>
    public int NoFaceTurn = -1;
    /// <summary>一時的な攻撃の増加（鼓舞など。期限は Game の buff 一覧が管理）</summary>
    public int Bonus;
    /// <summary>ずっと続く +N/+N（見習い魔術師、鍛錬など）</summary>
    public int Grow;
    /// <summary>「Xになる」で決まった元の値（なければカードの値）。氷牢・落とし子。
    /// 修正の処理順は、(1)「Xになる」 (2)プラス (3)マイナス。足し引きは順によらないので、元の値だけを分けて持ち、すべて足した後に0で止める</summary>
    public int? SetAtk, SetHp;
    /// <summary>修正を足す前の攻撃力・耐久力</summary>
    public int BaseAtk => SetAtk ?? Card.Atk;
    public int BaseHp => SetHp ?? Card.Hp;
    /// <summary>永続のプラスの修正の合計（マイナスとは相殺しない。Bonus と Grow にはもう入っている）。没落が見る</summary>
    internal int PlusAtk, PlusHp;
    /// <summary>没落でもうマイナスにした、常在のプラスの分</summary>
    internal int InvertedAuraAtk, InvertedAuraHp;
    /// <summary>常在効果による攻撃・耐久の増減（盤面が変わるたびに計算し直す）</summary>
    public int AuraAtk, AuraHp;
    /// <summary>修正が無効（司祭が場にいる）。攻撃力・耐久力は「Xになる」までの元の値になる。修正は覚えていて、無効でなくなれば戻る。受けたダメージは残る。Game が常在効果の計算のたびに決め直す</summary>
    public bool Unmodified;
    /// <summary>今働いている耐久力の修正の合計</summary>
    internal int HpModifier => Unmodified ? 0 : Grow + AuraHp;
    /// <summary>そのうちプラスの分だけの合計</summary>
    internal int AuraPlusAtk, AuraPlusHp, NextAuraPlusAtk, NextAuraPlusHp;

    // 常在効果の計算中の作業用
    internal int NextAuraAtk, NextAuraHp;
    // イベントの記録用：最後に取り除いた場所と、最後に UnitStats で出した値
    internal Pos TakenFrom;
    internal int LoggedAtk = -1, LoggedHp = -1, LoggedMaxHp = -1;
    // 複製のときの対応づけ
    internal Unit? CloneTo;
    internal int CloneEpoch;
    // 戦闘中、攻撃を済ませた印（【二段攻撃】には付けない）
    internal int StruckStamp;
    /// <summary>スペルで得たキーワード能力（毒塗り）。場にある限り続く</summary>
    public Keyword GrantedKeywords;
    /// <summary>スペルで得た【成長:+A/+H】（森の祝福・補強・籠城）。カードの【成長】と足し合わせる。場にある限り続く</summary>
    public Growth GrantedGrowth;
    /// <summary>スペルで得た【装甲:X】（籠城）。カードの【装甲】と足し合わせる。場にある限り続く</summary>
    public int GrantedArmor;
    /// <summary>【燃焼】を得てプレイされた（火山流）。燃やすのはプレイ時だけだが、キーワード能力として場にある限り残る</summary>
    public bool GrantedBurn;
    /// <summary>破壊された場合、消滅する（聖火、祓魔師）。破壊時の効果も【撤退】も働かず、墓地にも行かない。場にある限り続く</summary>
    public bool Vanish;
    /// <summary>今破壊されれば消滅するか（【凍結】の間は、得た効果も働かない）</summary>
    public bool Vanishes => Vanish && !Frozen;
    /// <summary>常在効果で【夜(…)】を持っている（満月。Game が常在効果の計算のたびに決め直す）</summary>
    public bool AuraNight;
    internal bool NextAuraNight;
    /// <summary>【装甲:X】の合計（カードと、スペルや常在効果で得たもの。【凍結】の間は0）</summary>
    public int Armor => Frozen ? 0 : Card.Armor + GrantedArmor + AuraArmor;
    /// <summary>【成長:+A/+H】の合計（カードと、スペルや常在効果で得たもの。【凍結】の間は0）</summary>
    public Growth Growth => Frozen ? default : Card.Growth + GrantedGrowth + AuraGrowth;
    /// <summary>常在効果で持っている【装甲】（城主。Game が常在効果の計算のたびに決め直す）</summary>
    public int AuraArmor;
    internal int NextAuraArmor;
    /// <summary>常在効果で持っている【成長】（軍医・妖精女王。Game が常在効果の計算のたびに決め直す）</summary>
    public Growth AuraGrowth;
    internal Growth NextAuraGrowth;
    /// <summary>【キーワード能力】を持つか（カードの能力と、スペルや常在効果で得たもの、付与された【凍結】。表示用の【能力なし】は含まない）。破砕・獄炎</summary>
    public bool HasKeywordAbility => Frozen || GrantedBurn || AuraNight || Card.HasKeywordAbility || (GrantedKeywords | AuraKeywords) != Keyword.None || Armor != 0 || !Growth.IsZero;
    /// <summary>このターンに受けたダメージの合計（戦闘と効果。【衰弱】はダメージではない）。ターンの終わりに0に戻る。共生獣</summary>
    public int DamagedThisTurn;
    /// <summary>このターンに与えたダメージの合計（戦闘と効果、ユニットとプレイヤー。【衰弱】はダメージではない）。ターンの終わりに0に戻る。吸血鬼</summary>
    public int DealtThisTurn;
    /// <summary>ターン終了時に働く【成長】：<see cref="Growth"/> に、そのときの状態で決まる分（共生獣）を足したもの</summary>
    public Growth TurnEndGrowth => Acting.HasDynamicGrowth ? Acting._abilities.Aggregate(Growth, (s, a) => s + a.DynamicGrowth(this)) : Growth;
    /// <summary>同時の破壊（焦土）で、これから破壊される印</summary>
    internal bool Doomed;
    /// <summary>後衛にいて、同じ列の自分の前衛が相手のターンに破壊された（次の自分のターンの終了時に消える）。簒奪者</summary>
    public bool FrontLost;
    /// <summary>攻撃できない状態の数（<see cref="Game.HoldAttack"/>。期限は Game の buff 一覧が管理）。【凍結】とは別で、ダメージは受け、効果も働く</summary>
    public int Held;
    /// <summary>【凍結】戦闘で攻撃せず、戦闘ダメージも受けない。場所はふさぐので、正面からの攻撃はここで止まる。効果（キーワードも、スペルで得たものも）は無効。このユニットの側のターン終了時に解ける（<see cref="Game.Freeze"/>）</summary>
    public bool Frozen;
    /// <summary>今働いている能力を見るためのカード（【凍結】の間は、能力のないカード）。能力のフックや印は、<see cref="Card"/> ではなくここから見る</summary>
    internal Card Acting => Frozen ? Card.Inert : Card;
    /// <summary>キーワード能力を持つか（カードの能力と、スペルや常在効果で得たもの）</summary>
    public bool Has(Keyword k) => !Frozen && (Card.Has(k) || ((GrantedKeywords | AuraKeywords) & k) != 0);
    /// <summary>常在効果で得ているキーワード能力（聖歌隊・甲板長・贖罪者。Game が常在効果の計算のたびに決め直す）</summary>
    public Keyword AuraKeywords;
    internal Keyword NextAuraKeywords;
    /// <summary>常在効果で攻撃できない（大海魔。Game が常在効果の計算のたびに決め直す）</summary>
    public bool AuraHeld;
    internal bool NextAuraHeld;
    /// <summary>攻撃できない（<see cref="Held"/> か、常在効果）。両者のターンで</summary>
    public bool CantAttack => Held > 0 || AuraHeld;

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
            return AtkWith(AuraAtk);
        }
    }


    private int AtkWith(int aura) => Math.Max(0, UnclampedAtkWith(aura));
    /// <summary>永続の修正までを数えた攻撃力（常在効果と DynamicAtk は数えない）。盤面の評価が使う</summary>
    public int PermanentAtk => Math.Max(0, Unmodified ? BaseAtk : BaseAtk + Grow + Bonus);
    /// <summary>0で止める前の攻撃力（マイナスの修正で0を下回った分も含む）</summary>
    internal int UnclampedAtk => UnclampedAtkWith(AuraAtk);

    private int UnclampedAtkWith(int aura)
    {
        if (Unmodified) return BaseAtk;
        int a = BaseAtk + Bonus + aura + Grow;
        if (Acting.HasDynamicAtk)
            foreach (var ab in Card._abilities)
                a += ab.DynamicAtk(this);
        return a;
    }

    public int MaxHp => BaseHp + HpModifier;

    /// <summary>常在効果から呼ぶ：このユニットの攻撃・耐久を増減する</summary>
    public void AddAura(int atk, int hp = 0)
    {
        NextAuraAtk += atk;
        NextAuraHp += hp;
        NextAuraPlusAtk += Math.Max(0, atk);
        NextAuraPlusHp += Math.Max(0, hp);
    }

    /// <summary>常在効果でキーワード能力を与える（ComputeAuras の中から）</summary>
    public void AddAuraKeywords(Keyword k) => NextAuraKeywords |= k;

    /// <summary>常在効果で【成長】を与える（ComputeAuras の中から。重なる）</summary>
    public void AddAuraGrowth(Growth n) => NextAuraGrowth += n;

    /// <summary>常在効果で【装甲】を与える</summary>
    public void AddAuraArmor(int n) => NextAuraArmor += n;

    /// <summary>常在効果で【夜(+A/+H)】を与える。night は今、このユニットの側の夜か（<see cref="Game.IsNight"/>）</summary>
    public void AddAuraNight(int atk, int hp, bool night)
    {
        NextAuraNight = true;
        if (night && !Frozen) AddAura(atk, hp);
    }

    /// <summary>常在効果で攻撃できなくする（ComputeAuras の中から）</summary>
    public void AddAuraHold() => NextAuraHeld = true;

    internal Unit CopyForClone()
        => new(Card, Hp, Owner, Played) { Id = Id, Bonus = Bonus, Grow = Grow, SetAtk = SetAtk, SetHp = SetHp, PlusAtk = PlusAtk, PlusHp = PlusHp, InvertedAuraAtk = InvertedAuraAtk, InvertedAuraHp = InvertedAuraHp, AuraPlusAtk = AuraPlusAtk, AuraPlusHp = AuraPlusHp, AuraAtk = AuraAtk, AuraHp = AuraHp, GrantedKeywords = GrantedKeywords, GrantedGrowth = GrantedGrowth, GrantedArmor = GrantedArmor, GrantedBurn = GrantedBurn, DamagedThisTurn = DamagedThisTurn, DealtThisTurn = DealtThisTurn, Vanish = Vanish, Unmodified = Unmodified, AuraNight = AuraNight, AuraKeywords = AuraKeywords, AuraGrowth = AuraGrowth, AuraArmor = AuraArmor, AuraHeld = AuraHeld, NoFaceTurn = NoFaceTurn, Held = Held, Frozen = Frozen, FrontLost = FrontLost };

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
