using Godot;

public partial class Main : Control
{
    enum Page { Home, Battle, Deck, Proof, Rulebook, MatchSetup }
    Page page;
    readonly Font ui = new SystemFont { FontNames = ["Yu Gothic UI", "Meiryo", "Noto Sans CJK JP"] };
    const int DetailWidth=178;
    // Measure and render the exact same lines, independent of automatic line breaking.
    readonly Dictionary<(string,int),string[]> effectLines=new();
    float LineWidth(string line,int size)=>ui.GetStringSize(line,HorizontalAlignment.Left,-1,size).X;
    string[] EffectLines(string text,int size){
        if(effectLines.TryGetValue((text,size),out var cached))return cached;
        return effectLines[(text,size)]=WrapLines(text,size,DetailWidth);
    }
    string[] WrapLines(string text,int size,float width){
        var lines=new List<string>();
        foreach(var paragraph in text.Split('\n')){
            if(paragraph.Length==0)lines.Add("");
            for(int start=0;start<paragraph.Length;){
                int end=start+1;
                while(end<paragraph.Length&&LineWidth(paragraph[start..(end+1)],size)<=width-2)end++;
                while(end<paragraph.Length&&end>start+1&&
                    ("、。）」】！？".Contains(paragraph[end])||"（「【".Contains(paragraph[end-1])))end--;
                lines.Add(paragraph[start..end]);
                start=end;
            }
        }
        return lines.ToArray();
    }
    float EffectHeight(string text,int size)=>EffectLines(text,size).Length*ui.GetHeight(size);
    void DrawEffect(string text,float x,float top,int size){
        foreach(var line in EffectLines(text,size)){
            float left=x+(DetailWidth-LineWidth(line,size))/2;
            DrawString(ui,new(left,top+ui.GetAscent(size)),line,HorizontalAlignment.Left,-1,size,C(Ink));
            top+=ui.GetHeight(size);
        }
    }
    readonly Font serif = new SystemFont { FontNames = ["Georgia", "Yu Mincho", "Meiryo"] };
    const string GameTitle="BattleLineDCG";
    Texture2D ground = null!, symbiote = null!;
    readonly Texture2D[] sheets=new Texture2D[26];
    readonly List<(Rect2 Rect, Action Left, Action? Right)> hits = [];
    Vector2 pointer = new(-1,-1);
    static Color C(string hex) => Color.FromHtml(hex);
    const string Ink = "fff8e6", Gold = "e4bd81", Blue = "abe0ff", Red = "ff9985";
    static Rect2 Box(float x,float y,float w,float h) => new(x,y,w,h);
    void Fill(Rect2 r,string color) => DrawRect(r,C(color));
    void Edge(Rect2 r,string color,float width=1) => DrawRect(r,C(color),false,width);
    void Text(string text,Rect2 r,int size=17,string color=Ink,HorizontalAlignment align=HorizontalAlignment.Left,bool roman=false)
    {
        var font=roman?serif:ui;
        var baseline=r.Position.Y+(r.Size.Y-font.GetHeight(size))/2+font.GetAscent(size);
        DrawString(font,new(r.Position.X,baseline),text,align,r.Size.X,size,C(color));
    }
    void Center(string t,Rect2 r,int size=17,string color=Ink,bool roman=false)
        => Text(t,r,size,color,HorizontalAlignment.Center,roman);
    bool Hot(Rect2 r) => r.HasPoint(pointer);
    void Hit(Rect2 r,Action action,Action? right=null) => hits.Add((r,action,right));
    void Button(Rect2 r,string name,Action action,bool selected=false)
    {
        Fill(r,selected?"783426":Hot(r)?"473829":"211c18ef");
        Edge(r,Hot(r)||selected?Gold:"90785a");
        Center(name,r,18);
        Hit(r,action);
    }

    public override void _Ready()
    {
        GetWindow().Title=GameTitle;
        symbiote=GD.Load<Texture2D>("res://art/symbiote.png");
        ground=GD.Load<Texture2D>("res://waste.png");
        for(int i=0;i<sheets.Length;i++)sheets[i]=GD.Load<Texture2D>($"res://art/cards-{i+1}.png");
        SetupDeck();
        SetPage(Page.Home);
        if(OS.GetCmdlineUserArgs().Contains("--check-play")){CheckPlay();return;}
        if(OS.GetCmdlineUserArgs().Contains("--preview")) Capture();
    }

    void SetPage(Page next)
    {
        if(page==Page.Deck){
            if(!unsavedDecks.Contains(deckSelect.Selected))matchDecks[Human]=deckSelect.Selected;
            deckNotice="";
        }
        page=next;
        hits.Clear();
        if(next==Page.MatchSetup){
            RefreshMatchSelectors();
        }
        foreach(var selector in matchSelectors)selector.Visible=next==Page.MatchSetup;
        search.Visible=deckSelect.Visible=next==Page.Deck;
        menu=false;
        Cancel();
        inspect=null;
        if(next==Page.Deck){
            setIndex=offset=0;
            search.Clear();
            inspect=cards.FirstOrDefault(c=>c.Name=="騎兵");
        }
        QueueRedraw();
    }
    public override void _Draw()
    {
        hits.Clear();
        if(page==Page.Home) Home();
        if(page==Page.Battle) Battle();
        if(page==Page.Deck) Deck();
        if(page==Page.Proof) Proof();
        if(page==Page.Rulebook) DrawRules();
        if(page==Page.MatchSetup) DrawMatchSetup();
        MouseDefaultCursorShape=Dragging?CursorShape.Cross:
            hits.Any(h=>Hot(h.Rect))||HoveredHandIndex()>=0?CursorShape.PointingHand:CursorShape.Arrow;
    }
    public override void _GuiInput(InputEvent e)
    {
        if(e is InputEventMouse m) pointer=m.Position;
        if(Dragging && e is InputEventMouseButton drag){
            if(drag.ButtonIndex==MouseButton.Left&&!drag.Pressed)DropCard();
            else if(drag.ButtonIndex==MouseButton.Right&&drag.Pressed)Cancel();
            QueueRedraw();
            return;
        }
        if(e is InputEventMouseButton {Pressed:true} b)
        {
            if(b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp or MouseButton.WheelLeft or MouseButton.WheelRight){
                int step=b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelRight?1:-1;
                if(page==Page.Battle)ScrollHand(step);
                else if(page==Page.MatchSetup)ScrollMatchDeck(step);
                else Scroll(step);
            }
            else if(b.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                var hit=hits.LastOrDefault(h=>Hot(h.Rect));
                if(b.ButtonIndex==MouseButton.Left){
                    // Resolve the hand index after any wheel events in this frame.
                    int index=HoveredHandIndex();
                    if(index<0)hit.Left?.Invoke();
                    else if(pendingTarget!=null)ToggleDiscard(index);
                    else BeginDrag(index);
                }
                else if(page==Page.Battle) Cancel();
                else hit.Right?.Invoke();
            }
        }
        if(e is InputEventMouse) QueueRedraw();
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if(e is not InputEventKey {Pressed:true} k) return;
        if(k.Keycode==Key.Escape&&!k.Echo){
            if(page==Page.Rulebook) CloseRules();
            else if(menu) menu=false;
            else if(selected>=0) Cancel();
            else SetPage(Page.Home);
        }
        QueueRedraw();
    }

    void Home()
    {
        const string background="101712";
        Fill(Box(0,0,1440,900),background);
        DrawTextureRect(symbiote,Box(540,0,900,900),false);
        for(int i=0;i<360;i++){
            var tint=C(background);
            tint.A=1-Mathf.SmoothStep(0,360,i);
            DrawRect(Box(540+i,0,1,900),tint);
        }
        Text(GameTitle,Box(94,136,620,116),74,Gold,roman:true);
        (string Label,Action? Select)[] items=[
            ("Rule",OpenRules),
            ("vs NPC",()=>SetPage(Page.MatchSetup)),
            ("vs Player",null),
            ("deck",()=>SetPage(Page.Deck))
        ];
        const int top=312;
        for(int i=0;i<items.Length;i++){
            var (label,select)=items[i];
            var r=Box(116,top+97*i,385,97);
            Fill(Box(r.Position.X,r.Position.Y,385,1),"826847");
            bool hover=select!=null&&Hot(r);
            if(hover){
                Fill(r,"bb833c27");
                Fill(Box(116,r.Position.Y,4,97),Gold);
            }
            Text(label,r.GrowIndividual(-20,0,0,0),40,select==null?"aa9f91":hover?Gold:Ink,roman:true);
            if(select==null) Text("（未実装）",Box(314,r.Position.Y+4,160,97),16,"aa9f91");
            else Hit(r,select);
        }
        Fill(Box(116,top+97*items.Length,385,1),"826847");
    }

    int proofSet=1;
    void Proof()
    {
        Fill(Box(0,0,1440,900),"191511");
        Text(GameTitle+"     /     CARD ART",Box(40,12,800,54),24,Gold,roman:true);
        if(proofSet==0){
            for(int j=0;j<RevisedCardNos.Length;j++){
                var revised=byNo[RevisedCardNos[j]];
                int left=23+j%8*178,top=68+j/8*166;
                Art(revised,Box(left,top,132,132));
                Center(revised.Name,Box(left-20,top+132,172,30),17);
            }
            return;
        }
        Text(FrontLine.Core.Cards.CardPool.SetName(proofSet),Box(600,12,800,54),21,Ink,HorizontalAlignment.Right);
        int i=0;
        var proofCards=byNo.Values.Where(c=>c.E.Set==proofSet).OrderBy(c=>c.Art).ToArray();
        foreach(var card in proofCards){
            if(proofSet>=2){
                int columns=proofCards.Length>18||proofSet<4?7:6;
                int stride=columns==6?230:198;
                int remaining=Math.Min(columns,proofCards.Length-i/columns*columns);
                int left=(1440-(remaining-1)*stride-184)/2+i%columns*stride,top=84+i/columns*264;
                Art(card,Box(left,top,184,184));
                Center($"{card.No}　{card.Name}",Box(left,top+188,184,40),18);
                i++;
                continue;
            }
            int n=card.No-1,x=42+n%13*105,y=76+n/13*135;
            Art(card,Box(x,y,95,95));
            Text($"{card.No:00}",Box(x,y+95,23,28),13,Gold);
            Text(card.Name,Box(x+23,y+95,78,28),14);
        }
    }

    // Render reference views without touching any game state or saved decks.
    async void Capture()
    {
        // 対戦は種を固定した新しい対戦。opening は初手、battle は2手番後、wide は8手番後（人の手番は AutoTurn で自動に進める）
        SetProcess(false);
        foreach(var name in new[]{"top","rules","deck","drain","deck4","deck6","deck7","deck8","deck9","setup","opening","charge","battle-drain","keywords","flank","battle","spells","wide","proof","expansion2","expansion3","expansion4","expansion5","expansion6","expansion7","expansion8","expansion9","revised","combat","first-strike","clash","advance","npc","hand"}){
            proofSet=name=="revised"?0:name.StartsWith("expansion")?int.Parse(name["expansion".Length..]):1;
            SetPage(name=="top"?Page.Home:name=="rules"?Page.Rulebook:name.StartsWith("deck")||name=="drain"?Page.Deck:name=="proof"||proofSet!=1?Page.Proof:Page.Battle);
            if(name is "deck8" or "deck9"){
                ChangeSet(Array.IndexOf(cardSets,name=="deck9"?9:8));
                inspect=byNo[name=="deck9"?263:231];pointer=new(-1,-1);
            }
            if(name=="deck7"){
                ChangeSet(Array.IndexOf(cardSets,7));
                inspect=byNo[219];pointer=new(-1,-1);
            }
            if(name=="deck6"){ChangeSet(6);inspect=byNo[181];pointer=new(-1,-1);}
            if(name=="deck4"){ChangeSet(4);inspect=byNo[125];pointer=new(-1,-1);}
            if(name=="drain"){ChangeSet(2);inspect=byNo[84];pointer=new(-1,-1);}
            if(name=="deck"&&deckSelect.ItemCount>1)deckSelect.Select(1); // サンプルデッキ
            if(name=="setup"){matchDecks[Human]=-1;matchDecks[Npc]=0;SetPage(Page.MatchSetup);}
            if(name=="opening"){deckSelect.Select(0);matchDecks[Human]=0;matchDecks[Npc]=-1;NewGame(7);}
            if(name=="battle")for(int i=0;i<2;i++)AutoTurn();
            if(name=="wide")for(int i=0;i<6;i++)AutoTurn();
            if(name=="charge"){
                BeginDrag(0);
                pointer=ManaCenter;
            }else if(name=="battle-drain"){
                var hand=view!.Hand.ToArray();
                hand[0]=byNo[84].E;
                view=view with {Hand=hand};
                pointer=HandRect(0).GetCenter();
            }else if(name is "keywords" or "flank"){
                var sample=byNo[name=="flank"?130:53];
                view=session!.View();
                view=view with {Units=[new(999,sample.E,new(Human,FrontLine.Core.Engine.Row.Front,0),Human,sample.Atk,sample.Hp,sample.Hp,false)]};
                LayoutBoard();
                pointer=Slot(0,1).GetCenter();
            }else if(name=="spells"){
                // Preview both spell rows without changing the game session.
                view=view! with {Spells=[new(Npc,byNo[62].E),new(Npc,byNo[68].E),
                    new(Human,byNo[61].E),new(Human,byNo[59].E),new(Human,byNo[62].E)]};
            }else if(name=="hand"){
                NewGame(7);
                for(int i=0;i<7;i++)session!.Game.DrawCard(Human);
                Refresh();
                ScrollHand(4);
                pointer=new(1090,800);
            }else if(name=="combat"){
                NewGame(7);
                AutoTurn();
                EndPlay();
                while(Playing&&damage.Count==0&&faceLoss.Sum()==0)NextBeat();
            }else if(name=="first-strike"){
                NewGame(7);
                var g=session!.Game;
                void Put(int player,int col,int no,bool rear=false){
                    var card=byNo[no];
                    g.Put(player,rear?FrontLine.Core.Engine.Row.Rear:FrontLine.Core.Engine.Row.Front,col,
                        new FrontLine.Core.Engine.Unit(card.E,card.Hp,player,0));
                }
                Put(Human,-1,110);Put(Npc,-1,4);
                Put(Human,0,4);Put(Npc,0,4);Put(Human,0,24,true);
                Put(Human,1,24);Put(Npc,1,2);
                Refresh();
                EndPlay();
                while(Playing&&battleRound!=1)NextBeat();
            }else if(name=="clash"){
                while(Playing&&battleRound!=2)NextBeat();
            }else if(name=="advance"){
                while(Playing&&!arrows.Any(a=>a.Move))NextBeat();
            }else if(name=="npc"){
                NewGame(7);
                EndPlay();
                while(Playing&&inspect==null)NextBeat();
            }else if(page==Page.Battle&&view is {IsOver:false}){
                int playable=Enumerable.Range(0,view.Hand.Count).FirstOrDefault(session!.CanPlay,-1);
                if(playable>=0){BeginDrag(playable);pointer=new(690,650);}
            }
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var path=ProjectSettings.GlobalizePath("res://../.tools/"+name+".png");
            GD.Print(name,": ",GetViewport().GetTexture().GetImage().SavePng(path));
        }
        GetTree().Quit();
    }
}
