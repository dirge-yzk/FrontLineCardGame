using Godot;

public partial class Main
{
    int scene, selected=-1;
    bool menu;
    Card? inspect;
    record Piece(int Art,int Column,int Lane);
    readonly Piece[] middle=[new(1,0,-2),new(6,-1,-1),new(0,0,-1),new(2,-1,1),new(0,0,1),new(3,1,1),new(1,0,2)];
    readonly Piece[] wings=[new(2,-4,-1),new(3,-3,1),new(0,-2,-1),new(2,2,-1),new(0,3,1),new(3,4,-1)];
    static readonly Card[] samples=[
        new("盾兵",2,1,5,false,"高耐久",false,0),new("弓兵",2,1,1,false,"後衛から先制で射撃する",false,1),
        new("槍兵",3,3,4,false,"【貫通】",false,2),new("騎兵",3,3,3,false,"出したターンでも本体を攻撃できる",false,3),
        new("火矢の雨",1,0,0,true,"相手のユニットすべてに1ダメージ",false,4),
        new("竜",8,8,9,false,"【先制攻撃】【貫通】",false,5),new("巨人",7,7,8,false,"【貫通】",false,6)
    ];
    Card[] hand=>scene==0?samples[..6]:[samples[0],samples[1],samples[3],samples[4],samples[5]];
    void Art(int index,Rect2 rect){
        var size=atlas.GetWidth()/3f;
        var src=Box(index%3*size+3,index/3*size+3,size-6,size-6);
        DrawTextureRectRegion(atlas,rect,src);
    }
    void Face(Card card,Rect2 r,string border,float scale=1)
    {
        Fill(new Rect2(r.Position+new Vector2(2,4),r.Size),"140b07aa");
        Art(card.Art,r);
        float band=34*scale;
        var strip=Box(r.Position.X,r.End.Y-band,r.Size.X,band);
        Fill(strip,"0d0b09e8");
        Edge(r,border,2);
        var p=r.Position+new Vector2(10,10)*scale;
        DrawCircle(p,16*scale,C("194866"));
        DrawCircle(p,16*scale,C(Blue),false,1.5f,true);
        Center(card.Cost.ToString(),new Rect2(p-new Vector2(16,16)*scale,new Vector2(32,32)*scale),(int)(21*scale),Ink,true);
        float pad=card.Spell?4:26*scale;
        var nr=strip.GrowIndividual(-pad,0,-pad,0);
        Center(card.Name,nr,(int)Math.Min(18*scale,nr.Size.X/card.Name.Length));
        if(card.Spell)return;
        Center(card.Atk.ToString(),Box(strip.Position.X,strip.Position.Y,pad,band),(int)(22*scale),"ffcd79",true);
        Center(card.Hp.ToString(),Box(strip.End.X-pad,strip.Position.Y,pad,band),(int)(22*scale),Blue,true);
    }
    void Detail(Card c,float x,float y){
        Face(c,Box(x,y,198,232),Gold);
        float height=ui.GetMultilineStringSize(c.Effect,HorizontalAlignment.Center,178,16).Y;
        var info=Box(x,y+232,198,Math.Max(110,74+height));
        Fill(info,"181410ef");
        Center(c.Spell?"スペル":c.Vanilla?"通常ユニット":"ユニット",Box(x,y+244,198,30),17,Gold);
        DrawMultilineString(ui,new(x+10,y+300),c.Effect,HorizontalAlignment.Center,178,16,5,C(Ink));
    }
    void Profile(bool enemy){
        int y=enemy?112:757;
        var center=new Vector2(81,y+45);
        var points=new Vector2[64];
        var uv=new Vector2[64];
        for(int i=0;i<points.Length;i++){
            var direction=Vector2.FromAngle(Mathf.Tau*i/points.Length);
            points[i]=center+direction*45;
            uv[i]=(new Vector2(enemy?1.5f:2.5f,2.5f)+direction*0.49f)/3f;
        }
        DrawColoredPolygon(points,Colors.White,uv,atlas);
        DrawCircle(center,45,C(enemy?Red:Blue),false,2,true);
        Text(enemy?"NPC":"あなた",Box(140,y,120,25));
        Text("♥ "+(scene==0?20:enemy?16:18),Box(140,y+24,120,38),29,enemy?Red:Blue);
        Text($"山札 {(scene==0?enemy?25:24:enemy?20:19)}　手札 {(enemy?scene==0?5:4:hand.Length)}",Box(140,y+63,156,25),15);
    }
    void Battle(){
        DrawTextureRect(ground,Box(0,0,1440,900),false);
        for(int i=0;i<450;i++){
            var tint=C("140f0c");
            tint.A=0.19f+0.62f*Mathf.Pow(1-i/450f,2.5f);
            DrawRect(Box(0,i,1440,1),tint);
            DrawRect(Box(0,899-i,1440,1),tint);
        }
        Profile(true);Profile(false);
        Button(Box(32,28,150,46),"☰　メニュー",()=>menu=true);
        var go=Box(1210,24,200,60);
        Fill(go,"762e1e");Edge(go,Gold,2);
        Center("戦闘フェイズへ　▶",go,20);
        Text($"第 {(scene==0?1:6)} ターン",Box(1200,88,208,30),16,Ink,HorizontalAlignment.Right);
        Fill(Box(255,449,1085,2),Ink);
        DrawColoredPolygon([new(710,433),new(730,433),new(720,449)],C(Ink));
        DrawColoredPolygon([new(710,467),new(730,467),new(720,451)],C(Ink));
        var mana=scene==0?2:scene==1?10:16;
        DrawCircle(new(1340,450),45,C("1c4359"));
        DrawCircle(new(1340,450),45,C(Blue),false,2,true);
        Center(mana.ToString(),Box(1295,411,90,47),35,Ink,true);
        Center("残りマナ",Box(1295,454,90,28),15);

        Piece[] board=scene switch{0=>[],1=>middle,_=>[..middle,..wings]};
        int radius=board.Length==0?0:board.Max(p=>Math.Abs(p.Column))+1;
        float zoom=Math.Min(0.94f,7f/(radius*2+1));
        Rect2 Slot(int col,int lane)=>Box(720+(128*col-50)*zoom,
            450+Math.Sign(lane)*Math.Max(0,24-32*zoom)+(Math.Sign(lane)*(87+124*(Math.Abs(lane)-1))-55)*zoom,100*zoom,110*zoom);
        foreach(var piece in board){
            var r=Slot(piece.Column,piece.Lane);
            var c=samples[piece.Art];
            Face(c,r,piece.Lane<0?Red:Blue,zoom);
            if(!menu&&Hot(r))inspect=c;
        }
        var items=hand;
        if(selected>=0&&!items[selected].Spell){
            for(int i=-radius;i<=radius;i++)for(int j=1;j<=2;j++){
                if(board.Any(p=>p.Column==i&&p.Lane==j))continue;
                var r=Slot(i,j);
                Fill(r,Hot(r)?"ffe39988":"ffdf903d");Edge(r,"ffe7a0",2);
                Center(j==1?"前衛":"後衛",r,(int)(17*zoom));
            }
        }
        for(int i=0;i<items.Length;i++){
            int index=i;
            var r=Box(720-items.Length*74+6+i*148,727,136,161);
            var c=items[i];
            bool hover=Hot(r)&&!menu;
            if(hover)inspect=c;
            if(hover||i==selected)r.Position-=new Vector2(0,10);
            Face(c,r,i==selected?"fffac5":Gold);
            if(c.Cost>mana)Fill(r,"14100e6e");
            else Hit(r,()=>{selected=selected==index?-1:index;inspect=c;});
        }
        if(inspect!=null)Detail(inspect,36,267);
        if(!menu)return;
        hits.Clear();
        Fill(Box(0,0,1440,900),"080603af");
        var panel=Box(520,240,400,420);
        Fill(panel,"211c18");Edge(panel,Gold);
        string[] options=["初手","中盤","広い戦線","TOPへ戻る","閉じる"];
        for(int i=0;i<options.Length;i++){
            int choice=i;
            Button(Box(558,280+i*70,324,52),options[i],()=>{
                menu=false;
                if(choice==3)SetPage(Page.Home);
                if(choice<3){scene=choice;selected=-1;inspect=null;}
            });
        }
    }
}
