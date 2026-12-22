using Godot;
using FrontLine.Core.Engine;

public partial class Main
{
    // The engine resolves the turn once. Replay only public events over the old
    // view, then replace it with the authoritative snapshot before taking input.
    readonly Queue<GameEvent> eventsToShow=new();
    readonly Dictionary<int,int> damage=new();
    readonly int[] faceLoss=new int[2];
    readonly HashSet<int> highlighted=new();
    double wait,damageTime;
    float beatAge;
    readonly Dictionary<int,Pos> hitPositions=new();
    // 本体ダメージが攻撃元の退場後に通知される場合も、矢印の始点だけは残す。
    readonly Dictionary<int,Pos> attackOrigins=new();
    readonly record struct BattleArrow(Pos From,Pos? To,int? Player=null,bool Move=false);
    readonly HashSet<BattleArrow> arrows=new();
    bool Playing {get;set;}
    int? battleRound;
    string PlaybackPhase=>battleRound switch{
        1=>"先制攻撃ラウンド",
        2=>"通常攻撃ラウンド",
        0=>"戦闘フェイズ",
        _=>$"{Who(view!.CurrentPlayer)}のターン"
    };
    string banner="";

    void ClearHighlights(){
        beatAge=0;
        hitPositions.Clear();
        arrows.Clear();
        highlighted.Clear();
        damage.Clear();
        Array.Clear(faceLoss);
        banner="";
    }

    void ResetPlayback(){
        Playing=false;
        battleRound=null;
        damageTime=0;
        attackOrigins.Clear();
        wait=0;
        eventsToShow.Clear();
        ClearHighlights();
    }

    void StartPlayback(){
        ResetPlayback();
        hits.Clear();
        foreach(var e in session!.TakeEvents())eventsToShow.Enqueue(e);
        Playing=true;
        NextBeat();
    }

    public override void _Process(double delta){
        if(page!=Page.Battle||menu||view is null||session is null)return;
        if(beatAge<.32f&&(damage.Count>0||faceLoss.Sum()>0)){
            beatAge+=(float)delta;
            QueueRedraw();
        }
        if(Playing){
            wait-=delta;
            if(wait<=0)NextBeat();
        }else if(damageTime>0){
            damageTime-=delta;
            if(damageTime<=0){
                ClearHighlights();
                QueueRedraw();
            }
        }
    }

    public override void _Notification(int what){
        if(what==NotificationWMWindowFocusOut&&Dragging){
            Cancel();
            QueueRedraw();
        }
    }

    static int DamageGroup(GameEvent e)=>e switch{
        UnitDamaged u=>u.Group,
        FaceDamaged f=>f.Group,
        UnitPoisoned=>-2,
        _=>-1
    };

    void NextBeat(){
        ClearHighlights();
        while(eventsToShow.TryDequeue(out var e)){
            Log(e);
            wait=ApplyEvent(e);
            if(wait<=0)continue;
            // Keep simultaneous hits together. Never split a swap into two visible positions.
            var group=DamageGroup(e);
            while(eventsToShow.TryPeek(out var next)&&
                (next is UnitStats || group>=0&&(DamageGroup(next)==group||next is UnitPoisoned)
                || e is UnitMoved&&next is UnitMoved
                || e is UnitDestroyed&&next is UnitDestroyed
                || e is UnitAppeared&&next is UnitAppeared)){
                eventsToShow.Dequeue();
                Log(next);
                ApplyEvent(next);
            }
            QueueRedraw();
            return;
        }
        ResetPlayback();
        inspect=null;
        Refresh();
    }

    double ApplyEvent(GameEvent e){
        var v=view!;
        void Change(int id,Func<UnitView,UnitView> update){
            view=view! with { Units=view.Units.Select(u=>u.Id==id?update(u):u).ToArray() };
        }
        switch(e){
            case TurnStarted t:
                inspect=null;
                view=v with {Turn=t.Turn,CurrentPlayer=t.Player,Mana=t.Mana};
                return .65;
            case CardDrawn d:
                v.DeckCount[d.Player]--;
                v.HandCount[d.Player]++;
                if(d.Player==Human)view=v with {Hand=[..v.Hand,d.Card]};
                break;
            case CardPlayed p:
                v.HandCount[p.Player]--;
                view=v with {Mana=Math.Max(0,v.Mana-p.Cost)};
                if(p.Card.IsSpell)view=view with {Spells=[..v.Spells,new SpellView(p.Player,p.Card)]};
                inspect=CardOf(p.Card);
                banner=p.Card.Name;
                if(p.Card.IsSpell&&p.Target.Kind==TargetKind.Slot){
                    int side=p.Card.Spell!.Target is FrontLine.Core.Cards.TargetRule.OwnUnit or FrontLine.Core.Cards.TargetRule.OwnEmptyFront?p.Player:1-p.Player;
                    var unit=v.Units.FirstOrDefault(u=>u.Pos==new Pos(side,p.Target.Row,p.Target.Col));
                    if(unit!=null)highlighted.Add(unit.Id);
                }
                return 1.15;
            case DeckChanged dc:
                v.DeckCount[dc.Player]=dc.Count; // 事前準備
                break;
            case CardDiscarded d:
                v.HandCount[d.Player]--;
                if(d.Player==Human){
                    var hand=v.Hand.ToList();hand.Remove(d.Card);
                    view=v with {Hand=hand};
                }
                break;
            case UnitAppeared a:
                view=v with {Units=[..v.Units,new UnitView(a.UnitId,a.Card,a.Pos,a.Owner,a.Card.Atk,a.Hp,a.Hp,false)]};
                highlighted.Add(a.UnitId);
                banner=$"{a.Card.Name}　配置";
                return .55;
            case BattleStarted:
                foreach(var u in v.Units)attackOrigins[u.Id]=u.Pos;
                inspect=null;
                battleRound=0;
                return .85;
            case BattleEnded:
                battleRound=null;
                attackOrigins.Clear();
                break;
            case UnitStats s:
                Change(s.UnitId,u=>u with {Atk=s.Atk,Hp=s.Hp,MaxHp=s.MaxHp});
                break;
            case UnitDamaged d:
                ShowHit(d);
                Change(d.UnitId,u=>u with {Hp=d.Hp});
                if(d.Group>0)battleRound=d.Group;
                else banner="ダメージ";
                return .95;
            case FaceDamaged f:
                v.Life[f.Player]=f.Life;
                ShowFaceHit(f);
                if(f.Group>0)battleRound=f.Group;
                else banner=$"{Who(f.Player)}にダメージ";
                return .95;
            case FaceHealed f:
                v.Life[f.Player]=f.Life;
                banner=$"{Who(f.Player)}　ライフ回復";
                return .6;
            case CardCopied c:
                v.HandCount[c.Player]++;
                if(c.Player==Human)view=v with {Hand=[..v.Hand,c.Card]};
                banner=$"{Who(c.Player)}　{c.Card.Name}を複製";
                return .6;
            case UnitStatusAdded st:
                highlighted.Add(st.UnitId);
                banner=st.Status switch {"Frozen"=>"凍結","Held"=>"攻撃不可","Growth"=>"成長","Armor"=>"装甲","Regen"=>"再生","Plague"=>"衰弱","Retreat"=>"撤退","Vanish"=>"消滅",_=>"道連れ"};
                return .5;
            case UnitPoisoned p:
                AttackArrow(p.PoisonerId,v.Units.FirstOrDefault(u=>u.Id==p.UnitId)?.Pos);
                Change(p.UnitId,u=>u with {Hp=0});
                highlighted.Add(p.UnitId);
                banner="道連れ";
                return .65;
            case UnitDestroyed d:
                // 各ラウンドの退場はエンジンの通知に従う。耐久だけでは退場を決めない。
                var gone=v.Units.FirstOrDefault(u=>u.Id==d.UnitId);
                view=v with {Units=v.Units.Where(u=>u.Id!=d.UnitId).ToArray()};
                if(d.ToHand&&gone!=null){
                    v.HandCount[gone.Owner]++;
                    if(gone.Owner==Human)view=view with {Hand=[..v.Hand,gone.Card]};
                }
                banner=d.ToHand?"撤退":"ユニット破壊";
                return .45;
            case UnitMoved m:
                Change(m.UnitId,u=>u with {Pos=m.To});
                ShowMove(m);
                banner=m.From.Player!=m.To.Player?"寝返り":m.To.Row==Row.Front?"前進":"移動";
                return .8;
            case UnitAuraChanged a:
                Change(a.UnitId,u=>u with {Hp=a.Hp,MaxHp=u.MaxHp+a.HpDelta});
                break;
            case UnitGrew g:
                Change(g.UnitId,u=>u with {Atk=u.Atk+g.Atk,Hp=u.Hp+g.Hp,MaxHp=u.MaxHp+g.Hp});
                highlighted.Add(g.UnitId);
                banner="能力上昇";
                return .45;
            case UnitHealed h:
                Change(h.UnitId,u=>u with {Hp=h.Hp});
                damage[h.UnitId]=-h.Amount;
                banner="回復";
                return .6;
            case SpellLeft s:
                var spells=v.Spells.ToList();
                spells.Remove(new SpellView(s.Owner,s.Card));
                view=v with {Spells=spells};
                if(s.Card.Spell!.Persistent)view.Counters[s.Owner]=0;
                break;
            case CountersChanged cc:
                v.Counters[cc.Player]=cc.Count;
                break;
            case DeckedOutEvent:
                banner="山札切れ";
                return .5;
            case ManaCharged m:
                v.HandCount[m.Player]--;
                if(m.Player==Human){
                    var hand=v.Hand.ToList();hand.Remove(m.Card);
                    v=v with {Hand=hand};
                }
                view=v with {Mana=v.Mana+m.Card.ChargeMana};
                banner="マナチャージ";
                return .4;
        }
        return 0;
    }

    void AttackArrow(int? source,Pos? to,int? player=null){
        if(source is not int id||to==null&&player==null)return;
        var unit=view!.Units.FirstOrDefault(u=>u.Id==id);
        if(unit==null&&!attackOrigins.ContainsKey(id))return;
        var from=unit?.Pos??attackOrigins[id];
        if(from==to)return;
        highlighted.Add(id);
        arrows.Add(new(from,to,player));
    }

    void ShowHit(UnitDamaged d){
        damage[d.UnitId]=damage.GetValueOrDefault(d.UnitId)+d.Amount;
        AttackArrow(d.SourceId,view!.Units.FirstOrDefault(u=>u.Id==d.UnitId)?.Pos);
    }

    void ShowFaceHit(FaceDamaged f){
        faceLoss[f.Player]+=f.Amount;
        AttackArrow(f.SourceId,null,f.Player);
    }

    void ShowMove(UnitMoved m){
        if(attackOrigins.ContainsKey(m.UnitId))attackOrigins[m.UnitId]=m.To;
        highlighted.Add(m.UnitId);
        arrows.Add(new(m.From,m.To,Move:true));
    }

    // 自分のスペルは即時に反映し、退場した場所にもダメージの数字だけを残す。
    void ShowPlayDamage(GameEvent e){
        switch(e){
            case UnitDamaged d:
                ShowHit(d);
                var target=view!.Units.FirstOrDefault(u=>u.Id==d.UnitId);
                if(target!=null)hitPositions[d.UnitId]=target.Pos;
                break;
            case FaceDamaged f: ShowFaceHit(f);break;
            case UnitMoved m: ShowMove(m);break;
            default:return;
        }
        damageTime=.95;
    }

    static string DamageText(int amount)=>amount<0?$"+{-amount}":$"-{amount}";

    Rect2 UnitRect(UnitView u){
        var r=Slot(u.Pos.Col,Lane(u.Pos));
        if(damage.GetValueOrDefault(u.Id)>0&&beatAge<.32f){
            float phase=beatAge*85;
            r.Position+=new Vector2(Mathf.Sin(phase)*8,Mathf.Sin(phase*1.6f)*3)
                *(1-beatAge/.32f)*boardZoom;
        }
        return r;
    }

    void DrawArrow(BattleArrow arrow){
        Vector2 At(Pos pos)=>Slot(pos.Col,Lane(pos)).GetCenter();
        var from=At(arrow.From);
        var to=arrow.To is Pos pos?At(pos):ProfileCenter(arrow.Player!.Value);
        var direction=(to-from).Normalized();
        var normal=new Vector2(-direction.Y,direction.X);
        float scale=Math.Min(1,boardZoom/.7f);
        // 同じ列での相互攻撃や位置交換は、往路と復路をずらす。
        bool both=arrow.To is Pos target&&arrows.Any(a=>a.From==target&&a.To==arrow.From);
        var offset=normal*(both?10*scale:0);
        float inset=from.DistanceTo(to)>145*boardZoom?53:34;
        var start=from+offset+direction*(arrow.Move&&!both?0:inset*boardZoom);
        var tip=to+offset-direction*(arrow.Player!=null?36:inset*boardZoom);
        var color=C(arrow.Move?"6bfff1":"ffab40");
        var shadow=C("25140d");
        var head=tip-direction*17*scale;
        var wing=normal*10*scale;
        DrawLine(start,head,shadow,10*scale,true);
        DrawCircle(start,6*scale,shadow);
        DrawColoredPolygon([tip+direction*4*scale,head+wing*1.45f-direction*2*scale,head-wing*1.45f-direction*2*scale],shadow);
        DrawLine(start,head,color,5*scale,true);
        DrawCircle(start,3.5f*scale,color);
        DrawColoredPolygon([tip,head+wing,head-wing],color);
    }

    void DrawPlayback(){
        void Number(Vector2 center,int amount,float scale){
            var r=Box(center.X-28*scale,center.Y-17*scale,56*scale,34*scale);
            Fill(r,amount<0?"17432bf5":"881f17fa");
            Edge(r,amount<0?"88dfad":Red);
            Center(DamageText(amount),r,Math.Max(1,(int)(23*scale)));
        }
        foreach(var u in view!.Units){
            var r=UnitRect(u);
            if(damage.GetValueOrDefault(u.Id)>0){
                Fill(r,beatAge<.12f?"ff4d3955":"ff4d3915");
                Edge(r.Grow(2),"ff715b",3);
            }else if(highlighted.Contains(u.Id))Edge(r.Grow(2),Gold,3);
        }
        foreach(var arrow in arrows)DrawArrow(arrow);
        foreach(var u in view.Units)
            if(damage.TryGetValue(u.Id,out var amount))
                Number(Slot(u.Pos.Col,Lane(u.Pos)).GetCenter(),amount,Math.Min(1,boardZoom/.8f));
        foreach(var (id,pos) in hitPositions)
            if(!view.Units.Any(u=>u.Id==id))Number(Slot(pos.Col,Lane(pos)).GetCenter(),damage[id],Math.Min(1,boardZoom/.8f));
        for(int p=0;p<2;p++)if(faceLoss[p]>0)Number(ProfileCenter(p),faceLoss[p],1.1f);
    }
}
