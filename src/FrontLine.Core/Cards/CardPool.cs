using FrontLine.Core.Cards.Abilities;
using FrontLine.Core.Cards.Effects;
using static FrontLine.Core.Cards.Card;
using static FrontLine.Core.Cards.Keyword;

namespace FrontLine.Core.Cards;

/// <summary>
/// カードの一覧（今のカードプール）。カードを足す・直すときは、ここだけを書き換える。
///
/// 標準スタッツ：1〜3コストは 1/2・2/3・3/4。4コスト以上は 3/4 から1コストごとに攻撃+1か耐久+2。
/// 通常ユニット（効果なし）は何枚でも、ほかは3枚までデッキに入れられる（<see cref="Card.MaxCopies"/>）。
///
/// カードを足す手順：
///   1. 下の <see cref="All"/> に1行足す。最初の引数は No（カードの識別子。測定結果やデッキのファイルはこれで指す）。
///      新しいカードには、今までで一番大きい No（欠番を含む）の次を使う。削除したカードの No は <see cref="RetiredNos"/> に足して欠番にし、使い回さない。名前はいつ変えてもよい（重ねない）
///   2. 今ある能力・効果で書けなければ、Abilities.cs に能力を、Effects.cs にスペルの効果を1クラス足す
///   3. 効果つきのカードは、tests/FrontLine.Tests/CardScenarioTests.cs に、効果が想定どおりに動くかの試験を足す
///      （試験のないカードがあると、CardScenarioTests の網羅チェックが失敗する）
/// 外したカードと、数値を変えた経緯は docs/rules.md に残す。
/// </summary>
public static class CardPool
{
    // ---------------- トークン ----------------
    public static readonly Card Husk = Token(73, "抜け殻", 1, 1);
    public static readonly Card EggBeast = Token(74, "錬成体", 3, 3);
    public static readonly Card ArcherToken = Token(75, "射手", 2, 2, Shooter, "【射撃】");
    public static readonly Card Minion = Token(76, "手下", 3, 3).InSet(2);
    public static readonly Card Bodyguard = Token(77, "用心棒", 5, 5, FirstStrike, "【先制攻撃】").InSet(2);

    public static IReadOnlyList<Card> Tokens { get; } = [Husk, EggBeast, ArcherToken, Minion, Bodyguard];

    /// <summary>セットの名前（<see cref="Card.Set"/>）</summary>
    public static string SetName(int set) => set switch { 1 => "基本セット", 2 => "陰謀・錬金術", _ => $"セット{set}" };

    // ---------------- 第二弾「陰謀・錬金術」（docs/expansion-02.md。数値は測定前の案） ----------------
    public static IReadOnlyList<Card> Expansion2 { get; } = InSet(2,
    [
        // 錬金術（スペル）
        SpellCard(78, "大爆成", 5, TargetRule.None, "相手プレイヤーに4ダメージを与える。自分の場に他のスペル1枚につき、さらに2ダメージを与える。", new FacePerOwnSpell(4, 2)),
        SpellCard(79, "火だるま", 3, TargetRule.OwnUnit, "対象の自分のユニット1体を破壊する。その耐久力と同じダメージを相手プレイヤーに与える。", new Immolate()),
        SpellCard(80, "腐食液", 2, TargetRule.EnemyUnit, "対象の相手のユニット1体に2ダメージを与える。自分の場に他のスペルが1枚以上あるなら、代わりに5ダメージを与える。", new DamageIfOwnSpell(2, 5)),
        SpellCard(81, "凍結瓶", 2, TargetRule.EnemyFront, "対象の相手の前衛1体は、このスペルが場にある限り攻撃できない（射撃と先制攻撃も含む）。カードを1枚引く。", new FreezeTarget(), new Draw(1)),
        SpellCard(82, "霊薬", 2, TargetRule.None, "自分のライフを3回復する。カードを1枚引く。", new HealOwnFace(3), new Draw(1)),
        SpellCard(83, "膏薬", 1, TargetRule.OwnUnit, "対象の自分のユニット1体のダメージをすべて取り除く。カードを1枚引く。", new HealTargetFully(), new Draw(1)),
        SpellCard(84, "吸魂", 3, TargetRule.EnemyUnit, "対象の相手のユニット1体に4ダメージを与える。そのダメージで実際に減らした耐久力と同じだけ、自分のライフを回復する。", new Drain(4)),
        SpellCard(85, "複製", 2, TargetRule.SpellOnField, "対象の、場にある他のスペル1枚と同じカードを1枚、手札に加える。同じ名前のカードは対象にできない。", new CopySpell()),
        // 陰謀
        Unit(86, "密使", 2, 2, 3, "このユニットが破壊された場合、カードを1枚引く。", new DrawOnDeath(1)),
        Unit(87, "奸臣", 3, 2, 4, "自分の他のユニットが破壊されるたび、+1/+1する。", new Schemer(1)),
        Unit(88, "死士", 3, 2, 3, "前衛にいる間にこのユニットが破壊された場合、正面のユニットに3ダメージを与える。", new DeathBlow(3)),
        Unit(89, "落武者", 4, 3, 2, Charge | Retreat, "【速攻】【撤退】"),
        Unit(90, "暗殺者", 4, 3, 2, Poison | FirstStrike, "【道連れ】【先制攻撃】"),
        Unit(91, "毒狩人", 4, 2, 3, Shooter | Poison, "【射撃】【道連れ】"),
        Unit(92, "黒幕", 5, 3, 6, "自分の他のユニットが破壊されるたび、相手プレイヤーに1ダメージを与える。", new Mastermind(1)),
        Unit(93, "簒奪者", 5, 4, 5, "同じ列の自分の前衛が相手のターンに破壊されていた場合、前進した時、+3/+3する。", new Usurp(3)),
        Unit(94, "暴君", 7, 9, 9, Charge, "【速攻】プレイする時、対象の他の自分のユニット1体を破壊する。", new Tyrant()),
        SpellCard(95, "毒塗り", 1, TargetRule.OwnUnit, "対象の自分のユニット1体を、相手ターンの終了時まで+2/+0し、【道連れ】を与える。", new CoatTarget(2, Poison)),
        SpellCard(96, "招集", 2, TargetRule.OwnEmptyFront, "自分の空いている前衛1か所に、3/3の手下を出す。", new SummonToken(Minion)),
        SpellCard(97, "雇い入れ", 5, TargetRule.OwnEmptyFront, "自分の空いている前衛1か所に、5/5【先制攻撃】の用心棒を出す。", new SummonToken(Bodyguard)),
        // テーマなし
        Unit(98, "鷹匠", 3, 2, 4, "後衛にいる間、自分の戦闘フェイズの初めに、相手プレイヤーに1ダメージを与える。", new Falconer(1)),
        Unit(99, "大盾兵", 4, 2, 7, "前衛にいる間、同じ列の自分の後衛を+0/+2する。", new Bulwark(2)),
        Unit(100, "魔術師", 6, 4, 1, Shooter, "【射撃】前進しない。このユニットは、出したターンには撃たない。", new Arcanist()),
    ]);

    private static IReadOnlyList<Card> InSet(int set, Card[] cards)
    {
        foreach (var c in cards) c.InSet(set);
        return cards;
    }

    // ---------------- カードプール ----------------
    public static IReadOnlyList<Card> All { get; } =
    [
        // 通常ユニット（何枚でも）。7コストは6コストから1コストごとに +1/+2（標準どおりだと弱すぎた）。8コスト以上は効果を持たせる
        // 1コスト 2/2 は弱すぎたので外した（第8弾の後）
        Vanilla(3, "山猫", 3, 3, 4),
        Vanilla(4, "斧手", 4, 4, 4), Vanilla(5, "岩蟹", 4, 3, 6),
        Vanilla(6, "猛虎", 5, 4, 6), Vanilla(7, "樹人", 5, 3, 8),
        Vanilla(8, "古参", 6, 4, 8), Vanilla(9, "門衛", 6, 3, 10), Vanilla(10, "荒鷲", 6, 5, 6),
        Vanilla(12, "玄武", 7, 6, 12), Vanilla(13, "壁傀儡", 7, 5, 14), // 7コストは大きく（第9弾）

        // 1コスト
        Unit(2, "針鼠", 2, 2, 4, "相手の戦闘フェイズの間、+1/+0する。", new Guard(1)),
        Unit(14, "斥候", 2, 2, 2, Retreat, "【撤退】"),
        // 2コスト
        Unit(15, "刺客", 2, 2, 3, Charge | Direct, "【速攻】【直接攻撃】"),
        Unit(16, "毒蛇", 2, 2, 3, Poison, "【道連れ】"),
        Unit(17, "先斬螂", 2, 3, 1, FirstStrike, "【先制攻撃】"),
        Unit(18, "突進猪", 2, 1, 3, "自分の戦闘フェイズの間、+4/+0する。", new Assault(4)),
        Unit(19, "爆裂茸", 2, 3, 3, "このユニットが破壊された場合、相手プレイヤーに1ダメージを与える。", new DeathFace(1)),
        Unit(20, "軍医", 2, 3, 4, "後衛にいる間、自分ターンの終了時に、同じ列の自分の前衛のダメージを2取り除く。", new Medic(2)),
        Unit(21, "魔喰い", 2, 3, 3, "自分がスペルをプレイするたび、+1/+1する。", new SpellGrow(1)),
        Unit(22, "進撃者", 2, 2, 3, "前進した時、+1/+1する。", new Reinforce(1)),
        Unit(23, "方陣", 2, 2, 3, "前衛にいる間、隣の列の自分の前衛1体につき、+1/+2する。", new Phalanx(1, 2)),
        Unit(24, "巨人殺し", 2, 2, 4, "前衛にいて、正面のユニットの攻撃力が4以上の間、+3/+0する。", new GiantSlayer(4, 3)),
        Unit(25, "錬成卵", 2, 0, 3, "このユニットが破壊された場合、同じ場所に3/3の錬成体を出す。", new LeaveToken(EggBeast)),
        Unit(26, "転位魔", 2, 2, 3, "プレイした時、同じ列の相手プレイヤーの前衛と後衛を入れ替える。片方だけなら、もう一方の場所へ動かす。", new Breach()),
        Unit(27, "前哨", 2, 2, 3, "前衛にプレイした時、正面が空いていれば、カードを1枚引く。", new ScoutDraw(1)),
        Unit(28, "補給兵", 3, 1, 4, "戦場にいる限り、自分のターン開始時に引くカードを+1枚、マナを+1する。", new Supply(1, 1)),
        // 3コスト
        Unit(29, "伍長", 3, 3, 3, "前衛にいる間、隣の列の自分の前衛を+1/+0する。", new Captain(1)),
        Unit(30, "再生体", 3, 3, 4, "各ターンの終了時に、このユニットのダメージを1取り除く。", new Regen(1)),
        Unit(31, "略奪者", 3, 3, 4, "相手プレイヤーを攻撃してダメージを与えるたび、カードを1枚引く。", new Plunder(1)),
        // 4コスト
        Unit(32, "騎兵", 4, 3, 3, Charge, "【速攻】自分の戦闘フェイズの間、+1/+0する。", new Assault(1)),
        Unit(33, "喰札鬼", 4, 7, 6, Trample, "【貫通】プレイする時、対象の他の手札2枚を捨てる。", new DiscardOnPlay(2)),
        Unit(34, "散棘蜥", 4, 2, 3, "プレイした時、同じ列と隣の列の相手の前衛すべてに2ダメージを与える。", new Javelin(2, withSameCol: true)),
        Unit(35, "鎧喰い", 4, 3, 3, "前衛にプレイした時、正面のユニットに3ダメージを与える。", new FacingDamageOnPlay(3)),
        Unit(36, "戦鬼", 4, 3, 5, "すべての前衛が受ける戦闘ダメージを+2する。", new WarBeast(2)),
        Unit(37, "騎馬兵", 4, 4, 3, "前衛にいて、正面が空いている間、+3/+0する。", new Breaker(3)),
        // 5コスト
        Unit(38, "脱皮獣", 5, 4, 5, "このユニットが破壊された場合、同じ場所に1/1の抜け殻を出す。", new LeaveToken(Husk)),
        Unit(39, "弓兵", 5, 4, 2, Shooter, "【射撃】"),
        Unit(40, "孤狼", 5, 3, 6, "隣の列に自分の前衛がいない間、+3/+0する。", new LoneWolf(3)),
        Unit(41, "破城槌", 5, 2, 7, "前衛にいて、正面にユニットがいる間、+3/+0する。", new Ram(3)),
        Unit(42, "狂戦士", 5, 4, 5, "受けているダメージ1につき、+1/+0する。", new Berserk()),
        Unit(43, "指揮官", 5, 3, 5, "後衛にいる間、同じ列の自分の前衛を+3/+0する。", new Commander(3)),
        Unit(44, "処刑人", 5, 3, 6, "戦闘で相手プレイヤーのユニットを破壊するたび、+2/+2する。", new Executioner(2)),
        Unit(45, "死爆蟲", 5, 5, 5, "このユニットが破壊された場合、すべてのユニットに2ダメージを与える。", new Calamity(2)),
        Unit(46, "弩手部隊", 4, 2, 3, "前衛にプレイした時、同じ列の後衛が空いていれば、そこに【射撃】を持つ2/2の射手を出す。", new RearToken(ArcherToken)),
        Unit(47, "投石機", 5, 3, 4, "後衛にいる間、自分の戦闘フェイズの初めに、同じ列と隣の列の相手の前衛すべてに2ダメージを与える。", new Mortar(2)),
        // 6コスト以上
        Unit(48, "将軍", 6, 5, 6, "前衛にいる間、ほかの自分の前衛すべてを+1/+0する。", new General(1)),
        Unit(49, "孤高の騎士", 4, 3, 4, "他の自分のユニットがいない間、+2/+2する。", new Lone(2, 2)),
        Unit(50, "共生獣", 6, 5, 8, "自分がダメージを受けるたび、このユニットも同じダメージを受ける。", new Symbiote()),
        Unit(51, "巨人", 7, 7, 8, Trample, "【貫通】"),
        Unit(52, "呪禁巨像", 7, 7, 9, Untargetable, "【禁呪】"),
        Unit(53, "迅雷竜", 8, 8, 7, Charge | FirstStrike | Trample, "【速攻】【先制攻撃】【貫通】"),
        Unit(54, "崩地蟲", 7, 6, 8, "プレイした時、他のユニットすべてに2ダメージを与える。", new Quake(2)),
        Unit(55, "皇帝", 7, 5, 6, "プレイした時、他の自分のユニットすべてを+2/+2する。", new RallyAll(2)),
        Unit(56, "殲滅竜", 9, 9, 9, Trample, "【貫通】プレイした時、相手のユニットすべてと相手プレイヤーに5ダメージを与える。", new ScorchEnemies(5, withFace: true)),

        // スペル
        SpellCard(58, "火花", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に2ダメージを与える。それがキーワード能力を持つなら、さらに2ダメージを与える。その後、カードを1枚引く。", new DamageTargetKeywordBonus(2, 2), new Draw(1)),
        SpellCard(59, "雷撃", 1, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に4ダメージを与える。", new DamageTarget(4)),
        SpellCard(61, "鼓舞", 1, TargetRule.OwnUnit, "対象の自分のユニット1体を、相手ターンの終了時まで+3/+0する。その後、カードを1枚引く。", new BuffTarget(3), new Draw(1)),
        SpellCard(62, "結界", 1, TargetRule.None, "このスペルが場にある限り、自分が受けるダメージをすべて3軽減し、自分のユニットが受けるダメージをすべて1軽減する。このスペルが場を離れた時、カードを1枚引く。", new ShieldWhileOnField(3), new ShieldUnitsWhileOnField(1), new DrawOnLeave(1)),
        Unit(63, "魔力の泉", 3, 0, 4, "自分のターンの開始時、このユニットを破壊し、そのターンのマナを+4する。", new ManaWell(4)),
        SpellCard(64, "火攻", 2, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に2ダメージを与える。その後、相手プレイヤーに2ダメージを与える。", new DamageTarget(2), new DamageEnemyFace(2)),
        SpellCard(66, "斉射", 4, TargetRule.None, "相手プレイヤーのユニットすべてに3ダメージを与える。", new DamageEnemyUnits(3)),
        SpellCard(67, "乱射", 3, TargetRule.None, "すべてのユニットに3ダメージを与える。", new DamageAllUnits(3)),
        SpellCard(68, "占術", 2, TargetRule.None, "カードを3枚引く。", new Draw(3)),
        SpellCard(69, "自滅", 3, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に、その攻撃力と同じダメージを与える。", new DamageTargetByItsAtk()),
        SpellCard(70, "抹消", 5, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体を破壊する。", new DestroyTarget()),
        SpellCard(71, "寝返り", 6, TargetRule.EnemyFrontFacingEmpty, "正面にユニットがいない、対象の相手プレイヤーの前衛1体を奪い、同じ列の自分の前衛に出す。", new StealFront()),
        SpellCard(72, "焦土", 9, TargetRule.None, "戦場のユニット1体につき、コストを-1する。すべてのユニットを破壊する。", new DiscountPerAnyUnit(), new DestroyAllUnits()),

        // ---- 候補（測定用。決めたら消す。No 901〜）：今はなし ----

        .. Expansion2,
    ];

    /// <summary>
    /// 測定で使うカード（既定は <see cref="All"/> のすべて）。シミュレーターの --sets で、セットを絞れる（第一弾だけの測定など）
    /// </summary>
    public static IReadOnlyList<Card> InPlay { get; private set; } = All;

    /// <summary>測定で使うセットを絞る（シミュレーター用）</summary>
    public static void UseSets(IReadOnlyCollection<int> sets) => InPlay = All.Where(c => sets.Contains(c.Set)).ToList();

    /// <summary>
    /// 欠番（削除したカードの No）。カードを消したら、その No をここに足す。同じ No を新しいカードに使うと、
    /// 古いデッキのファイルや測定結果が別のカードを指してしまうので、使い回しを禁止する（BuildIndex が弾く）
    /// </summary>
    public static IReadOnlyList<int> RetiredNos { get; } = [1, 11, 57, 60, 65]; // 1 剣士・11 灰熊（第一弾を70種にするため削除）、57 供犠、60 奇襲、65 特訓（第9弾で削除）

    private static readonly Dictionary<int, Card> _byNo = BuildIndex();

    private static Dictionary<int, Card> BuildIndex()
    {
        var d = new Dictionary<int, Card>();
        var names = new HashSet<string>();
        foreach (var c in All.Concat(Tokens))
        {
            if (c.No <= 0 || !d.TryAdd(c.No, c))
                throw new InvalidOperationException($"カードの No が正しくないか重なっている: {c.No} {c.Name}");
            if (RetiredNos.Contains(c.No))
                throw new InvalidOperationException($"欠番の No を使っている: {c.No} {c.Name}（新しいカードには、今までで一番大きい No の次を使う）");
            if (!names.Add(c.Name))
                throw new InvalidOperationException($"カードの名前が重なっている: {c.Name}");
        }
        return d;
    }

    /// <summary>No でカードを探す（プールとトークン）</summary>
    public static Card Get(int no)
        => _byNo.TryGetValue(no, out var c) ? c : throw new KeyNotFoundException($"No {no} のカードはない（欠番か、まだない番号）");

    public static bool TryGet(int no, out Card card) => _byNo.TryGetValue(no, out card!);


    // ---------- 定義用（No を付けて Card の作り方を呼ぶ） ----------

    private static Card Unit(int no, string name, int cost, int atk, int hp, Keyword keywords = None, string text = "", params Ability[] abilities)
        => Card.Unit(name, cost, atk, hp, keywords, text, abilities).Numbered(no);

    private static Card Unit(int no, string name, int cost, int atk, int hp, string text, params Ability[] abilities)
        => Card.Unit(name, cost, atk, hp, text, abilities).Numbered(no);

    private static Card Token(int no, string name, int atk, int hp, Keyword keywords = None, string text = "")
        => Card.Token(name, atk, hp, keywords, text).Numbered(no);

    private static Card SpellCard(int no, string name, int cost, TargetRule target, string text, params SpellEffect[] effects)
        => Card.SpellCard(name, cost, target, text, effects).Numbered(no);

    private static Card SpellCard(int no, string name, int cost, TargetRule target, string text, Ability costRule, params SpellEffect[] effects)
        => Card.SpellCard(name, cost, target, text, costRule, effects).Numbered(no);

    private static Card Vanilla(int no, string name, int cost, int atk, int hp)
        => Card.Unit(name, cost, atk, hp).Numbered(no);
}
