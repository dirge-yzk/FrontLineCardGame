// One illustrative turn. This module is disposable when the C# rules are available.
const $ = selector => document.querySelector(selector)
const cards = [
  ['盾兵',2,1,5,'高耐久','攻撃 1 ・ 耐久 5'],
  ['弓兵',2,1,1,'後衛射撃','後衛から正面の前衛を先に撃つ'],
  ['槍兵',3,3,4,'貫通','余ったダメージを後衛、いなければ本体に与える'],
  ['騎兵',3,3,3,'速攻','出したターンでも本体を攻撃できる'],
  ['火矢の雨',1,null,null,'スペル','相手の前衛と後衛すべてに 1 ダメージ'],
  ['竜',8,8,9,'先制攻撃・貫通','前衛戦の前に攻撃し、余ったダメージは貫通する'],
  ['巨人',7,7,8,'貫通','余ったダメージを後衛、いなければ本体に与える']
]
function unit(id,x,row,fresh=false){
  return {id,x,row,fresh,atk:cards[id][2],hp:cards[id][3]}
}
let state, selection, center, historyStack, phase
let opening, inspected, dragging, wide, camera
function reset(first=true,expanded=false){
  camera=null
  wide=expanded
  opening=first
  inspected=dragging=null
  state={units:[unit(1,0,0),unit(6,-1,1),unit(0,0,1),unit(2,-1,2),
    unit(0,0,2),unit(3,1,2),unit(1,0,3)],life:16,mana:10,hand:[0,1,3,4,5],spell:0}
  if(first)state={units:[],life:20,mana:2,hand:[0,1,2,3,4,5],spell:0}
  if(wide){
    state.units.push(unit(2,-4,1),unit(3,-3,2),unit(0,-2,1),unit(2,2,1),
      unit(0,3,2),unit(3,4,1))
    state.mana=16
  }
  center=phase=0
  selection=null
  historyStack=[]
  draw()
}
const at=(units,x,row)=>units.find(u=>u.x===x && u.row===row)
const living=units=>units.filter(u=>u.hp>0)
function resolve(source){
  const next=structuredClone(source)
  let units=next.units
  for(const u of units){
    const target=at(units,u.x,1)
    if(!target)continue
    if(u.row===3 && u.id===1){
      target.hp-=u.atk
      const archer=at(units,u.x,0), front=at(units,u.x,2)
      if(archer && front)front.hp-=archer.atk
    }
    if(u.row===2 && u.id===5)target.hp-=u.atk
  }
  units=living(units)
  for(const u of units.filter(u=>u.row===2)){
    const target=at(units,u.x,1)
    if(target){
      target.hp-=u.atk
      u.hp-=target.atk
      if(target.hp<0 && [2,5].includes(u.id)){
        const rear=at(units,u.x,0)
        if(rear)rear.hp+=target.hp
        else next.life+=target.hp
      }
    }else if(!u.fresh || u.id===3) next.life-=u.atk
  }
  next.units=living(units)
  for(const u of next.units){
    if(u.row===3 && !at(next.units,u.x,2))u.row=2
  }
  return next
}
function play(x,row){
  inspected=selection
  historyStack.push(structuredClone(state))
  const id=selection
  state.hand.splice(state.hand.indexOf(id),1)
  state.mana-=cards[id][1]
  if(id===4){
    state.units.forEach(u=>{if(u.row<2)u.hp--})
    state.units=living(state.units)
    state.spell++
  }else state.units.push(unit(id,x,row,true))
  selection=null
  dragging=null
  draw()
}
function end(){
  inspected=null
  selection=null
  phase=1
  draw()
  setTimeout(()=>{
    if(phase!==1)return
    state=resolve(state)
    phase=2
    draw()
  },700)
}
function cancel(){
  if(selection!==null){selection=null;draw()}
}
const position=id=>'--pos:'+ [id%3,Math.floor(id/3)].map(n=>[0.5,50,99.5][n]+'%').join(' ')
function card(id,type='card',hp=cards[id][3],attrs=''){
  return cardFace(cards[id],id,type,hp,attrs)
}
function cardFace([name,cost,atk],id,type,hp,attrs){
  return `<button class="${type} art" style="${position(id)}" data-id="${id}" ${attrs}>
    <span class="cost">${cost}</span><span class="stats"><b>${atk??''}</b>${name}<b>${hp??''}</b></span></button>`
}
function inspect(id,hp){
  inspected=id
  if(id===null){$('aside').innerHTML='';return}
  $('aside').innerHTML=detail(cards[id],id,hp)
}
function detail(data,id,hp=data[3]){
  const [,,atk,max,tag,desc]=data
  return cardFace(data,id,'card',hp,'tabindex="-1"')+
    `<div class="desc"><b>${tag}</b>${desc}${atk && hp<max?'<br>残り耐久 '+hp+' / '+max:''}</div>`
}
function profile(enemy){
  const life=enemy?state.life:opening?20:18
  return `<div class="art portrait" style="${position(enemy?7:8)}"></div>
  <div>${enemy?'CPU':'あなた'}<div class="life">♥ ${life}</div>
  <small>山札 ${opening?(enemy?25:24):(enemy?20:19)}　手札 ${enemy?(opening?5:4):state.hand.length}</small></div>`
}
function lane(x){
  const units=state.units
  const near=units.length?units.some(u=>Math.abs(u.x-x)<=1):x===0
  let html='<div class="lane">'
  for(let row=0;row<4;row++){
    if(row===2)html+='<div class="mid">'+(x===0?'▼<br>▲':'')+'</div>'
    const u=at(units,x,row)
    let content=''
    if(u)content=card(u.id,'tile',u.hp,'data-hp="'+u.hp+'"')
    else if(row>=2 && near && selection!==null && selection!==4){
      const rank=row===2?'前衛':'後衛'
      content=`<button class="place" aria-label="列${x} ${rank}に配置" onclick="play(${x},${row})">${rank}</button>`
    }
    html+='<div class="cell '+(row<2?'enemy':'ally')+'">'+content+'</div>'
  }
  return html+'</div>'
}
function field(){
  const cols=state.units.map(u=>u.x)
  // Keep both playable flanks visible. Clamp zoom before the stats get too small.
  const min=cols.length?Math.min(...cols)-1:0
  const max=cols.length?Math.max(...cols)+1:0
  const span=max-min+1
  const count=Math.max(7,Math.min(11,span))
  if(!camera || camera.min!==min || camera.max!==max){
    center=min>=-3 && max<=3?0:(min+max)/2
    if(span>11)center=min<camera?.min?min+5:max>camera?.max?max-5:Math.round(center)
    camera={min,max}
  }
  if(span>11)center=Math.max(min+5,Math.min(max-5,center))
  else if(count===7)center=Math.max(max-3,Math.min(min+3,0))
  else center=(min+max)/2
  const start=center-(count-1)/2
  const board=$('#field')
  board.style.width=count*128+'px'
  board.style.left=720-count*64+'px'
  board.style.transform='scale('+7/count+')'
  board.innerHTML=Array.from({length:count},(_,i)=>lane(start+i)).join('')+
    (min<start?'<button class="pan" style="left:-40px" onclick="center--;field()">‹</button>':'')+
    (max>=start+count?'<button class="pan" style="right:-40px" onclick="center++;field()">›</button>':'')
  for(const el of document.querySelectorAll('.tile')){
    el.onmouseenter=el.onfocus=el.onclick=()=>inspect(+el.dataset.id,+el.dataset.hp)
  }
  for(const el of document.querySelectorAll('.place')){
    el.ondragover=e=>{e.preventDefault();el.classList.add('over')}
    el.ondragleave=()=>el.classList.remove('over')
    el.ondrop=e=>{e.preventDefault();if(dragging!==null)el.click()}
  }
}
function hint(){
  if(phase===1)return '戦闘中'
  if(phase===2)return 'ターン終了　・　相手の次のマナ '+(3+state.units.length+state.spell)
  if(selection===4)return '右上で発動　・　Esc で解除'
  if(selection!==null)return state.units.length?'配置先を選択':'中央の前衛か後衛を選択'
  return state.spell?'火矢の雨　・　相手のターン終了時に消滅':''
}
function draw(){
  const next=phase===2?state:resolve(state)
  $('#cpu').innerHTML=profile(true)
  $('#me').innerHTML=profile(false)
  $('#pool').innerHTML='<b>'+(phase===2?0:state.mana)+'</b><small>残りマナ</small>'
  $('#pool').title='相手の次のマナ予測　'+(3+next.units.length+next.spell)
  $('#info').textContent=hint()
  field()
  inspect(selection??inspected)
  $('#hand').innerHTML=state.hand.map(id=>{
    const disabled=phase||cards[id][1]>state.mana
    return card(id,selection===id?'card selected':'card',undefined,disabled?'disabled':'draggable="true"')
  }).join('')
  for(const el of document.querySelectorAll('#hand button')){
    const id=+el.dataset.id
    el.onmouseenter=el.onfocus=()=>inspect(id)
    el.onclick=()=>{selection=selection===id?null:id;draw()}
    el.ondragstart=e=>{
      e.dataTransfer.setData('text/plain',String(id))
      dragging=selection=id
      field()
      $('#info').textContent=id===4?'盤面にドロップして発動':hint()
    }
    el.ondragend=()=>{dragging=null;cancel()}
  }
  $('#actions').innerHTML=`<button id="go" ${phase===1?'disabled':''}>${phase===2?'もう一度試す':phase?'戦闘中':selection===4?'火矢の雨を使う':'戦闘フェイズへ'}<b>➤</b></button>
    <small>第 ${opening?1:6} ターン</small>`
  $('#go').onclick=()=>phase===2?reset(opening,wide):selection===4?play():end()
  $('#go').title='本体へのダメージ予測　'+(state.life-next.life)
  $('#undo').hidden=!!phase||(!historyStack.length&&selection===null)
  $('#undo').textContent=selection!==null?'選択を解除':'↶　一手戻す'
}
$('#field').ondragover=e=>{if(dragging===4)e.preventDefault()}
$('#field').ondrop=e=>{if(dragging===4){e.preventDefault();play()}}
$('#undo').onclick=()=>{
  if(selection!==null)cancel()
  else{state=historyStack.pop();inspected=null;draw()}
}
document.oncontextmenu=e=>{if($('#deck').hidden && selection!==null){e.preventDefault();cancel()}}
document.onkeydown=e=>{
  if($('dialog[open]') || $('#battle').hidden)return
  if(e.key==='Escape')cancel()
  if(e.key==='ArrowLeft'||e.key==='ArrowRight'){
    center+=e.key==='ArrowLeft'?-1:1
    field()
  }
}
function fit(){
  $('main').style.zoom=Math.min(innerWidth/1440,innerHeight/900)
}
window.onresize=fit
fit()
function showTop(){
  $('#home').close()
  $('#battle').hidden=true
  $('#deck').hidden=true
  $('#top').hidden=false
  if(location.hash || location.search)history.replaceState(null,'',location.pathname)
}
function startNpc(first=true){
  $('#top').hidden=true
  $('#battle').hidden=false
  reset(first)
}
if(location.search.includes('mid'))startNpc(false)
