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
/// ゲームの状態とルールの処理。このファイルは状態と複製と勝敗。処理は Game.Board / Play / Effects / Auras / Turn / Battle の各ファイル。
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
public sealed partial class Game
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
    /// <summary>このターンに増えたマナ（マナチャージ）。手番の側（AI・GameSession）が TakeManaGain で受け取って使えるマナに足す</summary>
    public readonly int[] ManaGain = new int[2];
    /// <summary>
    /// 手番のプレイヤーの残りのマナ（金庫番）。StartTurn で決め、Play で使った分を引き、GainMana で足す。ターン終了時に0にする。
    /// 使えるマナそのものは手番の側（AI・GameSession）が持つ。これは盤面の効果が読むための写し
    /// </summary>
    public int ActiveMana;
    /// <summary>【夜】が働いている側のプレイヤー（いなければ -1）。相手の戦闘フェイズ開始時から、相手のターン終了時まで</summary>
    public int NightFor { get; private set; } = -1;
    /// <summary>player の側から見て、今が【夜】か</summary>
    public bool IsNight(int player) => NightFor == player;
    /// <summary>設置の上のカウンターの数（大聖堂）。設置が場を離れると0に戻る</summary>
    public readonly int[] Counters = new int[2];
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
        NightFor = src.NightFor;
        Array.Copy(src.Counters, Counters, 2);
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

    /// <summary>今ある一時的な効果（試験と状態の比較用）</summary>
    internal IEnumerable<(Unit Unit, int Amount, int Turn)> Buffs => _buffs.Select(b => (b.Unit, b.Amount, b.Turn));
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
