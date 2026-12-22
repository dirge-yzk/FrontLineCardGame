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
            log.Clear();
            const string longEntry="あなた：離反工作 でマナチャージ（+1）。続けて山札からカードを1枚引いた。";
            AddLog(longEntry);
            Check(log.Count>1&&string.Concat(log)==longEntry,"wrap long battle log without truncation");
            Check(log.All(s=>LineWidth(s,LogFontSize)<=LogPanel.Size.X-2*LogPadding),"battle log width");
            for(int i=0;i<=LogRows;i++)AddLog(i.ToString());
            Check(log.Count==LogRows&&log[0]=="1"&&log[^1]==LogRows.ToString(),"fixed log keeps latest lines");
            log.Clear();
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
            Check(byNo.Values.Where(c=>c.E.Set==3).Select(c=>c.Art).Order().SequenceEqual(Enumerable.Range(101,17)),"third set art");
            Check(byNo.Values.Where(c=>c.E.Set==4).Select(c=>c.Art).Order().SequenceEqual(Enumerable.Range(118,18)),"fourth set art");
            Check(byNo.Values.Where(c=>c.E.Set==5&&c.No is not (196 or 242)).OrderBy(c=>c.No).Select(c=>c.Art).SequenceEqual(Enumerable.Range(136,16).Where(a=>a!=138)),"fifth set art without market");
            Check(!byNo.ContainsKey(196)&&!byNo.ContainsKey(153),"preparation and market retired");
            Check(cards.All(c=>c.No is not (143 or 146)),"fourth set tokens cannot be drafted");
            Check(byNo.Values.Count(c=>c.E.Set==6&&!c.Token)==16&&cards.All(c=>c.No!=194),"sixth set cards without mirror image");
            Check(byNo.Values.Where(c=>c.E.Set==6).OrderBy(c=>c.No).Select(c=>c.Art).SequenceEqual(Enumerable.Range(152,17)),"sixth set art including mirror image");
            Check(byNo.Values.Where(c=>c.E.Set==7).OrderBy(c=>c.No).Select(c=>c.Art).SequenceEqual(Enumerable.Range(223,19)),"seventh set art including three tokens");
            Check(HelpFor(byNo[181]).Any(k=>k.Name=="成長")&&HelpFor(byNo[194]).Any(k=>k.Name=="能力なし"),"sixth set keyword help");
            SetPage(Page.Deck);
            Check(PackLabel(cardSets[setIndex])=="全て"&&cards.All(InPack),"all playable cards");
            ChangeSet(-1);
            Check(cardSets[setIndex]==9&&cards.Count(InPack)==VisibleCards,"ninth set in deck editor");
            Check(cards.Where(InPack).Select(c=>c.Art).Order().SequenceEqual(Enumerable.Range(261,16)),"night and hunters art");
            Check(byNo[259].Token&&byNo[259].Art==277&&sheets[24]!=null&&sheets[25]!=null,"bat token and night art loaded");
            Check(HelpFor(byNo[251]).Select(k=>k.Name).SequenceEqual(new[]{"先制攻撃","夜"}),"night keyword help");
            ChangeSet(-1);
            Check(cardSets[setIndex]==8&&cards.Count(InPack)==VisibleCards,"eighth set in deck editor");
            ChangeSet(-1);
            Check(cardSets[setIndex]==7&&cards.Count(InPack)==VisibleCards,"seventh set in deck editor");
            Check(cards.Where(InPack).All(c=>!c.Token),"seventh set tokens cannot be drafted");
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
            ChangeSet(6);
            Check(setIndex==0,"wrap to all sets");
            Check(cards.All(c=>c.No!=111),"seraph cannot be drafted");
            int[] Contents(int p)=>session!.Game.Deck[p].Concat(session.Game.Hand[p]).Select(c=>c.No).Order().ToArray();
            NewGame(7);
            var firstDeck=Contents(Human);
            Check(firstDeck.Length is >=20 and <=30&&!firstDeck.SequenceEqual(Contents(Npc)),"independent random decks");
            NewGame(8);
            Check(!firstDeck.SequenceEqual(Contents(Human)),"random rematch");
            Check(HelpFor(byNo[53]).Count()==3&&!HelpFor(byNo[24]).Any()&&HelpFor(byNo[2]).Select(k=>k.Name).SequenceEqual(new[]{"装甲","夜"}),"keyword count"); // 英雄は能力の語なし
            foreach(var card in cards.Where(c=>c.Text.Contains("【側面攻撃】")))
                Check(HelpFor(card).Count(k=>k.Name=="側面攻撃")==1,$"flank help {card.Name}");
            Check(HelpFor(byNo[125]).Count()==2&&HelpFor(byNo[130]).Count()==2,"flank with shooting or trample");
            Check(HelpFor(byNo[95]).Single().Name=="道連れ"&&HelpFor(byNo[97]).Single().Name=="先制攻撃","granted keywords");
            matchDecks[Human]=0;
            deckSelect.Select(0);
            // 先制攻撃で片側が退場し、隣の列では通常攻撃で相打ちになる。
            var clash=Setup();
            clash.Put(Human,Row.Front,0,new Unit(byNo[110].E,4,Human,0));
            clash.Put(Npc,Row.Front,0,new Unit(byNo[4].E,4,Npc,0));
            clash.Put(Human,Row.Front,1,new Unit(byNo[4].E,4,Human,0));
            clash.Put(Npc,Row.Front,1,new Unit(byNo[4].E,4,Npc,0));
            Refresh();
            LayoutBoard();
            clash.Battle(Human);
            StartPlayback();
            NextBeat();
            Check(PlaybackPhase=="先制攻撃ラウンド"&&view!.Units.Count==4&&arrows.Single().To==new Pos(Npc,Row.Front,0),"first strike before removal");
            var defeated=view!.Units.Single(u=>u.Hp<=0);
            _Process(.05);
            Check(UnitRect(defeated).Position!=Slot(0,-1).Position,"hit shake");
            var shaken=UnitRect(defeated);
            Check(shaken.Size.X==shaken.Size.Y&&shaken.Encloses(CostRect(shaken,boardZoom,true).Grow(1)),"board cost inside square during hit");
            Check(PhaseBox.Position.X>ProfileArea(Npc).End.X&&PhaseBox.End.Y<Slot(0,-2).Position.Y,"phase at top right");
            NextBeat();
            Check(view.Units.Count==3&&arrows.Count==0,"first strike cleanup");
            NextBeat();
            Check(PlaybackPhase=="通常攻撃ラウンド"&&arrows.Count==2&&damage.Count==2&&view.Units.Count(u=>u.Hp<=0)==2,"simultaneous attacks");
            NextBeat();
            Check(view.Units.Count==1&&arrows.Count==0,"normal attack cleanup");
            NextBeat();
            Check(!Playing&&view!.Units.Count==1,"battle playback complete");
            var gust=Setup(199);
            gust.Put(Npc,Row.Front,0,new Unit(byNo[2].E,4,1,0));
            Refresh();
            BeginDrag(0);
            Check(drops.Count==1&&drops[0].Area.HasPoint(Slot(0,-1).GetCenter()),"gust targets enemy front");
            Release(Slot(0,-1).GetCenter());
            Check(gust.At(Npc,Row.Front,0)==null&&gust.At(Npc,Row.Rear,0)!=null,"gust pushes enemy to rear");
            Check(arrows.Single() is {Move:true,From.Row:Row.Front,To: {Row:Row.Rear}},"push arrow");
            var g=Setup(2,59,61,62);
            Check(HandRect(0).Encloses(CostRect(HandRect(0),1,false).Grow(1)),"hand cost inside card");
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
                Check(first.Position.Y>Slot(0,2).End.Y&&first.End.Y<ProfileArea(Human).Position.Y,"spell row above player");
                Check(ProfileArea(Human).End.Y<HandRect(0).Position.Y-10,"player above raised hand");
                Check(enemy.End.Y<Slot(0,-2).Position.Y&&enemy.Position.Y-12>ProfileArea(Npc).End.Y,"spell row below NPC");
                Check(first.Position.X>260&&last.End.X<LogPanel.Position.X&&Mathf.IsEqualApprox(first.Position.X+last.End.X,1440),"centered spells clear of log");
                if(count>1)Check(first.End.X<SpellRect(Human,1,count).Position.X,"separate spells");
            }
            g.Put(1,Row.Front,0,new Unit(byNo[24].E,4,1,0)); // 英雄 2/4（針鼠は【装甲:1】で雷撃が足りない）
            Refresh();
            BeginDrag(0);
            Release(Slot(0,1).GetCenter());
            Check(g.At(1,Row.Front,0)!.Hp==4,"wrong side");
            BeginDrag(0);
            Release(Slot(0,-1).GetCenter());
            Check(g.At(1,Row.Front,0)==null&&hitPositions.Count==1&&view!.Units.All(u=>u.Owner!=Npc),"spell removes target immediately");
            Check(damageTime>0&&DamageText(damage.Values.Single())=="-4"&&DamageText(-2)=="+2","signed damage");
            _Process(2);
            Check(damage.Count==0&&hitPositions.Count==0,"damage timeout");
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
                npc|=PlaybackPhase=="NPCのターン"&&inspect!=null;
                battle|=PlaybackPhase=="戦闘フェイズ"&&view!.CurrentPlayer==Npc;
                hit|=damage.Count>0;
                _Process(2);
            }
            Check(npc&&battle&&hit&&!Playing&&view!.Turn==3,"NPC card and combat beats");
            Setup(59);
            _Process(10);
            Check(!Playing&&view!.Turn==1,"no legal target waits");
            EndPlay();
            for(int i=0;i<100&&Playing;i++)_Process(2);
            Check(!Playing&&view!.Turn==3,"return to player after playback");
            Setup(33,2,62);
            BeginDrag(0);
            Release(Slot(0,1).GetCenter());
            Check(pendingTarget==null&&view!.Hand.Count==0&&view.Units.Single().Atk==byNo[33].Atk+2,"random discard and growth");
            _Process(10);
            Check(view!.Units.Count==1&&!Playing&&view.Turn==1,"discard complete");
            g=Setup(2,219,59);
            int manaBefore=session!.Mana;
            Press(MouseButton.Left,HandRect(2).GetCenter());
            Check(CanDropMana&&drops.Count==0,"charge spell without target");
            Release(ManaCenter+new Vector2(70,70)); // 旧矩形の内側でも外周円の外ならキャンセル
            Check(g.Hand[0].Count==3&&g.Grave[0].Count==0,"outside mana cancels");
            Press(MouseButton.Left,HandRect(1).GetCenter());
            Check(CanDropMana&&drops.Count==0,"charge unaffordable card without placement highlights");
            Press(MouseButton.Right,ManaCenter);
            Check(!Dragging&&session.Mana==manaBefore,"cancel over mana");
            Press(MouseButton.Left,HandRect(1).GetCenter());
            Release(ManaCenter+new Vector2(0,ManaDropRadius-1)); // 外周円の内側、マナの輪の外
            Check(!Dragging&&session.Mana==manaBefore+1&&g.Hand[0].Count==2&&g.Grave[0].Single().No==219&&!session.CanCharge,"charge selected card");
            Press(MouseButton.Left,HandRect(0).GetCenter());
            Check(!CanDropMana&&drops.Count>0,"can still play after charge");
            Release(ManaCenter);
            Check(session.Mana==manaBefore+1&&g.Hand[0].Count==2,"no second charge");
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
            SetPage(Page.Deck);
            string originalFolder=deckFolder;
            var temp=Directory.CreateTempSubdirectory("BattleLine-decks-");
            try{
                deckFolder=temp.FullName;
                NewDeck();
                int draft=deckSelect.Selected;
                var cat=byNo[3];
                for(int i=0;i<30;i++)Adjust(cat,1);
                SaveDeck(false);
                Check(deckNotice=="保存しました"&&ReadyToPlay(draft)&&lists[draft][cat]==30,"save 30 cards");
                Adjust(cat,1);
                Check(picks[cat]==31&&deckNotice==""&&lists[draft][cat]==30,"draft above limit");
                int beforeCopy=lists.Count;
                SaveDeck(false);
                SaveDeck(true);
                Check(deckNotice==""&&lists.Count==beforeCopy&&lists[draft][cat]==30&&temp.GetFiles().Length==1,"reject both saves above limit");
                Adjust(cat,-1);
                Adjust(cat,-1);
                SaveDeck(true);
                int copy=deckSelect.Selected;
                Check(copy!=draft&&deckNotice=="保存しました"&&lists[copy][cat]==29,"save as");
                Adjust(cat,-1);
                SaveDeck(false);
                lists[copy].Clear();
                lists[draft].Clear();
                LoadDecks();
                Check(lists[copy][cat]==28&&lists[draft][cat]==30,"restore saved decks");
            }finally{
                deckFolder=originalFolder;
                temp.Delete(true);
            }
            GD.Print("Play checks passed");
            GetTree().Quit();
        }catch(Exception error){
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
}
