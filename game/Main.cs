using Godot;

public partial class Main : Control
{
    enum Page { Home, Battle, Deck, Proof, Rulebook }
    Page page;
    readonly Font ui = new SystemFont { FontNames = ["Yu Gothic UI", "Meiryo", "Noto Sans CJK JP"] };
    readonly Font serif = new SystemFont { FontNames = ["Georgia", "Yu Mincho", "Meiryo"] };
    Texture2D cover = null!, ground = null!;
    readonly Texture2D[] sheets=new Texture2D[5];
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
        cover=GD.Load<Texture2D>("res://shield-sample.png");
        ground=GD.Load<Texture2D>("res://waste.png");
        for(int i=0;i<sheets.Length;i++)sheets[i]=GD.Load<Texture2D>($"res://art/cards-{i+1}.png");
        SetupDeck();
        SetPage(Page.Home);
        if(OS.GetCmdlineUserArgs().Contains("--check-play")){CheckPlay();return;}
        if(OS.GetCmdlineUserArgs().Contains("--preview")) Capture();
    }

    void SetPage(Page next)
    {
        page=next;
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
        Fill(Box(0,0,1440,900),"14110f");
        DrawTextureRect(cover,Box(540,0,900,900),false);
        for(int i=0;i<400;i++){
            var tint=C("14110f");
            tint.A=Mathf.Pow(1-i/400f,1.6f);
            DrawRect(Box(540+i,0,1,900),tint);
        }
        (string Label,Action? Select)[] items=[
            ("Rule",OpenRules),
            ("vs NPC",()=>{session=null;SetPage(Page.Battle);}),
            ("vs Player",null),
            ("deck",()=>SetPage(Page.Deck))
        ];
        int top=(900-97*items.Length)/2;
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

    void Proof()
    {
        Fill(Box(0,0,1440,900),"191511");
        Text("FRONTLINE     /     CARD ART",Box(40,12,800,54),24,Gold,roman:true);
        Text("01–56  ユニット      57–72  スペル      73–75  トークン",Box(600,12,800,54),17,Ink,HorizontalAlignment.Right);
        foreach(var card in byNo.Values){
            int n=card.No-1,x=42+n%13*105,y=76+n/13*135;
            Art(card.Art,Box(x,y,95,95));
            Text($"{card.No:00}",Box(x,y+95,23,28),13,Gold);
            Text(card.Name,Box(x+23,y+95,78,28),14);
        }
    }

    // Render reference views without touching any game state or saved decks.
    async void Capture()
    {
        // 対戦は種を固定した新しい対戦。opening は初手、battle は2手番後、wide は8手番後（人の手番は AutoTurn で自動に進める）
        SetProcess(false);
        foreach(var name in new[]{"top","rules","deck","opening","battle","spells","wide","proof","combat","npc","hand"}){
            SetPage(name=="top"?Page.Home:name=="rules"?Page.Rulebook:name=="deck"?Page.Deck:name=="proof"?Page.Proof:Page.Battle);
            if(name=="deck"&&deckSelect.ItemCount>1)deckSelect.Select(1); // サンプルデッキ
            if(name=="opening"){deckSelect.Select(0);NewGame(7);}
            if(name=="battle")for(int i=0;i<2;i++)AutoTurn();
            if(name=="wide")for(int i=0;i<6;i++)AutoTurn();
            if(name=="spells"){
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
