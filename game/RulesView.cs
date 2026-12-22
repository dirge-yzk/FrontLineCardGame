using FrontLine.Core.Engine;

public partial class Main
{
    Page rulesOrigin;

    // Preserve the battle snapshot and playback position while reading.
    void OpenRules(){
        rulesOrigin=page;
        page=Page.Rulebook;
        menu=false;
        hits.Clear();
        QueueRedraw();
    }

    void CloseRules(){
        page=rulesOrigin;
        hits.Clear();
        QueueRedraw();
    }

    void DrawRules(){
        var rules=Rules.Current;
        Fill(Box(0,0,1440,900),"171310");
        Button(Box(40,32,126,48),"戻る",CloseRules);
        Center("ゲームルール",Box(0,24,1440,60),34,Gold);
        Center($"ライフは各{rules.Life}。相手のライフを0以下にするか、相手が山札切れになれば勝利。両者同時なら引き分け。",
            Box(0,94,1440,46),24);
        Fill(Box(80,164,1280,1),"806344");
        Fill(Box(720,204,1,620),"594633");

        void Section(int x,int y,string title,params string[] lines){
            Text(title,Box(x,y,590,40),26,Gold);
            for(int i=0;i<lines.Length;i++)
                Text(lines[i],Box(x,y+54+i*35,590,35),21);
        }
        Section(80,198,"ターンの流れ",
            $"初期手札は{rules.HandSize}枚。自分のターン開始時に{rules.DrawPerTurn}枚引く。",
            "マナが足りる限り、何枚でもカードを使える。",
            "手札をマナにドラッグすると墓地へ送り、マナ+1。",
            "「戦闘フェイズへ」を押すと戦闘が始まる。");
        Section(80,418,"マナとスペル",
            $"先攻の初回は{rules.FirstTurnMana}マナ。以降は基本{rules.BaseMana}マナに、",
            "場の全ユニットとスペルの合計枚数を加える。",
            "スペルは使うと発動し、相手のターン終了時に消える。",
            "チャージは1ターンに1回。余ったマナは持ち越せない。");
        Section(80,638,"ユニットの配置",
            "戦場が空なら中央の列の前衛に置く。次からは、",
            "敵か味方がいる列と、その左右の隣の列に置ける。",
            "後衛は、敵がいる列か、味方の隣にだけ置ける。",
            "各列に置けるのは、自分の前衛と後衛を1体ずつ。");
        Section(774,198,"戦闘と射撃",
            "両者のユニットが攻撃する。「先制攻撃」が先、残りは同時。",
            "「射撃」は1つ先を攻撃（後衛→敵前衛、前衛→敵後衛）。",
            "ダメージは残り、耐久力が0以下になると破壊される。",
            "修正は「Xになる」→プラス→マイナスの順に計算する。");
        Section(774,418,"相手への攻撃",
            "自分のターンに正面の敵前衛がいなければ、",
            "味方の前衛は敵後衛がいても相手のライフを削る。",
            "出したターンは敵ユニットとしか戦えない。",
            "「速攻」があれば、出したターンから相手を攻撃できる。");
        Section(774,638,"ターン終了と山札切れ",
            "戦闘後、自分の前衛が空いた列では後衛が前に出る。",
            "その後、相手のターンに移る。",
            "山札が空の状態でカードを引こうとすると、",
            "その時点で負けになる。");
    }
}
