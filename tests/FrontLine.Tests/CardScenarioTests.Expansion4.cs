using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using static FrontLine.Tests.TestKit;

namespace FrontLine.Tests;

/// <summary>
/// 第四弾「遊牧と城塞」（候補23枚）のカードの効果の試験。盤面の約束は CardScenarioTests と同じ
/// （Turn=5 はプレイヤー0の手番）。列0は最初に置いた列で、【側面攻撃】は正面がいなければ列0寄りの隣を攻撃する。
/// </summary>
public partial class CardScenarioTests
{
    // ====================================================================
    // 【側面攻撃】
    // ====================================================================

    // 側面攻撃: 正面の前衛を攻撃する（反撃あり）。いなければ1つ中央寄り（列0側）の列の前衛を攻撃し、反撃を受けない。外側の列は攻撃しない
    [Fact, Covers(124)]
    public void Flank_FrontThenInnerWithoutCounter()
    {
        // 正面がいれば正面（中央寄りの隣がいても）。反撃あり
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 1, Get(124)); // 馬賊 3/2
        var front = Put(g, 1, Row.Front, 1, V(3, 1, 5));
        var inner = Put(g, 1, Row.Front, 0, V(3, 1, 5));
        g.Battle(0);
        Assert.Equal(2, front.Hp);
        Assert.Equal(5, inner.Hp);
        Assert.Equal(1, u.Hp);

        // 正面が空いていれば、中央寄りの隣を攻撃する。反撃なし
        g = NewGame();
        u = Put(g, 0, Row.Front, 1, Get(124));
        inner = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        var outer = Put(g, 1, Row.Front, 2, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal(2, inner.Hp);
        Assert.Equal(5, outer.Hp);
        Assert.Equal(2, u.Hp);
        Assert.Equal(20, g.Life[1]);

        // 負の列でも中央寄り（列0側）
        g = NewGame();
        Put(g, 0, Row.Front, -2, Get(124));
        inner = Put(g, 1, Row.Front, -1, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal(2, inner.Hp);

        // 外側の隣しかいなければ、本体を攻撃する
        g = NewGame();
        Put(g, 0, Row.Front, 1, Get(124));
        outer = Put(g, 1, Row.Front, 2, V(3, 3, 5));
        g.Battle(0);
        Assert.Equal(5, outer.Hp);
        Assert.Equal(17, g.Life[1]);

        // 列0：中央寄りの列はないので、正面が空いていれば本体
        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(124));
        Put(g, 1, Row.Front, -1, V(3, 1, 5));
        Put(g, 1, Row.Front, 1, V(3, 1, 5));
        g.Battle(0);
        Assert.Equal(17, g.Life[1]);

        // 攻撃した相手が【側面攻撃】を持っていれば、反撃を受ける
        g = NewGame();
        Put(g, 0, Row.Front, 1, Get(124));
        Put(g, 1, Row.Front, 0, Get(124)); // 馬賊 3/2
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Null(g.At(0, Row.Front, 1)); // 反撃で相打ち
    }

    // 狼乗り: 【側面攻撃】【撤退】。【速攻】はないので出したターンは本体を攻撃しない。破壊されたら手札に戻る
    [Fact, Covers(126)]
    public void WolfRider_FlanksAndRetreats()
    {
        var g = NewGame();
        PlaceUnit(g, 0, Get(126), Row.Front, 0);
        g.Battle(0);
        Assert.Equal(20, g.Life[1]); // 【速攻】はないので、出したターンは本体を攻撃しない

        g = NewGame();
        Put(g, 1, Row.Front, 3, V(3, 1, 5));
        var w = Put(g, 0, Row.Front, 4, Get(126));
        g.Battle(0);
        Assert.Equal(2, g.At(1, Row.Front, 3)!.Hp); // 正面が空いているので、中央寄りの列3を攻撃
        Assert.True(w.Has(Keyword.Retreat));

        g = NewGame();
        Put(g, 0, Row.Front, 0, Get(126));
        Put(g, 1, Row.Front, 0, V(5, 5, 5));
        g.Battle(1);
        Assert.Null(g.At(0, Row.Front, 0));
        Assert.Contains(Get(126), g.Hand[0]); // 【撤退】で手札に戻る
    }

    // 隼: 【側面攻撃】【先制攻撃】。先に倒すので反撃も受けない
    [Fact, Covers(129)]
    public void Falcon_FlanksWithFirstStrike()
    {
        var g = NewGame();
        var u = Put(g, 0, Row.Front, 1, Get(129)); // 3/3
        Put(g, 1, Row.Front, 1, V(3, 4, 3));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 1));
        Assert.Equal(3, u.Hp);
    }

    // 大汗: 【側面攻撃】【貫通】。余りは攻撃した列の後衛へ、さらに本体へ
    [Fact, Covers(130)]
    public void GreatKhan_FlankTramplesThroughThatColumn()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 2, Get(130)); // 5/6
        Put(g, 1, Row.Front, 1, V(3, 1, 2));
        Put(g, 1, Row.Rear, 1, V(3, 1, 2));
        Put(g, 1, Row.Rear, 2, V(3, 1, 9)); // 正面の列の後衛には行かない
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 1));
        Assert.Null(g.At(1, Row.Rear, 1));
        Assert.Equal(9, g.At(1, Row.Rear, 2)!.Hp);
        Assert.Equal(19, g.Life[1]);
    }

    // 騎射: 後衛から、正面の前衛を撃つ。いなければ中央寄りの列の前衛を撃つ（外側は撃たない）。本体は撃たない
    [Fact, Covers(125)]
    public void MountedArcher_ShootsFrontThenInner()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(125)); // 弓騎兵 3/2
        var inner = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        var outer = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(6, inner.Hp);
        Assert.Equal(9, outer.Hp);

        g = NewGame();
        Put(g, 0, Row.Rear, 1, Get(125));
        Put(g, 1, Row.Front, 4, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(20, g.Life[1]);
    }

    // ====================================================================
    // 猟犬を出すカード・遊牧のほか
    // ====================================================================

    // 牧童: プレイした時、両隣の列の空いている前衛に、1/1【先制攻撃】の猟犬
    [Fact, Covers(121)]
    public void Herder_SummonsHoundsBeside()
    {
        var g = NewGame();
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        PlaceUnit(g, 0, Get(121), Row.Front, 0);
        var hound = g.At(0, Row.Front, -1)!;
        Assert.Equal(("猟犬", 1, 1, true), (hound.Card.Name, hound.Atk, hound.Hp, hound.Has(Keyword.FirstStrike)));
        Assert.NotEqual("猟犬", g.At(0, Row.Front, 1)!.Card.Name); // 埋まっている列には出ない
    }

    // 放牧（5コスト）: 相手のユニットを0/1の羊にする（攻撃力の上限なし。持ち主はそのまま）。破壊ではないので、破壊された時の効果・【撤退】は働かない。【禁呪】は対象にならない
    [Fact, Covers(145)]
    public void Pasture_TurnsUnitIntoSheep()
    {
        var g = NewGame();
        Assert.Equal(5, Get(145).Cost);
        StackDeck(g, 1, 3);
        var spy = Put(g, 1, Row.Front, 0, Get(86)); // 密使（破壊されたら1枚引く）
        Put(g, 1, Row.Rear, 0, Get(14)); // 斥候 2/2【撤退】
        Put(g, 1, Row.Front, 1, Get(110)); // 聖騎士【禁呪】
        Put(g, 1, Row.Front, 2, Get(89)); // 落武者 4/5【撤退】：攻撃力4でも対象になる
        Assert.DoesNotContain(Target.Slot(Row.Front, 1), g.Targets(0, Get(145)));
        Assert.Contains(Target.Slot(Row.Front, 2), g.Targets(0, Get(145)));
        Cast(g, 0, 145, Target.Slot(Row.Front, 0));
        var sheep = g.At(1, Row.Front, 0)!;
        Assert.Equal(("羊", 0, 1, 1), (sheep.Card.Name, sheep.Atk, sheep.Hp, sheep.Owner));
        Assert.Empty(g.Hand[1]); // 密使の1枚は引かない
        Cast(g, 0, 145, Target.Slot(Row.Rear, 0));
        Assert.Equal("羊", g.At(1, Row.Rear, 0)!.Card.Name);
        Assert.Empty(g.Hand[1]); // 【撤退】で手札に戻らない
        Cast(g, 0, 145, Target.Slot(Row.Front, 2));
        var big = g.At(1, Row.Front, 2)!;
        Assert.Equal(("羊", 0, 1), (big.Card.Name, big.Atk, big.Hp)); // 攻撃力4の落武者も羊になる
        Assert.Empty(g.Hand[1]);
        _ = spy;
    }

    // 物々交換: 手札からランダムに2枚捨て（足りなければある分だけ）、その後3枚引く
    [Fact, Covers(142)]
    public void Barter_DiscardsTwoThenDrawsThree()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var a = Hold(g, 0, V(2, 2, 2));
        Cast(g, 0, 142, Target.None);
        Assert.Equal(3, g.Hand[0].Count);
        Assert.Contains(a, g.Grave[0]);

        g = NewGame();
        StackDeck(g, 0, 5);
        for (int i = 0; i < 3; i++) Hold(g, 0, V(2, 2, 2));
        Cast(g, 0, 142, Target.None);
        Assert.Equal(4, g.Hand[0].Count);
        Assert.Equal(2, g.Grave[0].Count(c => c.IsVanilla));
    }

    // ====================================================================
    // 城塞
    // ====================================================================

    // 矢狭間: 同じ列に他の自分のユニットがいる間 +2/+0
    [Fact, Covers(136)]
    public void ArrowSlit_GrowsWhenColumnShared()
    {
        var g = NewGame();
        var slit = Put(g, 0, Row.Rear, 1, Get(136)); // 2/4
        Put(g, 0, Row.Front, 0, V(3, 3, 3));
        Assert.Equal(2, slit.Atk);
        Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Assert.Equal(4, slit.Atk);
    }

    // 補強: 対象の自分のユニット1体に【装甲:1】と【再生:2】を与える（場にある限り）、1枚引く。攻撃力・耐久力は変わらない
    [Fact, Covers(133)]
    public void Reinforce_GrantsArmorRegenAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var u = Put(g, 0, Row.Front, 0, V(3, 3, 5));
        var other = Put(g, 0, Row.Front, 1, V(3, 3, 5));
        Cast(g, 0, 133, Target.Slot(Row.Front, 0));
        Assert.Equal((3, 5, 5), (u.Atk, u.Hp, u.MaxHp));
        Assert.Equal((1, 2), (u.Armor, u.GrantedRegen));
        Assert.Equal((0, 0), (other.Armor, other.GrantedRegen)); // 対象だけ
        Assert.Single(g.Hand[0]);
        Assert.Equal([Target.Slot(Row.Front, 0), Target.Slot(Row.Front, 1)], g.Targets(0, Get(133)));
    }

    // 籠城: 自分のユニットすべてに【再生:2】（場にある限り。【禁呪】は除く）、1枚引く。【装甲】はもう与えない
    [Fact, Covers(147)]
    public void Siege_GrantsRegenToAllOwnAndDraws()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var a = Put(g, 0, Row.Front, 0, V(3, 3, 5));
        var b = Put(g, 0, Row.Rear, 1, V(3, 3, 5));
        var paladin = Put(g, 0, Row.Front, 2, Get(110)); // 聖騎士 4/4【禁呪】
        var e = Put(g, 1, Row.Front, 0, V(3, 3, 5));
        Cast(g, 0, 147, Target.None);
        Assert.Equal((2, 2, 0, 0), (a.GrantedRegen, b.GrantedRegen, paladin.GrantedRegen, e.GrantedRegen));
        Assert.Equal((0, 0, 0, 0), (a.Armor, b.Armor, paladin.Armor, e.Armor)); // 【装甲】は与えない
        Assert.Equal((3, 5), (a.Atk, a.Hp));
        Assert.Single(g.Hand[0]);
        g.Hurt(a, 3);
        g.Hurt(paladin, 3);
        g.Hurt(e, 3);
        Assert.Equal((2, 1, 2), (a.Hp, paladin.Hp, e.Hp)); // ダメージは軽減されない
        g.EndTurn(0);
        Assert.Equal((4, 1, 2), (a.Hp, paladin.Hp, e.Hp)); // 【再生:2】で +2。【禁呪】と相手のユニットは癒えない
        g.Turn = 6;
        g.EndTurn(1);
        Assert.Equal(5, a.Hp); // 切れない。相手のターン終了時にも効く（4+2 でも最大耐久 5 で止まる）
        Assert.Equal(2, g.Clone().At(0, Row.Front, 1)!.GrantedRegen); // AI の読みの複製にも残る（後衛 b は自分のターン終了時に前へ出ている）
    }

    // AI：補強で得た【装甲:1】【再生:2】、籠城で得た【再生:2】を盤面の評価に数える（装甲 1.2 と再生 0.8 を1点ごとに足す）
    [Fact, Covers(133), Covers(147)]
    public void Ai_ValuesGrantedArmorAndRegen()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        var a = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        var pos = new Pos(0, Row.Front, 0);
        double before = FrontLine.Core.Ai.SearchAi.UnitValue(g, pos, a);
        Cast(g, 0, 133, Target.Slot(Row.Front, 0));
        double afterReinforce = FrontLine.Core.Ai.SearchAi.UnitValue(g, pos, a);
        Assert.Equal(1 * 1.2 + 2 * 0.8, afterReinforce - before, 6); // 2.8
        Cast(g, 0, 147, Target.None);
        Assert.Equal(2 * 0.8, FrontLine.Core.Ai.SearchAi.UnitValue(g, pos, a) - afterReinforce, 6);
    }

    // 櫓（同じ列 +0/+2）・射楼（1/5、【装甲:1】。同じ列の他の自分のユニットに【射撃】を与える。【先制攻撃】は与えない）
    [Fact, Covers(135), Covers(137)]
    public void ColumnAuras()
    {
        var g = NewGame();
        var tower = Put(g, 0, Row.Rear, 0, Get(135)); // 櫓
        var same = Put(g, 0, Row.Front, 0, V(3, 3, 3));
        var adj = Put(g, 0, Row.Front, 1, V(3, 3, 3));
        Assert.Equal((5, 3, 4), (same.Hp, adj.Hp, tower.Hp));

        g = NewGame();
        var lodge = Put(g, 0, Row.Front, 0, Get(137)); // 射楼 1/5：同じ列の他の自分のユニットは【射撃】を持つ
        Assert.Equal((1, 1, 5), (Get(137).Cost, lodge.Atk, lodge.Hp));
        Assert.Equal(1, lodge.Armor);
        same = Put(g, 0, Row.Rear, 0, V(3, 3, 3));
        adj = Put(g, 0, Row.Rear, 1, V(3, 3, 3));
        Assert.Equal((true, false, false, 3), (same.Has(Keyword.Shooter), same.Has(Keyword.FirstStrike), adj.Has(Keyword.Shooter), same.Atk));
        Assert.False(lodge.Has(Keyword.Shooter)); // 射楼自身は持たない
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        g.Battle(0);
        Assert.Equal(9 - 1 - 3, e.Hp); // 射楼（1/5）の1、後衛から撃つ3
    }

    // 城主：自分のユニットすべて（城主自身も）は【再生:2】を持つ。どちらのターンの終了時も働き、相手のユニットには効かない
    [Fact, Covers(141)]
    public void Lord_GivesRegenToAllOwnUnits()
    {
        var g = NewGame();
        var lord = Put(g, 0, Row.Front, 0, Get(141)); // 城主 4/6
        var near = Put(g, 0, Row.Rear, 0, V(3, 3, 6));
        var far = Put(g, 0, Row.Front, 3, V(3, 3, 6));
        var foe = Put(g, 1, Row.Front, 1, V(3, 3, 6));
        foreach (var u in new[] { lord, near, far, foe }) u.Hp -= 3;
        Assert.Equal((4, 6), (lord.Atk, lord.MaxHp));
        g.EndTurn(1);
        Assert.Equal((5, 5, 5, 3), (lord.Hp, near.Hp, far.Hp, foe.Hp));
        g.EndTurn(0);
        Assert.Equal((6, 6, 6), (lord.Hp, near.Hp, far.Hp)); // 最大の耐久より多くは回復しない
        Assert.Contains(KeywordHelp.For(Get(141)), h => h.Name == "再生");
    }

    // 盾撃: 今いる自分のユニットの攻撃力を、攻撃力と耐久力のうち高い方にする（場にある限り。本体への攻撃・反撃も）。【禁呪】には効かない。1枚引く
    [Fact, Covers(138)]
    public void ShieldBash_AtkBecomesHigherOfAtkAndHp()
    {
        var g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Front, 0, V(3, 1, 6));
        var e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        Put(g, 0, Row.Front, 1, V(3, 1, 5));
        Put(g, 0, Row.Front, 2, Get(110)); // 聖騎士 4/4【禁呪】
        var e2 = Put(g, 1, Row.Front, 2, V(3, 0, 9));
        Cast(g, 0, 138, Target.None);
        Assert.Single(g.Hand[0]);
        Put(g, 0, Row.Front, 3, V(3, 1, 5)); // 後から出したユニットには効かない
        Assert.Equal(6, g.At(0, Row.Front, 0)!.Atk); // 攻撃力そのものが耐久力との高い方になる
        g.Battle(0);
        Assert.Equal(3, e.Hp);
        Assert.Equal(14, g.Life[1]); // 5 + 1
        Assert.Equal(5, e2.Hp);

        // 次の自分のターンにも効く（場にある限り。複製にも引き継ぐ）
        g = g.Clone();
        g.Turn = 7;
        g.Battle(0);
        Assert.Equal(0, g.At(1, Row.Front, 0)?.Hp ?? 0);

        // 攻撃力のほうが高ければ、攻撃力のまま。耐久が減れば、そのときの高い方
        g = NewGame();
        StackDeck(g, 0, 3);
        var big = Put(g, 0, Row.Front, 0, V(3, 5, 2));
        var wall = Put(g, 0, Row.Front, 1, V(3, 1, 6));
        Cast(g, 0, 138, Target.None);
        Assert.Equal((5, 6), (big.Atk, wall.Atk));
        g.DamageUnit(new Pos(0, Row.Front, 1), 3);
        Assert.Equal(3, wall.Atk);

        // 離反工作で奪ったユニット（持ち主は相手）にも、今いる側の盾撃が効く
        g = NewGame();
        StackDeck(g, 0, 3);
        var stolen = new Unit(V(3, 1, 6), 6, 1, 0);
        g.Put(0, Row.Front, 0, stolen);
        g.Refresh();
        e = Put(g, 1, Row.Front, 0, V(3, 0, 9));
        Cast(g, 0, 138, Target.None);
        g.Battle(0);
        Assert.Equal(3, e.Hp);
    }

    // 大弩: 【射撃】【貫通】。前衛 → 後衛 → 本体の順に余りを送る。空いた列なら本体まで届く
    [Fact, Covers(139)]
    public void Ballista_PiercesToRearAndFace()
    {
        var g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(139)); // 2/6
        Put(g, 1, Row.Front, 0, V(3, 0, 1));
        var rear = Put(g, 1, Row.Rear, 0, V(3, 0, 2));
        g.Battle(0);
        Assert.Null(g.At(1, Row.Front, 0));
        Assert.Equal(1, rear.Hp);
        Assert.Equal(20, g.Life[1]);

        g = NewGame();
        Put(g, 0, Row.Rear, 0, Get(139));
        Put(g, 1, Row.Front, 1, V(3, 0, 1));
        g.Battle(0);
        Assert.Equal(18, g.Life[1]);

        // 盾撃を受けていれば耐久6で撃つ
        g = NewGame();
        StackDeck(g, 0, 3);
        Put(g, 0, Row.Rear, 0, Get(139));
        Put(g, 1, Row.Front, 1, V(3, 0, 1));
        Cast(g, 0, 138, Target.None);
        g.Battle(0);
        Assert.Equal(14, g.Life[1]);
    }

    // 補強・籠城で得た【再生】: 両者のターン終了時にダメージを取り除く（最大耐久まで）。複製（AI の読み）にも残り、場を離れると消える
    [Fact, Covers(133), Covers(147)]
    public void GrantedRegen_HealsAtBothTurnEndsAndLastsWhileOnField()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var u = Put(g, 0, Row.Front, 0, V(3, 3, 6));
        u.Hp = 1;
        Cast(g, 0, 133, Target.Slot(Row.Front, 0)); // 【再生:2】
        g.EndTurn(1); // 相手のターン終了時にも癒える
        Assert.Equal(3, u.Hp);
        g.EndTurn(0); // 自分のターン終了時
        Assert.Equal(5, u.Hp);

        // 複製（AI の読み）にも残り、複製のターン終了でも癒える。元の盤面は変わらない
        var clone = g.Clone();
        var cu = clone.At(0, Row.Front, 0)!;
        Assert.Equal((2, 1), (cu.GrantedRegen, cu.Armor));
        clone.EndTurn(0);
        Assert.Equal(6, cu.Hp); // 5+2 でも最大耐久まで
        Assert.Equal(5, u.Hp);

        // 補強と籠城は重なる：2+2 = 4
        Cast(g, 0, 147, Target.None);
        Assert.Equal(4, u.GrantedRegen);
        u.Hp = 1;
        g.EndTurn(0);
        Assert.Equal(5, u.Hp);
    }

    // 補強で【再生】を得た【撤退】のユニットが場を離れて、また出されたら、【装甲】も【再生】もない（場にある限りの効果）
    [Fact, Covers(133)]
    public void GrantedRegen_VanishesWhenUnitLeavesField()
    {
        var g = NewGame();
        StackDeck(g, 0, 5);
        var u = PlaceUnit(g, 0, Get(14), Row.Front, 0); // 斥候 2/2【撤退】
        Cast(g, 0, 133, Target.Slot(Row.Front, 0));
        Assert.Equal((1, 2), (u.Armor, u.GrantedRegen));
        g.Kill(new Pos(0, Row.Front, 0));
        Assert.Contains(Get(14), g.Hand[0]); // 【撤退】で手札に戻る
        g.Place(0, Get(14), Target.Slot(Row.Front, 0));
        var again = g.At(0, Row.Front, 0)!;
        Assert.NotSame(u, again);
        Assert.Equal((0, 0), (again.Armor, again.GrantedRegen));
        again.Hp = 1;
        g.EndTurn(0);
        Assert.Equal(1, again.Hp);
    }
}
