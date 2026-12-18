"""第6弾（第2稿のA候補）の処理のテスト。python3 test_wave6.py"""
import random, sys
sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from sim import Game, Unit, Card, SearchAI, current_rules
V = lambda c,a,h: Card(c,a,h)
def game():
    g = Game(current_rules(deck=tuple(V(1,1,2) for _ in range(20))), [SearchAI(), SearchAI()], random.Random(1))
    g.hand=[[],[]]; g.turn=5
    return g
def put(g,p,row,col,card,played=0):
    u=Unit(card,card.hp,p,played); (g.front if row=="front" else g.rear)[p][col]=u; g.refresh_auras(); return u
ok=lambda c,m: print(("OK " if c else "NG ")+m)

# 突入兵
g=game(); f=put(g,1,"front",0,V(6,6,7)); r=put(g,1,"rear",0,Card(4,3,3,True)); c=Card(2,2,3,ability="breach"); g.hand[0]=[c]
g.place(0,c,"front",0); ok(g.front[1][0] is r and g.rear[1][0] is f, "突入兵 前衛と後衛を入れ替える")
g=game(); f=put(g,1,"front",0,V(6,6,7)); c=Card(2,2,3,ability="breach"); g.hand[0]=[c]
g.place(0,c,"front",0); ok(g.rear[1][0] is f and 0 not in g.front[1], "突入兵 前衛だけなら後衛へ動かす")
g=game(); r=put(g,1,"rear",0,Card(4,3,3,True)); c=Card(2,2,3,ability="breach"); g.hand[0]=[c]
g.place(0,c,"rear",0); ok(g.front[1][0] is r and 0 not in g.rear[1], "突入兵 後衛だけなら前衛へ動かす")
# 先遣隊
g=game(); put(g,1,"front",1,V(1,1,2)); c=Card(2,2,3,ability="scout"); g.hand[0]=[c,c]; n=len(g.deck[0])
g.place(0,c,"front",0); ok(len(g.deck[0])==n-1, "先遣隊 正面が空いた前衛で1枚引く")
g.place(0,c,"front",1); ok(len(g.deck[0])==n-1, "先遣隊 正面に相手がいれば引かない")
g=game(); put(g,0,"front",0,V(1,1,2)); c=Card(2,2,3,ability="scout"); g.hand[0]=[c]; n=len(g.deck[0])
g.place(0,c,"rear",0); ok(len(g.deck[0])==n, "先遣隊 後衛では引かない")
# 略奪者
g=game(); put(g,0,"front",0,Card(3,3,4,ability="plunder")); put(g,0,"front",1,V(1,1,2)); n=len(g.hand[0])
g.battle(0); ok(len(g.hand[0])==n+1 and g.life[1]==16, f"略奪者 本体に当てて1枚引く（ほかのユニットの分は引かない） 手札{len(g.hand[0])} ライフ{g.life[1]}")
g=game(); put(g,0,"front",0,Card(3,3,4,ability="plunder")); put(g,1,"front",0,V(1,1,2)); n=len(g.hand[0])
g.battle(0); ok(len(g.hand[0])==n, "略奪者 正面がいれば引かない")
# 破甲兵
g=game(); e=put(g,1,"front",0,V(6,3,10)); e.hp=7; c=Card(3,3,3,ability="armorbreak"); g.hand[0]=[c]
g.place(0,c,"rear",0); ok(e.hp==4, f"破甲兵 残り7 -> {e.hp}（端数切り上げ）")
# 弩兵隊
g=game(); c=Card(4,2,4,ability="crossbow"); g.hand[0]=[c]; g.place(0,c,"front",0); t=g.rear[0].get(0)
ok(t is not None and t.card.archer and (t.atk,t.hp)==(2,2), f"弩兵隊 後衛に弓兵トークン {t}")
g.kill(0,"rear",0); ok(len(g.grave[0])==0, "弓兵トークンは墓地に行かない")
g=game(); put(g,0,"front",0,V(1,1,2)); c=Card(4,2,4,ability="crossbow"); g.hand[0]=[c]; g.place(0,c,"rear",0)
ok(len(g.rear[0])==1, "弩兵隊 後衛に出したらトークンなし")
# 曲射兵
g=game(); put(g,0,"rear",0,Card(4,3,4,ability="mortar")); a=put(g,1,"front",-1,V(3,3,4)); b=put(g,1,"front",1,V(1,1,2)); m=put(g,1,"front",0,V(3,3,4))
g.battle(0); ok(a.hp==2 and 1 not in g.front[1] and m.hp==4, f"曲射兵 両隣に2、正面には当たらない {a} {m}")
g=game(); put(g,0,"front",0,Card(4,3,4,ability="mortar")); a=put(g,1,"front",1,V(3,3,4)); g.battle(0); ok(a.hp==4, "曲射兵 前衛では撃たない")
# 戦争の化身
g=game(); put(g,0,"rear",5,Card(4,3,6,ability="warbeast")); u=put(g,0,"front",0,V(3,3,8)); e=put(g,1,"front",0,V(3,3,8))
g.battle(0); ok(u.hp==3 and e.hp==3, f"戦争の化身 前衛は戦闘ダメージ+2 {u} {e}")
g=game(); put(g,0,"rear",5,Card(4,3,6,ability="warbeast")); put(g,1,"rear",6,Card(4,3,6,ability="warbeast")); u=put(g,0,"front",0,V(3,3,10)); e=put(g,1,"front",0,V(0,0,10))
g.battle(0); ok(e.hp==3 and u.hp==10, f"戦争の化身 2体で+4、0ダメージには足さない {u} {e}")
g=game(); put(g,0,"rear",5,Card(4,3,6,ability="warbeast")); e=put(g,1,"front",1,V(3,3,8)); c=Card(3,2,3,ability="javelin"); g.hand[0]=[c]
g.place(0,c,"rear",0); ok(e.hp==6, "戦争の化身 戦闘でないダメージには足さない")
# 破陣騎士
g=game(); k=put(g,0,"front",0,Card(4,4,4,ability="breaker")); ok(k.atk==7, f"破陣騎士 正面なし {k}"); put(g,1,"front",0,V(1,1,2)); ok(k.atk==4, f"破陣騎士 正面あり {k}")
# 共生獣
g=game(); s=put(g,0,"front",3,Card(4,5,8,ability="symbiote")); put(g,1,"front",0,V(3,3,4),played=1); g.turn=6; g.battle(1)
ok(g.life[0]==17 and s.hp==5, f"共生獣 本体3ダメージで同じだけ {s} ライフ{g.life[0]}")
s.hp=2; put(g,1,"front",1,V(3,3,4),played=1); g.turn=8; g.battle(1); ok(3 not in g.front[0], "共生獣 本体へのダメージで倒れる")
# 特訓
g=game(); u=put(g,0,"front",0,V(2,2,3)); b=put(g,0,"front",1,V(4,4,4)); D=Card(2,0,0,spell="drill"); g.hand[0]=[D,D]; n=len(g.deck[0])
g.cast(0,D,("front",0)); ok((u.atk,u.hp)==(4,5) and len(g.deck[0])==n-1, f"特訓 2コストに+2/+2、1枚引く {u}")
g.cast(0,D,("front",1)); ok((b.atk,b.hp)==(6,6) and len(g.deck[0])==n-1, f"特訓 4コストには引かない {b}")
