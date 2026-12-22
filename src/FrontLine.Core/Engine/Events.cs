using FrontLine.Core.Cards;

namespace FrontLine.Core.Engine;

/// <summary>
/// ゲームで起きたこと（UI のアニメーションと記録用）。<see cref="Game.Events"/> にリストを付けたときだけ記録する（測定では付けないので遅くならない）。
/// 起きた順に並ぶ。ユニットは個体ID（<see cref="Unit.Id"/>）で指す。
/// 耐久の変化はすべて、ダメージ・回復・成長・常在効果の増減のどれかのイベントになる（イベントだけを順に当てれば、耐久を追える）。
/// 攻撃力は修正の組み合わせで決まるので、各操作の終わりに、変わったユニットの今の値を <see cref="UnitStats"/> で出す。
/// </summary>
public abstract record GameEvent;

/// <summary>ターンの始め（マナを数えた後、引く前）</summary>
public sealed record TurnStarted(int Turn, int Player, int Mana) : GameEvent
{
    public int FieldMana { get; init; }
}

/// <summary>デッキの枚数が、引く以外の理由で変わった（【燃焼】）。Count は変わった後の枚数</summary>
public sealed record DeckChanged(int Player, int Count) : GameEvent;

/// <summary>設置の上のカウンターの数が変わった（大聖堂）。設置が場を離れる時（SpellLeft）は、出さずに0に戻る</summary>
public sealed record CountersChanged(int Player, int Count) : GameEvent;

/// <summary>1枚引いた（相手の画面では中身を見せないこと）</summary>
public sealed record CardDrawn(int Player, Card Card) : GameEvent;

/// <summary>山札が0枚の時に引こうとして、負けが決まった</summary>
public sealed record DeckedOutEvent(int Player) : GameEvent;
/// <summary>マナチャージ（手札を1枚墓地へ送り、このターンのマナを増やす。量は Card.ChargeMana）</summary>
public sealed record ManaCharged(int Player, Card Card) : GameEvent;

/// <summary>手札を捨てた（喰札鬼）</summary>
public sealed record CardDiscarded(int Player, Card Card) : GameEvent;

/// <summary>手札からカードをプレイした（効果の解決より前）。Cost は実際に払ったコスト。ユニットならこのあとに <see cref="UnitAppeared"/> が続く</summary>
public sealed record CardPlayed(int Player, Card Card, Target Target, int Cost) : GameEvent;

/// <summary>ユニットが場に出た（プレイ・トークン）。Hp は出た時点の耐久</summary>
public sealed record UnitAppeared(int UnitId, Card Card, Pos Pos, int Owner, int Hp) : GameEvent;

/// <summary>ユニットが場所を移った（前進・小悪魔・魅了）。To.Player が変われば、場に置いている側が変わった</summary>
public sealed record UnitMoved(int UnitId, Pos From, Pos To) : GameEvent;

/// <summary>
/// ユニットがダメージを受けた。SourceId は与えたユニット（スペルやデッキ切れなどは null）。
/// Group は戦闘で同時に起きるダメージのまとまり（同じ番号は同時。戦闘以外は 0）。Hp は受けた後の耐久
/// </summary>
public sealed record UnitDamaged(int UnitId, int Amount, int? SourceId, int Group, int Hp) : GameEvent;

/// <summary>道連れ：戦闘でこのユニットが破壊した相手が道連れを持っていたので、このユニットの耐久が0になった</summary>
public sealed record UnitPoisoned(int UnitId, int PoisonerId) : GameEvent;

/// <summary>ダメージを取り除いた（軍医・粘体）。Amount は実際に増えた分</summary>
public sealed record UnitHealed(int UnitId, int Amount, int Hp) : GameEvent;

/// <summary>本体のライフを回復した（霊薬・吸魂）。Amount は実際に増えた分（上限は初期ライフ）</summary>
public sealed record FaceHealed(int Player, int Amount, int Life) : GameEvent;

/// <summary>場のスペルと同じカードを手札に加えた（複製）</summary>
public sealed record CardCopied(int Player, Card Card) : GameEvent;

/// <summary>一時的な状態が付いた（毒塗りの【道連れ】、霊薬の「攻撃できない」、【凍結】など）</summary>
public sealed record UnitStatusAdded(int UnitId, string Status) : GameEvent;

/// <summary>ずっと続く +Atk/+Hp（見習い魔術師・後詰兵・処刑人・英雄王・特訓）</summary>
public sealed record UnitGrew(int UnitId, int Atk, int Hp) : GameEvent;

/// <summary>常在効果で耐久の上乗せが変わった（HpDelta だけ耐久が増減する。負なら倒れることがある）</summary>
public sealed record UnitAuraChanged(int UnitId, int HpDelta, int Hp) : GameEvent;

/// <summary>ユニットが破壊された。ToHand は撤退で持ち主の手札に戻った（トークンはどこにも行かない）</summary>
public sealed record UnitDestroyed(int UnitId, Pos Pos, bool ToHand) : GameEvent;

/// <summary>本体がダメージを受けた（守りの結界で減らした後の値）。戦闘では攻撃したユニットごとに出す</summary>
public sealed record FaceDamaged(int Player, int Amount, int? SourceId, int Group, int Life) : GameEvent;

/// <summary>戦闘フェイズの始めと終わり</summary>
public sealed record BattleStarted(int Player) : GameEvent;
public sealed record BattleEnded(int Player) : GameEvent;

/// <summary>スペルが場を離れた（相手ターンの終了時）</summary>
public sealed record SpellLeft(int Owner, Card Card) : GameEvent;

/// <summary>次の自分のターンに足すマナが増えた（魔力の泉）。Total はたまっている合計</summary>
public sealed record NextTurnManaAdded(int Player, int Amount, int Total) : GameEvent;

/// <summary>ターンの終わり（前進とスペルの期限切れの後）</summary>
public sealed record TurnEnded(int Player) : GameEvent;

/// <summary>ユニットの今の値（各操作の終わりに、前に出した値から変わったものだけ）</summary>
public sealed record UnitStats(int UnitId, int Atk, int Hp, int MaxHp) : GameEvent;

/// <summary>決着。Winner は勝ったプレイヤー（引き分けは -1）</summary>
public sealed record GameOver(int Winner) : GameEvent;
