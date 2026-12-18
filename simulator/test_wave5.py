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

# 後詰兵: 前進で +2/+2
g=game(); u=put(g,0,"rear",0,Card(2,2,3,ability="reinforce")); g.end_turn(0)
ok(g.front[0].get(0) is u and (u.atk,u.hp)==(3,4), f"後詰兵 前進で +1/+1 {u}")
# 密集歩兵
g=game(); m=put(g,0,"front",0,Card(2,2,3,ability="phalanx")); put(g,0,"front",1,V(1,1,2)); a=put(g,0,"front",-1,V(1,1,2))
ok((m.atk,m.hp)==(4,7), f"密集歩兵 両隣 {m}")
m.hp-=5; g.kill(0,"front",-1); g.refresh_auras(); ok((m.atk,m.hp,m.max_hp)==(3,0+0,5) or 0 not in g.front[0], f"密集歩兵 隣が倒れて耐久が下がり倒れる: 残っている={0 in g.front[0]}")
# 巨人殺し
g=game(); k=put(g,0,"front",0,Card(2,2,3,ability="giantslayer")); put(g,1,"front",0,V(4,4,4)); ok(k.atk==5, f"巨人殺し 正面4/4 {k}")
g=game(); k=put(g,0,"front",0,Card(2,2,3,ability="giantslayer")); put(g,1,"front",0,V(3,3,6)); ok(k.atk==2, f"巨人殺し 正面3/6 {k}")
# 不滅の卵
g=game(); put(g,0,"front",0,Card(2,0,3,ability="egg")); e=put(g,1,"front",0,V(3,3,4),played=1); g.turn=6; g.battle(1)
b=g.front[0].get(0); ok(b is not None and (b.atk,b.hp)==(3,3), f"不滅の卵 -> {b}")
# 投槍兵
g=game(); put(g,1,"front",1,V(3,3,4)); put(g,0,"front",0,V(1,1,2)); c=Card(3,2,3,ability="javelin"); g.hand[0]=[c]
ts=g.targets(0,c); ok((("front",2,1) in ts) and (("front",-1,None) in ts), f"投槍兵 候補 {len(ts)}")
g.place(0,c,"rear",0,1); ok(g.front[1][1].hp==2, f"投槍兵 2ダメージ -> {g.front[1][1]}")
# 一匹狼
g=game(); w=put(g,0,"front",0,Card(3,2,4,ability="lonewolf")); ok(w.atk==5, f"一匹狼 単独 {w}"); put(g,0,"front",1,V(1,1,2)); ok(w.atk==2, f"一匹狼 隣あり {w}")
# 破城槌
g=game(); r=put(g,0,"front",0,Card(3,1,5,ability="ram")); ok(r.atk==1,"破城槌 正面なし"); put(g,1,"front",0,V(1,1,2)); ok(r.atk==4, f"破城槌 正面あり {r}")
# 狂戦士
g=game(); z=put(g,0,"front",0,Card(3,2,5,ability="berserk")); z.hp-=3; ok(z.atk==5, f"狂戦士 3ダメージ {z}")
# 包囲兵
g=game(); put(g,0,"front",0,Card(3,2,4,ability="siege")); e=put(g,1,"front",0,V(4,4,4)); ok(e.atk==2, f"包囲兵 正面 {e}")
g=game(); put(g,0,"front",0,Card(3,2,4,ability="siege")); e=put(g,1,"front",0,V(1,1,2)); ok(e.atk==0, f"包囲兵 下限0 {e}")
# 戦場指揮官
g=game(); f=put(g,0,"front",0,V(1,1,2)); put(g,0,"rear",0,Card(4,3,5,ability="commander")); ok(f.atk==4, f"戦場指揮官 {f}")
# 反逆
g=game(); e=put(g,1,"front",0,V(6,6,4)); h=put(g,1,"rear",1,V(6,3,10)); t=Card(3,0,0,spell="treason"); g.hand[0]=[t,t]
g.cast(0,t,("front",0)); ok(0 not in g.front[1], "反逆 6/4 を破壊"); g.cast(0,t,("rear",1)); ok(h.hp==7, f"反逆 3/10 -> {h}")
# 軍勢
g=game(); put(g,1,"front",0,V(3,3,4)); put(g,0,"front",1,V(1,1,2)); L=Card(4,0,0,spell="legion3"); g.hand[0]=[L]
ok(g.targets(0,L)==[-1,0,1,2], f"軍勢 対象は列 {g.targets(0,L)}"); g.cast(0,L,0)
ok(sorted(g.front[0])==[-1,0,1], f"軍勢 選んだ列と両隣の空き {sorted(g.front[0])}")
# 鏡像
g=game(); d=put(g,0,"front",0,V(8,7,6)); d.hp=1; M=Card(4,0,0,spell="mirror"); g.hand[0]=[M]
ts=g.targets(0,M); g.cast(0,M,("front",0)); cpy=g.rear[0][0]; ok((cpy.atk,cpy.hp,cpy.copy)==(7,6,True) and ts==[("front",0)], f"鏡像 同じ列の後衛に {cpy} 候補{ts}")
g.kill(0,"rear",0); ok(len(g.grave[0])==0, "鏡像のコピーは墓地に行かない")
ok(g.targets(0,M)==[("front",0)], "鏡像 後衛が空けば対象になる"); put(g,0,"rear",0,V(1,1,2)); ok(g.targets(0,M)==[], "鏡像 同じ列が埋まっていれば対象にならない")
# 処刑獣
g=game(); x=put(g,0,"front",0,Card(4,4,4,ability="executioner"),played=0); put(g,1,"front",0,V(2,2,3)); g.battle(0); ok((x.atk,x.hp)==(6,4), f"処刑獣 {x}")
# 災厄の獣
g=game(); put(g,0,"front",0,Card(5,5,5,ability="calamity")); put(g,0,"front",1,V(3,3,3)); put(g,1,"front",0,V(8,7,6),played=1); put(g,1,"rear",3,V(4,3,6))
g.turn=6; g.battle(1)
ok(1 not in g.front[0] and g.front[1].get(0) is None and g.rear[1][3].hp==3, f"災厄の獣 前衛0={g.front[1].get(0)} 自分の列1={g.front[0].get(1)} 後衛={g.rear[1][3]}")
# 孤高の騎士
g=game(); K=Card(6,5,6,ability="lone"); ok(g.cost_of(0,K)==4, "孤高の騎士 ユニットなし -2"); put(g,0,"front",0,V(1,1,2)); ok(g.cost_of(0,K)==6, "孤高の騎士 ユニットあり")
# 災厄の獣を呪文で倒す
g=game(); put(g,1,"front",0,Card(5,5,5,ability="calamity")); put(g,1,"front",1,V(2,2,2)); D=Card(5,0,0,spell="destroy"); g.hand[0]=[D]; g.cast(0,D,("front",0))
ok(1 not in g.front[1], f"抹消で災厄の獣 -> 隣も倒れる {g.front[1]}")

# 第5弾: 「1枚引く」つきスペル・3枚引く・火矢の雨2・守りの結界2
from sim import Card as C
g=game(); g.deck[0]=[V(1,1,2)]*10; S=C(1,0,0,spell="face3_d"); g.hand[0]=[S]; g.cast(0,S); ok(g.life[1]==17 and len(g.hand[0])==1, f"奇襲の矢+引 ライフ{g.life[1]} 手札{len(g.hand[0])}")
g=game(); g.deck[0]=[V(1,1,2)]*10; S=C(4,0,0,spell="draw3"); g.hand[0]=[S]; g.cast(0,S); ok(len(g.hand[0])==3, "3枚引く")
g=game(); a=put(g,1,"front",0,V(2,2,2)); b=put(g,1,"rear",1,V(3,3,4)); R=C(3,0,0,spell="rain2"); g.hand[0]=[R]; g.cast(0,R); ok(0 not in g.front[1] and b.hp==2, "火矢の雨 2ダメージ")
g=game(); g.deck[1]=[V(1,1,2)]*10; Sh=C(1,0,0,spell="shield2_d"); g.hand[1]=[Sh]; g.cast(1,Sh); ok(g.face_dmg(1,5)==3 and len(g.hand[1])==1, "守りの結界 -2 と1枚引く")

# 魔弾（場のスペルの数、本体も可）と火炎（ユニットと本体に2点ずつ）
g=game(); e=put(g,1,"front",0,V(3,3,4)); A=C(2,0,0,spell="arc"); B=C(1,0,0,spell="buff2_d"); g.deck[0]=[V(1,1,2)]*5; u=put(g,0,"front",1,V(1,1,2))
g.hand[0]=[B,A,A]; g.cast(0,B,("front",1)); ok("face" in g.targets(0,A), "魔弾 本体も対象")
g.cast(0,A,("front",0)); ok(e.hp==2, f"魔弾 場のスペル2枚で2点 -> {e}"); g.cast(0,A,"face"); ok(g.life[1]==17, f"魔弾 3枚目で本体に3点 -> {g.life[1]}")
g=game(); e=put(g,1,"front",0,V(3,3,4)); F=C(2,0,0,spell="fire2"); g.hand[0]=[F]; g.cast(0,F,("front",0)); ok(e.hp==2 and g.life[1]==18, "火炎 2点ずつ")
g=game(); F=C(2,0,0,spell="fire2"); ok(g.targets(0,F)==[], "火炎 相手のユニットがいなければ使えない")

# 魔弾は相手のスペルも数える
g=game(); e=put(g,1,"front",0,V(6,3,10)); Sh=C(1,0,0,spell="shield2_d"); g.deck[1]=[V(1,1,2)]*5; g.hand[1]=[Sh]; g.cast(1,Sh); g.turn=6
A=C(2,0,0,spell="arc"); g.hand[0]=[A]; g.cast(0,A,("front",0)); ok(e.hp==8, f"魔弾 相手のスペル1枚＋自身で2点 -> {e}")
