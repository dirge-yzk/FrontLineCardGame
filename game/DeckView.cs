using Godot;
using System.Text.Json;
using System.Text.RegularExpressions;

public partial class Main
{
    record Card(string Key,int Cost,int Atk,int Hp,bool Spell,string Text,bool Vanilla,int Picture=-1)
    {
        public string Name {get;}=Vanilla?"通常兵":Regex.Replace(Regex.Replace(Key,@" \d+/\d+$",""),$@"(?<![+]){Cost}$","");
        public string Title=>Vanilla?$"{Name} {Atk}/{Hp}":Name;
        public string Effect=>string.IsNullOrEmpty(Text)?"能力なし":Text;
        public int Art=>Picture>=0?Picture:Spell?4:Key.Contains("竜")?5:Regex.IsMatch(Key,"巨|獣|粘体|卵")?6:
            Regex.IsMatch(Key,"弓|射|弩")?1:Regex.IsMatch(Key,"騎|速攻")?3:Regex.IsMatch(Key,"槍|先制|将軍|隊長|突入")?2:0;
    }
    Card[] cards=[];
    readonly LineEdit search=new();
    readonly OptionButton manaFilter=new(), deckSelect=new();
    readonly List<Dictionary<Card,int>> lists=[];
    Dictionary<Card,int> picks=>lists[deckSelect.Selected];
    int kind,offset,rightOffset;
    void SetupDeck(){
        var json=Godot.FileAccess.GetFileAsString("res://cards.json");
        cards=JsonSerializer.Deserialize<Card[]>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!
            .OrderBy(c=>c.Cost).ToArray();
        var starters=new[]{"通常1 ","先制兵","軍医","補給兵","隊長","火矢の雨","騎兵","弓兵","巨人7","竜8"};
        lists.Add(cards.Where(c=>starters.Any(s=>c.Key.StartsWith(s))).ToDictionary(c=>c,c=>2));
        deckSelect.AddItem("初期デッキ");
        deckSelect.Alignment=HorizontalAlignment.Right;
        deckSelect.ItemSelected+=_=>{rightOffset=0;QueueRedraw();};
        manaFilter.AddItem("全コスト");
        foreach(int cost in cards.Select(c=>c.Cost).Distinct())manaFilter.AddItem($"コスト {cost}",cost+100);
        manaFilter.ItemSelected+=_=>{offset=0;QueueRedraw();};
        search.PlaceholderText="カード名・効果を検索";
        search.ClearButtonEnabled=true;
        search.TextChanged+=_=>{offset=0;QueueRedraw();};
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
        Field(manaFilter,Box(995,155,165,41));
        Field(deckSelect,Box(760,18,282,43));
    }
    void Scroll(int direction){
        if(page!=Page.Deck)return;
        if(pointer.X>1180)rightOffset+=direction*2;
        else offset+=direction*3;
    }
    void Adjust(Card c,int delta){
        int count=picks.GetValueOrDefault(c);
        if(delta>0&&(picks.Values.Sum()>=30||!c.Vanilla&&count>=3))return;
        if(count+delta<=0)picks.Remove(c);
        else picks[c]=count+delta;
    }
    void AddList(bool copy){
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
        int mana=manaFilter.Selected==0?-1:manaFilter.GetSelectedId()-100;
        var rows=cards.Where(c=>(mana<0||c.Cost==mana)&&(kind==0||c.Spell==(kind==2))
            &&(c.Key+c.Title+c.Effect).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        Text("全カード",Box(244,78,100,74),21);
        Text($"{rows.Length} / {cards.Length} 種",Box(350,78,150,74),15,Gold);
        string[] types=["すべて","ユニット","スペル"];
        for(int i=0;i<3;i++){
            int n=i;
            Button(Box(244+i*115,155,104,40),types[i],()=>{kind=n;offset=0;},kind==i);
        }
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
            if(h>42)DrawMultilineString(ui,new(453,y+21),effect,HorizontalAlignment.Left,524,15,2,C("e0d4c2"));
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
        int Height(Card c)=>ui.GetStringSize(c.Effect,fontSize:15).X>524?56:41;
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
        if(rows.Length==0)Center("該当なし",Box(244,270,912,50),17,Gold);
        int total=picks.Values.Sum(), spells=picks.Where(p=>p.Key.Spell).Sum(p=>p.Value);
        Text("デッキリスト",Box(1192,78,130,74),18);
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
