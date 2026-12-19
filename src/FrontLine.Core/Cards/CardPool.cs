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
    public static readonly Card Husk = Token(73, "抜け殻トークン", 1, 1);
    public static readonly Card EggBeast = Token(74, "怪物トークン", 3, 3);
    public static readonly Card ArcherToken = Token(75, "射手トークン", 2, 2, Shooter, "【射撃】");

    public static IReadOnlyList<Card> Tokens { get; } = [Husk, EggBeast, ArcherToken];

    // ---------------- カードプール ----------------
    public static IReadOnlyList<Card> All { get; } =
    [
        // 通常ユニット（何枚でも）。7コストは6コストから1コストごとに +1/+2（標準どおりだと弱すぎた）。8コスト以上は効果を持たせる
        // 1コスト 2/2 は弱すぎたので外した（第8弾の後）
        Vanilla(1, "剣士", 2, 3, 3), Vanilla(2, "針鼠", 2, 2, 4),
        Vanilla(3, "山猫", 3, 3, 4),
        Vanilla(4, "斧使い", 4, 4, 4), Vanilla(5, "岩蟹", 4, 3, 6),
        Vanilla(6, "猛虎", 5, 4, 6), Vanilla(7, "樹人", 5, 3, 8),
        Vanilla(8, "歴戦の勇士", 6, 4, 8), Vanilla(9, "門番", 6, 3, 10), Vanilla(10, "荒鷲", 6, 5, 6),
        Vanilla(11, "灰色熊", 7, 6, 8), Vanilla(12, "玄武", 7, 5, 10), Vanilla(13, "動く城壁", 7, 4, 12),

        // 1コスト
        Unit(14, "斥候", 1, 1, 1, Retreat, "【撤退】"),
        // 2コスト
        Unit(15, "密偵", 2, 2, 3, Charge | Direct, "【速攻】【直接攻撃】"),
        Unit(16, "毒蛇", 2, 2, 3, Poison, "【猛毒】"),
        Unit(17, "大蟷螂", 2, 2, 3, FirstStrike, "【先制攻撃】"),
        Unit(18, "暴れ猪", 2, 2, 3, "自分の戦闘フェイズの間、+2/+0する。", new Assault(2)),
        Unit(19, "爆裂茸", 2, 3, 3, "このユニットが破壊された場合、相手プレイヤーに1ダメージを与える。", new DeathFace(1)),
        Unit(20, "軍医", 2, 3, 4, "後衛にいる間、自分ターンの終了時に、同じ列の自分の前衛のダメージを2取り除く。", new Medic(2)),
        Unit(21, "見習い魔術師", 2, 3, 3, "自分がスペルをプレイするたび、+1/+1する。", new SpellGrow(1)),
        Unit(22, "後詰兵", 2, 2, 3, "前進した時、+1/+1する。", new Reinforce(1)),
        Unit(23, "密集歩兵", 2, 2, 3, "前衛にいる間、隣の列の自分の前衛1体につき、+1/+2する。", new Phalanx(1, 2)),
        Unit(24, "巨人殺し", 2, 2, 4, "前衛にいて、正面のユニットの攻撃力が4以上の間、+3/+0する。", new GiantSlayer(4, 3)),
        Unit(25, "不滅の卵", 2, 0, 3, "このユニットが破壊された場合、同じ場所に3/3の怪物トークンを出す。", new LeaveToken(EggBeast)),
        Unit(26, "小悪魔", 2, 2, 3, "プレイした時、同じ列の相手プレイヤーの前衛と後衛を入れ替える。片方だけなら、もう一方の場所へ動かす。", new Breach()),
        Unit(27, "先遣隊", 2, 2, 3, "前衛にプレイした時、正面が空いていれば、カードを1枚引く。", new ScoutDraw(1)),
        Unit(28, "補給兵", 3, 1, 5, "戦場にいる限り、自分のターン開始時に引くカードを+1枚、マナを+1する。", new Supply(1, 1)),
        // 3コスト
        Unit(29, "隊長", 3, 3, 3, "前衛にいる間、隣の列の自分の前衛を+1/+0する。", new Captain(1)),
        Unit(30, "粘体", 3, 3, 4, "各ターンの終了時に、このユニットのダメージを1取り除く。", new Regen(1)),
        Unit(31, "略奪者", 3, 3, 4, "相手プレイヤーを攻撃してダメージを与えるたび、カードを1枚引く。", new Plunder(1)),
        // 4コスト
        Unit(32, "騎兵", 4, 3, 3, Charge, "【速攻】"),
        Unit(33, "大鬼", 4, 7, 8, "プレイする時、対象の他の手札2枚を捨てる。", new DiscardOnPlay(2)),
        Unit(34, "棘蜥蜴", 4, 2, 3, "プレイした時、隣の列の相手プレイヤーの前衛すべてに2ダメージを与える。", new Javelin(2)),
        Unit(35, "鎧喰らい", 4, 3, 3, "前衛にプレイした時、正面のユニットに3ダメージを与える。", new FacingDamageOnPlay(3)),
        Unit(36, "戦争の化身", 4, 3, 5, "すべての前衛が受ける戦闘ダメージを+2する。", new WarBeast(2)),
        Unit(37, "破陣騎士", 4, 4, 4, "前衛にいて、正面が空いている間、+3/+0する。", new Breaker(3)),
        // 5コスト
        Unit(38, "脱皮獣", 5, 4, 5, "このユニットが破壊された場合、同じ場所に1/1の抜け殻トークンを出す。", new LeaveToken(Husk)),
        Unit(39, "弓兵", 5, 3, 3, Shooter, "【射撃】"),
        Unit(40, "人狼", 5, 3, 6, "隣の列に自分の前衛がいない間、+3/+0する。", new LoneWolf(3)),
        Unit(41, "破城槌", 5, 2, 7, "前衛にいて、正面にユニットがいる間、+3/+0する。", new Ram(3)),
        Unit(42, "狂戦士", 5, 3, 7, "受けているダメージ1につき、+1/+0する。", new Berserk()),
        Unit(43, "戦場指揮官", 5, 3, 5, "後衛にいる間、同じ列の自分の前衛を+3/+0する。", new Commander(3)),
        Unit(44, "処刑人", 5, 4, 4, "戦闘で相手プレイヤーのユニットを破壊するたび、+2/+2する。", new Executioner(2)),
        Unit(45, "災厄の獣", 5, 5, 5, "このユニットが破壊された場合、すべてのユニットに2ダメージを与える。", new Calamity(2)),
        Unit(46, "弩兵隊", 4, 2, 2, "前衛にプレイした時、同じ列の後衛が空いていれば、そこに【射撃】を持つ2/2の射手トークンを出す。", new RearToken(ArcherToken)),
        Unit(47, "投石機", 5, 3, 4, "後衛にいる間、自分の戦闘フェイズの初めに、隣の列の相手プレイヤーの前衛すべてに2ダメージを与える。", new Mortar(2)),
        // 6コスト以上
        Unit(48, "将軍", 6, 5, 6, "前衛にいる間、ほかの自分の前衛すべてを+1/+0する。", new General(1)),
        Unit(49, "孤高の騎士", 4, 3, 4, "他の自分のユニットがいない間、+2/+2する。", new Lone(2, 2)),
        Unit(50, "共生獣", 6, 5, 8, "自分がダメージを受けるたび、このユニットも同じダメージを受ける。", new Symbiote()),
        Unit(51, "巨人", 7, 6, 6, Trample, "【貫通】"),
        Unit(52, "不可侵の巨像", 7, 7, 7, Untargetable, "このユニットはスペルの対象にならない。"),
        Unit(53, "竜", 8, 6, 5, Charge | FirstStrike | Trample, "【速攻】【先制攻撃】【貫通】"),
        Unit(54, "地割れの巨獣", 8, 6, 8, "プレイした時、このユニット以外のすべてのユニットに3ダメージを与える。", new Quake(3)),
        Unit(55, "英雄王", 9, 5, 7, "自分のユニット1体につき、コストを-1する。プレイした時、ほかの自分のユニットすべてを+2/+2する。", new DiscountPerOwnUnit(), new RallyAll(2)),
        Unit(56, "終焉の竜", 10, 6, 8, "相手プレイヤーのユニット1体につき、コストを-1する。プレイした時、相手プレイヤーのユニットすべてに2ダメージを与える。", new DiscountPerEnemyUnit(), new ScorchEnemies(2)),

        // スペル
        SpellCard(57, "生贄", 1, TargetRule.OwnUnit, "対象の自分のユニット1体を破壊する。その後、そのユニットの正面のユニットに、そのユニットの攻撃力と同じダメージを与える。その後、その攻撃力と同じ枚数のカードを引く。", new SacrificeForPower()),
        SpellCard(58, "火花", 1, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に1ダメージを与える。その後、カードを1枚引く。", new DamageTarget(1), new Draw(1)),
        SpellCard(59, "雷撃", 1, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に3ダメージを与える。", new DamageTarget(3)),
        SpellCard(60, "奇襲の矢", 1, TargetRule.None, "相手プレイヤーに2ダメージを与える。その後、カードを1枚引く。", new DamageEnemyFace(2), new Draw(1)),
        SpellCard(61, "鼓舞", 1, TargetRule.OwnUnit, "対象の自分のユニット1体を、相手ターンの終了時まで+2/+0する。その後、カードを1枚引く。", new BuffTarget(2), new Draw(1)),
        SpellCard(62, "守りの結界", 1, TargetRule.None, "相手ターンの終了時まで、自分が受けるダメージを1回ごとに3減らす。このスペルが場を離れた時、カードを1枚引く。", new ShieldWhileOnField(3), new DrawOnLeave(1)),
        SpellCard(63, "魔力の泉", 2, TargetRule.None, "次の自分ターンの開始時のマナを+5する。", new GainNextTurnMana(5)),
        SpellCard(64, "焼き討ち", 2, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に2ダメージを与える。その後、相手プレイヤーに2ダメージを与える。", new DamageTarget(2), new DamageEnemyFace(2)),
        SpellCard(65, "特訓", 3, TargetRule.OwnUnit, "対象の自分のユニット1体を+2/+2する。その後、それがコスト2以下のユニットなら、カードを1枚引く。", new DrillTarget(2, 2)),
        SpellCard(66, "火矢の雨", 4, TargetRule.None, "相手プレイヤーのユニットすべてに3ダメージを与える。", new DamageEnemyUnits(3)),
        SpellCard(67, "業火", 3, TargetRule.None, "すべてのユニットに3ダメージを与える。", new DamageAllUnits(3)),
        SpellCard(68, "叡智", 3, TargetRule.None, "カードを3枚引く。", new Draw(3)),
        SpellCard(69, "反逆", 3, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体に、その攻撃力と同じダメージを与える。", new DamageTargetByItsAtk()),
        SpellCard(70, "抹消", 5, TargetRule.EnemyUnit, "対象の相手プレイヤーのユニット1体を破壊する。", new DestroyTarget()),
        SpellCard(71, "魅了", 6, TargetRule.EnemyFrontFacingEmpty, "正面にユニットがいない、対象の相手プレイヤーの前衛1体を奪い、同じ列の自分の前衛に出す。", new StealFront()),
        SpellCard(72, "天変地異", 9, TargetRule.None, "戦場のユニット1体につき、コストを-1する。すべてのユニットを破壊する。", new DiscountPerAnyUnit(), new DestroyAllUnits()),
    ];

    /// <summary>
    /// 欠番（削除したカードの No）。カードを消したら、その No をここに足す。同じ No を新しいカードに使うと、
    /// 古いデッキのファイルや測定結果が別のカードを指してしまうので、使い回しを禁止する（BuildIndex が弾く）
    /// </summary>
    public static IReadOnlyList<int> RetiredNos { get; } = [];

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
