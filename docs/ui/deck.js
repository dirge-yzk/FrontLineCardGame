// Snapshot of CardPool.All. The full C# key identifies variants even when the UI hides stat suffixes.
const deckKey='frontline.preview.decks.v2'
const library=pool.map((c,id)=>{
  const name=c.vanilla?'通常兵':c.key.replace(/ \d+\/\d+$/,'').replace(new RegExp('(?<![+])'+c.cost+'$'),'')
  const art=c.spell?4:/竜/.test(name)?5:/巨|獣|粘体|卵/.test(name)?6:
    /弓|射|弩/.test(name)?1:/騎|速攻/.test(name)?3:/槍|先制|将軍|隊長|突入/.test(name)?2:0
  const title=c.vanilla?name+' '+c.atk+'/'+c.hp:name
  return {...c,id,name,title,art,limit:c.vanilla?30:3}
}).sort((a,b)=>a.cost-b.cost||a.id-b.id)
const example=Object.fromEntries(['通常1 2/2','先制兵2','軍医2','補給兵2','隊長3','火矢の雨3','騎兵4','弓兵5','巨人7','竜8']
  .map(prefix=>library.find(c=>c.key.startsWith(prefix))).filter(Boolean).map(c=>[c.key,2]))
const byId=new Map(library.map(c=>[c.id,c]))
let decks=[],active=0,draft,kind,shown
function cleanCounts(raw){
  const result={}
  for(const c of library){
    const n=raw?.[c.key]
    if(Number.isInteger(n)&&n>0&&n<=c.limit)result[c.key]=n
  }
  return result
}
try{
  const prior=JSON.parse(localStorage.getItem(deckKey))
  if(Array.isArray(prior?.decks)){
    decks=prior.decks.map(d=>({name:d.name,cards:cleanCounts(d.cards)}))
    if(decks[prior.active])active=prior.active
  }else{
    const legacy=JSON.parse(localStorage.getItem('frontline.preview.deck.v1'))
    if(legacy)decks.push({name:'マイデッキ',cards:cleanCounts(legacy)})
  }
}catch{}
if(!decks.length)decks.push({name:'初期デッキ',cards:example})
let current
const amount=c=>draft[c.key]||0
const size=()=>Object.values(draft).reduce((a,b)=>a+b,0)
const dirty=()=>library.some(c=>amount(c)!==(decks[current]?.cards[c.key]||0))
const notice=t=>$('#notice').textContent=t
function editDeck(){
  $('#home').close()
  $('#top').hidden=true
  $('#battle').hidden=true
  $('#deck').hidden=false
  loadDeck(active)
  kind='all'
  $('#query').value=$('#mana').value=''
  renderCatalog()
  renderPicks()
  showCard(library.find(c=>c.name==='騎兵')||library[0])
  $('#picks').scrollTop=0
}
const glossary={
  速攻:'出したターンでも本体を攻撃できる',
  直接攻撃:'正面の前衛をすり抜けて本体を攻撃する',
  射撃:'後衛から同じ列の相手の前衛を先に撃つ',
  先制攻撃:'前衛戦の前に正面の前衛を攻撃する',
  貫通:'余ったダメージを同じ列の後衛、いなければ本体に与える',
  撤退:'破壊されたとき手札に戻る',
  猛毒:'戦闘で破壊されると、ダメージを与えてきたユニットも破壊する'
}
function showCard(c){
  shown=c
  const keys=[...c.text.matchAll(/【([^】]+)】/g)].map(m=>m[1])
  const keywordsOnly=keys.length && !c.text.replace(/【[^】]+】/g,'')
  const face=[c.name,c.cost,c.spell?null:c.atk,c.spell?null:c.hp,
    keywordsOnly?keys.join('・'):c.spell?'スペル':c.vanilla?'通常ユニット':'ユニット',
    keywordsOnly?keys.map(k=>glossary[k]||k).join('<br>'):c.text||'能力なし']
  $('#preview').innerHTML=detail(face,c.art)
  for(const row of document.querySelectorAll('#deck [data-card]')){
    row.classList.toggle('current',+row.dataset.card===c.id)
  }
}
function renderCatalog(){
  const q=$('#query').value.trim().normalize('NFKC').toLowerCase()
  const mana=$('#mana').value
  const rows=library.filter(c=>(kind==='all'||c.spell===(kind==='spell')) &&
    (!mana||c.cost===Number(mana)) && (c.key+c.title+c.text).normalize('NFKC').toLowerCase().includes(q))
  $('#matches').textContent=rows.length+' / '+library.length+' 種'
  for(const el of document.querySelectorAll('[data-type]'))el.setAttribute('aria-pressed',el.dataset.type===kind)
  $('#catalog').innerHTML=rows.map(c=>`<button data-card="${c.id}">
    <span class="manaValue">${c.cost}</span><span>${c.name}</span>
    <span class="effect">${c.text||'能力なし'}</span>
    <span class="${c.spell?'spell':'values'}">${c.spell?'スペル':c.atk+' <i>/</i> <b>'+c.hp+'</b>'}</span>
    <span class="copies"></span></button>`).join('')||'<p>条件に合うカードがありません</p>'
  $('#catalog').scrollTop=0
  if(rows.length)showCard(rows[0])
  refreshLimits()
}
function refreshLimits(){
  for(const row of document.querySelectorAll('#catalog button')){
    const count=amount(byId.get(+row.dataset.card))
    row.classList.toggle('in-deck',count>0)
    const copies=row.querySelector('.copies')
    copies.textContent=count
    copies.classList.toggle('zero',count===0)
  }
}
function renderPicks(){
  const total=size()
  const units=library.reduce((n,c)=>n+(c.spell?0:amount(c)),0)
  $('#total').textContent=total+' / 30 枚'
  $('#summary').textContent='ユニット　'+units+'　　 スペル　'+(total-units)
  $('#save').disabled=$('#copyDeck').disabled=total<20||total>30
  $('#picks').innerHTML=library.filter(amount).map(c=>`<button data-card="${c.id}">
    <span class="manaValue">${c.cost}</span><span>${c.title}</span><b>${amount(c)}</b></button>`).join('')
  refreshLimits()
  showCard(shown)
}
for(const pane of [$('#catalog'),$('#picks')]){
  const find=e=>library.find(c=>c.id===Number(e.target.closest('[data-card]')?.dataset.card))
  pane.onmouseover=pane.onfocusin=e=>{
    const c=find(e)
    if(c && c!==shown)showCard(c)
  }
  function adjust(e,delta){
    const c=find(e)
    if(!c)return
    e.preventDefault()
    if(delta<0 && !amount(c))return
    if(delta>0 && (amount(c)>=c.limit||size()>=30)){
      notice(size()>=30?'デッキは30枚までです':'同じカードは3枚までです')
      return
    }
    shown=c
    const n=amount(c)+delta
    if(n)draft[c.key]=n
    else delete draft[c.key]
    notice(dirty()?'未保存':'')
    renderPicks()
    const picked=$('#picks [data-card="'+c.id+'"]')
    if(pane.id==='catalog')picked?.scrollIntoView({block:'nearest'})
    else if(e.detail===0) picked?.focus({preventScroll:true})
  }
  pane.onclick=e=>adjust(e,1)
  pane.oncontextmenu=e=>adjust(e,-1)
  pane.onkeydown=e=>{if(e.key==='Delete'||e.key==='Backspace')adjust(e,-1)}
}
for(const cost of [...new Set(library.map(c=>c.cost))])$('#mana').add(new Option('コスト '+cost,cost))
for(const el of document.querySelectorAll('[data-type]'))el.onclick=()=>{kind=el.dataset.type;renderCatalog()}
$('#query').oninput=$('#mana').onchange=renderCatalog
function updateSelector(){
  const select=$('#savedDecks')
  select.replaceChildren(...decks.map((d,i)=>new Option(d.name,i)))
  if(current===-1)select.add(new Option('新しいデッキ',-1))
  select.value=current
}
function loadDeck(index){
  current=index
  if(index>=0)active=index
  draft={...decks[index]?.cards}
  updateSelector()
  notice('')
}
function saveDeck(name){
  if(name)current=decks.length
  decks[current]={name:name||decks[current].name,cards:{...draft}}
  active=current
  updateSelector()
  try{
    localStorage.setItem(deckKey,JSON.stringify({decks,active}))
    notice('保存しました')
  }catch{notice('このページ内のみ保存')}
}
function saveAs(){
  $('#deckName').value=''
  $('#nameError').textContent=''
  $('#naming').showModal()
  $('#deckName').focus()
}
$('#copyDeck').onclick=saveAs
$('#save').onclick=()=>current<0?saveAs():saveDeck()
$('#nameForm').onsubmit=e=>{
  e.preventDefault()
  const name=$('#deckName').value.trim()
  if(!name||decks.some(d=>d.name===name)){
    $('#nameError').textContent=name?'同じ名前のデッキがあります':'デッキ名を入力してください'
    return
  }
  $('#naming').close()
  saveDeck(name)
}
function confirmEdit(message,action){
  $('#confirm p').textContent=message
  $('#confirm').showModal()
  $('#keep').onclick=()=>$('#confirm').close()
  $('#discard').onclick=()=>{$('#confirm').close();action()}
}
function switchDeck(index){
  const change=()=>{
    loadDeck(index)
    renderPicks()
    $('#picks').scrollTop=0
  }
  if(dirty())confirmEdit('保存していない変更を破棄しますか？',change)
  else change()
}
$('#savedDecks').onchange=e=>{
  const index=Number(e.target.value)
  e.target.value=current
  switchDeck(index)
}
$('#fresh').onclick=()=>switchDeck(-1)
$('#back').onclick=()=>{
  if(dirty())confirmEdit('保存していない変更を破棄しますか？',showTop)
  else showTop()
}
if(location.hash==='#deck')editDeck()
window.onhashchange=()=>{if(location.hash==='#deck' && $('#deck').hidden)editDeck()}
