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
    readonly Dictionary<int,Pos> hitPositions=new();
    bool Playing {get;set;}
    string banner="";

    void ClearHighlights(){
        highlighted.Clear();
        damage.Clear();
        Array.Clear(faceLoss);
        banner="";
    }

    void ResetPlayback(){
        Playing=false;
        damageTime=0;
        hitPositions.Clear();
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

    void SkipPlayback(){
        while(eventsToShow.TryDequeue(out var e))Log(e);
        ResetPlayback();
        inspect=null;
        Refresh();
    }

    public override void _Process(double delta){
        if(page!=Page.Battle||menu||view is null||session is null)return;
        if(Playing){
            wait-=delta;
            if(wait<=0)NextBeat();
        }else if(damageTime>0){
            damageTime-=delta;
            if(damageTime<=0){
                ClearHighlights();
                hitPositions.Clear();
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
        SkipPlayback();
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
                banner=$"第 {t.Turn} ターン　{Who(t.Player)}";
                return .65;
            case CardDrawn d:
                v.DeckCount[d.Player]--;
                v.HandCount[d.Player]++;
                if(d.Player==Human)view=v with {Hand=[..v.Hand,d.Card]};
                break;
            case CardPlayed p:
                v.HandCount[p.Player]--;
                // Variable-cost cards are accounted for before adding the spell.
                int cost=p.Card.No==72?Math.Max(0,p.Card.Cost-v.Units.Count):p.Card.Cost;
                view=v with {Mana=Math.Max(0,v.Mana-cost)};
                if(p.Card.IsSpell)view=view with {Spells=[..v.Spells,new SpellView(p.Player,p.Card)]};
                inspect=CardOf(p.Card);
                banner=$"{Who(p.Player)}　{p.Card.Name}";
                if(p.Card.IsSpell&&p.Target.Kind==TargetKind.Slot){
                    int side=p.Card.Spell!.Target==FrontLine.Core.Cards.TargetRule.OwnUnit?p.Player:1-p.Player;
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
            case BattleStarted b:
                inspect=null;
                banner=$"{Who(b.Player)}の戦闘フェイズ";
                return .85;
            case UnitStats s:
                Change(s.UnitId,u=>u with {Atk=s.Atk,Hp=s.Hp,MaxHp=s.MaxHp});
                break;
            case UnitDamaged d:
                Change(d.UnitId,u=>u with {Hp=d.Hp});
                damage[d.UnitId]=damage.GetValueOrDefault(d.UnitId)+d.Amount;
                if(d.SourceId is int source)highlighted.Add(source);
                banner=HitLabel(d.Group);
                return .95;
            case FaceDamaged f:
                v.Life[f.Player]=f.Life;
                faceLoss[f.Player]+=f.Amount;
                if(f.SourceId is int attacker)highlighted.Add(attacker);
                banner=f.Group>0?HitLabel(f.Group):$"{Who(f.Player)}にダメージ";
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
                banner=st.Status switch {"Frozen"=>"凍結","Growth"=>"成長","Armor"=>"装甲","Regen"=>"再生","Plague"=>"衰弱","Retreat"=>"撤退",_=>"道連れ"};
                return .5;
            case UnitPoisoned p:
                Change(p.UnitId,u=>u with {Hp=0});
                highlighted.Add(p.UnitId);
                banner="道連れ";
                return .65;
            case UnitDestroyed d:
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
                highlighted.Add(m.UnitId);
                banner=m.From.Player!=m.To.Player?"寝返り":m.To.Row==Row.Front?"前進":"移動";
                return .5;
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
                break;
            case DeckedOutEvent:
                banner="山札切れ";
                return .5;
            case ManaCharged m:
                v.HandCount[m.Player]--;
                if(m.Player==Human){
                    var hand=v.Hand.ToList();hand.Remove(m.Card);
                    view=v with {Hand=hand};
                }
                view=view with {Mana=view.Mana+m.Card.ChargeMana};
                banner="マナチャージ";
                return .4;
        }
        return 0;
    }

    static string HitLabel(int group)=>group switch{
        1=>"射撃・先制攻撃",2=>"前衛戦",_=>"ダメージ"
    };

    // Human plays update the snapshot immediately. Keep the old slot for lethal hits.
    void ShowPlayDamage(GameEvent e){
        if(e is UnitDamaged d){
            damage[d.UnitId]=damage.GetValueOrDefault(d.UnitId)+d.Amount;
            var target=view!.Units.FirstOrDefault(u=>u.Id==d.UnitId);
            if(target!=null)hitPositions[d.UnitId]=target.Pos;
        }else if(e is FaceDamaged f)faceLoss[f.Player]+=f.Amount;
        else return;
        damageTime=.95;
    }

    static string DamageText(int amount)=>amount<0?$"+{-amount}":$"-{amount}";

    void DrawPlayback(){
        if(Playing){
            var strip=Box(475,89,490,50);
            Fill(strip,"16110eee");Edge(strip,Gold);
            Center(banner,strip,22);
        }
        void Number(Vector2 center,int amount){
            var r=Box(center.X-28,center.Y-17,56,34);
            Fill(r,amount<0?"17432bef":"701d18f5");
            Center(DamageText(amount),r,23);
        }
        foreach(var u in view!.Units){
            var r=Slot(u.Pos.Col,Lane(u.Pos));
            if(highlighted.Contains(u.Id))Edge(r.Grow(3),Gold,3);
            if(damage.TryGetValue(u.Id,out var amount))Number(r.GetCenter(),amount);
        }
        foreach(var (id,pos) in hitPositions)
            if(!view.Units.Any(u=>u.Id==id))Number(Slot(pos.Col,Lane(pos)).GetCenter(),damage[id]);
        for(int p=0;p<2;p++)if(faceLoss[p]>0)Number(new(80,p==Human?801:157),faceLoss[p]);
    }
}
