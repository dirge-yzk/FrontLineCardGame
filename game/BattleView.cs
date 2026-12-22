using Godot;
using FrontLine.Core.Ai;
using FrontLine.Core.Cards;
using FrontLine.Core.Engine;
using ECard = FrontLine.Core.Cards.Card;

// ルールの解決は GameSession に任せ、操作とイベントの再生は画面側で行う。
public partial class Main
{
    int selected=-1;
    const float FrontY=366;
    const float FrontLeft=255;
    static readonly Rect2 PhaseBox=Box(1210,24,200,60);
    static readonly Vector2 ManaCenter=new(1340,FrontY);
    const float ManaDropRadius=86;
    bool CanDropMana=>Dragging&&session!.CanCharge;
    bool OverMana=>CanDropMana&&pointer.DistanceTo(ManaCenter)<=ManaDropRadius;
    const int HandWindow=6;
    int handStart;
    bool menu;
    Card? inspect;
    GameSession? session;
    GameView? view;
    string message="";
    const int LogRows=6,LogLineHeight=24,LogFontSize=15,LogPadding=12;
    static readonly Rect2 LogPanel=Box(1024,FrontY+104,310,LogRows*LogLineHeight+2*LogPadding);
    static readonly float BoardHalfWidth=LogPanel.Position.X-720-14;
    readonly List<string> log=[];
    readonly Dictionary<int,string> unitNames=[];
    // 喰札鬼など：置き場所を選んだ後、捨てる手札を選ぶ
    Target? pendingTarget;
    readonly List<int> discards=[];
    const int Human=0, Npc=1;

    Card CardOf(ECard e)=>byNo[e.No];

    void Art(Card card,Rect2 rect,float opacity=1){
        int index=RevisedArt.GetValueOrDefault(card.No,card.Art);
        if(index<1||index>277){
            DrawRect(rect,new Color(.16f,.13f,.1f,opacity));
            Center($"No.{Math.Abs(index)}",rect,14,Gold);
            return;
        }
        // Each atlas has its own grid size.
        var (sheetIndex,columns,tile)=index switch {
            <=96=>((index-1)/16,4,(index-1)%16),
            <=100=>(6,2,index-97),
            <=116=>(7,4,index-101),
            117=>(8,1,0),
            <=126=>(9,3,index-118),
            <=135=>(10,3,index-127),
            <=167=>(11+(index-136)/16,4,(index-136)%16),
            168=>(13,1,0),
            <=200=>(14+(index-169)/16,4,(index-169)%16),
            <=218=>(16+(index-201)/9,3,(index-201)%9),
            <=222=>(18,2,index-219),
            223=>(20,2,3), // 突風の修正版
            229=>(21,2,0), // 双螺旋
            240=>(21,2,1), // 螺旋
            236=>(21,2,2), // 森の狩人
            <=238=>(19,4,index-223),
            <=241=>(20,2,index-239),
            <=257=>(22,4,index-242),
            <=260=>(23,2,index-258),
            <=276=>(24,4,index-261),
            _=>(25,1,0)
        };
        var sheet=sheets[sheetIndex];
        var size=sheet.GetWidth()/(float)columns;
        var src=Box(tile%columns*size+3,tile/columns*size+3,size-6,size-6);
        DrawTextureRectRegion(sheet,rect,src,new Color(1,1,1,opacity));
    }
    static Rect2 CostRect(Rect2 card,float scale,bool onBoard){
        float side=(onBoard?28:32)*scale;
        return new Rect2(card.Position+Vector2.One*(4*scale),Vector2.One*side);
    }

    void Face(Card card,Rect2 r,string border,float scale=1,int? cost=null,UnitView? unit=null)
    {
        Fill(new Rect2(r.Position+new Vector2(2,4),r.Size),"140b07aa");
        Art(card,r);
        float band=34*scale;
        var strip=Box(r.Position.X,r.End.Y-band,r.Size.X,band);
        Fill(strip,"0d0b09e8");
        Edge(r,border,2);
        var badge=CostRect(r,scale,unit!=null);
        DrawCircle(badge.GetCenter(),badge.Size.X/2,C("194866"));
        DrawCircle(badge.GetCenter(),badge.Size.X/2,C(Blue),false,1.5f*scale,true);
        int paid=cost??card.Cost;
        Center(paid.ToString(),badge,Math.Max(1,(int)(21*scale)),paid>card.Cost?"ff9d8a":Ink,true);
        float pad=card.Spell?4:26*scale;
        var nr=strip.GrowIndividual(-pad,0,-pad,0);
        Center(card.Name,nr,(int)Math.Min(18*scale,nr.Size.X/card.Name.Length));
        if(card.Spell)return;
        int atk=unit?.Atk??card.Atk,hp=Math.Max(0,unit?.Hp??card.Hp);
        Center(atk.ToString(),Box(strip.Position.X,strip.Position.Y,pad,band),(int)(22*scale),atk>card.Atk?"9dff8a":"ffcd79",true);
        Center(hp.ToString(),Box(strip.End.X-pad,strip.Position.Y,pad,band),(int)(22*scale),unit!=null&&hp<unit.MaxHp?Red:Blue,true);
    }

    // Include keywords granted by spells and those of units summoned by this card.
    // 説明欄の一覧はエンジンの KeywordHelp（【維持コスト:X】【再生:X】【能力なし】も含む）
    static IEnumerable<(Keyword Flag,string Name,string Description)> HelpFor(Card c)=>KeywordHelp.For(c.E);

    void Detail(Card c,float x,float y){
        var help=HelpFor(c).Select(k=>(k.Name,k.Description,Height:EffectHeight(k.Description,15))).ToArray();
        var effect=c.DetailEffect;
        float body=EffectHeight(effect,16)+50;
        float total=body+help.Sum(k=>k.Height+34);
        float artHeight=page==Page.Battle?Math.Min(232,530-total):232;
        if(page==Page.Battle)y=Math.Min(y,744-total-artHeight);
        float scale=artHeight/232;
        Face(c,Box(x+99*(1-scale),y,198*scale,artHeight),Gold,scale);
        float top=y+artHeight;
        Fill(Box(x,top,198,total),"181410ef");
        Center(c.Spell?"スペル":c.Vanilla?"通常ユニット":"ユニット",Box(x,top+3,198,30),17,Gold);
        DrawEffect(effect,x+10,top+36,16);
        top+=body;
        foreach(var item in help){
            Fill(Box(x+10,top,DetailWidth,1),"735838");
            Center(item.Name,Box(x,top+1,198,25),16,Gold);
            DrawEffect(item.Description,x+10,top+26,15);
            top+=item.Height+34;
        }
    }

    void NewGame(ulong seed,bool usePreview=false){
        ResetPlayback();
        handStart=0;
        var rng=new Rng(seed);
        List<ECard> Deal(int player)=>matchDecks[player]<0&&!usePreview?RandomDeck(rng):BuildDeck(player);
        var mine=Deal(Human);
        var opponent=Deal(Npc);
        var game=new Game(Rules.Current,mine,opponent,[new SearchAi(),new SearchAi{W=AiWeights.Npc}],rng); // NPC は勝ち切り・負け筋の読みつき
        session=new GameSession(game,Human);
        log.Clear();unitNames.Clear();
        message="";selected=-1;inspect=null;pendingTarget=null;discards.Clear();
        session.Advance();
        Refresh();
    }

    // ランダムなデッキ：22〜26枚。コストの帯ごとに枚数を決めてから、帯の中でランダムに選ぶ（手札が重すぎて何も出せない、を避ける）
    // 帯の割合：1〜2コスト 30%、3〜4コスト 36%、5〜6コスト 22%、7コスト以上 12%。スペルは全体の 40% まで（残りはユニット）
    // （シミュレーターの Deck.Random はカードの価値を測る土台なので、こちらだけを変えている）
    static readonly (int Lo,int Hi,double Share)[] CostBands=[(0,2,0.30),(3,4,0.36),(5,6,0.22),(7,99,0.12)];
    static List<ECard> RandomDeck(Rng rng){
        int size=rng.Range(22,26);
        int spellCap=(int)(size*0.4);
        var count=new Dictionary<ECard,int>();
        var deck=new List<ECard>();
        int spells=0;
        bool TryAdd(ECard c){
            if(count.GetValueOrDefault(c)>=c.MaxCopies)return false;
            if(c.IsSpell&&spells>=spellCap)return false;
            count[c]=count.GetValueOrDefault(c)+1;
            deck.Add(c);
            if(c.IsSpell)spells++;
            return true;
        }
        int filled=0;
        for(int b=0;b<CostBands.Length;b++){
            var (lo,hi,share)=CostBands[b];
            int want=b==CostBands.Length-1?size-filled:(int)Math.Round(size*share);
            var pool=CardPool.All.Where(c=>c.Cost>=lo&&c.Cost<=hi).ToList();
            int got=0;
            for(int tries=0;got<want&&tries<500;tries++)
                if(TryAdd(rng.Choice(pool)))got++;
            filled+=got;
        }
        for(int tries=0;deck.Count<size&&tries<1000;tries++) // 帯で埋まらなかった分は、プール全体から
            TryAdd(rng.Choice(CardPool.All));
        return deck;
    }

    void Refresh(bool humanPlay=false){
        if(humanPlay)ResetPlayback();
        foreach(var e in session!.TakeEvents()){
            Log(e);
            if(humanPlay)ShowPlayDamage(e);
        }
        view=session.View();
        ClampHand();
        hits.Clear();
        QueueRedraw();
    }

    string Who(int p)=>p==Human?"あなた":"NPC";
    string UnitName(int id)=>unitNames.GetValueOrDefault(id,"ユニット");
    void AddLog(string text){
        log.AddRange(WrapLines(text,LogFontSize,LogPanel.Size.X-2*LogPadding));
        if(log.Count>LogRows)log.RemoveRange(0,log.Count-LogRows);
    }

    void DrawLog(){
        Fill(LogPanel,"000000da");
        var area=LogPanel.Grow(-LogPadding);
        for(int i=0;i<log.Count;i++){
            var line=Box(area.Position.X,area.Position.Y+i*LogLineHeight,area.Size.X,LogLineHeight);
            Text(log[i],line,LogFontSize,Ink);
        }
    }

    void Log(GameEvent e){
        switch(e){
            case TurnStarted t:
                AddLog($"― 第{t.Turn}ターン（{Who(t.Player)}）マナ {t.Mana}");
                break;
            case UnitAppeared u: unitNames[u.UnitId]=u.Card.Name;break;
            case CardPlayed c: AddLog($"{Who(c.Player)}：{c.Card.Name} をプレイ");break;
            case CardDiscarded d: AddLog($"{Who(d.Player)}：{d.Card.Name} を捨てた");break;
            case UnitDestroyed d: AddLog($"{UnitName(d.UnitId)} が{(d.ToHand?"手札に戻った":"破壊された")}");break;
            case FaceDamaged f: AddLog($"{Who(f.Player)} {DamageText(f.Amount)}（残り {f.Life}）");break;
            case FaceHealed f: AddLog($"{Who(f.Player)} ライフを{f.Amount}回復（{f.Life}）");break;
            case CardCopied c: AddLog($"{Who(c.Player)}：{c.Card.Name}を手札に加えた");break;
            case CountersChanged cc: AddLog($"{Who(cc.Player)}の設置：カウンター{cc.Count}個");break;
            case DeckChanged dc: AddLog($"{Who(dc.Player)}：山札が{dc.Count}枚になった");break;
            case DeckedOutEvent d: AddLog($"{Who(d.Player)}：山札切れ");break;
            case ManaCharged m: AddLog($"{Who(m.Player)}：{m.Card.Name} でマナチャージ（+{m.Card.ChargeMana}）");break;
            case GameOver g: AddLog(g.Winner<0?"引き分け":$"{Who(g.Winner)}の勝ち");break;
        }
    }

    // 盤面の場所：自分（人）は下、相手は上。lane は 1=自分の前衛、2=自分の後衛、-1=相手の前衛、-2=相手の後衛
    static int Lane(Pos p)=>(p.Player==Human?1:-1)*(p.Row==Row.Front?1:2);

    // 手札 i の合法な対象を、盤面のどこに出すか（ユニットは自分の場所、スペルは対象のユニットのいる側）
    IEnumerable<(Target T,int Col,int Lane)> TargetSlots(int i){
        var card=session!.HandCard(i);
        foreach(var t in session.TargetsFor(i)){
            if(t.Kind==TargetKind.None){yield return (t,0,0);continue;}
            if(t.Kind==TargetKind.Column){yield return (t,t.Col,-1);continue;}
            if(t.Kind==TargetKind.Spell){yield return (t,t.Col,SpellLane);continue;} // 場のスペル（複製）。Col は場のスペルの番号
            bool enemy=card.IsSpell&&card.Spell!.Target is TargetRule.EnemyUnit or TargetRule.EnemyUnitOrFace
                or TargetRule.EnemyKeywordUnit or TargetRule.EnemyFrontFacingEmpty or TargetRule.EnemyUnitOrNone
                or TargetRule.EnemyFrontWithEmptyRear;
            yield return (t,t.Col,(enemy?-1:1)*(t.Row==Row.Front?1:2));
        }
    }

    bool Dragging=>page==Page.Battle&&selected>=0&&pendingTarget is null;
    int HandEnd=>Math.Min(handStart+HandWindow,view!.Hand.Count);
    void ClampHand()=>handStart=Math.Clamp(handStart,0,Math.Max(0,view!.Hand.Count-HandWindow));
    void ScrollHand(int step){
        if(menu||Dragging||view is null||view.IsOver)return;
        handStart+=step;
        ClampHand();
    }
    Rect2 HandRect(int index){
        int visible=HandEnd-handStart;
        return Box(720+(index-handStart-(visible-1)/2f)*148-68,727,136,161);
    }
    int HoveredHandIndex(){
        if(page!=Page.Battle||menu||Playing||view is null||view.IsOver||view.CurrentPlayer!=Human)return -1;
        for(int i=handStart;i<HandEnd;i++)
            if(Hot(HandRect(i).GrowIndividual(0,10,0,0)))return i;
        return -1;
    }
    static readonly Rect2 CastArea=Box(260,116,920,500);
    Rect2 DragRect(){
        var size=new Vector2(82,94)*Math.Min(1f,boardZoom/.94f);
        return new Rect2(pointer-size/2,size);
    }

    void DrawDrag(Card card){
        if(OverMana)return; // チャージ後のマナ表示をカードで隠さない
        var ghost=DragRect();
        var target=drops.FirstOrDefault(d=>Hot(d.Area));
        bool valid=target.Area.HasArea();
        bool aiming=valid&&target.Target.Kind!=TargetKind.None;
        // Preserve the cursor anchor even at screen edges. Keep portraits and HP readable.
        if(ghost.Intersects(ProfileArea(Npc))||ghost.Intersects(ProfileArea(Human)))return;
        float opacity = aiming ? (card.Spell ? 0.18f : 0.63f) : 0.88f;
        Art(card,ghost,opacity);
        if(!aiming||!card.Spell)Edge(ghost,valid?"baffcc":Gold,2);
        if(aiming)Edge(target.Area.Grow(2),"baffcc",3);
    }
    readonly List<(Target Target,Rect2 Area)> drops=[];
    float boardMid,boardZoom;

    Rect2 Slot(int col,int lane){
        var center=new Vector2(720+128*(col-boardMid)*boardZoom,
            FrontY+Math.Sign(lane)*(Math.Max(0,24-32*boardZoom)+(87+124*(Math.Abs(lane)-1))*boardZoom));
        var size=Vector2.One*(110*boardZoom);
        return new Rect2(center-size/2,size);
    }

    // 盤面とドロップ判定は同じ座標を使い、描画を待たずに離しても判定できるようにする。
    void LayoutBoard(){
        drops.Clear();
        var targets=Dragging?TargetSlots(selected).ToArray():[];
        var cols=view!.Units.Select(u=>u.Pos.Col).Concat(arrows.Select(a=>a.From.Col))
            .Concat(hitPositions.Values.Select(pos=>pos.Col))
            .Concat(targets.Where(t=>t.Lane!=0&&t.Lane!=SpellLane).Select(t=>t.Col)).DefaultIfEmpty(0).ToArray();
        boardMid=(cols.Min()+cols.Max())/2f;
        // 両端のユニットと配置候補がログの下に隠れないようにする。
        float halfWidth=128*(cols.Max()-boardMid)+55;
        boardZoom=Math.Min(view.Spells.Count>0?.71f:.90f,BoardHalfWidth/halfWidth);
        foreach(var t in targets){
            var area=t.T.Kind switch{
                TargetKind.None=>CastArea,
                TargetKind.Column=>Slot(t.Col,-2).Merge(Slot(t.Col,2)),
                TargetKind.Spell=>SpellRectAt(t.Col),
                _=>Slot(t.Col,t.Lane)
            };
            drops.Add((t.T,area));
        }
    }

    void BeginDrag(int i){
        if(view is null||menu||Playing||pendingTarget is not null||i<0||i>=view.Hand.Count)return;
        if(!session!.CanCharge&&!session.CanPlay(i))return;
        selected=i;
        inspect=CardOf(view.Hand[i]);
        message="";
        LayoutBoard();
    }

    void DropCard(){
        if(OverMana){
            var result=session!.Charge(selected);
            Cancel();
            if(!result.Ok)message=result.Error??"";
            Refresh(humanPlay:result.Ok);
            return;
        }
        foreach(var drop in drops){
            if(!Hot(drop.Area))continue;
            PickTarget(drop.Target);
            return;
        }
        Cancel();
    }

    void PickTarget(Target t){
        int need=session!.DiscardsRequired(selected);
        if(need>0){
            pendingTarget=t;discards.Clear();
            message=$"捨てる手札を {need} 枚選ぶ（右クリックでやめる）";
            return;
        }
        Commit(t,null);
    }

    void Commit(Target t,IReadOnlyList<int>? toDiscard){
        var r=session!.Play(selected,t,toDiscard);
        message=r.Ok?"":r.Error??"";
        selected=-1;pendingTarget=null;discards.Clear();
        Refresh(humanPlay:r.Ok);
    }

    void ToggleDiscard(int i){
        if(i==selected)return;
        if(!discards.Remove(i))discards.Add(i);
        if(discards.Count==session!.DiscardsRequired(selected))Commit(pendingTarget!.Value,[..discards]);
    }

    void Cancel(){
        selected=-1;pendingTarget=null;discards.Clear();message="";
        drops.Clear();
    }

    void EndPlay(){
        if(view is null||view.IsOver||Playing||selected>=0||session?.Phase!=SessionPhase.HumanPlay)return;
        Cancel();
        inspect=null;
        session.EndPlay();
        StartPlayback();
    }

    static Vector2 ProfileCenter(int p)=>new(720,p==Human?666:60);
    static Rect2 ProfileArea(int p)=>Box(538,ProfileCenter(p).Y-43,364,86);

    void Profile(int p){
        bool enemy=p==Npc, hurt=faceLoss[p]>0;
        var center=ProfileCenter(p);
        var y=center.Y;
        var color=enemy?Red:Blue;
        Fill(Box(550,y-31,340,62),"130e0be0");
        DrawCircle(center,42,C("130e0b"));
        var points=new Vector2[64];
        var uv=new Vector2[64];
        for(int i=0;i<points.Length;i++){
            var direction=Vector2.FromAngle(Mathf.Tau*i/points.Length);
            points[i]=center+direction*38;
            uv[i]=((enemy?new Vector2(3.5f,2.5f):new Vector2(.5f,3.5f))+direction*0.48f)/4f;
        }
        DrawColoredPolygon(points,Colors.White,uv,sheets[4]);
        DrawCircle(center,38,C(hurt?"ff644a":color),false,hurt?4:2,true);
        Text(Who(p),Box(770,y-29,110,24),17,color);
        int guard=view!.Spells.Where(s=>s.Owner==p).Sum(s=>s.Card.Spell!.Shield); // 結界の【装甲】（受けるダメージの軽減）
        if(guard>0)Text($"装甲 {guard}",Box(831,y-29,58,24),14,Gold);
        var hpColor=view.Life[p]<session!.Game.Rules.Life?Red:Blue;
        Text("♥ "+Math.Max(0,view.Life[p]),Box(768,y-7,120,38),29,hpColor);
        Center($"山札  {view.DeckCount[p]}",Box(550,y-25,126,25),16);
        Center($"手札  {view.HandCount[p]}",Box(550,y,126,25),16);
    }

    Rect2 SpellRect(int owner,int index,int count){
        float pitch=Math.Min(114,2*BoardHalfWidth/count);
        float width=pitch-Math.Min(8,pitch*.1f);
        float x=720+(index-(count-1)/2f)*pitch;
        float y=owner==Human?Slot(0,2).End.Y+10:Slot(0,-2).Position.Y-48;
        return Box(x-width/2,y,width,38);
    }

    const int SpellLane=99;
    // 場のスペルの index 番目（ゲームの並び）を描く場所
    Rect2 SpellRectAt(int index){
        var s=view!.Spells[index];
        var mine=view.Spells.Where(x=>x.Owner==s.Owner).ToList();
        int i=view.Spells.Take(index).Count(x=>x.Owner==s.Owner);
        return SpellRect(s.Owner,i,mine.Count);
    }

    void DrawSpells(bool myTurn){
        foreach(var row in view!.Spells.GroupBy(s=>s.Owner)){
            int i=0,count=row.Count();
            foreach(var spell in row){
                var r=SpellRect(row.Key,i++,count);
                var card=CardOf(spell.Card);
                bool hover=!menu&&myTurn&&!Dragging&&Hot(r);
                Fill(r,"17130ff2");
                float side=Math.Min(36,r.Size.X-2);
                Art(card,Box(r.Position.X+1,r.GetCenter().Y-side/2,side,side));
                if(r.Size.X>=74)
                    Center(card.Name,r.GrowIndividual(-38,0,-2,0),(int)Math.Min(17,(r.Size.X-40)/card.Name.Length));
                if(spell.Card.Spell!.Persistent&&view.Counters[row.Key]>0){ // 設置の上のカウンターの数
                    var badge=Box(r.End.X-26,r.Position.Y-12,28,22);
                    Fill(badge,"17130ff2");
                    Edge(badge,Gold,1);
                    Center(view.Counters[row.Key].ToString(),badge,15,Gold);
                }
                Edge(r,hover?Gold:row.Key==Human?Blue:Red,hover?2:1);
                if(hover)inspect=card;
            }
        }
    }

    void DrawDropArea(Rect2 r,bool freeCast=false){
        Fill(r,freeCast?"ffdf9010":Hot(r)?"ffe39930":"ffdf9030");
        Edge(r,Hot(r)?"fffbea":"ffe7a0",2);
    }

    void DrawPhaseBox(bool myTurn){
        if(!myTurn&&!Playing)return;
        bool enabled=myTurn&&selected<0&&!menu;
        Fill(PhaseBox,!enabled?"481e17":Hot(PhaseBox)?"8f3a26":"762e1e");
        Edge(PhaseBox,enabled?Gold:"997255",2);
        if(enabled)Hit(PhaseBox,EndPlay);
        if(!Playing){
            Center(enabled?"戦闘フェイズへ　▶":"戦闘フェイズへ",PhaseBox,20);
        }else if(banner==""){
            Center(PlaybackPhase,PhaseBox,20);
        }else{
            Center(PlaybackPhase,PhaseBox.GrowIndividual(0,0,0,-26),19);
            int size=15;
            while(size>10&&LineWidth(banner,size)>PhaseBox.Size.X-16)size--;
            Center(banner,PhaseBox.GrowIndividual(0,-31,0,-3),size,Gold);
        }
    }

    void Battle(){
        if(session is null)NewGame((ulong)System.Environment.TickCount64);
        var v=view!;
        DrawTextureRect(ground,Box(0,0,1440,900),false);
        for(int i=0;i<450;i++){
            var tint=C("140f0c");
            tint.A=0.19f+0.62f*Mathf.Pow(1-i/450f,2.5f);
            DrawRect(Box(0,i,1440,1),tint);
            DrawRect(Box(0,899-i,1440,1),tint);
        }
        Profile(Npc);Profile(Human);
        Button(Box(32,28,150,46),"☰　メニュー",()=>{Cancel();menu=true;});
        bool myTurn=!Playing&&!v.IsOver&&v.CurrentPlayer==Human;
        DrawPhaseBox(myTurn);
        bool charge=CanDropMana,over=OverMana;
        Fill(Box(FrontLeft,FrontY-1,ManaCenter.X-FrontLeft-(charge?ManaDropRadius:0),2),Ink);
        foreach(int side in new[]{-1,1})
            DrawColoredPolygon([new(710,FrontY+side*17),new(730,FrontY+side*17),new(720,FrontY+side)],C(Ink));
        if(charge){
            DrawCircle(ManaCenter,ManaDropRadius,C(over?"baffcc30":"ffdf9030"));
            DrawCircle(ManaCenter,ManaDropRadius,C(over?"baffcc":"ffe7a0"),false,over?3:2,true);
        }
        DrawCircle(ManaCenter,45,C(over?"23614d":"1c4359"));
        DrawCircle(ManaCenter,45,C(over?"baffcc":Blue),false,2,true);
        Center((v.Mana+(over?1:0)).ToString(),Box(1295,FrontY-39,90,47),35,Ink,true);
        Center(over?"+1":v.CurrentPlayer==Npc?"NPCマナ":"残りマナ",Box(1295,FrontY+4,90,28),15);

        LayoutBoard();
        DrawSpells(myTurn);
        float zoom=boardZoom;
        foreach(var u in v.Units){
            var r=UnitRect(u);
            var c=CardOf(u.Card);
            Face(c,r,u.Owner==Npc?Red:Blue,zoom,unit:u);
            if(u.Hp<=0)Fill(r,"160a0866");
            if(!menu&&myTurn&&!Dragging&&Hot(r)&&u.Hp>0)inspect=c;
        }
        foreach(var (target,r) in drops){
            bool freeCast=target.Kind==TargetKind.None;
            DrawDropArea(r,freeCast);
            if(freeCast)Center("戦場で離して発動",Box(230,36,300,40),20,Ink);
            else if(!v.Hand[selected].IsSpell)Center(target.Row==Row.Front?"前衛":"後衛",r,(int)(17*zoom));
        }

        var hand=v.Hand;
        ClampHand();
        if(hand.Count>HandWindow){
            Center($"{handStart+1}–{HandEnd} / {hand.Count}",Box(1190,785,174,38),18,Gold);
            if(handStart>0)Button(Box(1190,826,76,40),"←",()=>ScrollHand(-1));
            if(HandEnd<hand.Count)Button(Box(1288,826,76,40),"→",()=>ScrollHand(1));
        }
        int hovered=HoveredHandIndex();
        for(int i=handStart;i<HandEnd;i++){
            var r=HandRect(i);
            var c=CardOf(hand[i]);
            bool hover=hovered==i&&(!Dragging||selected==i);
            if(hover)inspect=c;
            bool lifted=hover||i==selected||discards.Contains(i);
            if(lifted)r.Position-=new Vector2(0,10);
            // 今払うコスト（蛮族などで変わる）。再生の途中で手札がずれている間は、書かれたコスト
            var now=session!.Game.Hand[Human];
            Face(c,r,i==selected?"fffac5":discards.Contains(i)?Red:Gold,1,i<now.Count&&ReferenceEquals(now[i],hand[i])?session.CostOf(i):null);
            if(i==selected&&Dragging)Fill(r,"14100e99");
            else if(pendingTarget is null&&(!myTurn||!session!.CanPlay(i)))Fill(r,"14100e6e");
        }

        DrawLog();
        if(message!="")Center(message,Box(190,30,350,46),16,Gold);
        if(Playing||damageTime>0)DrawPlayback();
        if(Dragging)DrawDrag(CardOf(hand[selected]));
        if(inspect!=null)Detail(inspect,36,267);

        if(v.IsOver){
            hits.Clear();
            Fill(Box(0,0,1440,900),"080603af");
            Center(v.Winner<0?"引き分け":v.Winner==Human?"勝利":"敗北",Box(0,330,1440,90),64,v.Winner==Human?Gold:Red,true);
            Button(Box(558,460,324,52),"もう一度",()=>NewGame((ulong)System.Environment.TickCount64));
            Button(Box(558,530,324,52),"TOPへ戻る",()=>SetPage(Page.Home));
            return;
        }
        if(!menu)return;
        hits.Clear();
        Fill(Box(0,0,1440,900),"080603af");
        var panel=Box(520,275,400,350);
        Fill(panel,"211c18");Edge(panel,Gold);
        string[] options=["Rule","新しい対戦","TOPへ戻る","閉じる"];
        for(int i=0;i<options.Length;i++){
            int choice=i;
            Button(Box(558,319+i*70,324,52),options[i],()=>{
                menu=false;
                if(choice==0)OpenRules();
                if(choice==1)SetPage(Page.MatchSetup);
                if(choice==2)SetPage(Page.Home);
            });
        }
    }

    // 確認用：人の手番を、出せる最初のカードを最初の対象に出す形で自動で進める（--preview の画面の書き出しで使う）
    void AutoTurn(){
        if(view is null||view.IsOver)return;
        for(int guard=0;guard<10;guard++){
            int i=Enumerable.Range(0,session!.View().Hand.Count).FirstOrDefault(session.CanPlay,-1);
            if(i<0)break;
            var t=session.TargetsFor(i)[0];
            int need=session.DiscardsRequired(i);
            var d=Enumerable.Range(0,session.View().Hand.Count).Where(k=>k!=i).Take(need).ToList();
            if(!session.Play(i,t,d).Ok)break;
        }
        session!.EndPlay();
        Refresh();
    }
}
