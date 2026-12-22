using Godot;
using System.Text.Json;
using FrontLine.Core.Cards;
using ECard = FrontLine.Core.Cards.Card;

public partial class Main
{
    // cards-15～19 の左上から行順。0 は未使用の枠。
    static readonly int[] RevisedSlots=[
        0,29,80,161, 25,24,68,82, 0,0,133,152, 173,174,176,177,
        78,88,102,27, 0,167,108,109, 168,187,41,97, 105,158,0,183,
        0,0,141, 71,94,130, 0,0,0,
        79,121,113, 0,0,0, 110,119,192,
        52,156, 169,0
    ];
    static readonly Dictionary<int,int> RevisedArt=RevisedSlots
        .Select((no,i)=>(no,index:169+i)).Where(x=>x.no!=0).ToDictionary(x=>x.no,x=>x.index);
    static readonly int[] RevisedCardNos=RevisedSlots.Where(no=>no!=0).ToArray();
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
        public string SearchText=>Vanilla?$"{Name} {Atk}/{Hp} {Effect}":$"{Name} {Effect}";
        public string Effect=>string.IsNullOrEmpty(Text)?"能力なし":Text;
        public string DetailEffect {
            get {
                var text=Effect;
                int end=0;
                while(end<text.Length&&text[end]=='【'){
                    int close=text.IndexOf('】',end+1);
                    if(close<0)break;
                    end=close+1;
                }
                return end>0&&end<text.Length&&text[end] is not ('\n' or '\r')
                    ? text.Insert(end,"\n") : text;
            }
        }
        // 画像の通し番号。カード番号の欠番や肖像の枠は詰め直さない。
        public int Art=>No switch {
            20=>78, // 軍医
            77=>81, // 用心棒
            >=86 and <=94=>No-4, // 密使～大悪魔
            100=>91, // 魔術師
            78=>92,79=>93,80=>94,82=>95,84=>96,
            85=>97,95=>98,97=>99,
            101 or 102=>No,
            >=104 and <=110=>No-1,
            112 or 113=>No-2,
            >=115 and <=119=>No-3,
            111=>117, // 熾天使
            // 遊牧とトークン（cards-10）
            121=>118,124=>119,125=>120,126=>121,129=>122,130=>123,
            145=>124,143=>125,146=>126,
            // 城塞と物々交換（cards-11）
            133=>127,135=>128,136=>129,137=>130,147=>131,138=>132,
            139=>133,141=>134,142=>135,
            // 拡張4（cards-12）商会7枚、貧民街9枚
            148=>136,152=>137,153=>138,155=>139,
            156=>140,158=>141,159=>142,160=>143,
            161=>144,165=>145,166=>146,167=>147,
            168=>148,169=>149,170=>150,172=>151,
            // 拡張5「狂気と道化」（cards-13）と鏡像（cards-14）
            173=>152,174=>153,175=>154,176=>155,
            177=>156,179=>157,180=>158,181=>159,
            182=>160,183=>161,184=>162,186=>163,
            187=>164,188=>165,189=>166,192=>167,
            194=>168,
            // 拡張6（cards-20～22）。差し替え後も一覧の順序を維持する。
            199=>223,200=>224,201=>225,203=>226,204=>227,
            207=>228,208=>229,209=>230,210=>231,211=>232,
            212=>233,213=>234,216=>235,217=>236,218=>237,219=>238,
            220=>239,221=>240,222=>241,
            // 拡張7「灼熱と氷結」（cards-23、氷7枚と炎9枚）
            223=>242,225=>243,230=>244,243=>245,
            248=>246,249=>247,250=>248,231=>249,
            232=>250,236=>251,239=>252,240=>253,
            241=>254,244=>255,245=>256,247=>257,
            // cards-24。火牛、没落、旧カードの事前準備
            246=>258,242=>259,196=>260,
            // 拡張8「闇夜と狩人」。cards-25 は怪物8種と狩人8種、cards-26 は蝙蝠トークン。
            251=>261,252=>262,253=>263,254=>264,
            255=>265,262=>266,263=>267,264=>268,
            256=>269,257=>270,258=>271,260=>272,
            261=>273,265=>274,266=>275,267=>276,
            259=>277,
            _ when E.Set==1=>No,
            _=>-No // 未登録のカードは仮の枠にカード番号を出す
        };
    }
    Card[] cards=[];
    Dictionary<int,Card> byNo=new();
    readonly LineEdit search=new();
    readonly OptionButton deckSelect=new();
    readonly List<Dictionary<Card,int>> lists=[];
    readonly List<Dictionary<Card,int>> drafts=[];
    readonly HashSet<int> unsavedDecks=[];
    Dictionary<Card,int> picks=>drafts[deckSelect.Selected];
    string deckNotice="";
    bool deckError;
    readonly Godot.Timer noticeTimer=new(){OneShot=true,WaitTime=2.5};
    // デッキのセットのタグ（lists と同じ並び）
    readonly List<string> deckSets=[];
    string pickSet=>deckSets[deckSelect.Selected];
    static readonly string BaseSet=CardPool.SetName(1);
    int setIndex,offset,rightOffset;
    const int VisibleCards=16,CardRowHeight=39;
    readonly int[] cardSets=CardPool.All.Select(c=>c.Set).Distinct().Order().Prepend(0).ToArray();
    static string PackLabel(int id)=>id==0?"全て":id>=100?CardPool.SetName(id):$"{CardPool.SetCode(id)}:{CardPool.SetName(id)}";
    bool InPack(Card c)=>cardSets[setIndex]==0||c.E.Set==cardSets[setIndex];
    void ChangeSet(int step){
        setIndex=(setIndex+step+cardSets.Length)%cardSets.Length;
        offset=0;
        inspect=cards.FirstOrDefault(c=>InPack(c) && MatchesSearch(c));
    }
    bool MatchesSearch(Card c)=>c.SearchText.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase);
    void SetupDeck(){
        // Include preview artwork and generated units without changing playable decks.
        byNo=CardPool.Everything.Concat(CardPool.Tokens).Append(CardPool.Archangel)
            .Append(CardPool.Hound).Append(CardPool.Sheep).DistinctBy(e=>e.No)
            .Select(e=>new Card(e)).ToDictionary(c=>c.No);
        cards=CardPool.All.Select(CardOf).OrderBy(c=>c.Cost).ThenBy(c=>c.No).ToArray();
        // 初期デッキとサンプルデッキ：res://decks/*.txt（1行に「枚数 No 名前」。# から後ろは無視。シミュレーターの match でもそのまま読める）。
        // 一覧の名前はファイル名。並びは初期デッキが先頭で、あとはファイル名の文字コード順（サンプル1〜4、サンプル（強デッキ…））
        foreach(var file in DirAccess.GetFilesAt("res://decks").Where(f=>f.EndsWith(".txt")).OrderBy(f=>f=="初期デッキ.txt"?0:1).ThenBy(f=>f,StringComparer.Ordinal)){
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
            if(set=="栄光と影")set=BaseSet;
            int pack=Array.FindIndex(cardSets,id=>id>0&&CardPool.SetName(id)==set);
            deckSets.Add(pack<0?set:PackLabel(cardSets[pack]));
            deckSelect.AddItem(file=="sample.txt"?"サンプルデッキ":Path.GetFileNameWithoutExtension(file));
        }
        if(!OS.GetCmdlineUserArgs().Contains("--check-play")&&!OS.GetCmdlineUserArgs().Contains("--preview"))
            LoadDecks();
        foreach(var deck in lists)drafts.Add(new(deck));
        AddChild(noticeTimer);
        noticeTimer.Timeout+=()=>{deckNotice="";QueueRedraw();};
        deckSelect.Alignment=HorizontalAlignment.Right;
        deckSelect.ItemSelected+=_=>{rightOffset=0;deckNotice="";QueueRedraw();};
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
        foreach(int player in new[]{Human,Npc}){
            var selector=matchSelectors[player];
            selector.Alignment=deckSelect.Alignment;
            Field(selector,Box(player==Human?120:770,143,550,43));
            selector.ItemSelected+=index=>{
                matchDecks[player]=selector.GetItemId((int)index)-1;
                PreparePreview(player);
                QueueRedraw();
            };
        }
    }
    void Scroll(int direction){
        if(page!=Page.Deck)return;
        if(pointer.X>1180)rightOffset+=direction*2;
        else offset+=direction*3;
    }
    void Adjust(Card c,int delta){
        int count=picks.GetValueOrDefault(c);
        if(delta>0&&count+delta>c.E.MaxCopies)return;
        deckNotice="";
        if(count+delta<=0)picks.Remove(c);
        else picks[c]=count+delta;
    }
    string NextDeckName(){
        int n=lists.Count+1;
        while(Enumerable.Range(0,lists.Count).Any(i=>deckSelect.GetItemText(i)=="デッキ "+n))n++;
        return "デッキ "+n;
    }
    void AddList(string name,string set,Dictionary<Card,int> deck){
        deckSets.Add(set);
        lists.Add(deck);
        drafts.Add(new(deck));
        deckSelect.AddItem(name);
        deckSelect.Select(lists.Count-1);
        rightOffset=0;
        deckNotice="";
    }
    void NewDeck(){
        AddList(NextDeckName(),PackLabel(cardSets[setIndex]),new());
        unsavedDecks.Add(deckSelect.Selected);
    }
    // 同梱デッキは変更せず、同名の保存データを優先する。
    sealed record DeckData(string Set,Dictionary<int,int> Cards);
    string deckFolder=ProjectSettings.GlobalizePath("user://decks");
    void LoadDecks(){
        if(!Directory.Exists(deckFolder))return;
        foreach(string file in Directory.GetFiles(deckFolder,"*.json").Order(StringComparer.Ordinal)){
            try{
                var data=JsonSerializer.Deserialize<DeckData>(File.ReadAllText(file));
                if(data?.Cards==null||data.Set==null||data.Cards.Values.Sum(n=>(long)n)>30||
                    data.Cards.Any(p=>!byNo.TryGetValue(p.Key,out var c)||!cards.Contains(c)||p.Value<1||p.Value>c.E.MaxCopies)){
                    GD.PushWarning($"読み込めないデッキ: {file}");
                    continue;
                }
                string name=Path.GetFileNameWithoutExtension(file);
                int i=Enumerable.Range(0,lists.Count).FirstOrDefault(j=>deckSelect.GetItemText(j)==name,-1);
                var deck=data.Cards.ToDictionary(p=>byNo[p.Key],p=>p.Value);
                if(i<0){
                    deckSelect.AddItem(name);
                    lists.Add(deck);
                    deckSets.Add(data.Set);
                }else{
                    lists[i]=deck;
                    deckSets[i]=data.Set;
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){
                GD.PushWarning(e.Message);
            }
        }
    }
    void SaveDeck(bool copy){
        if(picks.Values.Sum()>30)return;
        int i=deckSelect.Selected;
        string name=copy?NextDeckName():deckSelect.GetItemText(i);
        string path=Path.Combine(deckFolder,name+".json");
        var data=new DeckData(pickSet,picks.ToDictionary(p=>p.Key.No,p=>p.Value));
        try{
            Directory.CreateDirectory(deckFolder);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(data));
            File.Move(path+".tmp",path,true);
            if(copy)AddList(name,pickSet,new(picks));
            else{
                lists[i]=new(picks);
                unsavedDecks.Remove(i);
            }
            deckError=false;
            deckNotice="保存しました";
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            GD.PushWarning(e.Message);
            deckError=true;
            deckNotice="保存できませんでした";
        }
        noticeTimer.Start();
        QueueRedraw();
    }
    void Deck(){
        Fill(Box(0,0,1440,900),"211b16");
        Fill(Box(0,0,1440,78),"16130f");
        Fill(Box(228,78,952,822),"19150f");
        Fill(Box(0,78,228,822),"30261e");
        Fill(Box(0,77,1440,1),"927451");
        Button(Box(28,17,96,44),"‹　戻る",()=>SetPage(Page.Home));
        Text("デッキ作成",Box(141,0,300,78),23);
        int total=picks.Values.Sum();
        Button(Box(1060,17,106,44),"新規作成",NewDeck);
        var copy=Box(1182,17,118,44);
        var save=Box(1316,17,96,44);
        if(total>30){
            Text($"あと{total-30}枚減らすと保存できます",Box(310,0,430,78),18,Red,HorizontalAlignment.Right);
            Edge(copy,"594832");Center("別名で保存",copy,18,"998e82");
            Edge(save,"594832");Center("保存",save,18,"998e82");
        }else{
            Text(deckNotice,Box(310,0,430,78),18,deckError?Red:"92e3bd",HorizontalAlignment.Right);
            Button(copy,"別名で保存",()=>SaveDeck(true));
            Button(save,"保存",()=>SaveDeck(false),true);
        }
        var available=cards.Where(InPack).ToArray();
        var rows=available.Where(MatchesSearch).ToArray();
        Text("カード一覧",Box(244,78,120,74),21);
        Text($"{rows.Length} / {available.Length} 種",Box(370,78,150,74),15,Gold);
        Button(Box(525,153,52,42),"←",()=>ChangeSet(-1));
        Center(PackLabel(cardSets[setIndex]),Box(577,153,254,42),22,Gold);
        Button(Box(831,153,52,42),"→",()=>ChangeSet(1));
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
            var name=c?.Name??"名前";
            int nameSize=c==null?15:17;
            while(nameSize>12&&LineWidth(name,nameSize)>102)nameSize--;
            Text(name,Box(307,y,102,h),nameSize,c==null?Gold:Ink);
            Text(c?.Effect??"効果",Box(415,y,565,h),15,c==null?Gold:"e0d4c2");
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
        int last=Math.Max(0,rows.Length-VisibleCards);
        offset=Math.Clamp(offset,0,last);
        int y=252;
        foreach(var c in rows.Skip(offset).Take(VisibleCards)){
            Row(y,CardRowHeight,c);y+=CardRowHeight;
        }
        if(last>0)Fill(Box(1162,252+offset*538f/last,4,90),"967954");
        if(rows.Length==0)Center(available.Length==0?"収録カードなし":"該当なし",Box(244,270,912,50),17,Gold);
        int spells=picks.Where(p=>p.Key.Spell).Sum(p=>p.Value);
        Text("デッキリスト",Box(1192,70,130,60),18);
        Text($"［{pickSet}］",Box(1192,106,236,36),14,Gold);
        Text($"{total} / 30 枚",Box(1320,70,106,60),16,total>30?Red:Gold,HorizontalAlignment.Right);
        Center($"ユニット　{total-spells}　　スペル　{spells}",Box(1192,152,236,44),15,Gold);
        Fill(Box(1192,152,236,1),"745d42");Fill(Box(1192,196,236,1),"745d42");
        rightOffset=Math.Clamp(rightOffset,0,Math.Max(0,picks.Count-16));
        y=205;
        foreach(var c in cards.Where(picks.ContainsKey).Skip(rightOffset).Take(16)){
            var r=Box(1192,y,236,41);
            if(Hot(r)){inspect=c;Fill(r,"463926");}
            Hit(r,()=>Adjust(c,1),()=>Adjust(c,-1));
            Center(c.Cost.ToString(),Box(1192,y,32,41),19,Blue,true);
            Text(c.Name,Box(1230,y,160,41),16);
            Center(picks[c].ToString(),Box(1390,y,36,41),19,Gold,true);
            Fill(Box(1192,y+40,236,1),"594832");y+=41;
        }
        if(inspect!=null)Detail(inspect,16,108);
    }
}
