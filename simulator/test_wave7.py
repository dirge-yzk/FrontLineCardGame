"""第7弾（8コスト以上の派手なカードとマナ加速）の処理のテスト。python3 test_wave7.py"""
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

# 地割れの巨獣
g=game(); a=put(g,0,"front",1,V(3,3,4)); b=put(g,1,"front",0,V(4,4,4)); put(g,1,"rear",2,V(2,2,2)); Q=Card(8,6,8,ability="quake"); g.hand[0]=[Q]
g.place(0,Q,"front",0); ok(a.hp==1 and b.hp==1 and 2 not in g.rear[1] and g.front[0][0].hp==8, "地割れの巨獣 ほかのすべてに3（自分は無傷）")
# 不可侵の巨像
g=game(); P=put(g,1,"front",0,Card(8,7,7,ability="spellproof")); put(g,1,"front",1,V(1,1,2))
for sp in ("dmg3","destroy","treason","fire2"):
    ok(("front",0) not in g.targets(0,Card(1,0,0,spell=sp)) and ("front",1) in g.targets(0,Card(1,0,0,spell=sp)), f"不可侵の巨像 {sp} の対象にならない")
ok(0 not in g.targets(0,Card(6,0,0,spell="steal")), "不可侵の巨像 魅了の対象にならない")
W=Card(3,0,0,spell="wipe3"); g.hand[0]=[W]; g.cast(0,W); ok(P.hp==4, "不可侵の巨像 全体スペルは当たる")
g=game(); M=put(g,0,"front",0,Card(8,7,7,ability="spellproof")); ok(("front",0) not in g.targets(0,Card(1,0,0,spell="train2")), "不可侵の巨像 自分のスペルの対象にもならない")
# 英雄王
g=game(); H=Card(9,5,7,ability="heroking"); ok(g.cost_of(0,H)==9, "英雄王 自分のユニット0体なら9")
a=put(g,0,"front",1,V(3,3,4)); b=put(g,0,"rear",2,V(2,2,2)); e=put(g,1,"front",0,V(1,1,2)); g.hand[0]=[H]
ok(g.cost_of(0,H)==7, "英雄王 自分のユニット2体で7（相手のは数えない）")
g.place(0,H,"front",0); ok((a.atk,a.hp,b.atk,b.hp,e.hp)==(5,6,4,4,2) and g.front[0][0].atk==5, "英雄王 ほかの自分のユニットに +2/+2")
# 終焉の竜
g=game(); D=Card(10,6,8,ability="doom"); ok(g.cost_of(0,D)==10, "終焉の竜 相手のユニット0体なら10")
for c in range(4): put(g,1,"front",c,V(2,2,2))
mine=put(g,0,"front",5,V(3,3,4)); ok(g.cost_of(0,D)==6, "終焉の竜 相手4体で6")
g.hand[0]=[D]; g.place(0,D,"front",0); ok(len(g.front[1])==0 and mine.hp==4, "終焉の竜 相手のユニットだけに2")
# 天変地異
g=game(); put(g,0,"front",0,V(6,6,6)); put(g,1,"rear",1,V(3,3,3)); put(g,1,"front",2,Card(2,0,3,ability="egg")); A=Card(9,0,0,spell="annihilate"); g.hand[0]=[A]
ok(g.cost_of(0,A)==6, "天変地異 戦場のユニット3体で6")
g.cast(0,A); ok(not g.front[0] and not g.rear[1] and g.front[1].get(2) is not None and g.front[1][2].card.atk==3, "天変地異 すべて破壊（卵の怪物は残る）")
# マナ加速
g=Game(current_rules(deck=tuple(V(1,1,2) for _ in range(20))), [SearchAI(), SearchAI()], random.Random(1))
put(g,0,"rear",0,Card(2,1,3,ability="supply")); put(g,0,"rear",1,Card(4,0,6,ability="supply2"))
class Spy:
    def play(self, g, p, mana): self.m = mana
s=Spy(); g.ais=[s,s]; g.turn=2; g.play_turn(); ok(s.m==3+2+1+2, f"マナ加速 3+ユニット2+1+2 = {s.m}")
