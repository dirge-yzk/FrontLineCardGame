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
///   1. 下の <see cref="All"/> に1行足す（名前は重ねない。名前が測定結果やデッキの指定のキーになる）
///   2. 今ある能力・効果で書けなければ、Abilities.cs に能力を、Effects.cs にスペルの効果を1クラス足す
///   3. 効果つきのカードは、tests/FrontLine.Tests/CardScenarioTests.cs に、効果が想定どおりに動くかの試験を足す
///      （試験のないカードがあると、CardScenarioTests の網羅チェックが失敗する）
/// 外したカードと、数値を変えた経緯は docs/rules.md に残す。
/// </summary>
public static class CardPool
{
    // ---------------- トークン ----------------
    public static readonly Card Husk = Token("残骸トークン 1/1", 1, 1);
    public static readonly Card EggBeast = Token("怪物トークン 3/3", 3, 3);
    public static readonly Card Soldier = Token("兵士トークン 2/3", 2, 3);

    public static IReadOnlyList<Card> Tokens { get; } = [Husk, EggBeast, Soldier];

    // ---------------- カードプール ----------------
    public static IReadOnlyList<Card> All { get; } =
    [
        // 通常ユニット（何枚でも）
        Vanilla(1, 2, 2),
        Vanilla(2, 3, 3), Vanilla(2, 2, 4),
        Vanilla(3, 3, 4),
        Vanilla(4, 4, 4), Vanilla(4, 3, 6),
        Vanilla(5, 4, 6), Vanilla(5, 3, 8),
        Vanilla(6, 4, 8), Vanilla(6, 3, 10), Vanilla(6, 5, 6),

        // 1コスト
        Unit("撤退1 1/1", 1, 1, 1, Retreat, "【撤退】"),
        // 2コスト
        Unit("速攻直接2 2/3", 2, 2, 3, Charge | Direct, "【速攻】【直接攻撃】"),
        Unit("猛毒2 2/3", 2, 2, 3, Poison, "【猛毒】"),
        Unit("ドロー2 1/2", 2, 1, 2, "プレイした時、カードを1枚引く", new DrawOnPlay(1)),
        Unit("先制兵2 2/3", 2, 2, 3, FirstStrike, "【先制攻撃】"),
        Unit("攻撃時+2 2/3", 2, 2, 3, "自分の戦闘フェイズの間、+2/+0", new Assault(2)),
        Unit("置き土産2 3/3", 2, 3, 3, "破壊された時、相手に1ダメージ", new DeathFace(1)),
        Unit("軍医2 3/4", 2, 3, 4, "後衛にいる間、自分のターン終了時に、同じ列の自分の前衛のダメージを2取り除く", new Medic(2)),
        Unit("見習い魔術師2 3/3", 2, 3, 3, "自分がスペルをプレイするたび、ずっと +1/+1", new SpellGrow(1)),
        Unit("後詰兵2 2/3", 2, 2, 3, "前進した時、ずっと +1/+1", new Reinforce(1)),
        Unit("密集歩兵2 2/3", 2, 2, 3, "隣の列の自分の前衛1体につき +1/+2", new Phalanx(1, 2)),
        Unit("巨人殺し2 2/4", 2, 2, 4, "前衛にいて、正面の相手の前衛の元の攻撃力が4以上の間、+3/+0", new GiantSlayer(4, 3)),
        Unit("不滅の卵2 0/3", 2, 0, 3, "破壊された時、その場所に3/3の怪物トークンを出す", new LeaveToken(EggBeast)),
        // 3コスト
        Unit("騎兵3 3/3", 3, 3, 3, Charge, "【速攻】"),
        Unit("隊長3 3/3", 3, 3, 3, "前衛にいる間、隣の列の自分の前衛は +1/+0", new Captain(1)),
        Unit("粘体3 3/4", 3, 3, 4, "毎ターン終了時に、ダメージを1取り除く", new Regen(1)),
        Unit("抜け殻3 3/3", 3, 3, 3, "破壊された時、その場所に1/1の残骸トークンを出す", new LeaveToken(Husk)),
        Unit("投槍兵3 2/3", 3, 2, 3, "プレイした時、隣の列の相手の前衛すべてに2ダメージ", new Javelin(2)),
        Unit("一匹狼3 2/4", 3, 2, 4, "隣の列に自分の前衛がいない間、+3/+0", new LoneWolf(3)),
        Unit("破城槌3 1/5", 3, 1, 5, "前衛にいて、正面に相手の前衛がいる間、+3/+0", new Ram(3)),
        Unit("狂戦士3 2/5", 3, 2, 5, "受けているダメージ1につき +1/+0", new Berserk()),
        Unit("包囲兵3 2/4", 3, 2, 4, "前衛にいる間、正面の相手の前衛は -2/+0", new Siege(2)),
        // 4コスト以上
        Unit("弓兵4 3/3", 4, 3, 3, Shooter, "【射撃】"),
        Unit("狂獣4 6/7", 4, 6, 7, "プレイする時、ほかの手札を1枚捨てる（捨てられなければプレイできない）", new DiscardOnPlay()),
        Unit("戦場指揮官4 3/5", 4, 3, 5, "後衛にいる間、同じ列の自分の前衛は +3/+0", new Commander(3)),
        Unit("処刑獣4 4/4", 4, 4, 4, "戦闘で相手のユニットを破壊するたび、ずっと +2/+2", new Executioner(2)),
        Unit("伏兵5 4/6", 5, 4, 6, "相手のユニットが自分のユニットより多い間、コスト-2", new Ambush(2)),
        Unit("災厄の獣5 5/5", 5, 5, 5, "破壊された時、すべてのユニットに3ダメージ", new Calamity(3)),
        Unit("将軍6 5/6", 6, 5, 6, "前衛にいる間、ほかの自分の前衛すべては +1/+0", new General(1)),
        Unit("孤高の騎士6 5/6", 6, 5, 6, "自分のユニットがいない間、コスト-2", new Lone(2)),
        Unit("巨人7 6/6", 7, 6, 6, Trample, "【貫通】"),
        Unit("竜8 6/5", 8, 6, 5, FirstStrike | Trample, "【先制攻撃】【貫通】"),

        // スペル
        SpellCard("生贄0", 0, TargetRule.OwnUnit, "自分のユニット1体を破壊する。カードを3枚引く", new SacrificeTarget(), new Draw(3)),
        SpellCard("火花1", 1, TargetRule.EnemyUnit, "相手のユニット1体に1ダメージ。カードを1枚引く", new DamageTarget(1), new Draw(1)),
        SpellCard("雷撃1", 1, TargetRule.EnemyUnit, "相手のユニット1体に3ダメージ", new DamageTarget(3)),
        SpellCard("鍛錬1", 1, TargetRule.OwnUnit, "自分のユニット1体をずっと +2/+2", new GrowTarget(2)),
        SpellCard("奇襲の矢1", 1, TargetRule.None, "相手に2ダメージ。カードを1枚引く", new DamageEnemyFace(2), new Draw(1)),
        SpellCard("鼓舞1", 1, TargetRule.OwnUnit, "自分のユニット1体は、相手のターン終了時まで +2/+0。カードを1枚引く", new BuffTarget(2), new Draw(1)),
        SpellCard("守りの結界1", 1, TargetRule.None, "相手のターン終了時まで、自分が受けるダメージを1回ごとに2減らす。カードを1枚引く", new ShieldWhileOnField(2), new Draw(1)),
        SpellCard("火炎2", 2, TargetRule.EnemyUnit, "相手のユニット1体に2ダメージ。相手に2ダメージ", new DamageTarget(2), new DamageEnemyFace(2)),
        SpellCard("火矢の雨3", 3, TargetRule.None, "相手のユニットすべてに2ダメージ", new DamageEnemyUnits(2)),
        SpellCard("業火3", 3, TargetRule.None, "すべてのユニットに3ダメージ", new DamageAllUnits(3)),
        SpellCard("3枚引く3", 3, TargetRule.None, "カードを3枚引く", new Draw(3)),
        SpellCard("反逆3", 3, TargetRule.EnemyUnit, "相手のユニット1体に、その元の攻撃力と同じダメージ", new DamageTargetByItsAtk()),
        SpellCard("軍勢4", 4, TargetRule.PlacementColumn, "列を1つ選ぶ。その列と隣の列の、自分の前衛が空いているところに2/3の兵士トークンを出す", new SummonFrontLine(Soldier)),
        SpellCard("抹消5", 5, TargetRule.EnemyUnit, "相手のユニット1体を破壊する", new DestroyTarget()),
        SpellCard("魅了6", 6, TargetRule.EnemyFrontFacingEmpty, "正面に自分の前衛がいない、相手の前衛1体を奪い、同じ列の自分の前衛に置く", new StealFront()),
    ];

    private static readonly Dictionary<string, Card> _byName = BuildIndex();

    private static Dictionary<string, Card> BuildIndex()
    {
        var d = new Dictionary<string, Card>();
        foreach (var c in All.Concat(Tokens))
            if (!d.TryAdd(c.Name, c))
                throw new InvalidOperationException($"カードの名前が重なっている: {c.Name}");
        return d;
    }

    /// <summary>名前でカードを探す（プールとトークン）</summary>
    public static Card Get(string name)
        => _byName.TryGetValue(name, out var c) ? c : throw new KeyNotFoundException($"カードが見つからない: {name}");

    public static bool TryGet(string name, out Card card) => _byName.TryGetValue(name, out card!);
}
