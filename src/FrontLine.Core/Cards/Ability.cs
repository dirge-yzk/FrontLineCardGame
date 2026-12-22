using FrontLine.Core.Engine;

namespace FrontLine.Core.Cards;

/// <summary>
/// 戦闘で同時に破壊されたユニットの「破壊時」を起こす順番。全員を戦場から取り除いた後、段ごとに全員の分をまとめて起こすので、列やプレイヤーの順番で結果が変わらない
/// </summary>
public enum DeathStep
{
    /// <summary>プレイヤーへの効果（引く・回復・本体へのダメージ）</summary>
    Player,
    /// <summary>残っているユニットへのダメージ（爆裂茸・死爆蟲）</summary>
    Damage,
    /// <summary>破壊された場所に出る（錬成卵・脱皮獣・双螺旋・母蜘蛛）。場所を取り合わないように、ほかの場所には出さない</summary>
    SamePlace,
}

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

    /// <summary>マナチャージに使った時に増えるマナ（ふつうのカードは1）。金貨袋</summary>
    public virtual int ChargeMana => 1;

    /// <summary>場にいる間、相手のスペルのコストに足す値。蛮族</summary>
    public virtual int EnemySpellTax => 0;

    /// <summary>自分の戦闘の間だけの攻撃の増加（攻撃時+N）</summary>
    public virtual int BattleAtkBonus => 0;

    /// <summary>このユニットの側のプレイヤーがスペルを使った時（効果の解決より前）</summary>
    public virtual void OnControllerCastSpell(Game g, Unit self) { }

    /// <summary>ターン開始時のマナの増減（このユニットの側のプレイヤーのターンだけ呼ばれる）</summary>
    public virtual int TurnStartMana(Game g, Unit self) => 0;

    /// <summary>ターン開始時に引く枚数の増減（このユニットの側のプレイヤーのターンだけ呼ばれる）。補給兵</summary>
    public virtual int TurnStartDraw(Game g, Unit self) => 0;

    /// <summary>ターン終了時（両者のターンで呼ばれる。active は手番プレイヤー）。前進より前</summary>
    public virtual void OnTurnEnd(Game g, Unit self, Pos pos, int active) { }

    /// <summary>後衛から前衛へ前進した時</summary>
    public virtual void OnAdvance(Game g, Unit self) { }

    // ---------- 戦闘と破壊 ----------

    /// <summary>ターン開始時（両者のターンで呼ばれる。active は手番プレイヤー。手番の側のユニットが先）。マナを決めた後、カードを引く前。【凍結】の間は呼ばれない。氷雪竜・魔力の泉</summary>
    public virtual void OnTurnStart(Game g, Unit self, Pos pos, int active) { }
    /// <summary>戦闘時：ユニットを攻撃する時（両者のターンで）、そのラウンドのダメージを与え合う前。enemy は攻撃対象で、atk と hp は、どのユニットの戦闘時の効果も起きる前の、その攻撃力と耐久力（処理の順番で結果が変わらないように、相手の値はこれを見る）。頂点捕食者・英雄</summary>
    public virtual void OnFight(Game g, Unit self, Unit enemy, int atk, int hp) { }
    /// <summary>戦闘でユニットを破壊した時（自分が生き残っている場合だけ。相手1体につき1回）</summary>
    public virtual void OnCombatKill(Game g, Unit self, Unit victim) { }

    /// <summary>自分の戦闘フェイズの初め（射撃と同じタイミング）。<see cref="Game.QueueBattleDamage"/> で、射撃と同時に与えるダメージを足せる。投石機</summary>
    public virtual void OnOwnBattleStart(Game g, Unit self, Pos pos) { }

    /// <summary>このユニットが戦闘で相手の本体にダメージを与えた時（戦闘のダメージをすべて与えた後。1回の戦闘で1回）。
    /// controller はこのユニットを場に置いているプレイヤー（奪われていれば持ち主と違う）。略奪者</summary>
    public virtual void OnCombatFaceDamage(Game g, Unit self, int controller) { }

    /// <summary>【装甲:X】受けるダメージを X 軽減する（戦闘・効果の両方。【衰弱】は軽減しない）。拡張6</summary>
    public virtual int Armor => 0;

    /// <summary>【成長:+A/+H】自分のターン終了時、+A/+H する（負なら減る）。拡張6</summary>
    public virtual Growth Growth => default;

    /// <summary>そのときの状態で決まる【成長】。ターン終了時の【成長】に足す。共生獣</summary>
    public virtual Growth DynamicGrowth(Unit self) => default;
    /// <summary>破壊された時（場から取り除き、墓地・手札へ送った後）。pos は破壊されたときの場所</summary>
    public virtual void OnDeath(Game g, Unit self, Pos pos) { }

    /// <summary>戦闘で同時に破壊されたとき、<see cref="OnDeath"/> を起こす順番（<see cref="DeathStep"/>）</summary>
    public virtual DeathStep DeathStep => DeathStep.Player;

    /// <summary>同じ側の他のユニットが破壊された時（破壊されたユニットの OnDeath の後）。このユニットの耐久が0以下（破壊待ち）なら呼ばれない。奸臣・黒幕</summary>
    public virtual void OnAllyDeath(Game g, Unit self, Pos pos, Unit victim) { }

    /// <summary>他のユニット（両者の）が破壊された時。呼ばれる時と条件は <see cref="OnAllyDeath"/> と同じ。夜の王</summary>
    public virtual void OnUnitDeath(Game g, Unit self, Pos pos, Unit victim) { }

    /// <summary>戦闘で攻撃した後（両者のターンで。戦闘のダメージをすべて与え、片付けた後。生き残っている場合だけ）。同時に起きるので、倒れたユニットは全員分が終わってから取り除く。pos は今いる場所。妖刀・花火鼠</summary>
    public virtual void OnAfterAttack(Game g, Unit self, Pos pos) { }

    /// <summary>【夜】で決まる常在効果を持つか。持つユニットがいれば、戦闘フェイズの始めに常在効果を計算し直す。狼憑き</summary>
    public virtual bool WatchesNight => false;

    /// <summary>戦闘で破壊したユニットを消滅させる（相打ちでも）。祓魔師</summary>
    public virtual bool VanishesCombatKills => false;

    /// <summary>相手のターンの戦闘でも、攻撃する相手のユニットがいなければ本体を攻撃する。人狼</summary>
    public virtual bool AttacksFaceAnyTurn => false;

    /// <summary>自分のターンの間、攻撃されない（両者のターンに戦闘があるので、自分のターンの相手の攻撃だけ）。亡霊</summary>
    public virtual bool SafeOnOwnTurn => false;

    /// <summary>戦闘でダメージを与えたユニットに【凍結】を付与する。鎖の狩人</summary>
    public virtual bool FreezesOnHit => false;

    /// <summary>場にいる間、すべてのユニットの修正（数字の増減）を無効にする。司祭</summary>
    public virtual bool NullifiesModifiers => false;

    /// <summary>後衛から前進しない。魔術師</summary>
    public virtual bool NoAdvance => false;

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
