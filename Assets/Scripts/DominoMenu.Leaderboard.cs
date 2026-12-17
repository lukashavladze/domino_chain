using UnityEngine;
using UnityEngine.UI;
using System;
using System.Text.RegularExpressions;

public sealed partial class DominoMenu
{
    void DrawRankings()
    {
        Label(column,"Leaderboard",0,329,64,Ivory,true);
        Ornament(275,90);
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

    void NameForm()
    {
        Label(column,"Choose a public nickname",0,166,32,Ivory);
        Label(column,"Your name and level will be visible to players.",0,110,21,Gold);
        var field=Box(column,"Nickname",0,20,466,84);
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
        var row=Box(parent,"Place "+rank,0,0,500,58);
        row.anchorMin=row.anchorMax=new Vector2(.5f,1);
        row.anchoredPosition=new Vector2(0,-31-index*62);
        Plate(row,0,500,56,mine ? Gold : index%2==0 ? Hex("0B4036") : Hex("063129"));
        RankText(row,"#"+rank,-195,0,23,mine ? Ink : rank<=3 ? Gold : Ivory);
        var label=RankText(row,name,-6,0,25,mine ? Ink : Ivory);
        label.rectTransform.sizeDelta=new Vector2(258,48);
        label.alignment=TextAnchor.MiddleLeft;
        label.horizontalOverflow=HorizontalWrapMode.Wrap;
        label.resizeTextForBestFit=true;
        label.resizeTextMinSize=14;
        label.resizeTextMaxSize=25;
        RankText(row,level.ToString(),194,0,26,mine ? Ink : Gold);
    }

    async void RankList(RectTransform panel)
    {
        Plate(panel,0,540,412,Ink);
        Label(panel,"RANK",-195,236,20,Gold);
        Label(panel,"TOP 20",0,236,21,Gold);
        Label(panel,"LEVEL",194,236,20,Gold);
        var view=Box(panel,"Standings",0,0,512,376);
        view.gameObject.AddComponent<Image>().color=Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
        var scroll=view.gameObject.AddComponent<ScrollRect>();
        var rows=Box(view,"Players",0,0,504,376);
        rows.anchorMin=rows.anchorMax=rows.pivot=new Vector2(.5f,1);
        scroll.content=rows;
        scroll.viewport=view;
        scroll.horizontal=false;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity=42;
        var status=RankText(panel,"Loading rankings…",0,0,26,Ivory);
        Plate(panel,-251,532,66,Gold);
        var self=RankText(panel,"You    •    Level "+TreasureWallet.Load().Level,0,-251,26,Ink);
        ActionButton(panel,"Back",-176,-344,148,68,()=>Draw(Page.Home));
        ActionButton(panel,"Edit name",0,-344,180,68,()=>{
            foreach(Transform t in panel) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            Label(panel,"Leaderboard",0,329,64,Ivory,true);
            NameForm();
        });
        ActionButton(panel,"Refresh",176,-344,148,68,()=>Draw(Page.Leaderboard));
        try
        {
            var data=await RankingService.Read();
            if(!panel || panel!=column || !status || !status.gameObject.activeInHierarchy) return;
            status.text="";
            rows.sizeDelta=new Vector2(504,Mathf.Max(376,data.rows.Count*62));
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
