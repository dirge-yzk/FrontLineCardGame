using Godot;
using FrontLine.Core.Cards;
using ECard = FrontLine.Core.Cards.Card;

public partial class Main
{
    /// <summary>画面で使うカード。中身はエンジンのカード（CardPool）。1枚のエンジンのカードに1つ</summary>
    sealed record Card(ECard E)
    {
        public int No=>E.No;
        public string Key=>E.Name;
        public int Cost=>E.Cost;
        public int Atk=>E.Atk;
        public int Hp=>E.Hp;
        public bool Spell=>E.IsSpell;
        public string Text=>E.Text;
        public bool Vanilla=>E.IsVanilla;
        public bool Token=>E.IsToken;
        public string Name=>Key;
        public string Title=>Vanilla?$"{Name} {Atk}/{Hp}":Name;
        public string Effect=>string.IsNullOrEmpty(Text)?"能力なし":Text;
        public int Art=>No==20?78:No; // 軍医は薬草と包帯の差分
    }
    Card[] cards=[];
    Dictionary<int,Card> byNo=new();
    readonly LineEdit search=new();
    readonly OptionButton deckSelect=new();
    readonly List<Dictionary<Card,int>> lists=[];
    Dictionary<Card,int> picks=>lists[deckSelect.Selected];
    // デッキのセットのタグ（lists と同じ並び）。今あるデッキはすべて「基本セット」
    readonly List<string> deckSets=[];
    string pickSet=>deckSets[deckSelect.Selected];
    const string BaseSet="基本セット";
    int setIndex,offset,rightOffset;
    readonly (string Name, Func<Card,bool> Includes)[] cardSets=[
        (CardPool.SetName(1),c=>c.E.Set==1),
        (CardPool.SetName(2),c=>c.E.Set==2)
    ];
    void ChangeSet(int step){
        setIndex=(setIndex+step+cardSets.Length)%cardSets.Length;
        offset=0;
        inspect=cards.FirstOrDefault(c=>cardSets[setIndex].Includes(c) && MatchesSearch(c));
    }
    bool MatchesSearch(Card c)=>(c.Key+c.Title+c.Effect).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase);
    void SetupDeck(){
        byNo=CardPool.All.Concat(CardPool.Tokens).Select(e=>new Card(e)).ToDictionary(c=>c.No);
        cards=byNo.Values.Where(c=>!c.Token).OrderBy(c=>c.Cost).ThenBy(c=>c.No).ToArray();
        int[] starters=[3,17,20,28,29,66,32,39,51,53];
        lists.Add(starters.ToDictionary(no=>byNo[no],_=>2));
        deckSets.Add(BaseSet);
        deckSelect.AddItem("初期デッキ");
        // サンプルデッキ：res://decks/*.txt（1行に「枚数 No 名前」。# から後ろは無視。シミュレーターの match でもそのまま読める）
        foreach(var file in DirAccess.GetFilesAt("res://decks").Where(f=>f.EndsWith(".txt")).Order()){
            var deck=new Dictionary<Card,int>();
            string set=BaseSet; // 「# セット: 名前」の行があれば、そのセット
            foreach(var raw in Godot.FileAccess.GetFileAsString("res://decks/"+file).Split('\n')){
                var tag=raw.Trim();
                if(tag.StartsWith("# セット:"))set=tag["# セット:".Length..].Trim();
                var line=raw.Split('#')[0].Trim();
                if(line=="")continue;
                var parts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(byNo.TryGetValue(int.Parse(parts[1]),out var card))deck[card]=deck.GetValueOrDefault(card)+int.Parse(parts[0]);
            }
            lists.Add(deck);
            deckSets.Add(set);
            deckSelect.AddItem(file=="sample.txt"?"サンプルデッキ":Path.GetFileNameWithoutExtension(file));
        }
        deckSelect.Alignment=HorizontalAlignment.Right;
        deckSelect.ItemSelected+=_=>{rightOffset=0;QueueRedraw();};
        search.PlaceholderText="カード名・効果を検索";
        search.ClearButtonEnabled=true;
        search.TextChanged+=_=>{ChangeSet(0);QueueRedraw();};
        void Field(Control node,Rect2 r){
            AddChild(node);
            node.Position=r.Position; node.Size=r.Size;
            node.AddThemeFontOverride("font",ui);
            node.AddThemeFontSizeOverride("font_size",16);
            node.AddThemeColorOverride("font_color",C(Ink));
            var box=new StyleBoxFlat{BgColor=C("29231e"),BorderColor=C("796047"),ContentMarginLeft=12,ContentMarginRight=12};
            box.SetBorderWidthAll(1);box.SetCornerRadiusAll(4);
            node.AddThemeStyleboxOverride("normal",box);
        }
        Field(search,Box(865,94,295,43));
        Field(deckSelect,Box(760,18,282,43));
    }
    void Scroll(int direction){
        if(page!=Page.Deck)return;
        if(pointer.X>1180)rightOffset+=direction*2;
        else offset+=direction*3;
    }
    void Adjust(Card c,int delta){
        int count=picks.GetValueOrDefault(c);
        if(delta>0&&(picks.Values.Sum()>=30||count>=c.E.MaxCopies))return;
        if(count+delta<=0)picks.Remove(c);
        else picks[c]=count+delta;
    }
    void AddList(bool copy){
        deckSets.Add(copy?pickSet:cardSets[setIndex].Name); // 複製は元のセット、新規は今見ているセット
        lists.Add(copy?new(picks):new());
        deckSelect.AddItem("デッキ "+lists.Count);
        deckSelect.Select(lists.Count-1);
        rightOffset=0;
    }
    void Deck(){
        Fill(Box(0,0,1440,900),"211b16");
        Fill(Box(0,0,1440,78),"16130f");
        Fill(Box(228,78,952,822),"19150f");
        Fill(Box(0,78,228,822),"30261e");
        Fill(Box(0,77,1440,1),"927451");
        Button(Box(28,17,96,44),"‹　戻る",()=>SetPage(Page.Home));
        Text("デッキ作成",Box(141,0,300,78),23);
        Button(Box(1060,17,106,44),"新規作成",()=>AddList(false));
        Button(Box(1182,17,118,44),"別名で保存",()=>AddList(true));
        Fill(Box(1316,17,96,44),"843929");
        Edge(Box(1316,17,96,44),Gold);
        Center("保存",Box(1316,17,96,44));
        var set=cardSets[setIndex];
        var available=cards.Where(set.Includes).ToArray();
        var rows=available.Where(MatchesSearch).ToArray();
        Text("カード一覧",Box(244,78,120,74),21);
        Text($"{rows.Length} / {available.Length} 種",Box(370,78,150,74),15,Gold);
        Button(Box(552,153,52,42),"←",()=>ChangeSet(-1));
        Center(set.Name,Box(604,153,200,42),22,Gold);
        Button(Box(804,153,52,42),"→",()=>ChangeSet(1));
        Fill(Box(242,210,924,1),"745d42");
        Fill(Box(242,250,924,1),"745d42");
        void Row(int y,int h,Card? c){
            var r=Box(244,y,912,h);
            if(c!=null){
                bool used=picks.ContainsKey(c);
                Fill(r,Hot(r)?used?"335956":"463926":used?"254644":"29221c");
                if(used)Fill(Box(244,y,4,h),"7cc9b1");
                Fill(Box(244,y+h-1,912,1),"574733");
                if(Hot(r))inspect=c;
                Hit(r,()=>Adjust(c,1),()=>Adjust(c,-1));
            }
            Center(c?.Cost.ToString()??"コスト",Box(245,y,58,h),c==null?15:19,c==null?Gold:Blue,c!=null);
            Text(c?.Name??"名前",Box(315,y,128,h),c==null?15:17,c==null?Gold:Ink);
            var effect=c?.Effect??"効果";
            if(h>42)DrawMultilineString(ui,new(453,y+21),effect,HorizontalAlignment.Left,524,15,-1,C("e0d4c2"));
            else Text(effect,Box(453,y,524,h),15,c==null?Gold:"e0d4c2");
            if(c==null||c.Spell) Center(c==null?"攻撃 / 耐久":"スペル",Box(986,y,95,h),15,c==null?Gold:"dac4ec");
            else{
                Center(c.Atk.ToString(),Box(993,y,30,h),19,Gold,true);
                Center("/",Box(1023,y,18,h));
                Center(c.Hp.ToString(),Box(1041,y,30,h),19,Blue,true);
            }
            Center(c==null?"採用数":picks.GetValueOrDefault(c).ToString(),Box(1098,y,58,h),c==null?15:19,
                c==null||picks.ContainsKey(c)?Gold:"998e82",c!=null);
        }
        Row(211,39,null);
        int Height(Card c)=>Math.Max(41,(int)ui.GetMultilineStringSize(c.Effect,HorizontalAlignment.Left,524,15).Y+12);
        int last=rows.Length,space=628;
        while(last>0&&space>=Height(rows[last-1]))space-=Height(rows[--last]);
        offset=Math.Clamp(offset,0,last);
        int y=252;
        foreach(var c in rows.Skip(offset)){
            int h=Height(c);
            if(y+h>880)break;
            Row(y,h,c);y+=h;
        }
        if(last>0)Fill(Box(1162,252+offset*538f/last,4,90),"967954");
        if(rows.Length==0)Center(available.Length==0?"収録カードなし":"該当なし",Box(244,270,912,50),17,Gold);
        int total=picks.Values.Sum(), spells=picks.Where(p=>p.Key.Spell).Sum(p=>p.Value);
        Text("デッキリスト",Box(1192,70,130,60),18);
        Text($"［{pickSet}］",Box(1192,106,236,36),14,Gold);
        Text($"{total} / 30 枚",Box(1320,78,106,74),16,Gold,HorizontalAlignment.Right);
        Center($"ユニット　{total-spells}　　スペル　{spells}",Box(1192,152,236,44),15,Gold);
        Fill(Box(1192,152,236,1),"745d42");Fill(Box(1192,196,236,1),"745d42");
        rightOffset=Math.Clamp(rightOffset,0,Math.Max(0,picks.Count-16));
        y=205;
        foreach(var c in cards.Where(picks.ContainsKey).Skip(rightOffset).Take(16)){
            var r=Box(1192,y,236,41);
            if(Hot(r)){inspect=c;Fill(r,"463926");}
            Hit(r,()=>Adjust(c,1),()=>Adjust(c,-1));
            Center(c.Cost.ToString(),Box(1192,y,32,41),19,Blue,true);
            Text(c.Title,Box(1230,y,160,41),16);
            Center(picks[c].ToString(),Box(1390,y,36,41),19,Gold,true);
            Fill(Box(1192,y+40,236,1),"594832");y+=41;
        }
        if(inspect!=null)Detail(inspect,16,108);
    }
}
