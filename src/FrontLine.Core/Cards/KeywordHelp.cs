namespace FrontLine.Core.Cards;

/// <summary>
/// キーワード能力の表示用の一覧（名前と、説明欄の文）。画面の説明欄はここから引く。
/// 文の元は docs/rules.md の「キーワード能力の説明欄（Godot）の文（2026-12-19）」。
/// Flag が None のものは、Keyword の値を持たず、カードのテキストの【名前】や【名前:X】で見分けるもの（維持コスト・成長・夜・能力なし）。
/// <para>並びは、カードのテキストに書く順番と、処理する順番の決まりを兼ねる（2026-12-22）。カードの処理はテキストの上から行い、キーワード能力はテキストの頭にあるので先に処理する。
/// プレイ時 → ターン開始時 → 出す・狙う時の制限 → 攻撃 → ダメージ → 破壊 → ターン終了時、の順。CardPoolTests が確かめる</para>
/// </summary>
public static class KeywordHelp
{
    public static IReadOnlyList<(Keyword Flag, string Name, string Description)> All { get; } =
    [
        (Keyword.None, "設置", "戦場に残り続ける。お互いに1枚ずつで、新しくプレイすると、自分の前のものは墓地に置かれる。"),
        (Keyword.None, "燃焼", "プレイ時、山札の上からX枚を墓地に置く。"),
        (Keyword.None, "維持コスト", "自分のターン開始時、マナをX支払う。"),
        (Keyword.Charge, "速攻", "プレイしたターンに、相手を攻撃できる。"),
        (Keyword.Taunt, "挑発", "前衛にいる間、相手はこのユニットの正面にしかユニットを出せない。"),
        (Keyword.Untargetable, "禁呪", "スペルの影響を受けない。"),
        (Keyword.Flank, "側面攻撃", "正面の前衛を攻撃する。いなければ、1つ中央寄りの列の前衛を攻撃する。"),
        (Keyword.Shooter, "射撃", "1つ先のユニットを攻撃する。"),
        (Keyword.FirstStrike, "先制攻撃", "先制攻撃ラウンドで攻撃する。"),
        (Keyword.DoubleStrike, "二段攻撃", "先制攻撃ラウンドと攻撃ラウンドで攻撃する。"),
        (Keyword.Trample, "貫通", "戦闘でユニットを破壊した場合、余剰ダメージを後衛に与える。さらに余剰ダメージを相手に与える。"),
        (Keyword.Plague, "衰弱", "-X/-Xの形で戦闘ダメージを与える。"),
        (Keyword.Poison, "道連れ", "戦闘で破壊時、ダメージを与えたユニットを破壊する。"),
        (Keyword.None, "装甲", "受けるダメージをX軽減する。"),
        (Keyword.Retreat, "撤退", "破壊時、手札に戻る。"),
        (Keyword.None, "成長", "自分のターン終了時、その値だけ攻撃力と耐久力を増減する。"),
        (Keyword.None, "夜", "相手の戦闘フェイズ開始時から相手のターン終了時まで、()の中の効果が働く。"),
        (Keyword.None, "凍結", "戦闘で攻撃せず、戦闘ダメージも受けない。効果は無効化される。自分のターン終了時に解除される。"),
        (Keyword.None, "キーワード能力", "【】で書かれた能力（【能力なし】を除く）。付与された【凍結】も含む。"),
        (Keyword.None, "能力なし", "デッキに何枚でも入れられる。"),
    ];

    /// <summary>カードの説明欄に出す項目（持っているキーワードと、テキストに【名前】があるもの。トークンを出すカードや、与えるカードも拾う）</summary>
    public static IEnumerable<(Keyword Flag, string Name, string Description)> For(Card c)
        => All.Where(k => (k.Flag != Keyword.None && c.Has(k.Flag)) || c.Text.Contains($"【{k.Name}") || InNight(c, k.Name));

    /// <summary>【夜(…)】の括弧の中にあるキーワード能力（【】で囲わずに書く）</summary>
    private static bool InNight(Card c, string name)
    {
        int from = c.Text.IndexOf("【夜(", StringComparison.Ordinal);
        return from >= 0 && c.Text.IndexOf(name, from, c.Text.IndexOf('】', from) - from, StringComparison.Ordinal) is var at && at > from + 1;
    }
}
