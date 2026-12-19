using Godot;
using System.Text.Json;

public partial class Main : Control
{
    enum Page { Home, Battle, Deck }
    Page page;
    readonly Font ui = new SystemFont { FontNames = ["Yu Gothic UI", "Meiryo", "Noto Sans CJK JP"] };
    readonly Font serif = new SystemFont { FontNames = ["Georgia", "Yu Mincho", "Meiryo"] };
    Texture2D cover = null!, ground = null!, atlas = null!;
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
        atlas=GD.Load<Texture2D>("res://atlas.png");
        SetupDeck();
        SetPage(Page.Home);
        if(OS.GetCmdlineUserArgs().Contains("--preview")) Capture();
    }

    void SetPage(Page next)
    {
        page=next;
        search.Visible=deckSelect.Visible=manaFilter.Visible=next==Page.Deck;
        menu=false;
        selected=-1;
        inspect=null;
        if(next==Page.Deck) inspect=cards.FirstOrDefault(c=>c.Name=="騎兵");
        QueueRedraw();
    }
    public override void _Draw()
    {
        hits.Clear();
        if(page==Page.Home) Home();
        if(page==Page.Battle) Battle();
        if(page==Page.Deck) Deck();
        MouseDefaultCursorShape=hits.Any(h=>Hot(h.Rect))?CursorShape.PointingHand:CursorShape.Arrow;
    }
    public override void _GuiInput(InputEvent e)
    {
        if(e is InputEventMouse m) pointer=m.Position;
        if(e is InputEventMouseButton {Pressed:true} b)
        {
            if(b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
                Scroll(b.ButtonIndex==MouseButton.WheelDown?1:-1);
            else if(b.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                var hit=hits.LastOrDefault(h=>Hot(h.Rect));
                if(b.ButtonIndex==MouseButton.Left) hit.Left?.Invoke();
                else if(page==Page.Battle) selected=-1;
                else hit.Right?.Invoke();
            }
        }
        if(e is InputEventMouse) QueueRedraw();
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if(e is not InputEventKey {Pressed:true} k) return;
        if(k.Keycode==Key.Escape){
            if(menu) menu=false;
            else if(selected>=0) selected=-1;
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
        string[] labels=["vs NPC","vs Player","deck"];
        for(int i=0;i<3;i++){
            var r=Box(116,304+97*i,385,97);
            Fill(Box(r.Position.X,r.Position.Y,385,1),"826847");
            bool hover=i!=1&&Hot(r);
            if(hover){
                Fill(r,"bb833c27");
                Fill(Box(116,r.Position.Y,4,97),Gold);
            }
            Text(labels[i],r.GrowIndividual(-20,0,0,0),40,i==1?"aa9f91":hover?Gold:Ink,roman:true);
            if(i==1) Text("（未実装）",Box(314,405,160,97),16,"aa9f91");
            if(i==0) Hit(r,()=>{scene=0;SetPage(Page.Battle);});
            if(i==2) Hit(r,()=>SetPage(Page.Deck));
        }
        Fill(Box(116,595,385,1),"826847");
    }

    // Render reference views without touching any game state or saved decks.
    async void Capture()
    {
        foreach(var name in new[]{"top","deck","opening","battle","wide"}){
            SetPage(name=="top"?Page.Home:name=="deck"?Page.Deck:Page.Battle);
            scene=name=="wide"?2:name=="battle"?1:0;
            if(name=="opening"||name=="wide")selected=0;
            if(page==Page.Battle)inspect=hand[0];
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var path=ProjectSettings.GlobalizePath("res://../.tools/"+name+".png");
            GD.Print(name,": ",GetViewport().GetTexture().GetImage().SavePng(path));
        }
        GetTree().Quit();
    }
}
