using UnityEngine;
using UnityEngine.UI;
using System;
using System.Text.RegularExpressions;

public sealed partial class DominoMenu
{
    void DrawRankings()
    {
        RankingHeader();
        if (RankingService.Name=="") { NameForm(); return; }
        RankList(column);
    }

    Text RankText(Transform parent,string value,float x,float y,int size,Color color)
    {
        Label(parent,value,x,y,size,color);
        var t=parent.GetChild(parent.childCount-1).GetComponent<Text>();
        t.supportRichText=false;
        return t;
    }

    void RankingHeader()
    {
        Label(column,"Leaderboard",0,355,56,Ivory,true);
        Ornament(302,154);
    }

    void NameForm()
    {
        RewardFrame("Player profile",0,478,false);
        Label(column,"Choose a public nickname",0,166,32,Ivory);
        Label(column,"Your name and level will be visible to players.",0,110,21,Gold);
        var field=Box(column,"Nickname",0,20,466,84);
        ShopPlate(field,0,470,88,Gold);
        var bg=Plate(field,0,466,84,Ink);
        bg.raycastTarget=true;
        var input=field.gameObject.AddComponent<InputField>();
        input.targetGraphic=bg;
        var edit=RankText(field,"",0,0,32,Ivory);
        edit.rectTransform.sizeDelta=new Vector2(428,66);
        edit.horizontalOverflow=HorizontalWrapMode.Wrap;
        input.textComponent=edit;
        input.placeholder=RankText(field,"Enter name",0,0,29,Gold);
        input.characterLimit=14;
        input.text=RankingService.Name;
        var hint=RankText(column,"2–14 letters, numbers or spaces",0,-63,22,Gold);
        ActionButton(column,"Save name",0,-158,400,82,()=>{
            string name=Regex.Replace(input.text.Trim()," +"," ");
            if (!Regex.IsMatch(name,@"^[a-zA-Z0-9 ]{2,14}$"))
            { hint.text="Use 2–14 English letters, numbers or spaces"; return; }
            RankingService.SetName(name);
            Draw(Page.Leaderboard);
        },"",true);
        ActionButton(column,"Back",0,-309,240,74,()=>Draw(Page.Home));
    }

    void RankRow(Transform parent,int index,int rank,string name,int level,bool mine)
    {
        var row=Box(parent,"Place "+rank,0,0,506,62);
        row.anchorMin=row.anchorMax=new Vector2(.5f,1);
        row.anchoredPosition=new Vector2(0,-34-index*68);
        bool medal=rank<=3;
        Color metal=rank==1?Hex("FFDC83"):rank==2?Hex("D5E5ED"):Hex("F4AF79");
        ShopPlate(row,0,506,62,mine?Gold:medal?metal:Hex("347062"));
        ShopPlate(row,0,502,58,mine?Hex("138464"):index%2==0?Hex("105145"):Hex("0B4036"));
        var badge=Box(row,"Rank",-202,0,76,46);
        if(medal)
        {
            Plate(badge,-2,48,48,Hex("49301A"));
            Plate(badge,0,48,48,metal);
            Plate(badge,0,42,42,Color.Lerp(metal,Ink,.28f));
            Plate(badge,0,38,38,metal);
        }
        RankText(badge,medal?rank.ToString():"#"+rank,0,0,24,medal?Ink:Ivory);
        var label=RankText(row,name,-14,0,25,mine?Hex("FFF1BA"):Ivory);
        label.rectTransform.sizeDelta=new Vector2(258,48);
        label.alignment=TextAnchor.MiddleLeft;
        label.horizontalOverflow=HorizontalWrapMode.Wrap;
        label.resizeTextForBestFit=true;
        label.resizeTextMinSize=14;
        label.resizeTextMaxSize=25;
        var score=Box(row,"Level",193,0,98,42);
        ShopPlate(score,0,98,42,Hex("042B24"));
        RankText(score,level.ToString(),0,0,25,Gold);
    }

    async void RankList(RectTransform panel)
    {
        RewardFrame("Top players",44,476,false);
        Label(panel,"RANK",-207,250,19,Gold);
        Label(panel,"TOP 20 PLAYERS",-26,250,20,Gold);
        Label(panel,"LEVEL",188,250,19,Gold);
        var view=Box(panel,"Standings",-5,12,510,408);
        view.gameObject.AddComponent<Image>().color=Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
        var scroll=view.gameObject.AddComponent<ScrollRect>();
        var rows=Box(view,"Players",0,0,510,408);
        rows.anchorMin=rows.anchorMax=rows.pivot=new Vector2(.5f,1);
        scroll.content=rows;
        scroll.viewport=view;
        scroll.horizontal=false;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity=42;
        var rail=Box(panel,"Scroll track",258,12,8,398);
        Plate(rail,0,8,398,Ink);
        var thumb=Plate(rail,0,8,0,Gold);
        thumb.rectTransform.sizeDelta=Vector2.zero;
        var bar=rail.gameObject.AddComponent<Scrollbar>();
        bar.direction=Scrollbar.Direction.BottomToTop;
        bar.handleRect=thumb.rectTransform;
        bar.targetGraphic=thumb;
        scroll.verticalScrollbar=bar;
        scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        var status=RankText(panel,"Loading rankings…",0,12,26,Ivory);
        ShopPlate(panel,-246,548,76,Gold);
        ShopPlate(panel,-246,542,70,Hex("0C674F"));
        var self=RankText(panel,"You    •    Level "+TreasureWallet.Load().Level,0,-246,26,Hex("FFE6A4"));
        ActionButton(panel,"Back",-184,-349,160,68,()=>Draw(Page.Home));
        ActionButton(panel,"Edit name",0,-349,180,68,()=>{
            foreach(Transform t in panel) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            RankingHeader();
            NameForm();
        });
        ActionButton(panel,"Refresh",184,-349,160,68,()=>Draw(Page.Leaderboard),"",true).GetComponentInChildren<Text>().fontSize=24;
        try
        {
            var data=await RankingService.Read();
            if(!panel || panel!=column || !status || !status.gameObject.activeInHierarchy) return;
            status.text="";
            rows.sizeDelta=new Vector2(510,Mathf.Max(408,data.rows.Count*68));
            int i=0, rank=0, last=-1;
            foreach(var r in data.rows)
            {
                if(last!=r.level) rank=i+1;
                last=r.level;
                RankRow(rows,i++,rank,r.name,r.level,r.mine);
            }
            self.text="Your rank   #"+data.rank+"     •     Level "+data.level;
        }
        catch(Exception e)
        {
            if(status) status.text=e is InvalidOperationException && e.Message=="setup"
                ? "Online rankings coming soon" : "Offline — tap Refresh to retry";
            Debug.LogWarning("Leaderboard unavailable: "+e.GetBaseException().GetType().Name);
        }
    }
}
