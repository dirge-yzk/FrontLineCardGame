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

    // 第四弾のトークン（猟犬・羊）は後ろで定義するので、初めて使うときに作る
    public static IReadOnlyList<Card> Tokens => _tokens ??= [Husk, EggBeast, ArcherToken, Bodyguard, Hound, Sheep, ChronoDevice, MirrorImage];
    private static IReadOnlyList<Card>? _tokens;

    /// <summary>セットの名前（<see cref="Card.Set"/>）</summary>
    public static string SetName(int set) => set switch { 1 => "栄光と暗黒", 2 => "陰謀と錬金", 3 => "信仰と略奪", 4 => "遊牧と城塞", 5 => "繁栄と没落", 6 => "道化と狂気", _ => $"セット{set}" };

    // ---------------- 第三弾「信仰と略奪」（docs/expansion-03.md） ----------------

    /// <summary>大聖堂が手札に加える 0 コストのユニット（デッキには入れられない）。旧 大天使</summary>
    public static readonly Card Archangel = Unit(111, "熾天使", 0, 4, 8, Untargetable | DoubleStrike, "【禁呪】【二段攻撃】大聖堂が手札に加える。").InSet(3);

    public static IReadOnlyList<Card> Expansion3 { get; } = InSet(3,
    [
        // 宗教
        SpellCard(101, "修道院", 2, TargetRule.None, "【設置】自分のターン終了時、手札が5枚以下なら、カードを1枚引く。", new Monastery(5)),
        SpellCard(102, "大聖堂", 3, TargetRule.None, "【設置】自分のユニットが破壊されるたび、この設置に祈りを1つ置く。祈りが3つになったら、手札に0コスト 4/8【禁呪】【二段攻撃】の熾天使を加え、この設置を墓地に置く。", new Cathedral(3, Archangel)),
        SpellCard(104, "昇天", 3, TargetRule.EnemyUnit, "対象の相手のユニット1体を破壊する。その持ち主は、そのユニットの攻撃力と同じだけライフを回復する。", new DestroyTargetOwnerHeals()),
        SpellCard(105, "最後の審判", 5, TargetRule.None, "すべてのユニットを+1/+0する。その後、すべてのユニットに、それぞれの攻撃力と同じダメージを与える。", new DamageAllByOwnAtk()),
        Unit(106, "殉教者", 2, 2, 2, "このユニットが破壊された場合、自分のライフを3回復する。", new HealOnDeath(3)),
        Unit(107, "聖歌隊", 1, 1, 3, Untargetable, "【禁呪】同じ列の他の自分のユニットは【先制攻撃】を持つ。", new GrantToColumn(FirstStrike)),
        Unit(108, "異端審問官", 4, 3, 5, "戦闘で相手のユニットを破壊するたび、自分のライフを2回復し、このユニットのダメージを2取り除く。", new HealOnCombatKill(2)),
        Unit(109, "贖罪者", 4, 3, 5, "自分のライフが相手より少ない間、+2/+0し、【貫通】を持つ。", new WhileBehind(2, Trample)),
        Unit(110, "聖騎士", 6, 4, 4, FirstStrike | Untargetable, "【先制攻撃】【禁呪】"),
        // 海賊
        SpellCard(112, "鬨の声", 2, TargetRule.None, "【設置】自分の前衛すべてを+1/+0する。", new WarCry(1)),
        SpellCard(113, "焼き討ち", 2, TargetRule.EnemyInstallationOrOwnUnit, "相手の設置1枚か、自分のユニット1体を対象にする。設置なら、墓地に置く。ユニットなら、+2/+1する。その後、カードを1枚引く。", new BurnInstallationOrGrow(2, 1), new Draw(1)),
        Unit(115, "銛投げ", 3, 2, 3, Shooter, "【射撃】"),
        Unit(116, "夜襲者", 4, 3, 4, "前衛にプレイした時、相手の設置を墓地に置く。なければ、正面のユニットに2ダメージを与える。", new RaidOnPlay(2)),
        Unit(117, "艦砲", 6, 2, 3, "自分の戦闘フェイズの初めに、同じ列の相手の前衛に4ダメージを与え、その両隣の相手の前衛と、同じ列の相手の後衛に1ダメージを与える。", new Broadside(4, 1)),
        Unit(118, "大海魔", 7, 6, 9, "前衛にいる間、隣の列の相手の前衛は攻撃できない（射撃・先制攻撃も含む）。", new Tentacles()),
        Unit(119, "呑海獣", 8, 5, 7, "前衛にプレイした時、正面の相手のユニットを破壊し、その攻撃力と耐久力の分だけ+X/+Yする。", new Devour()),
    ]);

    // ---------------- 第四弾「遊牧と城塞」（docs/expansion-04.md） ----------------

    public static readonly Card Hound = Token(143, "猟犬", 1, 1, FirstStrike, "【先制攻撃】").InSet(4);
    public static readonly Card Sheep = Token(146, "羊", 0, 1).InSet(4);

    public static IReadOnlyList<Card> Expansion4 { get; } = InSet(4,
    [
        // 遊牧
        Unit(121, "牧童", 2, 1, 1, "プレイした時、両隣の列の空いている前衛に、1/1【先制攻撃】の猟犬を1体ずつ出す。", new FlankTokensOnPlay(Hound)),
        Unit(124, "馬賊", 3, 3, 2, Flank, "【側面攻撃】"),
        Unit(125, "弓騎兵", 4, 3, 2, Shooter | Flank, "【射撃】【側面攻撃】"),
        Unit(126, "狼乗り", 5, 3, 3, Flank | Retreat, "【側面攻撃】【撤退】"),
        Unit(129, "隼", 5, 3, 4, Flank | FirstStrike, "【側面攻撃】【先制攻撃】"),
        Unit(130, "大汗", 7, 5, 6, Flank | Trample, "【側面攻撃】【貫通】"),
        SpellCard(145, "放牧", 2, TargetRule.EnemyUnit, "対象の、攻撃力3以下の相手のユニット1体を、0/1の羊にする。", new TransformTarget(Sheep, maxAtk: 3)),
        // 城塞
        SpellCard(133, "補強", 2, TargetRule.OwnUnit, "対象の自分のユニット1体を+0/+4する。カードを1枚引く。", new GrowOwnTarget(0, 4), new Draw(1)),
        Unit(135, "櫓", 3, 1, 4, Shooter, "【射撃】同じ列の他の自分のユニットを+0/+2する。", new ColumnAura(0, 2, sameCol: true, adjCols: false)),
        Unit(136, "矢狭間", 4, 2, 4, Shooter, "【射撃】同じ列に他の自分のユニットがいる間、+2/+0する。", new WhileColumnShared(2)),
        Unit(137, "射楼", 1, 0, 4, "同じ列の他の自分のユニットは【射撃】と【先制攻撃】を持つ。", new GrantToColumn(Shooter | FirstStrike)),
        SpellCard(147, "籠城", 1, TargetRule.None, "自分のユニットすべてを+0/+2する。カードを1枚引く。", new GrowAllOwn(0, 2), new Draw(1)),
        SpellCard(138, "盾撃", 1, TargetRule.None, "今いる自分のユニットの攻撃力を、攻撃力と耐久力のうち高い方にする。カードを1枚引く。", new GrantHpCombat(), new Draw(1)),
        Unit(139, "大弩", 5, 2, 6, Shooter | Trample, "【射撃】【貫通】"),
        Unit(141, "城主", 6, 4, 6, "同じ列と隣の列の他の自分のユニットを+1/+1する。", new ColumnAura(1, 1, sameCol: true, adjCols: true)),
        // テーマなし
        SpellCard(142, "物々交換", 0, TargetRule.None, "手札からランダムに2枚捨てる。その後、カードを4枚引く。", new DiscardRandom(2), new Draw(4)),
    ]);

    // ---------------- 第五弾「繁栄と没落」（もとの仮の名前は商会・貧民街）（docs/expansion-05.md。16枚。results/expansion5 の10回目の測定で確定） ----------------

    public static IReadOnlyList<Card> Expansion5 { get; } = InSet(5,
    [
        // 商会
        SpellCard(148, "金貨袋", 0, TargetRule.None, "このターンのマナを3増やす。", new GainManaThisTurn(3)),
        Unit(152, "剣客", 2, 4, 4, "【維持コスト2】", new Upkeep(2)),
        SpellCard(153, "大市場", 2, TargetRule.None, "【設置】自分のコスト6以上のユニットのコストを3減らす。", new Market(6, 3)),
        Unit(155, "金庫番", 3, 1, 6, "プレイした時、このターンのマナを2増やす。", new GainManaOnPlay(2)),
        Unit(156, "民兵", 3, 5, 5, "次の自分のターン開始時のマナを2減らす。", new NextTurnManaOnPlay(-2)),
        Unit(158, "大商人", 5, 3, 5, "プレイした時、自分の手札が5枚になるまでカードを引く。", new DrawUpToOnPlay(5)),
        Unit(159, "傭兵団", 5, 7, 7, "【維持コスト3】", new Upkeep(3)),
        // 貧民街
        Unit(160, "溝鼠", 1, 2, 3, Plague, "【疫病】"),
        SpellCard(161, "汚染水", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体を-2/-0する。カードを1枚引く。", new WeakenTarget(2, 0), new Draw(1)),
        Unit(165, "瘴気使い", 3, 2, 2, Plague | FirstStrike, "【疫病】【先制攻撃】"),
        SpellCard(166, "闇市", 2, TargetRule.None, "【設置】自分のターン開始時、自分に1ダメージを与える。カードを1枚引き、そのターンのマナを1増やす。", new BlackMarket(1)),
        SpellCard(167, "一揆", 3, TargetRule.None, "自分のライフが相手より少ないなら、その差と同じダメージを相手に与える。", new Uprising()),
        Unit(168, "吹矢使い", 4, 2, 3, Plague, "【疫病】前衛にプレイした時、正面のユニットを-2/-2する。", new FacingWeakenOnPlay(2, 2)),
        Unit(169, "暴徒", 5, 6, 6, Charge, "【速攻】プレイした時、自分に6ダメージを与える。", new SelfDamageOnPlay(6)),
        Unit(170, "狂人", 5, 2, 4, Plague | DoubleStrike, "【疫病】【二段攻撃】"),
        Unit(172, "疫病神", 8, 20, 20, Trample, "【貫通】自分のライフ1点につき、-1/-1する。", new ShrinkPerOwnLife()),
    ]);

    // ---------------- 第六弾「道化と狂気」（docs/expansion-06.md。候補。数値は測定前の案。16枚に絞るまで All には入れない） ----------------

    public static readonly Card ChronoDevice = Token(193, "時空装置", 0, 1, Untargetable, "【禁呪】ダメージを受けない。置かれた側のプレイヤーのターン終了時に破壊され、除外したユニットを同じ場所に出す。", new ChronoDevice()).InSet(6);
    /// <summary>写し鏡が出す鏡像の見本（実際の鏡像は、対象と同じ攻撃力と耐久力で、使うたびに作る）</summary>
    public static readonly Card MirrorImage = Token(194, "鏡像", 0, 1, None, "対象と同じ攻撃力と耐久力を持つ。").InSet(6);

    public static IReadOnlyList<Card> Expansion6 { get; } = InSet(6,
    [
        // 見世物・呪物
        Unit(173, "道化師", 2, 3, 3, "前衛にプレイした時、正面の相手の前衛と攻撃力を入れ替える。", new SwapAtkWithFacing()),
        Unit(174, "腹話術師", 2, 0, 5, "このユニットは、1つ内側の列の同じ段にいる自分のユニットの攻撃力で戦う。", new Ventriloquist()),
        Unit(175, "玉乗り", 2, 2, 3, "攻撃した後、列0から遠い方の隣の列の同じところへ移る。", new MoveOutwardAfterAttack()),
        Unit(176, "綱渡り", 2, 2, 3, "列0から1列離れるごとに、+1/+0する。", new AtkPerColumnDistance(int.MaxValue)),
        Unit(177, "妖刀", 2, 7, 3, "攻撃した後、正面の相手の前衛が空いていれば、そこへ移り、相手のユニットになる。", new DefectAfterAttack()),
        Unit(178, "生き人形", 2, 5, 4, "このユニットがダメージを受けた時、今いる側のプレイヤーも同じダメージを受ける。", new LinkedDamage()),
        Unit(179, "人間大砲", 3, 0, 2, "後衛から前衛に移った時、相手プレイヤーに6ダメージを与え、このユニットを破壊する。", new CannonOnAdvance(6)),
        Unit(180, "軽業師", 3, 3, 2, "正面の相手の前衛を飛び越えて、同じ列の相手の後衛を攻撃する。後衛がいなければ、相手プレイヤーを攻撃する。", new Vault()),
        Unit(181, "不死の棺", 3, 5, 5, "プレイしたプレイヤーの場で破壊された時、相手の同じ列の空いているところに出て、相手のユニットになる。", new DefectOnDeath()),
        SpellCard(182, "写し鏡", 3, TargetRule.EnemyFrontFacingEmpty, "対象の相手の前衛と同じ攻撃力と耐久力の鏡像を、その正面に出す。", new MirrorFacing()),
        SpellCard(183, "魂の天秤", 4, TargetRule.None, "両プレイヤーのライフを入れ替える。", new SwapLife()),
        // 深淵
        SpellCard(184, "時間の巻き戻し", 1, TargetRule.None, "すべてのユニットのダメージを取り除き、強化と弱体化をすべてなくす。カードを1枚引く。", new RewindAll(), new Draw(1)),
        SpellCard(185, "時間からの影", 2, TargetRule.EnemyUnit, "対象の相手のユニット1体を除外し、その場所に時空装置を出す。", new ExileUntilTurnEnd()),
        Unit(186, "時の番人", 3, 2, 3, "このゲームのターン数が5以上、10以上、15以上なら、それぞれ+1/+1する。", new GrowWithTurns(5, 10, 15)),
        Unit(187, "虚空", 4, 4, 4, "このユニットが場にいる間、すべてのユニットは【貫通】を持つ。", new AllTrample()),
        Unit(188, "異界の捕食者", 5, 3, 6, "ユニットと戦う時、相手の耐久力と同じ攻撃力で戦う。", new MatchHp()),
        Unit(189, "落とし子", 6, 0, 1, Plague, "【疫病】プレイした時、攻撃力を場で最も高い攻撃力に、耐久力を場で最も高い耐久力にする。", new CopyHighestStats()),
        Unit(190, "時空の神", 8, 6, 8, Untargetable, "【禁呪】このユニットが場にいる間、すべての列は互いに隣り合っているものとして扱う。", new AllColumnsAdjacent()),
        Unit(191, "深海の王", 8, 6, 9, "このユニットが場にいる間、すべてのユニットの攻撃力は、耐久力を超えない。", new CapAtkByHp()),
        Unit(192, "眠れる神", 20, 10, 10, Trample, "【貫通】このカードのコストは、このゲームのターン数だけ少ない。このユニットが場にいる間、他のユニットすべてを-2/-0する。", new CheaperPerTurn(20), new WeakenOthers(2)),
    ]);

    /// <summary>すべてのカード（ゲームに入れたもの＋候補の第六弾）。--sets で絞るときと、No で探すときに使う</summary>
    public static IReadOnlyList<Card> Everything => _everything ??= [.. All, .. Expansion6];
    private static IReadOnlyList<Card>? _everything;

    // ---------------- 第二弾「陰謀と錬金」（docs/expansion-02.md。数値は測定前の案） ----------------
    public static IReadOnlyList<Card> Expansion2 { get; } = InSet(2,
    [
        // 錬金術（スペル）
        SpellCard(78, "大爆成", 3, TargetRule.EnemyUnitOrFace, "相手のユニット1体か相手プレイヤーに4ダメージを与える。自分の場に他のスペル1枚につき、さらに2ダメージを与える。", new FacePerOwnSpell(4, 2)),
        SpellCard(79, "火だるま", 0, TargetRule.OwnUnit, "対象の自分のユニット1体を破壊する。その耐久力と同じダメージを相手プレイヤーに与える。", new Immolate()),
        SpellCard(80, "腐食液", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に1ダメージを与える。自分の場に他のスペルが1枚以上あるなら、代わりに破壊する。", new DamageOrDestroyIfOwnSpell(1)),
        SpellCard(82, "霊薬", 2, TargetRule.EnemyFront, "対象の相手の前衛1体は、このスペルが場にある限り攻撃できない。自分のライフを3回復する。カードを1枚引く。", new FreezeTarget(), new HealOwnFace(3), new Draw(1)),
        SpellCard(84, "吸魂", 3, TargetRule.EnemyUnit, "対象の相手のユニット1体に3ダメージを与える。自分のライフを2回復する。", new DamageTarget(3), new HealOwnFace(2)),
        // 陰謀
        Unit(86, "密使", 2, 2, 3, "このユニットが破壊された場合、カードを1枚引く。", new DrawOnDeath(1)),
        Unit(87, "奸臣", 2, 1, 4, Charge, "【速攻】自分の他のユニットが破壊されるたび、+1/+1する。", new Schemer(1)),
        Unit(88, "死士", 3, 3, 1, "このユニットが破壊された場合、同じ列の相手の前衛に5ダメージを与える。", new DeathBlow(5)),
        Unit(89, "落武者", 6, 4, 2, Charge | Retreat, "【速攻】【撤退】"),
        Unit(90, "暗殺者", 4, 4, 1, Poison | FirstStrike, "【道連れ】【先制攻撃】"),
        Unit(92, "黒幕", 5, 3, 6, "自分の他のユニットが破壊されるたび、相手プレイヤーに2ダメージを与える。", new Mastermind(2)),
        Unit(93, "簒奪者", 5, 4, 6, "同じ列の他の自分のユニットが破壊されるたび、+2/+2する。", new Usurp(2)),
        Unit(94, "暴君", 7, 5, 8, Charge, "【速攻】プレイした時、他の自分のユニットすべてを破壊し、その数だけ+2/+1する。", new Tyrant(2, 1)),
        SpellCard(95, "毒塗り", 1, TargetRule.OwnUnit, "対象の自分のユニット1体に、【道連れ】を与える。カードを1枚引く。", new CoatTarget(0, Poison), new Draw(1)),
        SpellCard(97, "緊急招集", 5, TargetRule.OwnEmptyFront, "自分の空いている前衛1か所に、4/5【先制攻撃】の用心棒を出す。", new SummonToken(Bodyguard)),
        // テーマなし
        Unit(100, "魔術師", 6, 5, 5, Shooter, "【射撃】前進しない。", new Arcanist()),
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
        Vanilla(12, "玄武", 7, 6, 12), // 7コストは大きく（第9弾）

        // 1コスト
        Unit(2, "針鼠", 2, 2, 4, "相手の戦闘フェイズの間、+1/+0する。", new Guard(1)),
        Unit(14, "斥候", 2, 2, 2, Retreat, "【撤退】"),
        // 2コスト
        Unit(15, "刺客", 2, 2, 3, Charge | Direct, "【速攻】【直接攻撃】"),
        Unit(16, "毒蛇", 2, 2, 2, Poison, "【道連れ】"),
        Unit(17, "先斬螂", 2, 3, 1, FirstStrike, "【先制攻撃】"),
        Unit(18, "突進猪", 2, 1, 3, "自分の戦闘フェイズの間、+4/+0する。", new Assault(4)),
        Unit(19, "爆裂茸", 2, 3, 3, "このユニットが破壊された場合、相手プレイヤーに1ダメージを与える。", new DeathFace(1)),
        Unit(20, "軍医", 2, 3, 4, "自分ターンの終了時に、同じ列の他の自分のユニットのダメージを2取り除く。", new Medic(2)),
        Unit(21, "魔喰らい", 2, 3, 3, "自分がスペルをプレイするたび、+1/+1する。", new SpellGrow(1)),
        Unit(22, "旗持ち", 2, 2, 3, "前進した時、+1/+1する。", new Reinforce(1)),
        Unit(23, "方陣", 2, 2, 3, "隣の列の自分のユニット1体につき、+1/+2する。", new Phalanx(1, 2)),
        Unit(24, "英雄", 2, 2, 4, "正面のユニットの攻撃力が4以上の間、+3/+0する。", new GiantSlayer(4, 3)),
        Unit(25, "錬成卵", 2, 0, 3, "このユニットが破壊された場合、同じ場所に3/3の錬成体を出す。", new LeaveToken(EggBeast)),
        Unit(26, "転位魔", 2, 2, 3, "プレイした時、同じ列の相手プレイヤーの前衛と後衛を入れ替える。片方だけなら、もう一方の場所へ動かす。", new Breach()),
        Unit(27, "前哨", 2, 2, 3, "プレイした時、正面が空いていれば、カードを1枚引く。", new ScoutDraw(1)),
        Unit(28, "補給兵", 3, 1, 4, "戦場にいる限り、自分のターン開始時に引くカードを+1枚、マナを+1する。", new Supply(1, 1)),
        // 3コスト
        Unit(29, "伍長", 3, 3, 3, "隣の列の自分の前衛を+1/+0する。", new Captain(1)),
        Unit(30, "再生体", 3, 3, 4, "各ターンの終了時に、このユニットのダメージを1取り除く。", new Regen(1)),
        // 4コスト
        Unit(32, "騎兵", 4, 3, 3, Charge, "【速攻】自分の戦闘フェイズの間、+1/+0する。", new Assault(1)),
        Unit(33, "喰札鬼", 4, 5, 5, Trample, "【貫通】プレイした時、他の手札からランダムに2枚捨て、捨てた1枚につき+1/+1する。", new RandomDiscardGrow(2, 1, 1)),
        Unit(34, "散棘蜥", 4, 2, 3, "プレイした時、同じ列と隣の列の相手の前衛すべてに2ダメージを与える。", new Javelin(2, withSameCol: true)),
        Unit(35, "鎧喰い", 4, 3, 3, "前衛にプレイした時、正面のユニットに3ダメージを与える。", new FacingDamageOnPlay(3)),
        Unit(36, "戦鬼", 4, 3, 5, "すべての前衛が受ける戦闘ダメージを+2する。", new WarBeast(2)),
        Unit(37, "騎馬兵", 4, 3, 3, FirstStrike, "【先制攻撃】前衛にいて、正面が空いている間、+3/+0する。", new Breaker(3)),
        // 5コスト
        Unit(38, "脱皮獣", 5, 4, 5, "このユニットが破壊された場合、同じ場所に1/1の抜け殻を出す。", new LeaveToken(Husk)),
        Unit(39, "弓兵", 5, 3, 4, Shooter, "【射撃】後衛にいる間、【先制攻撃】を持つ。", new KeywordInRear(FirstStrike)),
        Unit(40, "孤狼", 5, 3, 6, "隣の列に自分の前衛がいない間、+3/+0する。", new LoneWolf(3)),
        Unit(41, "破城槌", 5, 2, 7, "前衛にいて、正面にユニットがいる間、+3/+0する。", new Ram(3)),
        Unit(42, "狂戦士", 5, 4, 5, "受けているダメージ1につき、+1/+0する。", new Berserk()),
        Unit(43, "指揮官", 5, 3, 5, "後衛にいる間、同じ列の自分の前衛を+3/+0する。", new Commander(3)),
        Unit(44, "処刑人", 5, 3, 6, "戦闘で相手のユニットを破壊するたび、+2/+2する。", new Executioner(2)),
        Unit(45, "死爆蟲", 5, 5, 5, "このユニットが破壊された場合、すべてのユニットに2ダメージを与える。", new Calamity(2)),
        Unit(46, "弩手部隊", 4, 2, 3, "前衛にプレイした時、同じ列の後衛が空いていれば、そこに【射撃】を持つ2/2の射手を出す。", new RearToken(ArcherToken)),
        Unit(47, "投石機", 5, 3, 4, "後衛にいる間、自分の戦闘フェイズの初めに、同じ列と隣の列の相手の前衛すべてに2ダメージを与える。", new Mortar(2)),
        // 6コスト以上
        Unit(48, "将軍", 6, 5, 6, "前衛にいる間、ほかの自分の前衛すべてを+1/+0する。", new General(1)),
        Unit(49, "孤高の騎士", 4, 3, 4, "他の自分のユニットがいない間、+2/+2する。", new Lone(2, 2)),
        Unit(50, "共生獣", 6, 4, 6, "自分がダメージを受けるたび、このユニットのダメージを同じだけ取り除く。耐久力が0以下になっても、ターン終了時に正なら破壊されない。", new Symbiote()),
        Unit(51, "巨人", 7, 7, 8, Trample, "【貫通】"),
        Unit(52, "呪禁巨像", 6, 4, 8, Untargetable, "【禁呪】"),
        Unit(53, "迅雷竜", 7, 5, 5, Charge | FirstStrike | Trample, "【速攻】【先制攻撃】【貫通】"),
        Unit(54, "崩地蟲", 7, 6, 8, "プレイした時、他のユニットすべてに2ダメージを与える。", new Quake(2)),
        Unit(55, "皇帝", 7, 5, 6, "プレイした時、他の自分のユニットすべてを+2/+2する。", new RallyAll(2)),
        Unit(56, "殲滅竜", 10, 10, 10, "プレイした時、相手のユニットすべてと相手プレイヤーに5ダメージを与える。", new ScorchEnemies(5, withFace: true)),

        // スペル
        SpellCard(58, "火花", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に1ダメージを与える。それがキーワード能力を持つなら、さらに2ダメージを与える。その後、カードを1枚引く。", new DamageTargetKeywordBonus(1, 2), new Draw(1)),
        SpellCard(59, "雷撃", 1, TargetRule.EnemyUnit, "対象の相手のユニット1体に4ダメージを与える。", new DamageTarget(4)),
        SpellCard(61, "鼓舞", 1, TargetRule.OwnUnit, "対象の自分のユニット1体を+2/+0する。その後、カードを1枚引く。", new BuffTarget(2), new Draw(1)),
        SpellCard(62, "結界", 1, TargetRule.None, "このスペルが場にある限り、自分が受けるダメージをすべて3軽減し、自分のユニットが受けるダメージをすべて1軽減する。このスペルが場を離れた時、カードを1枚引く。", new ShieldWhileOnField(3), new ShieldUnitsWhileOnField(1), new DrawOnLeave(1)),
        Unit(63, "魔力の泉", 3, 0, 4, "自分のターンの開始時、このユニットを破壊し、そのターンのマナを+5する。", new ManaWell(5)),
        SpellCard(64, "火炎壺", 2, TargetRule.EnemyUnit, "対象の相手のユニット1体に2ダメージを与える。その後、相手プレイヤーに2ダメージを与える。", new DamageTarget(2), new DamageEnemyFace(2)),
        SpellCard(66, "掃射", 4, TargetRule.None, "相手のユニットすべてに3ダメージを与える。", new DamageEnemyUnits(3)),
        SpellCard(68, "占術", 2, TargetRule.None, "カードを3枚引く。", new Draw(3)),
        SpellCard(69, "自刃", 3, TargetRule.EnemyUnit, "対象の相手のユニット1体に、その攻撃力と同じダメージを与える。", new DamageTargetByItsAtk()),
        SpellCard(70, "抹消", 5, TargetRule.EnemyUnit, "対象の相手のユニット1体を破壊する。", new DestroyTarget()),
        SpellCard(71, "寝返り", 7, TargetRule.EnemyFrontFacingEmpty, "正面にユニットがいない、対象の相手プレイヤーの前衛1体を奪い、同じ列の自分の前衛に出す。奪ったターンは、そのユニットは相手プレイヤーを攻撃できない。", new StealFront()),
        SpellCard(72, "焦土", 8, TargetRule.None, "戦場のユニット1体につき、コストを-1する。すべてのユニットを破壊する。", new DiscountPerAnyUnit(), new DestroyAllUnits()),

        // ---- 候補（測定用。決めたら消す。No 901〜）：今はなし ----

        .. Expansion2,
        .. Expansion3,
        .. Expansion4,
        .. Expansion5,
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
    public static IReadOnlyList<int> RetiredNos { get; } = [1, 11, 13, 31, 57, 60, 65, 67, 76, 81, 83, 85, 91, 96, 98, 99, 103, 114, 120, 127, 128, 131, 132, 140, 144, 122, 123, 134, 162, 154, 149, 150, 151, 157, 163, 164, 171]; // 1 剣士・11 灰熊（第一弾を70種にするため削除）、57 供犠、60 奇襲、65 特訓（第9弾で削除）。76 手下・81 凍結瓶（霊薬に統合）・96 招集・98 鷹匠・99 大盾兵（第二弾の調整で削除）。13 壁傀儡・31 略奪者・67 乱射・83 膏薬・85 複製（第二弾のテストプレイ前に削除）。103 巡礼・114 甲板長（第三弾の1回目の測定の後に削除）。91 毒狩人（弾を16枚にするため削除）。120 物見・127 野営地・128 族長・131 石工・132 跳ね橋・140 砲塔・144 石塁（第四弾の候補。1回目の測定の後に削除）。122 遠征・123 荷下ろし・134 石垣（第四弾の候補。2回目の測定の後に削除）。162 飢饉（第五弾の候補。1回目の測定の後に削除）。154 商取引（第五弾の候補。2回目の測定の後に削除）。149 質入れ・150 手付金・151 行商人・157 問屋・163 浮浪者・164 掏摸・171 顔役（第五弾を16枚に絞るため削除）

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
