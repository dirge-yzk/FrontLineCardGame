using Godot;
using FrontLine.Core.Ai;
using FrontLine.Core.Engine;

// Repeatable interaction checks for the actual Godot view, without a separate rules simulator.
public partial class Main
{
    void CheckPlay()
    {
        static void Check(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
        }
        Game Setup(params int[] numbers){
            ResetPlayback();
            SetPage(Page.Battle);
            var g=Game.Empty(Rules.Current with {FirstTurnMana=6,DrawPerTurn=0},[new SearchAi(),new SearchAi()],new Rng(123));
            session=new GameSession(g,Human);
            g.Hand[Human].AddRange(numbers.Select(n=>byNo[n].E));
            g.Hand[Npc].Add(byNo[2].E);
            session.Advance();
            Refresh();
            return g;
        }
        void Release(Vector2 point){
            using var move=new InputEventMouseMotion{Position=point};
            _GuiInput(move);
            Check(Dragging&&DragRect().GetCenter().IsEqualApprox(point),"cursor and drag center");
            using var mouse=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=false,Position=point};
            _GuiInput(mouse);
        }
        void Press(MouseButton button,Vector2 point){
            using var mouse=new InputEventMouseButton{ButtonIndex=button,Pressed=true,Position=point};
            _GuiInput(mouse);
        }
        try{
            using var esc=new InputEventKey{Pressed=true,Keycode=Key.Escape};
            SetPage(Page.Home);
            OpenRules();
            _UnhandledKeyInput(esc);
            Check(page==Page.Home,"rules return home");
            var g=Setup(2,59,61,62);
            BeginDrag(0);
            Check(drops.Count==2,"opening target count");
            Release(new(10,10));
            Check(g.Hand[0].Count==4&&session!.Mana==6,"invalid drop");
            BeginDrag(0);
            Release(Slot(0,1).GetCenter());
            Check(g.UnitCount()==1,"placement");
            BeginDrag(1);
            Check(drops.Count==1,"buff target");
            Release(Slot(0,1).GetCenter());
            Check(g.Spells.Count==1,"buff");
            LayoutBoard();
            foreach(int count in new[]{1,3,10,30}){
                var first=SpellRect(Human,0,count);
                var last=SpellRect(Human,count-1,count);
                var enemy=SpellRect(Npc,0,count);
                Check(first.Position.Y>Slot(0,2).End.Y&&first.End.Y<HandRect(0).Position.Y-10,"spell row above hand");
                Check(enemy.End.Y<Slot(0,-2).Position.Y&&enemy.Position.Y>153,"spell row below banner");
                Check(first.Position.X>260&&last.End.X<1100&&Mathf.IsEqualApprox(first.Position.X+last.End.X,1440),"centered spells");
                if(count>1)Check(first.End.X<SpellRect(Human,1,count).Position.X,"separate spells");
            }
            g.Put(1,Row.Front,0,new Unit(byNo[2].E,4,1,0));
            Refresh();
            BeginDrag(0);
            Release(Slot(0,1).GetCenter());
            Check(g.At(1,Row.Front,0)!.Hp==4,"wrong side");
            BeginDrag(0);
            Release(Slot(0,-1).GetCenter());
            Check(g.At(1,Row.Front,0)==null&&hitPositions.Count==1,"lethal damage location");
            Check(damageTime>0&&DamageText(damage.Values.Single())=="-4"&&DamageText(-2)=="+2","signed damage");
            _Process(2);
            Check(damage.Count==0,"damage timeout");
            g.Put(1,Row.Front,0,new Unit(byNo[2].E,1,1,0));
            Refresh();
            BeginDrag(0);
            Release(new(700,780));
            Check(g.Hand[0].Count==1,"spell cancelled over hand");
            BeginDrag(0);
            Release(new(700,450));
            _Process(10);
            Check(!Playing&&g.Hand[0].Count==0&&view!.Turn==1,"empty hand waits");
            EndPlay();
            Check(Playing&&view!.Turn==1,"battle playback");
            menu=true;_Process(8);Check(Playing&&view!.Turn==1,"pause playback");menu=false;
            double before=wait;
            OpenRules();
            _Process(8);
            Check(page==Page.Rulebook&&wait==before,"rules pause");
            _UnhandledKeyInput(esc);
            Check(page==Page.Battle&&Playing&&session!.Game==g,"rules resume");
            bool npc=false,battle=false,hit=false;
            for(int i=0;i<100&&Playing;i++){
                npc|=banner.StartsWith("NPC　");
                battle|=banner=="NPCの戦闘フェイズ";
                hit|=damage.Count>0;
                _Process(2);
            }
            Check(npc&&battle&&hit&&!Playing&&view!.Turn==3,"NPC card and combat beats");
            Setup(59);
            _Process(10);
            Check(!Playing&&view!.Turn==1,"no legal target waits");
            EndPlay();SkipPlayback();
            Check(!Playing&&view!.Turn==3,"skip");
            Setup(33,2,62);
            BeginDrag(0);
            Release(Slot(0,1).GetCenter());
            Check(pendingTarget!=null&&!Playing,"discard pending");
            ToggleDiscard(1);ToggleDiscard(2);
            _Process(10);
            Check(view!.Units.Count==1&&!Playing&&view.Turn==1,"discard complete");
            g=Setup(33,2,2,2,2,2,2,2,2,2,2,2,14);
            var left=new Vector2(350,800);
            var right=new Vector2(1090,800);
            for(int n=0;n<15;n++)Press(MouseButton.WheelDown,left);
            Check(handStart==7&&HandEnd==13&&HandRect(handStart).Position.X>265,"hand bounds and HP clearance");
            Press(MouseButton.Left,right);
            Check(selected==12,"drag last card after scrolling");
            Press(MouseButton.WheelUp,right);
            Check(handStart==7,"freeze while dragging");
            Release(Slot(0,1).GetCenter());
            Check(g.Hand[0].Count==12&&handStart==6,"clamp after playing");
            for(int n=0;n<12;n++)Press(MouseButton.WheelUp,left);
            Press(MouseButton.Left,left);
            Check(selected==0,"return to first card");
            Release(Slot(0,2).GetCenter());
            Press(MouseButton.Left,right);
            for(int n=0;n<6;n++)Press(MouseButton.WheelDown,left);
            Press(MouseButton.Left,right);
            Check(g.Hand[0].Count==9&&handStart==3&&pendingTarget==null,"discard across hand windows");
            for(ulong seed=1;seed<=20;seed++){
                NewGame(seed);
                for(int step=0;step<5000&&!view!.IsOver;step++){
                    if(Playing){_Process(2);continue;}
                    int index=Enumerable.Range(0,view.Hand.Count).FirstOrDefault(session!.CanPlay,-1);
                    if(index<0){EndPlay();continue;}
                    BeginDrag(index);
                    Release(drops[0].Area.GetCenter());
                    if(pendingTarget!=null){
                        int[] choices=Enumerable.Range(0,view.Hand.Count).Where(i=>i!=index)
                            .Take(session.DiscardsRequired(index)).ToArray();
                        foreach(int choice in choices)ToggleDiscard(choice);
                    }
                }
                Check(view!.IsOver&&!Playing&&session!.Phase==SessionPhase.Over,$"game {seed}");
            }
            GD.Print("Play checks passed");
            GetTree().Quit();
        }catch(Exception error){
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
}
