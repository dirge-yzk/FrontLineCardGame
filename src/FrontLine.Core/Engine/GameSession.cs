using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

/// <summary>対戦の進み具合（人の側から見た段階）</summary>
public enum SessionPhase
{
    /// <summary>まだ始めていない（<see cref="GameSession.Advance"/> を呼ぶ）</summary>
    NotStarted,
    /// <summary>人のプレイフェイズ。カードをプレイするか、<see cref="GameSession.EndPlay"/> で戦闘へ</summary>
    HumanPlay,
    /// <summary>決着した（ターン上限の引き分けを含む）</summary>
    Over,
}

/// <summary>プレイの結果。Ok でなければ、何も起きていない</summary>
public readonly record struct PlayResult(bool Ok, string? Error)
{
    public static readonly PlayResult Success = new(true, null);
    public static PlayResult Fail(string error) => new(false, error);
}

/// <summary>
/// 人とCPUの対戦を1手ずつ進める窓口（UI 用）。ルールの処理はすべて <see cref="Game"/> が行い、ここは手番の進行・残りマナ・入力の検査だけを持つ。
///
/// 使い方：
/// 1. <see cref="Advance"/>：CPU の手番を丸ごと進め、人のプレイフェイズで止まる（または決着）
/// 2. 人の手番：<see cref="CanPlay"/>・<see cref="TargetsFor"/> で合法な手を調べ、<see cref="Play"/> でプレイする。手札は位置（0から）で指す
/// 3. <see cref="EndPlay"/>：戦闘とターン終了を行い、続けて CPU の手番を進め、次の人のプレイフェイズで止まる
/// 4. 各段階のあとに <see cref="TakeEvents"/> で、起きたことを順に受け取る。盤面は <see cref="View"/> で、人から見える分だけを受け取る
/// </summary>
public sealed class GameSession
{
    public Game Game { get; }
    /// <summary>人が操作するプレイヤー（0 か 1）。もう一方は Game.Ais の CPU が操作する</summary>
    public int Human { get; }
    public SessionPhase Phase { get; private set; } = SessionPhase.NotStarted;
    /// <summary>人のプレイフェイズの残りマナ</summary>
    public int Mana { get; private set; }

    private readonly List<GameEvent> _events = new();
    private int _taken;

    public GameSession(Game game, int human)
    {
        if (human is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(human));
        Game = game;
        Human = human;
        game.Events = _events;
    }

    /// <summary>前回から起きたことを順に返す（相手の引いたカードの中身は、表示側で隠すこと。<see cref="CardDrawn"/>）</summary>
    public IReadOnlyList<GameEvent> TakeEvents()
    {
        var r = _events.GetRange(_taken, _events.Count - _taken);
        _taken = _events.Count;
        return r;
    }

    /// <summary>これまでに起きたことすべて</summary>
    public IReadOnlyList<GameEvent> AllEvents => _events;

    private bool Finished => Game.IsOver || Game.Turn >= Game.Rules.TurnCap;

    /// <summary>CPU の手番を進め、人のプレイフェイズの始めか、決着で止まる</summary>
    public void Advance()
    {
        if (Phase == SessionPhase.HumanPlay) throw new InvalidOperationException("人のプレイフェイズ中（EndPlay を呼ぶ）");
        while (true)
        {
            if (Finished) { Finish(); return; }
            int mana = Game.StartTurn();
            if (mana < 0) { Finish(); return; }
            int p = Game.CurrentPlayer;
            if (p == Human)
            {
                Mana = mana;
                Phase = SessionPhase.HumanPlay;
                return;
            }
            Game.Ais[p].Play(Game, p, mana);
            if (Game.IsOver) { Finish(); return; }
            Game.Battle(p);
            if (Game.IsOver) { Finish(); return; }
            Game.EndTurn(p);
        }
    }

    /// <summary>人のプレイフェイズを終え、戦闘とターン終了を行い、次の人のプレイフェイズまで進める</summary>
    public void EndPlay()
    {
        if (Phase != SessionPhase.HumanPlay) throw new InvalidOperationException("人のプレイフェイズではない");
        Phase = SessionPhase.NotStarted;
        Mana = 0;
        Game.Battle(Human);
        if (Game.IsOver) { Finish(); return; }
        Game.EndTurn(Human);
        Advance();
    }

    private void Finish()
    {
        if (Phase == SessionPhase.Over) return;
        Phase = SessionPhase.Over;
        _events.Add(new GameOver(Game.Winner));
    }

    /// <summary>手札の index 番目のカード（人の手札）</summary>
    public Card HandCard(int index) => Game.Hand[Human][index];

    /// <summary>今の残りマナでのコスト</summary>
    public int CostOf(int handIndex) => Game.CostOf(Human, HandCard(handIndex));

    /// <summary>今プレイできるか（人のプレイフェイズで、マナが足り、対象がある）</summary>
    public bool CanPlay(int handIndex) => Check(handIndex) is null && TargetsFor(handIndex).Count > 0;

    /// <summary>合法な対象（ユニットなら置ける場所、スペルなら対象。対象を取らないスペルは <see cref="Target.None"/> 1つ）。プレイできなければ空</summary>
    public IReadOnlyList<Target> TargetsFor(int handIndex)
        => Check(handIndex) is null ? Game.Targets(Human, HandCard(handIndex)) : [];

    /// <summary>プレイする時に捨てる枚数（喰札鬼。他の手札が足りなければある分だけ）。0なら捨てない</summary>
    public int DiscardsRequired(int handIndex)
        => Math.Min(HandCard(handIndex).DiscardOnPlay, Game.Hand[Human].Count - 1);

    /// <summary>
    /// 手札の handIndex 番目をプレイする。target は <see cref="TargetsFor"/> のどれか。
    /// 捨てる効果のあるカードは、discards に捨てる手札の位置（プレイするカード以外、重ねない）を <see cref="DiscardsRequired"/> 枚渡す
    /// </summary>
    public PlayResult Play(int handIndex, Target target, IReadOnlyList<int>? discards = null)
    {
        if (Check(handIndex) is { } err) return PlayResult.Fail(err);
        var card = HandCard(handIndex);
        if (!Game.Targets(Human, card).Contains(target)) return PlayResult.Fail($"{target} には出せない");
        int need = DiscardsRequired(handIndex);
        discards ??= [];
        if (discards.Count != need) return PlayResult.Fail($"捨てる手札を{need}枚選ぶ");
        if (discards.Distinct().Count() != discards.Count || discards.Any(i => i == handIndex || i < 0 || i >= Game.Hand[Human].Count))
            return PlayResult.Fail("捨てる手札の指定が正しくない");

        int cost = CostOf(handIndex);
        if (need > 0) Game.PendingDiscards = new Queue<Card>(discards.Select(i => Game.Hand[Human][i]));
        // 同じカードが手札に2枚あるとき、Game は最初の1枚を出す。選んだ位置のものを先頭へ移して、そのカードを出したことにする
        var hand = Game.Hand[Human];
        hand.RemoveAt(handIndex);
        hand.Insert(0, card);
        try
        {
            Game.Play(Human, card, target);
        }
        finally
        {
            Game.PendingDiscards = null;
        }
        Mana -= cost;
        Mana += Game.TakeManaGain(Human);
        if (Game.IsOver) Finish();
        return PlayResult.Success;
    }

    /// <summary>マナチャージができるか（人のプレイフェイズで、このターンにまだしておらず、手札がある）</summary>
    public bool CanCharge => Phase == SessionPhase.HumanPlay && Game.CanCharge(Human);

    /// <summary>マナチャージ：手札の handIndex 番目を墓地へ送り、このターンのマナを+1（金貨袋は+2）する（1ターンに1回）</summary>
    public PlayResult Charge(int handIndex)
    {
        if (Phase != SessionPhase.HumanPlay) return PlayResult.Fail("人のプレイフェイズではない");
        if (handIndex < 0 || handIndex >= Game.Hand[Human].Count) return PlayResult.Fail("手札の位置が正しくない");
        if (!Game.CanCharge(Human)) return PlayResult.Fail("マナチャージは1ターンに1回");
        Game.Charge(Human, HandCard(handIndex));
        Mana += Game.TakeManaGain(Human);
        return PlayResult.Success;
    }

    private string? Check(int handIndex)
    {
        if (Phase != SessionPhase.HumanPlay) return "人のプレイフェイズではない";
        if (handIndex < 0 || handIndex >= Game.Hand[Human].Count) return "手札の位置が正しくない";
        var card = HandCard(handIndex);
        if (Game.CostOf(Human, card) > Mana) return "マナが足りない";
        if (!Game.CanPlay(Human, card)) return "今はプレイできない";
        return null;
    }

    /// <summary>viewer から見える盤面（相手の手札の中身と、山札の並びは含めない）</summary>
    public GameView View(int? viewer = null) => GameView.Of(Game, viewer ?? Human, Phase == SessionPhase.HumanPlay ? Mana : 0);
}

/// <summary>プレイヤー1人から見える盤面の写し（UI 用。ゲームの状態は変えない）</summary>
public sealed record GameView(
    int Turn,
    int CurrentPlayer,
    int Viewer,
    int Mana,
    int[] Life,
    int[] DeckCount,
    int[] HandCount,
    int[] GraveCount,
    int[] NextTurnMana,
    IReadOnlyList<Card> Hand,
    IReadOnlyList<UnitView> Units,
    IReadOnlyList<SpellView> Spells,
    bool IsOver,
    int Winner,
    int[] Counters)
{
    public static GameView Of(Game g, int viewer, int mana)
    {
        var units = g.AllUnits().Select(x => new UnitView(
            x.Unit.Id, x.Unit.Card, x.Pos, x.Unit.Owner, x.Unit.Atk, x.Unit.Hp, x.Unit.MaxHp,
            CanAttackFace: !x.Unit.Frozen && g.CanHitFace(x.Unit), Frozen: x.Unit.Frozen)).ToList();
        return new GameView(
            g.Turn, g.CurrentPlayer, viewer, mana,
            [g.Life[0], g.Life[1]],
            [g.Deck[0].Count, g.Deck[1].Count],
            [g.Hand[0].Count, g.Hand[1].Count],
            [g.Grave[0].Count, g.Grave[1].Count],
            [g.NextTurnMana[0], g.NextTurnMana[1]],
            g.Hand[viewer].ToList(),
            units,
            g.Spells.Select(s => new SpellView(s.Owner, s.Card)).ToList(),
            g.IsOver, g.Winner,
            [g.Counters[0], g.Counters[1]]);
    }
}

/// <summary>場のユニット1体。CanAttackFace は、このターンに本体を攻撃できるか（出したターンは速攻がなければできない）。Frozen は【凍結】</summary>
public sealed record UnitView(int Id, Card Card, Pos Pos, int Owner, int Atk, int Hp, int MaxHp, bool CanAttackFace, bool Frozen = false);

/// <summary>場に残っているスペル（相手ターンの終了時まで）</summary>
public sealed record SpellView(int Owner, Card Card);
