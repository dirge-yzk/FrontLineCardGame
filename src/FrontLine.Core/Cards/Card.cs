namespace FrontLine.Core.Cards;

/// <summary>戦闘の処理に直接かかわるキーワード能力。組み合わせられる（例: 先制攻撃＋貫通）</summary>
[Flags]
public enum Keyword
{
    None = 0,
    /// <summary>【射撃】1つ先のユニットを攻撃する（2026-12-23）。後衛からは相手の前衛、いなければ本体。前衛からは相手の後衛、いなければ相手の前衛、いなければ本体</summary>
    Shooter = 1 << 0,
    /// <summary>【先制攻撃】先制攻撃ラウンドで攻撃する（両者のターンで働く）</summary>
    FirstStrike = 1 << 1,
    /// <summary>【貫通】余ったダメージを、攻撃対象の後ろの後衛に。後衛も倒して余れば（後衛がいなければそのまま）本体に（本体へは自分のターンだけ）</summary>
    Trample = 1 << 2,
    /// <summary>速攻：出したターンでも相手の本体を攻撃できる</summary>
    Charge = 1 << 3,
    // 1 << 4 は廃止した【直接攻撃】（2026-12-21）。ほかの値は変えない
    /// <summary>道連れ：戦闘で破壊されたら、それにダメージを与えたユニットも破壊する</summary>
    Poison = 1 << 5,
    /// <summary>撤退：破壊されたら墓地ではなく持ち主の手札に戻る</summary>
    Retreat = 1 << 6,
    /// <summary>【禁呪】スペルの影響を受けない（対象にならず、全体へのダメージ・破壊も、結界の軽減も効かない）。呪禁巨像</summary>
    Untargetable = 1 << 7,
    /// <summary>【二段攻撃】先制攻撃ラウンドと攻撃ラウンドで、2回攻撃する（両者のターンで働く）。大天使</summary>
    DoubleStrike = 1 << 8,
    /// <summary>
    /// 【側面攻撃】正面の相手の前衛を攻撃する。いなければ1つ中央寄りの列の前衛を攻撃し、それもいなければ本体（外側の列は攻撃しない）。
    /// 【射撃】も持てば、それぞれの列で【射撃】の決まりで相手を探す。拡張3
    /// </summary>
    Flank = 1 << 9,
    /// <summary>
    /// 【衰弱】相手のユニットに戦闘ダメージを与えるときは、代わりにその点数だけ -1/-1 する（永続の修正。攻撃力は0で止まる）。
    /// ダメージではないので、軽減（結界・【装甲】）を受けない。プレイヤーにはふつうのダメージ。拡張4（旧名【疫病】）
    /// </summary>
    Plague = 1 << 10,
    /// <summary>【挑発】前衛にいる間、相手がユニットをプレイするときは、このユニットの正面の前衛にしか出せない（複数ならどれかの正面。正面がすべて埋まっていれば制限なし）。2026-12-21</summary>
    Taunt = 1 << 11,
}

public enum CardKind { Unit, Spell, Token }

/// <summary>
/// カード1種類の定義（変更しない）。ゲーム中は同じ種類のカードは同じインスタンスを共有する。
/// 新しいカードは <see cref="CardPool"/> に1行足す。新しい効果が要るときだけ <see cref="Ability"/> か <see cref="SpellEffect"/> を足す。
/// </summary>
public sealed class Card
{
    /// <summary>カードの識別子（1から。測定結果やデッキのファイルはこれで指す）。削除したカードの No は欠番にして使い回さない。プールにないカード（試験の相手役など）は 0</summary>
    public int No { get; private set; }
    /// <summary>画面に出す名前。いつ変えてもよい（識別子は <see cref="No"/>）。プールの中で重ねない</summary>
    public string Name { get; }
    public int Cost { get; }
    public int Atk { get; }
    public int Hp { get; }
    public CardKind Kind { get; }
    public Keyword Keywords { get; }
    public IReadOnlyList<Ability> Abilities => _abilities;
    public SpellDef? Spell { get; }
    /// <summary>カードテキスト（表示用。処理には使わない）</summary>
    public string Text { get; }
    /// <summary>収録されたセット（1 = 基本1 栄光と暗黒、2 = 拡張1 陰謀と錬金、3 = 拡張2 信仰と略奪、4 = 拡張3 城塞と遊牧、5 = 拡張4 繁栄と没落、6 = 拡張5 狂気と道化、7 = 拡張6 進歩と循環、8 = 拡張7 灼熱と氷結、9 = 拡張8 闇夜と狩人）。<see cref="CardPool.SetName"/></summary>
    public int Set { get; private set; } = 1;

    internal readonly Ability[] _abilities;
    internal readonly bool HasDynamicAtk;
    internal readonly bool HasContinuous;
    internal readonly bool HasCombatKill;
    internal readonly bool HasOwnBattleStart;
    internal readonly bool HasFight;
    internal readonly bool HasDynamicGrowth;
    internal readonly bool HasCombatFaceDamage;
    internal readonly bool HasAllyDeath, HasUnitDeath;
    /// <summary>後衛から前進しない（魔術師）</summary>
    public bool NoAdvance { get; }
    internal readonly bool HasAfterAttack;
    /// <summary><see cref="Ability.WatchesNight"/> など、同じ名前の Ability の印</summary>
    internal readonly bool WatchesNight, VanishesCombatKills, AttacksFaceAnyTurn, SafeOnOwnTurn, FreezesOnHit, NullifiesModifiers, HasDeath;
    internal readonly bool HasTurnStart;
    /// <summary>残りのマナで決まる常在効果を持つ（<see cref="Ability.WatchesMana"/>）</summary>
    internal readonly bool WatchesMana;
    /// <summary>自分の戦闘の間だけの攻撃の増加（能力の合計）</summary>
    public int BattleAtkBonus { get; }

    internal Card(string name, int cost, int atk, int hp, CardKind kind, Keyword keywords,
                  Ability[] abilities, SpellDef? spell, string text)
    {
        Name = name;
        Cost = cost;
        Atk = atk;
        Hp = hp;
        Kind = kind;
        Keywords = keywords;
        _abilities = abilities;
        Spell = spell;
        // 能力を持たないユニット・トークンは【能力なし】（表示用のキーワード。KeywordHelp）
        Text = kind != CardKind.Spell && keywords == Keyword.None && abilities.Length == 0 && text == "" ? NoAbilityText : text;
        HasDynamicAtk = abilities.Any(a => a.Overrides(nameof(Ability.DynamicAtk)));
        HasContinuous = abilities.Any(a => a.Overrides(nameof(Ability.Continuous)));
        HasCombatKill = abilities.Any(a => a.Overrides(nameof(Ability.OnCombatKill)));
        HasOwnBattleStart = abilities.Any(a => a.Overrides(nameof(Ability.OnOwnBattleStart)));
        HasFight = abilities.Any(a => a.Overrides(nameof(Ability.OnFight)));
        HasDynamicGrowth = abilities.Any(a => a.Overrides(nameof(Ability.DynamicGrowth)));
        HasCombatFaceDamage = abilities.Any(a => a.Overrides(nameof(Ability.OnCombatFaceDamage)));
        HasAllyDeath = abilities.Any(a => a.Overrides(nameof(Ability.OnAllyDeath)));
        HasUnitDeath = abilities.Any(a => a.Overrides(nameof(Ability.OnUnitDeath)));
        NoAdvance = abilities.Any(a => a.NoAdvance);
        HasAfterAttack = abilities.Any(a => a.Overrides(nameof(Ability.OnAfterAttack)));
        HasTurnStart = abilities.Any(a => a.Overrides(nameof(Ability.OnTurnStart)));
        WatchesMana = abilities.Any(a => a.WatchesMana);
        WatchesNight = abilities.Any(a => a.WatchesNight);
        VanishesCombatKills = abilities.Any(a => a.VanishesCombatKills);
        AttacksFaceAnyTurn = abilities.Any(a => a.AttacksFaceAnyTurn);
        SafeOnOwnTurn = abilities.Any(a => a.SafeOnOwnTurn);
        FreezesOnHit = abilities.Any(a => a.FreezesOnHit);
        NullifiesModifiers = abilities.Any(a => a.NullifiesModifiers);
        HasDeath = abilities.Any(a => a.Overrides(nameof(Ability.OnDeath)));
        BattleAtkBonus = abilities.Sum(a => a.BattleAtkBonus);
        DiscardOnPlay = abilities.OfType<Abilities.DiscardOnPlay>().Sum(a => a.Count);
        Armor = abilities.Sum(a => a.Armor);
        ChargeMana = abilities.Length == 0 ? 1 : abilities.Max(a => a.ChargeMana);
        Growth = abilities.Aggregate(default(Engine.Growth), (s, a) => s + a.Growth);
    }

    /// <summary>能力のないカード（【凍結】のユニットが、代わりに見せるもの）</summary>
    internal static readonly Card Inert = Vanilla(0, 0, 0);

    /// <summary>マナチャージに使った時に増えるマナ（ふつうは1、金貨袋は2）</summary>
    public int ChargeMana { get; }

    /// <summary>【装甲:X】の合計（拡張6）</summary>
    public int Armor { get; }
    /// <summary>【成長:+A/+H】の合計（拡張6。重なりは足し合わせ）</summary>
    public Engine.Growth Growth { get; }

    /// <summary>プレイする時に捨てる、他の手札の枚数（喰札鬼。足りなければある分だけ）</summary>
    public int DiscardOnPlay { get; }

    /// <summary>能力を持たないユニット・トークンのテキスト</summary>
    public const string NoAbilityText = "【能力なし】";

    /// <summary>キーワード能力を持つか（【】の付く能力。【成長】【維持コスト】も含み、表示用の【能力なし】は含まない）。場のユニットは <see cref="Engine.Unit.HasKeywordAbility"/></summary>
    public bool HasKeywordAbility => Keywords != Keyword.None || _abilities.Any(a => a is FrontLine.Core.Cards.Abilities.Upkeep or FrontLine.Core.Cards.Abilities.Burn or FrontLine.Core.Cards.Abilities.INightAbility || a.Armor != 0 || !a.Growth.IsZero) || HasDynamicGrowth;

    public bool IsSpell => Kind == CardKind.Spell;
    public bool IsToken => Kind == CardKind.Token;
    public bool Has(Keyword k) => (Keywords & k) != 0;

    /// <summary>効果のない通常ユニット（デッキに何枚でも入れられる）</summary>
    public bool IsVanilla => Kind == CardKind.Unit && Keywords == Keyword.None && _abilities.Length == 0;

    /// <summary>デッキに入れられる枚数の上限</summary>
    public int MaxCopies => IsVanilla ? int.MaxValue : 3;

    public override string ToString() => Name;

    // ---------- 定義用 ----------

    public static Card Unit(string name, int cost, int atk, int hp, Keyword keywords = Keyword.None,
                            string text = "", params Ability[] abilities)
        => new(name, cost, atk, hp, CardKind.Unit, keywords, abilities, null, text);

    public static Card Unit(string name, int cost, int atk, int hp, string text, params Ability[] abilities)
        => new(name, cost, atk, hp, CardKind.Unit, Keyword.None, abilities, null, text);

    public static Card Token(string name, int atk, int hp, Keyword keywords = Keyword.None, string text = "", params Ability[] abilities)
        => new(name, 0, atk, hp, CardKind.Token, keywords, abilities, null, text);

    public static Card SpellCard(string name, int cost, TargetRule target, string text, params SpellEffect[] effects)
        => new(name, cost, 0, 0, CardKind.Spell, Keyword.None, [], new SpellDef(target, effects), text);

    /// <summary>コストが変わるスペル。costRule はコストのフック（<see cref="Ability.CostDelta"/>）だけが使われる</summary>
    public static Card SpellCard(string name, int cost, TargetRule target, string text, Ability costRule, params SpellEffect[] effects)
        => new(name, cost, 0, 0, CardKind.Spell, Keyword.None, [costRule], new SpellDef(target, effects), text);

    /// <summary>プールにない、効果のない通常ユニット（試験の相手役など。No は 0、名前は「通常3 3/4」の形）</summary>
    public static Card Vanilla(int cost, int atk, int hp) => Unit($"通常{cost} {atk}/{hp}", cost, atk, hp);

    /// <summary>No を付ける（CardPool の定義用）</summary>
    internal Card Numbered(int no)
    {
        No = no;
        return this;
    }

    /// <summary>セットを付ける（CardPool の定義用）</summary>
    internal Card InSet(int set)
    {
        Set = set;
        return this;
    }
}

/// <summary>スペルの対象の選び方。スペルは対象を1つ選ぶか、何も選ばない</summary>
public enum TargetRule
{
    /// <summary>対象なし</summary>
    None,
    /// <summary>プレイできない（手札からマナチャージに使うカード）。金貨袋</summary>
    Unplayable,
    /// <summary>相手のユニット1体（前衛・後衛）</summary>
    EnemyUnit,
    /// <summary>自分のユニット1体（前衛・後衛）</summary>
    OwnUnit,
    /// <summary>正面に自分の前衛がいない、相手の前衛のいる列</summary>
    EnemyFrontFacingEmpty,
    /// <summary>キーワード能力（【】の付くもの）を持つ相手のユニット1体</summary>
    EnemyKeywordUnit,
    /// <summary>相手のユニット1体（前衛・後衛）。いなければ対象なしで使える（霊薬）</summary>
    EnemyUnitOrNone,
    /// <summary>自分の空いている前衛1か所（トークンを出すスペル。ユニットを出せる場所の決まりに従う）。空きがなければ対象なしで使える（何も出ない）。緊急招集</summary>
    OwnEmptyFront,
    /// <summary>相手のユニット1体か、相手プレイヤー（Target.None）。大爆発</summary>
    EnemyUnitOrFace,
    /// <summary>場にある、このカードと名前の違うスペル1枚（自分のでも相手のでも）。複製</summary>
    SpellOnField,
    /// <summary>同じ列の後衛が空いている、相手の前衛1体。突風</summary>
    EnemyFrontWithEmptyRear,
}

public sealed class SpellDef
{
    public TargetRule Target { get; }
    public IReadOnlyList<SpellEffect> Effects => _effects;
    internal readonly SpellEffect[] _effects;
    /// <summary>場にある間、持ち主の本体が受けるダメージを1回ごとに減らす量</summary>
    public int Shield { get; }
    /// <summary>場を離れた時に、持ち主が引く枚数（守りの結界）</summary>
    public int DrawOnLeave { get; }
    /// <summary>場にある間、誰もカードをプレイできない（焦土）</summary>
    public bool BlocksPlay { get; }
    /// <summary>【設置】相手のターン終了時に消えず、場を離れるまで残る。1人1枚（新しく出すと古いものは墓地へ）</summary>
    public bool Persistent { get; }
    /// <summary>設置の効果（設置でなければ null）</summary>
    public Effects.Installation? Installation { get; }

    public SpellDef(TargetRule target, SpellEffect[] effects)
    {
        Target = target;
        _effects = effects;
        Shield = effects.OfType<Effects.ShieldWhileOnField>().Sum(e => e.Amount);
        DrawOnLeave = effects.OfType<Effects.DrawOnLeave>().Sum(e => e.Count);
        BlocksPlay = effects.OfType<Effects.NoPlayWhileOnField>().Any();
        Installation = effects.OfType<Effects.Installation>().FirstOrDefault();
        Persistent = Installation is not null;
    }
}
