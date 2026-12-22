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
            for(int p=0;p<2;p++)g.Deck[p].AddRange(Enumerable.Repeat(byNo[2].E,5)); // 効果で引く分（山札切れは負け）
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
            Check(EffectLines(byNo[84].Effect,16).Length>1,"吸魂 wraps in detail");
            float CheckLines(string text,int size){
                var lines=EffectLines(text,size);
                Check(string.Concat(lines)==text.Replace("\n",""),$"complete detail {text}");
                Check(lines.All(line=>LineWidth(line,size)<=DetailWidth),$"detail width {text}");
                return EffectHeight(text,size);
            }
            Check(byNo[32].DetailEffect.StartsWith("【速攻】\n自分")&&!byNo[32].Effect.Contains('\n'),"detail-only keyword break");
            Check(byNo[53].DetailEffect==byNo[53].Effect&&byNo[46].DetailEffect==byNo[46].Effect,"preserve keyword groups and inline references");
            foreach(var card in byNo.Values){
                float height=CheckLines(card.DetailEffect,16)+50;
                foreach(var k in HelpFor(card)){
                    height+=CheckLines(k.Description,15)+34;
                }
                Check(height+232<=792&&height<530,$"detail height {card.Name}");
            }
            using var esc=new InputEventKey{Pressed=true,Keycode=Key.Escape};
            SetPage(Page.Home);
            OpenRules();
            _UnhandledKeyInput(esc);
            Check(page==Page.Home,"rules return home");
            SetPage(Page.MatchSetup);
            void Choose(int player,int index){
                var selector=matchSelectors[player];
                Check(selector.Visible&&selector.ItemCount==lists.Count+1&&selector.GetItemText(0)=="ランダム","deck options");
                selector.Select(index);
                selector.EmitSignal(OptionButton.SignalName.ItemSelected,index);
            }
            Choose(Human,2);
            Choose(Npc,1);
            Check(matchDecks[Human]==1&&matchDecks[Npc]==0,"independent selection");
            StartMatch();
            void CheckMatchDecks(){
                var game=session!.Game;
                foreach(int player in new[]{Human,Npc}){
                    var actual=game.Deck[player].Concat(game.Hand[player]).OrderBy(c=>c.No);
                    Check(actual.SequenceEqual(BuildDeck(player).OrderBy(c=>c.No)),"selected deck contents");
                }
            }
            Check(page==Page.Battle,"start selected game");
            CheckMatchDecks();
            NewGame(7);
            CheckMatchDecks();
            SetPage(Page.MatchSetup);
            Check(matchSelectors[Human].Selected==2&&matchSelectors[Npc].Selected==1,"restore deck choices");
            Choose(Human,0);
            Check(matchDecks[Human]==-1&&matchDecks[Npc]==0,"random player only");
            StartMatch();
            Check(deckSelect.Selected==1,"keep editor selection");
            SetPage(Page.MatchSetup);
            Check(matchSelectors[Human].Selected==0,"restore random player");
            Choose(Npc,0);
            var cpuPreview=PreviewDeck(Npc);
            var humanPreview=PreviewDeck(Human);
            MovePreview(Human,30);
            PreparePreview(Human);
            Check(matchOffsets[Human]==0&&humanPreview!=PreviewDeck(Human)&&cpuPreview==PreviewDeck(Npc),"independent reroll");
            StartMatch();
            CheckMatchDecks();
            Check(ManaBreakdown(new TurnStarted(2,1,9){FieldMana=4},Rules.Current)=="場 4 + 3 +2","mana bonus");
            Check(byNo.Values.Where(c=>c.E.Set==3).Select(c=>c.Art).Order().SequenceEqual(Enumerable.Range(101,17)),"third set art");
            Check(byNo.Values.Where(c=>c.E.Set==4).Select(c=>c.Art).Order().SequenceEqual(Enumerable.Range(118,18)),"fourth set art");
            Check(byNo.Values.Where(c=>c.E.Set==5&&c.No is not (196 or 242)).OrderBy(c=>c.No).Select(c=>c.Art).SequenceEqual(Enumerable.Range(136,16).Where(a=>a!=138)),"fifth set art without market");
            Check(cards.All(c=>c.No is not (143 or 146)),"fourth set tokens cannot be drafted");
            Check(byNo.Values.Count(c=>c.E.Set==6&&!c.Token)==16&&cards.All(c=>c.No!=194),"sixth set cards without mirror image");
            SetPage(Page.Deck);
            Check(PackLabel(cardSets[setIndex])=="全て"&&cards.All(InPack),"all playable cards");
            ChangeSet(-1);
            Check(cardSets[setIndex]==8&&cards.Count(InPack)==VisibleCards,"eighth set in deck editor");
            ChangeSet(-1);
            Check(cardSets[setIndex]==7&&cards.Count(InPack)==VisibleCards,"seventh set in deck editor");
            ChangeSet(-1);
            Check(cardSets[setIndex]==6&&cards.Count(InPack)==VisibleCards,"sixth set in deck editor");
            ChangeSet(-1);
            Check(cardSets[setIndex]==5&&cards.Count(InPack)==VisibleCards,"fifth set in deck editor");
            ChangeSet(-1);
            Check(cardSets[setIndex]==4&&cards.Count(InPack)==VisibleCards,"fourth set in deck editor");
            Check(252+VisibleCards*CardRowHeight<=880,"16 cards fit");
            var herder=byNo[121];
            int previous=picks.GetValueOrDefault(herder);
            Adjust(herder,1);
            Check(picks[herder]==previous+1,"add fourth set card");
            Adjust(herder,-1);
            Check(picks.GetValueOrDefault(herder)==previous,"remove fourth set card");
            ChangeSet(5);
            Check(setIndex==0,"wrap to all sets");
            Check(cards.All(c=>c.No!=111),"seraph cannot be drafted");
            int[] Contents(int p)=>session!.Game.Deck[p].Concat(session.Game.Hand[p]).Select(c=>c.No).Order().ToArray();
            NewGame(7);
            var firstDeck=Contents(Human);
            Check(firstDeck.Length is >=20 and <=30&&!firstDeck.SequenceEqual(Contents(Npc)),"independent random decks");
            NewGame(8);
            Check(!firstDeck.SequenceEqual(Contents(Human)),"random rematch");
            Check(HelpFor(byNo[53]).Count()==3&&!HelpFor(byNo[24]).Any()&&HelpFor(byNo[2]).Single().Name=="装甲","keyword count"); // 英雄は能力の語なし、針鼠は【装甲:1】
            foreach(var card in cards.Where(c=>c.Text.Contains("【側面攻撃】")))
                Check(HelpFor(card).Count(k=>k.Name=="側面攻撃")==1,$"flank help {card.Name}");
            Check(HelpFor(byNo[125]).Count()==2&&HelpFor(byNo[130]).Count()==2,"flank with shooting or trample");
            Check(HelpFor(byNo[95]).Single().Name=="道連れ"&&HelpFor(byNo[97]).Single().Name=="先制攻撃","granted keywords");
            matchDecks[Human]=0;
            deckSelect.Select(0);
            var g=Setup(2,59,61,62);
            BeginDrag(0);
            Check(drops.Count==1,"opening target count"); // 空の盤面では列0の前衛だけ（後衛の制限 2026-12-21）
            Release(new(10,10));
            Check(g.Hand[0].Count==4&&session!.Mana==6,"invalid drop");
            BeginDrag(0);
            Release(Slot(0,1).GetCenter());
            Check(g.UnitCount()==1,"placement");
            BeginDrag(1);
            Check(drops.Count==1,"buff target");
            Release(Slot(0,1).GetCenter());
            Check(g.Spells.Count==1&&g.Hand[0].Count==3,"buff");
            g.Hand[0].RemoveAt(2); // 鼓舞で引いた1枚を除く（この後の手札の枚数の確認を変えないため）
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
            g.Put(1,Row.Front,0,new Unit(byNo[24].E,4,1,0)); // 英雄 2/4（針鼠は【装甲:1】で雷撃が足りない）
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
            Check(pendingTarget==null&&view!.Hand.Count==0&&view.Units.Single().Atk==byNo[33].Atk+2,"random discard and growth");
            _Process(10);
            Check(view!.Units.Count==1&&!Playing&&view.Turn==1,"discard complete");
            g=Setup(2,2);
            int manaBefore=session!.Mana;
            ToggleCharge();
            Check(charging,"charge mode");
            Press(MouseButton.Left,HandRect(1).GetCenter());
            Check(!charging&&session!.Mana==manaBefore+1&&g.Hand[0].Count==1&&g.Grave[0].Count==1&&!session.CanCharge,"mana charge once per turn");
            ToggleCharge();
            Check(!charging,"no second charge");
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
            Check(g.Hand[0].Count==9&&pendingTarget==null,"random discard from long hand");
            for(int n=0;n<6;n++)Press(MouseButton.WheelDown,left);
            Check(handStart==3&&HandEnd==9,"scroll after discard");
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
