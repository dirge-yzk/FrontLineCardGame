using Godot;
using FrontLine.Core.Engine;
using ECard = FrontLine.Core.Cards.Card;

public partial class Main
{
    // -1 rolls a fresh deck independently for each player on every match.
    readonly int[] matchDecks=[0,-1];
    readonly OptionButton[] matchSelectors=[new(),new()];
    readonly int[] matchOffsets=new int[2];
    readonly Dictionary<Card,int>[] randomPreviews=[new(),new()];
    const int PreviewRows=15;

    Dictionary<Card,int> PreviewDeck(int player)=>matchDecks[player]<0?randomPreviews[player]:lists[matchDecks[player]];

    void PreparePreview(int player){
        matchOffsets[player]=0;
        if(matchDecks[player]>=0)return;
        var rng=new Rng((ulong)Random.Shared.NextInt64());
        randomPreviews[player]=RandomDeck(rng).GroupBy(CardOf).ToDictionary(g=>g.Key,g=>g.Count());
    }

    List<ECard> BuildDeck(int player)=>PreviewDeck(player)
        .SelectMany(p=>Enumerable.Repeat(p.Key.E,p.Value)).ToList();

    void RefreshMatchSelectors(){
        foreach(int player in new[]{Human,Npc}){
            var selector=matchSelectors[player];
            selector.Clear();
            selector.AddItem("ランダム",0);
            for(int i=0;i<deckSelect.ItemCount;i++)
                if(!unsavedDecks.Contains(i))selector.AddItem(deckSelect.GetItemText(i),i+1);
            selector.Select(selector.GetItemIndex(matchDecks[player]+1));
            PreparePreview(player);
        }
    }

    void ScrollMatchDeck(int step){
        int player=pointer.X<720?Human:Npc;
        MovePreview(player,step);
    }

    void MovePreview(int player,int step)=>
        matchOffsets[player]=Math.Clamp(matchOffsets[player]+step,0,Math.Max(0,PreviewDeck(player).Count-PreviewRows));

    bool ReadyToPlay(int index)=>index==-1||lists[index].Values.Sum() is >=20 and <=30
        &&lists[index].All(p=>p.Value<=p.Key.E.MaxCopies);

    void StartMatch(){
        if(!matchDecks.All(ReadyToPlay))return;
        if(matchDecks[Human]>=0)deckSelect.Select(matchDecks[Human]);
        rightOffset=0;
        SetPage(Page.Battle);
        NewGame((ulong)System.Environment.TickCount64,usePreview:true);
    }

    void DrawMatchSetup(){
        Fill(Box(0,0,1440,900),"171310");
        Button(Box(40,32,126,48),"戻る",()=>SetPage(Page.Home));
        Center("デッキ選択",Box(0,24,1440,60),32,Gold);
        DrawMatchDeck(Human,120);
        DrawMatchDeck(Npc,770);
        Center("VS",Box(670,138,100,54),26,Gold,true);
        var start=Box(570,798,300,62);
        if(matchDecks.All(ReadyToPlay))Button(start,"対戦開始",StartMatch,true);
        else Center("20～30枚で同名カードの上限を満たすデッキを選んでください",Box(0,798,1440,62),19,Red);
    }

    void DrawMatchDeck(int player,int x){
        int index=matchDecks[player];
        string tint=player==Human?Blue:Red;
        Center(player==Human?"あなた":"CPU",Box(x,90,550,40),22,tint);
        if(index<0)Button(Box(x+436,202,114,36),"リロール",()=>PreparePreview(player));
        Fill(Box(x,250,550,1),"806344");
        var deck=PreviewDeck(player);
        int total=deck.Values.Sum(), spells=deck.Where(p=>p.Key.Spell).Sum(p=>p.Value);
        Center($"{total} 枚　　 ユニット {total-spells}　 スペル {spells}",Box(x,196,550,48),17,ReadyToPlay(index)?Gold:Red);
        int y=255;
        foreach(var card in cards.Where(deck.ContainsKey).Skip(matchOffsets[player]).Take(PreviewRows)){
            Fill(Box(x,y,550,32),"241f19");
            Center(card.Cost.ToString(),Box(x,y,62,32),18,Blue,true);
            Text(card.Name,Box(x+76,y,265,32),17);
            Center(card.Spell?"スペル":$"{card.Atk} / {card.Hp}",Box(x+350,y,100,32),16,card.Spell?"dac4ec":Ink);
            Center($"× {deck[card]}",Box(x+460,y,80,32),17,Gold);
            y+=34;
        }
        int extra=deck.Count-PreviewRows;
        if(extra>0){
            int offset=matchOffsets[player];
            Fill(Box(x+554,255+offset*440f/extra,4,68),"967954");
            Center($"{offset+1}–{offset+PreviewRows} / {deck.Count} 種",Box(x,768,550,36),15,Gold);
            if(offset>0)Button(Box(x+148,768,48,36),"↑",()=>MovePreview(player,-PreviewRows));
            if(offset<extra)Button(Box(x+354,768,48,36),"↓",()=>MovePreview(player,PreviewRows));
        }
    }
}
