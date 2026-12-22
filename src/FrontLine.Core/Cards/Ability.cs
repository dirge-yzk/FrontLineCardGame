using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards;

/// <summary>
/// ユニットの能力。ゲームの決まった時点で呼ばれるフックを、必要なものだけ上書きする。
/// 戦闘そのものにかかわる能力（先制攻撃、貫通など）は <see cref="Keyword"/> で表す。
/// フックが呼ばれる順番（盤面の走査順）は <see cref="Game"/> の先頭のコメントを参照。
/// </summary>
public abstract class Ability
{
    // ---------- プレイ ----------

    /// <summary>コストの増減（終焉の竜など）。p はプレイする人</summary>
    public virtual int CostDelta(Game g, int p) => 0;

    /// <summary>手札から場に出す直前（このカードは手札から除いた後）。喰札鬼の「手札を捨てる」</summary>
    public virtual void BeforePlay(Game g, int p) { }

    /// <summary>プレイした時（場に置いた直後）。このあとに常在効果の計算と、倒れたユニットの片付けが入る</summary>
    public virtual void OnPlay(Game g, Unit self, Pos pos) { }

    // ---------- 場にある間 ----------

    /// <summary>常在効果：今の盤面から、攻撃・耐久の増減を計算する。
    /// 増やす相手の <see cref="Unit.AddAura"/> を呼ぶ（自分にも、ほかのユニットにも使える）。盤面が変わるたびに計算し直される</summary>
    public virtual void Continuous(Game g, Unit self, Pos pos) { }

    /// <summary>そのときの状態で決まる攻撃の増減（狂戦士）。常在効果と違い、参照するたびに計算する</summary>
    public virtual int DynamicAtk(Unit self) => 0;

    /// <summary>このフックを上書きしているか（よく呼ばれるフックだけ、上書きしていないカードを飛ばすのに使う）</summary>
    internal bool Overrides(string method)
        => GetType().GetMethod(method)!.DeclaringType != typeof(Ability);

    /// <summary>手番のプレイヤーの残りのマナ（<see cref="Game.ActiveMana"/>）で決まる常在効果を持つか。持つユニットがいる間は、マナが変わるたびに計算し直す。金庫番</summary>
    public virtual bool WatchesMana => false;

    /// <summary>自分の戦闘の間だけの攻撃の増加（攻撃時+N）</summary>
    public virtual int BattleAtkBonus => 0;

    /// <summary>相手の戦闘の間だけの攻撃の増加（相手ターン+N）</summary>
    public virtual int DefendAtkBonus => 0;

    /// <summary>このユニットの側のプレイヤーがスペルを使った時（効果の解決より前）</summary>
    public virtual void OnControllerCastSpell(Game g, Unit self) { }

    /// <summary>ターン開始時のマナの増減（このユニットの側のプレイヤーのターンだけ呼ばれる）</summary>
    public virtual int TurnStartMana(Game g, Unit self) => 0;

    /// <summary>持ち主のターン開始時に割れるか（割れるユニットはマナに数えず、BurstMana を足してから破壊される）。魔力の泉</summary>
    public virtual bool DiesAtTurnStart(Game g, Unit self) => false;

    /// <summary>割れた時に足すマナ。魔力の泉</summary>
    public virtual int BurstMana => 0;
    /// <summary>割れた時に引く枚数（ターン開始時のドローに足す）。魔力の泉</summary>
    public virtual int BurstDraw => 0;

    /// <summary>ターン開始時に引く枚数の増減（このユニットの側のプレイヤーのターンだけ呼ばれる）。補給兵</summary>
    public virtual int TurnStartDraw(Game g, Unit self) => 0;

    /// <summary>ターン終了時（両者のターンで呼ばれる。active は手番プレイヤー）。前進より前</summary>
    public virtual void OnTurnEnd(Game g, Unit self, Pos pos, int active) { }

    /// <summary>後衛から前衛へ前進した時</summary>
    public virtual void OnAdvance(Game g, Unit self) { }

    /// <summary>自分のターン開始時（魔力の泉などが割れた後、カードを引く前）。【凍結】の間は呼ばれない。氷牢</summary>
    public virtual void OnOwnTurnStart(Game g, Unit self) { }

    // ---------- 戦闘と破壊 ----------

    /// <summary>戦闘でユニットを破壊した時（自分が生き残っている場合だけ。相手1体につき1回）</summary>
    public virtual void OnCombatKill(Game g, Unit self, Unit victim) { }

    /// <summary>このユニットの側の本体がダメージを受けた時（戦闘・スペル・デッキ切れなど。守りの結界で減らした後の値）。
    /// このあとに常在効果の計算と、倒れたユニットの片付けが入る。共生獣</summary>
    public virtual void OnOwnerFaceDamaged(Game g, Unit self, int damage) { }

    /// <summary>プレイフェイズの終わり（戦闘フェイズに入る直前。両者のターンで呼ばれる。active は手番プレイヤー）。氷雪竜</summary>
    public virtual void OnPlayPhaseEnd(Game g, Unit self, Pos pos, int active) { }

    /// <summary>自分の戦闘フェイズの初め（射撃と同じタイミング）。<see cref="Game.QueueBattleDamage"/> で、射撃と同時に与えるダメージを足せる。投石機</summary>
    public virtual void OnOwnBattleStart(Game g, Unit self, Pos pos) { }

    /// <summary>このユニットが戦闘で相手の本体にダメージを与えた時（戦闘のダメージをすべて与えた後。1回の戦闘で1回）。
    /// controller はこのユニットを場に置いているプレイヤー（奪われていれば持ち主と違う）。略奪者</summary>
    public virtual void OnCombatFaceDamage(Game g, Unit self, int controller) { }

    /// <summary>【装甲:X】受けるダメージを X 軽減する（戦闘・効果の両方。【衰弱】は軽減しない）。拡張6</summary>
    public virtual int Armor => 0;

    /// <summary>【成長:+A/+H】自分のターン終了時、+A/+H する（負なら減る）。拡張6</summary>
    public virtual Growth Growth => default;

    /// <summary>場にいる間、すべての前衛（両者）が受ける戦闘ダメージの増加。戦争の化身</summary>
    public virtual int FrontCombatDamageBonus => 0;

    /// <summary>破壊された時（場から取り除き、墓地・手札へ送った後）。pos は破壊されたときの場所</summary>
    public virtual void OnDeath(Game g, Unit self, Pos pos) { }

    /// <summary>同じ側の他のユニットが破壊された時（破壊されたユニットの OnDeath の後）。このユニットの耐久が0以下（破壊待ち）なら呼ばれない。奸臣・黒幕</summary>
    public virtual void OnAllyDeath(Game g, Unit self, Pos pos, Unit victim) { }

    /// <summary>自分の戦闘で攻撃した後（戦闘のダメージをすべて与え、片付けた後。生き残っている場合だけ）。pos は今いる場所。玉乗り・妖刀</summary>
    public virtual void OnAfterAttack(Game g, Unit self, Pos pos) { }

    /// <summary>正面の相手の前衛を飛び越えて、同じ列の相手の後衛を攻撃する（後衛がいなければ本体）。軽業師</summary>
    public virtual bool Vaults => false;

    /// <summary>ユニットと戦う時、相手の耐久力と同じ攻撃力で戦う。頂点捕食者</summary>
    public virtual bool MatchesHp => false;

    /// <summary>後衛から前進しない。魔術師</summary>
    public virtual bool NoAdvance => false;

    /// <summary>耐久が0以下になってもすぐには破壊されず、ターン終了時にまだ0以下なら破壊される（共生獣）</summary>
    public virtual bool DefersDeath => false;

    // ---------- AI ----------

    /// <summary>読みのあるAIが盤面を評価するときの、体（攻撃・耐久）以外の価値</summary>
    public virtual double AiValue(Game g, Unit self, Pos pos) => 0;
}

/// <summary>場にある限り、持ち主の手札のユニットのコストを下げる（大市場）。判定はカードに書かれたコスト</summary>
public interface ICostDiscount
{
    int Discount(Card unit);
}

/// <summary>スペルの対象にできるユニットを絞る（放牧：攻撃力3以下）。TargetRule.EnemyUnit のときに Game.Targets が使う</summary>
public interface ITargetFilter
{
    bool Allows(Unit u);
}

/// <summary>
/// スペルの効果1つ分。スペルは効果を並べた順に解決する（例: 2ダメージ → 1枚引く）。
/// 対象は <see cref="SpellDef.Target"/> で選んだもの（対象なしのスペルでは <see cref="Target.None"/>）
/// </summary>
public abstract class SpellEffect
{
    public abstract void Resolve(Game g, int p, Target target);

    /// <summary>読みのあるAIが、この効果を使う手に足す価値。使う前の盤面で呼ばれる。
    /// AI の評価は、手札を枚数でしか見ず、2ターン先より後のことも見ない。そこにしか得が出ない効果は、ここで値を足さないと AI がほとんど使わず、測定の値も低く出る（緊急招集）</summary>
    public virtual double AiValue(Game g, int p, Target target) => 0;
}
