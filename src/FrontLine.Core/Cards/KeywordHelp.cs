namespace FrontLine.Core.Cards;

/// <summary>
/// キーワード能力の表示用の一覧（名前と、説明欄の文）。画面の説明欄はここから引く。
/// 文の元は docs/rules.md の「キーワード能力の説明欄（Godot）の文（2026-12-19）」。
/// Flag が None のものは、Keyword の値を持たず、カードのテキストの【名前】で見分けるもの（維持コスト・能力なし）
/// </summary>
public static class KeywordHelp
{
    public static IReadOnlyList<(Keyword Flag, string Name, string Description)> All { get; } =
    [
        (Keyword.Charge, "速攻", "出したターンに、相手プレイヤーを攻撃できる。"),
        (Keyword.FirstStrike, "先制攻撃", "先制攻撃ラウンド（通常の攻撃より前）で攻撃する。"),
        (Keyword.DoubleStrike, "二段攻撃", "自分の戦闘で2回攻撃する。1回目は先制攻撃ラウンドで攻撃する。"),
        (Keyword.Trample, "貫通", "ユニットを倒した場合、余剰ダメージを後衛に与える。さらに余剰ダメージを相手プレイヤーに与える。"),
        (Keyword.Shooter, "射撃", "後衛にいる時でもユニットを攻撃できる。"),
        (Keyword.Flank, "側面攻撃", "自分の戦闘で、正面と両隣の敵前衛のうち、中央から最も遠い敵を攻撃する。同距離なら正面を狙う。隣の列から反撃できるのは側面攻撃を持つ敵だけ。"),
        (Keyword.Direct, "直接攻撃", "ユニットを攻撃せず、相手プレイヤーを攻撃する。"),
        (Keyword.Poison, "道連れ", "戦闘で破壊されたとき、ダメージを与えたユニットを破壊する。"),
        (Keyword.Retreat, "撤退", "破壊された場合、手札に戻る。"),
        (Keyword.Untargetable, "禁呪", "スペルの影響を受けない。"),
        (Keyword.Plague, "疫病", "相手のユニットに戦闘ダメージを与える場合、代わりにその点数だけ-1/-1する。"),
        (Keyword.None, "維持コスト", "自分のターン開始時のマナが、【維持コストN】のNだけ減る。"),
        (Keyword.None, "能力なし", "能力を持たない。トークンでなければ、デッキに何枚でも入れられる。"),
    ];

    /// <summary>カードの説明欄に出す項目（持っているキーワードと、テキストに【名前】があるもの。トークンを出すカードや、与えるカードも拾う）</summary>
    public static IEnumerable<(Keyword Flag, string Name, string Description)> For(Card c)
        => All.Where(k => (k.Flag != Keyword.None && c.Has(k.Flag)) || c.Text.Contains($"【{k.Name}"));
}
