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
    public static readonly Card ArcherToken = Token(75, "射手", 2, 2, Shooter, "【射撃】後衛にいる間、【先制攻撃】を持つ。", new KeywordInRear(FirstStrike));
    public static readonly Card Bodyguard = Token(77, "用心棒", 4, 5, FirstStrike, "【先制攻撃】").InSet(2);

    // 拡張3のトークン（猟犬・羊）は後ろで定義するので、初めて使うときに作る
    public static IReadOnlyList<Card> Tokens => _tokens ??= [Husk, EggBeast, ArcherToken, Bodyguard, Hound, Sheep, MirrorImage, Part, Spiral, Spiderling, FireOx, BatToken];
    private static IReadOnlyList<Card>? _tokens;

    /// <summary>セットの呼び方（1 = 基本1、2〜9 = 拡張1〜8）。内部の番号 <see cref="Card.Set"/> とは1つずれる</summary>
    public static string SetCode(int set) => set == 1 ? "基本1" : $"拡張{set - 1}";

    /// <summary>セットの名前（<see cref="Card.Set"/>）</summary>
    public static string SetName(int set) => set switch { 1 => "栄光と暗黒", 2 => "陰謀と錬金", 3 => "信仰と略奪", 4 => "城塞と遊牧", 5 => "繁栄と没落", 6 => "狂気と道化", 7 => "進歩と循環", 8 => "灼熱と氷結", 9 => "闇夜と狩人", _ => $"セット{set}" };

    // ---------------- 拡張2「信仰と略奪」（docs/expansion-03.md） ----------------

    /// <summary>大聖堂が手札に加える 0 コストのユニット（デッキには入れられない）。旧 大天使</summary>
    public static readonly Card Archangel = Unit(111, "熾天使", 0, 4, 8, Untargetable | DoubleStrike, "【禁呪】【二段攻撃】大聖堂が手札に加える。").InSet(3);

    public static IReadOnlyList<Card> Expansion3 { get; } = InSet(3,
    [
        // 宗教
        SpellCard(101, "修道院", 4, TargetRule.None, "【設置】自分のターン終了時、手札が3枚以下なら、カードを1枚引き、ライフを1回復する。", new Monastery(3, 1)),
        SpellCard(102, "大聖堂", 3, TargetRule.None, "【設置】自分のユニットが破壊されるたび、カウンターを1個置く。カウンターが3個になった時、このカードを破壊し、手札に0コスト 4/8【禁呪】【二段攻撃】の熾天使を加える。", new Cathedral(3, Archangel)),
        SpellCard(104, "昇天", 4, TargetRule.EnemyUnit, "対象の相手のユニット1体を破壊する。相手は、その攻撃力と同じだけライフを回復する。", new DestroyTargetOwnerHeals()),
        SpellCard(105, "黙示録", 6, TargetRule.None, "すべてのユニットを+1/+0し、それぞれに自身の攻撃力と同じダメージを与える。", new DamageAllByOwnAtk()),
        Unit(106, "殉教者", 2, 1, 4, "破壊時、自分のライフを3回復する。", new HealOnDeath(3)),
        Unit(107, "聖歌隊", 1, 1, 5, Untargetable, "【禁呪】同じ列の他の自分のユニットは【先制攻撃】を持つ。", new GrantToColumn(FirstStrike)),
        Unit(108, "審問官", 4, 3, 5, "戦闘で相手のユニットを破壊するたび、自分のライフを2回復し、ダメージを2取り除く。", new HealOnCombatKill(2)),
        Unit(109, "贖罪者", 4, 3, 5, "自分のライフが相手より少ない間、+2/+0し、【貫通】を持つ。", new WhileBehind(2, Trample)),
        Unit(110, "聖騎士", 6, 4, 4, FirstStrike | Untargetable, "【禁呪】【先制攻撃】"),
        // 海賊
        SpellCard(112, "鬨の声", 2, TargetRule.None, "【設置】自分の前衛すべてを+1/+0する。", new WarCry(1)),
        SpellCard(113, "焼き討ち", 2, TargetRule.None, "相手の設置があれば墓地に置き、なければ相手に2ダメージを与える。カードを1枚引く。", new BurnInstallationOrFace(2), new Draw(1)),
        Unit(115, "銛投げ", 3, 2, 3, Shooter | Trample, "【射撃】【貫通】"),
        Unit(116, "夜襲者", 4, 3, 4, "プレイ時、相手の設置を墓地に置く。なければ、正面のユニットに2ダメージを与える。", new RaidOnPlay(2)),
        Unit(117, "艦砲", 7, 3, 5, "自分の戦闘フェイズ開始時、同じ列の相手の前衛に5ダメージ、その両隣の相手の前衛と同じ列の相手の後衛に2ダメージを与える。", new Broadside(5, 2)),
        Unit(118, "大海魔", 7, 5, 7, "前衛にいる間、隣の列の相手の前衛は攻撃できない。", new Tentacles()),
        Unit(119, "海中の恐怖", 7, 3, 5, "プレイ時、正面のユニットを破壊し、その攻撃力を得る。", new Devour()),
    ]);

    // ---------------- 拡張3「城塞と遊牧」（docs/expansion-04.md） ----------------

    public static readonly Card Hound = Token(143, "猟犬", 1, 1, FirstStrike, "【先制攻撃】").InSet(4);
    public static readonly Card Sheep = Token(146, "羊", 0, 1).InSet(4);

    public static IReadOnlyList<Card> Expansion4 { get; } = InSet(4,
    [
        // 遊牧
        Unit(121, "牧童", 2, 1, 1, "プレイ時、両隣の列の空いている前衛に、1/1【先制攻撃】の猟犬を1体ずつ出す。", new FlankTokensOnPlay(Hound)),
        Unit(124, "馬賊", 3, 3, 2, Flank, "【側面攻撃】"),
        Unit(125, "弓騎兵", 4, 3, 2, Shooter | Flank, "【側面攻撃】【射撃】"),
        Unit(126, "狼乗り", 5, 3, 2, Flank | Retreat, "【側面攻撃】【撤退】"),
        Unit(129, "隼", 5, 4, 3, Flank | FirstStrike, "【側面攻撃】【先制攻撃】"),
        Unit(130, "大汗", 7, 6, 6, Flank | Trample, "【側面攻撃】【貫通】"),
        SpellCard(145, "放牧", 5, TargetRule.EnemyUnit, "対象の相手のユニット1体を、0/1の羊にする。", new TransformTarget(Sheep)),
        // 城塞
        SpellCard(133, "補強", 3, TargetRule.OwnUnit, "対象の自分のユニット1体に【装甲:1】と【成長:+0/+1】を与える。カードを1枚引く。", new GrantArmorTarget(1), new GrantGrowthTarget(0, 1), new Draw(1)),
        Unit(135, "櫓", 3, 1, 2, Shooter, "【射撃】同じ列の自分のユニットを+0/+2する。", new ColumnAura(0, 2, sameCol: true, adjCols: false)),
        Unit(136, "矢狭間", 4, 2, 4, Shooter, "【射撃】同じ列に他の自分のユニットがいる間、+2/+0する。", new WhileColumnShared(2)),
        Unit(137, "射楼", 1, 2, 2, Shooter, "【射撃】"),
        SpellCard(147, "籠城", 2, TargetRule.None, "自分のユニットすべてに【成長:+0/+2】を与える。カードを1枚引く。", new GrantHpGrowthAllOwn(2), new Draw(1)),
        SpellCard(138, "盾撃", 1, TargetRule.None, "攻撃力が耐久力より低い自分のユニットすべては、攻撃力が耐久力と同じ値になる。カードを1枚引く。", new AtkBecomesHpAllOwn(), new Draw(1)),
        Unit(139, "大弩", 5, 2, 6, Shooter | Trample, "【射撃】【貫通】"),
        Unit(141, "城主", 5, 3, 5, "同じ列と隣の列の他の自分のユニットは【装甲:1】を持つ。", new ArmorAround(1)),
        // テーマなし
        SpellCard(142, "物々交換", 2, TargetRule.None, "手札からランダムに2枚捨て、カードを3枚引く。", new DiscardRandom(2), new Draw(3)),
    ]);

    // ---------------- 拡張4「繁栄と没落」（もとの仮の名前は商会・貧民街）（docs/expansion-05.md。16枚。results/expansion5 の10回目の測定で確定） ----------------

    public static IReadOnlyList<Card> Expansion5 { get; } = InSet(5,
    [
        // 商会
        SpellCard(148, "金貨袋", 0, TargetRule.Unplayable, "プレイできない。マナチャージに使うと、このターンのマナを+1する代わりに+2する。", new ChargeFor(2)),
        Unit(152, "剣客", 2, 4, 4, "【維持コスト:3】", new Upkeep(3)),
        Unit(155, "金庫番", 4, 1, 6, "そのターンのプレイヤーの残りのマナ1につき、+1/+0する。", new VaultKeeper()),
        Unit(156, "民兵", 4, 5, 5, "次の自分のターン開始時のマナを-2する。", new NextTurnManaOnPlay(-2)),
        Unit(158, "大商人", 6, 3, 5, "プレイ時、手札が4枚になるまでカードを引く。", new DrawUpToOnPlay(4)),
        Unit(159, "傭兵団", 5, 6, 6, "【維持コスト:3】", new Upkeep(3)),
        SpellCard(242, "没落", 2, TargetRule.EnemyUnit, "対象の相手のユニット1体のプラスの修正をすべてマイナスにする。破壊した場合、カードを1枚引く。", new InvertBuffs(1)),
        // 貧民街
        Unit(160, "溝鼠", 1, 2, 3, Plague, "【衰弱】"),
        SpellCard(161, "汚染水", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体を-3/-0する。", new WeakenTarget(3, 0)),
        Unit(165, "瘴気使い", 3, 2, 2, Plague | FirstStrike, "【先制攻撃】【衰弱】"),
        SpellCard(166, "闇市", 1, TargetRule.None, "【設置】自分のターン開始時、自分に2ダメージを与え、カードを1枚引き、このターンのマナを+1する。", new BlackMarket(2)),
        SpellCard(167, "一揆", 3, TargetRule.None, "自分のライフが相手より少ないなら、その差と同じダメージを相手に与える。", new Uprising()),
        Unit(168, "吹矢使い", 1, 1, 2, Plague, "【衰弱】プレイ時、正面のユニットを-1/-1する。", new FacingWeakenOnPlay(1, 1)),
        Unit(169, "暴徒", 6, 6, 7, Charge, "【速攻】プレイ時、自分に6ダメージを与える。", new SelfDamageOnPlay(6)),
        Unit(170, "狂人", 5, 2, 2, Plague | DoubleStrike, "【二段攻撃】【衰弱】"),
        Unit(172, "黒死", 7, 20, 20, FirstStrike | Plague, "【先制攻撃】【衰弱】自分のライフ1点につき、-1/-1する。", new ShrinkPerOwnLife()),
    ]);

    // ---------------- 拡張5「狂気と道化」（docs/expansion-06.md。16枚。results/expansion6 の2回目の測定の後に確定） ----------------

    /// <summary>写し鏡が出す鏡像の見本（実際の鏡像は、対象と同じ攻撃力と耐久力で、使うたびに作る）</summary>
    public static readonly Card MirrorImage = Token(194, "鏡像", 0, 1, None, "【能力なし】対象と同じ攻撃力と耐久力を持つ。").InSet(6);

    public static IReadOnlyList<Card> Expansion6 { get; } = InSet(6,
    [
        // 見世物・呪物
        Unit(173, "道化師", 2, 3, 3, "プレイ時、正面のユニットと攻撃力を入れ替える。", new SwapAtkWithFacing()),
        Unit(174, "腹話術師", 2, 0, 5, "1つ中央寄りの列の同じ段にいる自分のユニットの攻撃力で戦う。", new Ventriloquist()),
        Unit(175, "玉乗り", 2, 2, 4, "自分のターン終了時、中央から遠い方の隣の列へ移る。", new MoveOutwardAtTurnEnd()),
        Unit(176, "綱渡り", 2, 2, 3, "中央から1列離れるごとに、+1/+0する。", new AtkPerColumnDistance(int.MaxValue)),
        Unit(177, "妖刀", 2, 5, 3, "攻撃後、正面が空いていれば、そこへ移り、相手のユニットになる。", new DefectAfterAttack()),
        Unit(179, "人間大砲", 6, 1, 1, Retreat, "【撤退】前進時、相手に4ダメージを与える。", new CannonOnAdvance(4)),
        Unit(180, "軽業師", 2, 2, 3, "自分の戦闘フェイズ開始時、同じ列の相手の後衛に2ダメージを与える。", new StrikeRear(2)),
        Unit(181, "復活の棺", 3, 3, 4, "【成長:+0/+2】破壊時、相手の手札に復活の棺を1枚加える。", new GrowthAbility(0, 2), new GiveCopyOnDeath()),
        SpellCard(182, "写し鏡", 3, TargetRule.EnemyFrontFacingEmpty, "対象の相手の前衛と同じ攻撃力と耐久力の鏡像を、その正面に出す。", new MirrorFacing()),
        SpellCard(183, "魂の天秤", 6, TargetRule.None, "自分と相手のライフを入れ替える。", new SwapLife()),
        // 深淵
        SpellCard(184, "時間の逆行", 1, TargetRule.None, "すべてのユニットの修正とダメージをなくす。カードを1枚引く。", new RewindAll(), new Draw(1)),
        Unit(186, "時の番人", 4, 2, 3, "ターン数が5以上、10以上、15以上、20以上、25以上なら、それぞれ+1/+1する。", new GrowWithTurns(5, 10, 15, 20, 25)),
        Unit(187, "虚空", 4, 4, 4, "すべてのユニットは【貫通】を持つ。", new AllTrample()),
        Unit(188, "頂点捕食者", 5, 3, 5, "戦闘時、攻撃力が、戦う相手のユニットの耐久力と同じ値になる。", new AtkBecomesEnemyHp()),
        Unit(189, "落とし子", 6, 0, 1, Plague, "【衰弱】プレイ時、攻撃力と耐久力を、戦場で最も高い値にする。", new CopyHighestStats()),
        Unit(192, "眠れる神", 22, 12, 10, Trample, "【貫通】ターン数1につき、コストを-1する。すべてのユニットを-2/-0する。", new CheaperPerTurn(22), new WeakenAll(2)),
    ]);

    /// <summary>すべてのカード（拡張6もゲームに入れたので <see cref="All"/> と同じ）。--sets で絞るときと、No で探すときに使う</summary>
    public static IReadOnlyList<Card> Everything => All;

    // ---------------- 拡張6（docs/expansion-07.md。16枚） ----------------

    public static readonly Card Part = Token(220, "部品", 2, 2, None, "【装甲:1】", new ArmorAbility(1)).InSet(7);
    public static readonly Card Spiral = Token(221, "螺旋", 3, 3, Trample, "【貫通】").InSet(7);
    public static readonly Card Spiderling = Token(222, "子蜘蛛", 0, 1, Plague, "【衰弱】【成長:+1/+1】", new GrowthAbility(1, 1)).InSet(7);

    public static IReadOnlyList<Card> Expansion7 => _ex7 ??= InSet(7,
    [
        // 機械
        SpellCard(199, "突風", 2, TargetRule.EnemyFrontWithEmptyRear, "後衛が空いている相手の前衛1体を、同じ列の後衛に移動させる。", new PushToRear()),
        SpellCard(200, "誘導電流", 3, TargetRule.EnemyUnit, "対象の相手のユニット1体と、そこから上下左右につながっている相手のユニットすべてに2ダメージを与える。", new ChainDamage(2)),
        SpellCard(201, "脱出口", 2, TargetRule.None, "自分のユニットすべてに【撤退】を与える。カードを1枚引く。", new GrantKeywordToOwnUnits(Retreat), new Draw(1)),
        SpellCard(203, "量産工場", 3, TargetRule.None, "【設置】自分のターン終了時、中央の前衛が空いていれば、そこに2/2【装甲:1】の部品を出す。", new Factory(Part)),
        Unit(204, "排除装置", 4, 6, 7, "正面のユニットは【撤退】を持つ。", new FacingRetreats()),
        Unit(207, "巡回機", 5, 4, 3, None, "【装甲:2】", new ArmorAbility(2)),
        Unit(208, "双螺旋", 7, 6, 6, Trample, "【貫通】破壊時、同じ場所に3/3【貫通】の螺旋を出す。", new LeaveToken(Spiral)),
        // 森
        Unit(209, "幼虫", 1, 1, 2, None, "【成長:+1/+1】", new GrowthAbility(1, 1)),
        SpellCard(210, "森の祝福", 1, TargetRule.OwnUnit, "対象の自分のユニット1体に【成長:+1/+1】を与える。カードを1枚引く。", new GrantGrowthTarget(1, 1), new Draw(1)),
        Unit(211, "蜉蝣", 2, 4, 4, None, "【成長:-1/-1】", new GrowthAbility(-1, -1)),
        Unit(212, "母蜘蛛", 4, 2, 3, Plague, "【衰弱】【成長:+1/+1】破壊時、同じ場所に0/1【衰弱】【成長:+1/+1】の子蜘蛛を出す。", new GrowthAbility(1, 1), new LeaveToken(Spiderling)),
        Unit(213, "吸血蛭", 2, 1, 2, "自分のターン終了時、正面にユニットがいれば、それを-1/-2し、+1/+2する。", new Leech(1, 2)),
        Unit(216, "仔熊", 3, 2, 2, None, "【成長:+2/+2】", new GrowthAbility(2, 2)),
        Unit(217, "森の狩人", 3, 2, 2, Shooter | Plague, "【射撃】【衰弱】"),
        Unit(218, "木霊", 3, 2, 3, Untargetable, "【禁呪】【成長:+1/+1】", new GrowthAbility(1, 1)),
        Unit(219, "妖精女王", 8, 3, 8, Untargetable | Shooter, "【禁呪】【射撃】自分のユニットすべては【成長:+1/+1】を、相手のユニットすべては【成長:-1/-1】を持つ。", new FairyQueen(1)),
    ]);
    private static IReadOnlyList<Card>? _ex7;

    // ---------------- 拡張1「陰謀と錬金」（docs/expansion-02.md。数値は測定前の案） ----------------
    public static IReadOnlyList<Card> Expansion2 { get; } = InSet(2,
    [
        // 錬金術（スペル）
        SpellCard(78, "大爆発", 4, TargetRule.EnemyUnitOrFace, "対象の相手のユニット1体か相手に4ダメージを与える。戦場の他のスペル1枚につき、さらに1ダメージを与える。", new DamagePerSpell(4, 1)),
        SpellCard(79, "火だるま", 0, TargetRule.OwnUnit, "対象の自分のユニット1体を破壊し、その耐久力と同じダメージを相手に与える。", new Immolate()),
        SpellCard(80, "腐食液", 5, TargetRule.EnemyUnit, "対象の相手のユニット1体を-4/-4する。", new WeakenTarget(4, 4)),
        SpellCard(82, "霊薬", 2, TargetRule.None, "自分のライフを3回復する。カードを1枚引く。", new HealOwnFace(3), new Draw(1)),
        SpellCard(84, "吸魂", 3, TargetRule.EnemyUnit, "対象の相手のユニット1体に3ダメージを与える。自分のライフを2回復する。", new DamageTarget(3), new HealOwnFace(2)),
        // 陰謀
        Unit(86, "密使", 2, 2, 3, "破壊時、カードを1枚引く。", new DrawOnDeath(1)),
        Unit(87, "奸臣", 2, 2, 4, "自分の他のユニットが破壊されるたび、+1/+1する。", new Schemer(1)),
        Unit(88, "死士", 4, 3, 1, Poison, "【道連れ】"),
        Unit(89, "落武者", 6, 4, 5, Retreat, "【撤退】"),
        Unit(90, "暗殺者", 5, 3, 3, Poison | FirstStrike, "【先制攻撃】【道連れ】"),
        Unit(92, "黒幕", 5, 3, 6, "自分の他のユニットが破壊されるたび、相手に2ダメージを与える。", new Mastermind(2)),
        Unit(93, "簒奪者", 5, 4, 6, "同じ列の他の自分のユニットが破壊されるたび、+1/+2する。", new Usurp(1, 2)),
        Unit(94, "大悪魔", 7, 5, 8, Charge | Taunt, "【速攻】【挑発】プレイ時、他の自分のユニットすべてを破壊し、破壊した1体につき、+2/+1する。", new Tyrant(2, 1)),
        SpellCard(95, "毒塗り", 1, TargetRule.OwnUnit, "対象の自分のユニット1体に【道連れ】を与える。", new GrantKeywordTarget(Poison)),
        SpellCard(97, "緊急招集", 5, TargetRule.OwnEmptyFront, "自分の空いている前衛1か所に、4/5【先制攻撃】の用心棒を出す。", new SummonToken(Bodyguard)),
        // テーマなし
        Unit(100, "魔術師", 6, 3, 2, Shooter, "【射撃】前進しない。", new Arcanist()),
    ]);

    // ---------------- 拡張7「灼熱と氷結」（docs/expansion-08.md。16枚） ----------------
    public static readonly Card FireOx = Token(246, "火牛", 3, 1, Charge, "【速攻】").InSet(8);

    public static IReadOnlyList<Card> Expansion8 { get; } = InSet(8,
    [
        // 氷
        SpellCard(223, "雪女の息吹", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に【凍結】を付与する。カードを1枚引く。", new FreezeTarget(), new Draw(1)),
        Unit(225, "雪女", 5, 2, 3, "プレイ時、他のユニットすべてに【凍結】を付与し、付与した1体につき、+1/+1する。", new FreezeOthersOnPlay(1)),
        Unit(230, "氷雪竜", 6, 4, 4, Charge, "【速攻】相手のターン開始時、隣の列の相手の前衛に【凍結】を付与する。", new FreezeAdjacentFronts()),
        SpellCard(243, "薄氷", 6, TargetRule.None, "耐久力が最も高いユニットすべてを破壊し、破壊した自分のユニット1体につき、カードを1枚引く。", new DestroyHighestHpAndDraw()),
        SpellCard(248, "滑降風", 3, TargetRule.None, "後衛が空いている列の前衛すべてを、同じ列の後衛に移動させる。移動させた自分のユニット1体につき、カードを1枚引く。", new PushAllToRear(1)),
        Unit(249, "滑走嘴", 3, 3, 3, "前進時、+2/+0し、【貫通】を得る。", new GrowOnAdvance(2, 0), new KeywordOnAdvance(Trample)),
        Unit(250, "氷牢", 4, 0, 5, Taunt, "【挑発】耐久力が5以上の間、攻撃できない。4以下の間、+4/+0し、【二段攻撃】を持つ。", new SealedUntilHurt(4, 4, DoubleStrike)),
        // 炎
        Unit(231, "炎の踊子", 2, 3, 3, Taunt, "【燃焼:6】【挑発】プレイ時、相手のユニットすべてに2ダメージを与える。山札が6枚以下なら、相手に4ダメージを与える。", new Burn(6), new ScorchEnemies(2), new FaceDamageIfThinDeck(4, 6)),
        SpellCard(232, "焔の矢", 3, TargetRule.EnemyUnit, "【燃焼:6】対象の相手のユニット1体に4ダメージを与える。山札が6枚以下なら、相手にも4ダメージを与える。", new BurnDeck(6), new FlameArrow(4, 6)),
        Unit(236, "不死鳥", 4, 5, 5, Retreat, "【燃焼:6】【撤退】山札が6枚以下の間、【速攻】を持つ。", new Burn(6), new KeywordWhileThinDeck(6, Charge)),
        SpellCard(239, "破砕", 6, TargetRule.None, "相手の【設置】と、【キーワード能力】を持つ相手のユニットすべてを破壊する。", new Shatter()),
        SpellCard(240, "獄炎", 2, TargetRule.EnemyUnit, "【燃焼:3】対象の相手のユニット1体に3ダメージを与える。【キーワード能力】を持つなら、さらに2ダメージを与える。", new BurnDeck(3), new DamageTargetKeywordBonus(3, 2)),
        SpellCard(241, "火山流", 2, TargetRule.None, "【設置】プレイするカードはすべて【燃焼:1】を得る。", new Volcano(1)),
        SpellCard(244, "火祭り", 3, TargetRule.None, "【燃焼:6】自分のユニットすべてを+2/+2する。", new BurnDeck(6), new GrowOwnUnits(2)),
        SpellCard(245, "火牛の計", 5, TargetRule.None, "【燃焼:6】中央とその両隣の空いている前衛に、3/1【速攻】の火牛を1体ずつ出す。", new BurnDeck(6), new SummonCenterThree(FireOx)),
        Unit(247, "花火鼠", 1, 4, 2, "攻撃後、破壊される。", new DieAfterAttack()),
    ]);

    // ---------------- 拡張8「闇夜と狩人」（docs/expansion-09.md。16枚） ----------------
    public static readonly Card BatToken = Token(259, "蝙蝠トークン", 1, 1).InSet(9);

    public static IReadOnlyList<Card> Expansion9 { get; } = InSet(9,
    [
        // 怪物
        Unit(251, "狼憑き", 2, 2, 3, "【夜(先制攻撃 +1/+0)】", new AtNight(1, FirstStrike)),
        Unit(252, "人狼", 4, 3, 5, "相手のターンでも、プレイヤーに攻撃できる。", new FaceAttackAnyTurn()),
        Unit(253, "吸血鬼", 5, 4, 4, "【成長:+0/+X】Xは、このターンにこのユニットが与えたダメージ。", new GrowthByDamageDealt()),
        Unit(254, "蝙蝠", 1, 1, 1, "【夜(破壊時、同じ場所に1/1の蝙蝠トークンを出す)】", new LeaveTokenAtNight(BatToken)),
        SpellCard(255, "満月", 1, TargetRule.None, "【設置】自分のユニットは【夜(+1/+0)】を持つ。カードを1枚引く。", new FullMoon(1), new Draw(1)),
        Unit(262, "呪詛師", 4, 2, 4, "【夜(相手のユニットすべてを-1/-1する)】", new WeakenEnemiesAtNight(1)),
        Unit(263, "夜の王", 7, 5, 6, "プレイ時、両隣の列の空いている前衛に、1/1の蝙蝠トークンを1体ずつ出す。ユニットが破壊されるたび、+1/+1する。", new FlankTokensOnPlay(BatToken), new GrowOnAnyDeath(1)),
        Unit(264, "亡霊", 2, 2, 3, "自分のターンの間、攻撃されない。", new SafeOnOwnTurnAbility()),
        // 狩人
        Unit(256, "祓魔師", 4, 4, 4, "戦闘で破壊したユニットを消滅させる。", new VanishCombatKills()),
        SpellCard(257, "聖火", 1, TargetRule.None, "相手のユニットすべては、破壊された場合、消滅する。カードを1枚引く。", new VanishEnemies(), new Draw(1)),
        Unit(258, "熟練の狩人", 6, 3, 5, FirstStrike, "【先制攻撃】戦闘で相手のユニットを破壊するたび、カードを1枚引く。", new DrawOnCombatKill(1)),
        SpellCard(260, "魔女裁判", 2, TargetRule.EnemyUnit, "対象の相手のユニット1体に3ダメージを与え、【凍結】を付与する。", new DamageAndFreezeTarget(3)),
        SpellCard(261, "火刑台", 2, TargetRule.None, "【設置】お互いのターン終了時、ダメージを受けている相手のユニットすべてに1ダメージを与える。", new BurnTheWounded(1)),
        Unit(265, "夜警", 3, 2, 4, "相手のターン開始時、正面のユニットに1ダメージを与える。", new HitFacingOnEnemyTurnStart(1)),
        Unit(266, "鎖の狩人", 3, 1, 5, "戦闘でダメージを与えたユニットに【凍結】を付与する。", new FreezeOnHit()),
        Unit(267, "司祭", 5, 3, 5, Untargetable, "【禁呪】すべてのユニットの修正は無効になる。", new NullifyModifiers()),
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
        Vanilla(5, "岩蟹", 4, 3, 6),
        Vanilla(6, "猛虎", 5, 4, 6), Vanilla(7, "樹人", 5, 3, 8),
        Vanilla(8, "古参兵", 6, 4, 8), Vanilla(9, "門衛", 6, 3, 10), Vanilla(10, "荒鷲", 6, 5, 6),
        Vanilla(12, "玄武", 7, 6, 12), // 7コストは大きく（第9弾）

        Unit(4, "蛮族", 4, 4, 4, "相手のスペルのコストを+1する。", new EnemySpellTaxed(1)), // 効果なしの斧手だった

        // 1コスト
        Unit(2, "針鼠", 2, 2, 3, None, "【装甲:1】【夜(+1/+0)】", new ArmorAbility(1), new AtNight(1)),
        Unit(14, "斥候", 2, 1, 2, Retreat, "【撤退】"),
        // 2コスト
        Unit(15, "刺客", 2, 2, 2, Charge, "【速攻】"),
        Unit(16, "毒蛇", 2, 1, 1, "【夜(道連れ)】", new AtNight(0, Poison)),
        Unit(17, "先斬螂", 2, 3, 1, FirstStrike, "【先制攻撃】"),
        Unit(18, "突進猪", 2, 1, 3, "自分の戦闘フェイズの間、+4/+0する。", new Assault(4)),
        Unit(19, "爆裂茸", 3, 3, 3, "破壊時、正面のユニットと相手に1ダメージを与える。", new DeathBlow(1), new DeathFace(1)),
        Unit(20, "軍医", 2, 3, 4, "同じ列の他の自分のユニットは【成長:+0/+1】を持つ。", new Medic(1)),
        Unit(21, "魔喰らい", 2, 3, 3, "自分がスペルをプレイするたび、+1/+1する。", new SpellGrow(1)),
        Unit(22, "旗持ち", 2, 2, 3, "前進時、+1/+1する。", new GrowOnAdvance(1, 1)),
        Unit(23, "方陣", 2, 2, 3, "隣の列の自分のユニット1体につき、+1/+2する。", new Phalanx(1, 2)),
        Unit(24, "英雄", 3, 2, 4, "戦闘時、戦う相手のユニットの攻撃力が、このユニットの攻撃力以上なら、+2/+0する。", new GrowAgainstStronger(2)),
        Unit(25, "錬成卵", 2, 1, 3, "破壊時、同じ場所に3/3の錬成体を出す。", new LeaveToken(EggBeast)),
        Unit(26, "転位魔", 2, 2, 3, "プレイ時、同じ列の相手の前衛と後衛を入れ替える。片方だけなら、もう一方の場所へ動かす。", new Breach()),
        Unit(27, "前哨", 2, 2, 4, Taunt, "【挑発】"),
        Unit(28, "補給兵", 3, 1, 4, "自分のターン開始時、カードを1枚引き、マナを+1する。", new Supply(1, 1)),
        // 3コスト
        Unit(29, "切込隊長", 3, 3, 3, "隣の列の自分の前衛を+1/+0する。", new Captain(1)),
        Unit(30, "再生体", 3, 3, 4, "【成長:+0/+1】", new GrowthAbility(0, 1)),
        // 4コスト
        Unit(32, "騎兵", 4, 2, 3, Charge, "【速攻】自分の戦闘フェイズの間、+1/+0する。", new Assault(1)),
        Unit(33, "喰札鬼", 4, 5, 5, Trample, "【貫通】プレイ時、他の手札からランダムに2枚捨て、捨てた1枚につき、+1/+1する。", new RandomDiscardGrow(2, 1, 1)),
        Unit(34, "散棘蜥", 4, 2, 3, "プレイ時、同じ列と隣の列の相手の前衛すべてに2ダメージを与える。", new Javelin(2, withSameCol: true)),
        Unit(35, "鉄喰虫", 5, 3, 5, "正面のユニットを-2/-0する。", new FacingWeakened(2)),
        Unit(36, "戦鬼", 4, 3, 5, "すべての前衛を+2/+0する。", new RallyFronts(2)),
        Unit(37, "騎馬兵", 4, 3, 3, FirstStrike, "【先制攻撃】前衛にいて、正面が空いている間、+3/+0する。", new Breaker(3)),
        // 5コスト
        Unit(38, "脱皮獣", 5, 4, 5, "破壊時、同じ場所に1/1の抜け殻を出す。", new LeaveToken(Husk)),
        Unit(39, "弓兵", 5, 3, 4, Shooter, "【射撃】後衛にいる間、【先制攻撃】を持つ。", new KeywordInRear(FirstStrike)),
        Unit(40, "孤狼", 5, 2, 4, Flank, "【側面攻撃】隣の列に自分の前衛がいない間、+2/+0する。", new LoneWolf(2)),
        Unit(41, "破城槌", 5, 2, 5, "プレイ時、相手の【設置】を破壊する。破壊しなかった場合、【貫通】を得る。前進時、+3/+0する。", new BreachOnPlay(), new GrowOnAdvance(3, 0)),
        Unit(42, "狂戦士", 5, 4, 5, "受けているダメージ1につき、+1/+0する。", new Berserk()),
        Unit(43, "指揮官", 5, 3, 5, "後衛にいる間、同じ列の自分の前衛を+3/+0する。", new Commander(3)),
        Unit(44, "処刑人", 5, 3, 6, "戦闘で相手のユニットを破壊するたび、+2/+2する。", new Executioner(2)),
        Unit(45, "死爆蟲", 5, 4, 4, Poison, "【道連れ】破壊時、すべてのユニットに2ダメージを与える。", new Calamity(2)),
        Unit(46, "弩手部隊", 4, 2, 3, "プレイ時、同じ列の後衛が空いていれば、そこに2/2【射撃】の射手を出す。", new RearToken(ArcherToken)),
        Unit(47, "投石機", 5, 3, 4, "後衛にいる間、自分の戦闘フェイズ開始時、同じ列と隣の列の相手の前衛すべてに2ダメージを与える。", new Mortar(2)),
        // 6コスト以上
        Unit(48, "将軍", 6, 4, 6, "自分のユニットすべてを+0/+2する。", new General(0, 2)),
        Unit(49, "孤高の騎士", 4, 2, 3, FirstStrike, "【先制攻撃】他の自分のユニットがいない間、+2/+2する。", new Lone(2, 2)),
        Unit(50, "共生獣", 6, 4, 6, "【成長:+0/+X】Xは、このターンにこのユニットが受けたダメージ。", new GrowthByDamage()),
        Unit(51, "巨人", 7, 7, 8, Trample, "【貫通】"),
        Unit(52, "呪禁巨像", 6, 4, 8, Untargetable, "【禁呪】"),
        Unit(53, "迅雷竜", 7, 5, 5, Charge | FirstStrike | Trample, "【速攻】【先制攻撃】【貫通】"),
        Unit(54, "崩地蟲", 7, 5, 9, "【成長:+0/+2】プレイ時、すべてのユニットに2ダメージを与える。", new GrowthAbility(0, 2), new Quake(2)),
        Unit(55, "皇帝", 7, 4, 4, "プレイ時、自分のユニットすべてを+2/+2する。", new RallyAll(2)),
        Unit(56, "殲滅竜", 10, 10, 10, "プレイ時、相手と相手のユニットすべてに5ダメージを与える。", new ScorchEnemies(5, withFace: true)),

        // スペル
        SpellCard(58, "火花", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に1ダメージを与える。カードを1枚引く。", new DamageTarget(1), new Draw(1)),
        SpellCard(59, "雷撃", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に4ダメージを与える。", new DamageTarget(4)),
        SpellCard(61, "鼓舞", 1, TargetRule.OwnUnit, "対象の自分のユニット1体を+2/+0する。カードを1枚引く。", new BuffTarget(2), new Draw(1)),
        SpellCard(62, "結界", 2, TargetRule.None, "自分は【装甲:2】を得る。戦場を離れた時、カードを1枚引く。", new ShieldWhileOnField(2), new DrawOnLeave(1)),
        Unit(63, "魔力の泉", 3, 0, 4, "自分のターン開始時、破壊され、このターンのマナを+3し、カードを1枚引く。", new Supply(3, 1), new DieAtTurnStart()),
        SpellCard(64, "火炎壺", 2, TargetRule.EnemyUnit, "対象の相手のユニット1体と相手に、2ダメージずつ与える。", new DamageTarget(2), new DamageEnemyFace(2)),
        SpellCard(66, "掃射", 4, TargetRule.None, "相手のユニットすべてに3ダメージを与える。", new DamageEnemyUnits(3)),
        SpellCard(68, "占術", 3, TargetRule.None, "カードを2枚引く。", new Draw(2)),
        SpellCard(69, "自刃", 4, TargetRule.EnemyUnit, "対象の相手のユニット1体に、その攻撃力と同じダメージを与える。", new DamageTargetByItsAtk()),
        SpellCard(70, "抹消", 6, TargetRule.EnemyUnit, "対象の相手のユニット1体を破壊する。", new DestroyTarget()),
        SpellCard(71, "離反工作", 7, TargetRule.EnemyFrontFacingEmpty, "正面が空いている対象の相手の前衛1体を奪い、その正面に出す。そのターンは相手を攻撃できない。", new StealFront()),
        SpellCard(72, "焦土", 7, TargetRule.None, "戦場のカード1枚につき、コストを-1する。すべてのユニットと他のスペルを破壊する。誰もカードをプレイできない。", new DiscountPerCardOnField(), new DestroyAllUnits(), new DestroyOtherSpells(), new NoPlayWhileOnField()),

        // ---- 候補（測定用。決めたら消す。No 901〜）：今はなし ----

        .. Expansion2,
        .. Expansion3,
        .. Expansion4,
        .. Expansion5,
        .. Expansion6,
        .. Expansion7,
        .. Expansion8,
        .. Expansion9,
    ];

    /// <summary>
    /// 測定で使うカード（既定は <see cref="All"/> のすべて）。シミュレーターの --sets で、セットを絞れる（第一弾だけの測定など）
    /// </summary>
    public static IReadOnlyList<Card> InPlay { get; private set; } = All;

    /// <summary>測定で使うセットを絞る（シミュレーター用）</summary>
    public static void UseSets(IReadOnlyCollection<int> sets) => InPlay = Everything.Where(c => sets.Contains(c.Set)).ToList();

    /// <summary>測定で使うカードから、指定した No を外す（シミュレーター用。UseSets のあとに呼ぶ）</summary>
    public static void Exclude(IReadOnlyCollection<int> nos) => InPlay = InPlay.Where(c => !nos.Contains(c.No)).ToList();

    /// <summary>
    /// 欠番（削除したカードの No）。カードを消したら、その No をここに足す。同じ No を新しいカードに使うと、
    /// 古いデッキのファイルや測定結果が別のカードを指してしまうので、使い回しを禁止する（BuildIndex が弾く）
    /// </summary>
    public static IReadOnlyList<int> RetiredNos { get; } = [1, 11, 13, 31, 57, 60, 65, 67, 76, 81, 83, 85, 91, 96, 98, 99, 103, 114, 120, 122, 123, 127, 128, 131, 132, 134, 140, 144, 149, 150, 151, 154, 157, 162, 163, 164, 171, 178, 185, 190, 191, 193, 195, 197, 153, 198, 202, 205, 206, 214, 215, 196]; // 1 剣士・11 灰熊（第一弾を70種にするため削除）、57 供犠、60 奇襲、65 特訓（第9弾で削除）。76 手下・81 凍結瓶（霊薬に統合）・96 招集・98 鷹匠・99 大盾兵（拡張1の調整で削除）。13 壁傀儡・31 略奪者・67 乱射・83 膏薬・85 複製（拡張1のテストプレイ前に削除）。103 巡礼・114 甲板長（拡張2の1回目の測定の後に削除）。91 毒狩人（弾を16枚にするため削除）。120 物見・127 野営地・128 族長・131 石工・132 跳ね橋・140 砲塔・144 石塁（拡張3の候補。1回目の測定の後に削除）。122 遠征・123 荷下ろし・134 石垣（拡張3の候補。2回目の測定の後に削除）。162 飢饉（拡張4の候補。1回目の測定の後に削除）。154 商取引（拡張4の候補。2回目の測定の後に削除）。149 質入れ・150 手付金・151 行商人・157 問屋・163 浮浪者・164 掏摸・171 顔役（拡張4を16枚に絞るため削除）。190 時空の神・191 深海の王（拡張5の候補。1回目の測定の後に削除）。178 生き人形・185 時間からの影・193 時空装置（拡張5を16枚に絞るため削除）。195 調和・197 魂の花（EX1弾。ゲームに入れた後の測定で削除）。198 仮面舞踏会・153 大市場（1〜6弾の要調整の直しで削除。EX1弾はなくなり、事前準備は拡張4の大市場の枠に移った）。202 狡猾な罠・205 自律機・206 放熱機械・214 森へ還す・215 蝗害（拡張6の調整で削除）。196 事前準備（2026-12-21、ルール変更の後の12回目の測定で削除。拡張4の枠は空き）

    private static readonly Dictionary<int, Card> _byNo = BuildIndex();

    private static Dictionary<int, Card> BuildIndex()
    {
        var d = new Dictionary<int, Card>();
        var names = new HashSet<string>();
        foreach (var c in Everything.Concat(Tokens).Append(Archangel))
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

    private static Card Token(int no, string name, int atk, int hp, Keyword keywords = None, string text = "", params Ability[] abilities)
        => Card.Token(name, atk, hp, keywords, text, abilities).Numbered(no);

    private static Card SpellCard(int no, string name, int cost, TargetRule target, string text, params SpellEffect[] effects)
        => Card.SpellCard(name, cost, target, text, effects).Numbered(no);

    private static Card SpellCard(int no, string name, int cost, TargetRule target, string text, Ability costRule, params SpellEffect[] effects)
        => Card.SpellCard(name, cost, target, text, costRule, effects).Numbered(no);

    private static Card Vanilla(int no, string name, int cost, int atk, int hp)
        => Card.Unit(name, cost, atk, hp).Numbered(no);
}
