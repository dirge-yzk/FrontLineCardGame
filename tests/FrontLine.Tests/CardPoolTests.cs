using System.Text.RegularExpressions;
using FrontLine.Core.Cards;
using FrontLine.Core.Cards.Abilities;

namespace FrontLine.Tests;

/// <summary>
/// カードプール全体の決まりごと。カードを足したり直したりしたときの、定義とテキストの食い違いを見つける。
/// 1枚ずつの効果の試験は CardScenarioTests
/// </summary>
public class CardPoolTests
{
    private static IEnumerable<Card> Cards => CardPool.Everything.Concat(CardPool.Tokens).Append(CardPool.Archangel);

    /// <summary>テキストの頭に並ぶ【】（自分が持つ能力）。「【速攻】プレイ時、…」なら 速攻</summary>
    private static List<string> LeadingKeywords(Card c)
        => Regex.Match(c.Text, @"^(【[^】]+】)*").Value.Split('【', '】').Where(s => s != "").ToList();

    private static void AssertNone(IEnumerable<string> bad, string what)
    {
        var list = bad.ToList();
        Assert.True(list.Count == 0, what + "\n" + string.Join("\n", list));
    }

    // 1つの弾は16枚まで、基本セットは64枚（欠番で空いた枠があってもよい）
    [Fact]
    public void Sets_StayWithinTheirSize()
        => AssertNone(CardPool.Everything.GroupBy(c => c.Set).Where(g => g.Count() > (g.Key == 1 ? 64 : 16)).Select(g => $"セット{g.Key}：{g.Count()}枚"), "枚数を超えたセット");

    // 持っているキーワード能力は、テキストの頭に書いてある
    [Fact]
    public void Keywords_AreWrittenAtTheHeadOfTheText()
        => AssertNone(
            from c in Cards
            from k in KeywordHelp.All
            where k.Flag != Keyword.None && c.Keywords.HasFlag(k.Flag) && !LeadingKeywords(c).Contains(k.Name)
            select $"{c.No} {c.Name}：【{k.Name}】がテキストの頭にない（{c.Text}）", "定義にあって、テキストにないキーワード");

    // テキストの頭に書いてあるキーワード能力は、定義にもある（数値も合う）
    [Fact]
    public void LeadingKeywords_MatchTheDefinition()
    {
        bool Has(Card c, string text)
        {
            var (name, n) = text.Split(':') is [var a, var b] ? (a, b) : (text, "");
            return name switch
            {
                "設置" => c.Spell?.Persistent == true,
                "能力なし" => c.IsVanilla || c.IsToken,
                "装甲" => c.Armor.ToString() == n,
                "成長" => c.HasDynamicGrowth ? n == "+0/+X" : $"{c.Growth.Atk:+0;-0;+0}/{c.Growth.Hp:+0;-0;+0}" == n,
                "燃焼" => c.Abilities.OfType<Burn>().Sum(x => x.Count) + (c.Spell?.Effects.OfType<FrontLine.Core.Cards.Effects.BurnDeck>().Sum(x => x.Count) ?? 0) is var burn && burn.ToString() == n,
                _ when text.StartsWith("夜(") => text == $"夜({c.Abilities.OfType<INightAbility>().SingleOrDefault()?.Inside})",
                "維持コスト" => c.Abilities.Any(x => x is Upkeep),
                _ => KeywordHelp.All.FirstOrDefault(k => k.Name == name).Flag is var f && f != Keyword.None && c.Has(f),
            };
        }
        AssertNone(from c in Cards from k in LeadingKeywords(c) where !Has(c, k) select $"{c.No} {c.Name}：【{k}】（{c.Text}）", "テキストにあって、定義と合わないキーワード");
    }

    // テキストに続けて並ぶ【】は、KeywordHelp の表の順（＝処理する順）。頭だけでなく、トークンや与えるキーワードの並びも
    [Fact]
    public void AdjacentKeywords_FollowTheFixedOrder()
    {
        var order = KeywordHelp.All.Select(k => k.Name).ToList();
        AssertNone(
            from c in Cards
            from Match m in Regex.Matches(c.Text, @"(【[^】]+】){2,}")
            let names = Regex.Matches(m.Value, @"【([^】:(]+)").Select(x => order.IndexOf(x.Groups[1].Value)).ToList()
            where !names.SequenceEqual(names.Order())
            select $"{c.No} {c.Name}：{m.Value}", "表の順になっていないキーワード");
    }

    // キーワード能力（【燃焼】【維持コスト】【装甲】【成長】）は、ほかの効果より前に定義してある（定義の並びが処理の順）
    [Fact]
    public void KeywordAbilities_ComeBeforeOtherEffects()
    {
        static bool Sorted(IEnumerable<bool> isKeyword) => isKeyword.SkipWhile(x => x).All(x => !x);
        AssertNone(
            from c in Cards
            where !Sorted(c.Abilities.Select(a => a is Burn or Upkeep or INightAbility || a.Armor != 0 || !a.Growth.IsZero))
                || !Sorted((c.Spell?.Effects ?? []).Select(e => e is FrontLine.Core.Cards.Effects.BurnDeck))
            select $"{c.No} {c.Name}（{c.Text}）", "キーワード能力より先に処理される効果がある");
    }

    // 【】の名前には、すべて説明がある（KeywordHelp。画面の説明欄に出る）
    [Fact]
    public void BracketedNames_AllHaveHelp()
    {
        var known = KeywordHelp.All.Select(k => k.Name).ToHashSet();
        AssertNone(
            from c in Cards
            from Match m in Regex.Matches(c.Text, @"【([^】:(]+)([:(][^】]+)?】")
            where !known.Contains(m.Groups[1].Value)
            select $"{c.No} {c.Name}：【{m.Groups[1].Value}】", "説明のないキーワード");
    }

    // 効果があるのにテキストのないカードはない。スペルの【設置】は、テキストの頭に書いてある
    [Fact]
    public void Effects_AreDescribed()
    {
        AssertNone(Cards.Where(c => c.Text == "").Select(c => $"{c.No} {c.Name}"), "テキストのないカード");
        AssertNone(Cards.Where(c => c.Spell?.Persistent == true && !c.Text.StartsWith("【設置】")).Select(c => $"{c.No} {c.Name}"), "【設置】と書いていない設置");
    }
}
