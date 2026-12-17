using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public sealed partial class DominoMenu
{
    TreasureWallet wallet;
    RectTransform hud, levelBadge, lifeBadge, moneyBadge, hintButton;
    Text stage, balance;
    TreasureArt[] hearts;
    int lastLives = -1, lastLevel = -1, lastCoins = -1;
    float changedAt;
    string shopMessage = "";
    bool celebrating;
    RectTransform celebrationLayer;
    public void ClearCelebration()
    {
        if (!celebrationLayer) return;
        celebrationLayer.gameObject.SetActive(false);
        Destroy(celebrationLayer.gameObject);
        celebrationLayer=null;
        wallet=TreasureWallet.Load();
        lastCoins=-1;
        moneyBadge.localScale=Vector3.one;
        celebrating=false;
        launcher.gameObject.SetActive(!open && !Previewing);
    }
    RectTransform[] hudControls;
    public bool Previewing { get; private set; }
    public bool CanPreview => !open && !loading && !celebrating && !Previewing;
    bool cancelPreview;
    float previewScale;
    bool previewInput, previewCamera;

    public IEnumerator PreviewChest()
    {
        if (!CanPreview) yield break;
        Previewing=true;
        cancelPreview=false;
        previewScale=Time.timeScale;
        previewCamera=cameraControls && cameraControls.enabled;
        previewInput=controls && controls.enabled;
        if (controls) controls.enabled=false;
        if (cameraControls) cameraControls.enabled=false;
        Time.timeScale=0;
        yield return Celebrate(wallet.Balance+TreasureWallet.Reward);
    }

    public void EndPreview()
    {
        if (!Previewing) return;
        cancelPreview=true;
        Previewing=false;
        Time.timeScale=previewScale;
        if (controls) controls.enabled=previewInput;
        if (cameraControls) cameraControls.enabled=previewCamera;
        launcher.gameObject.SetActive(!open);
    }

    TreasureArt Art(Transform owner,string kind,float x,float y,float size)
    {
        var art=Box(owner,kind,x,y,size,size).gameObject.AddComponent<TreasureArt>();
        art.kind=kind;
        art.raycastTarget=false;
        return art;
    }

    RectTransform Badge(Transform owner,string name,float width)
    {
        var badge=Box(owner,name,0,0,width,73);
        Plate(badge,-4,width,73,Hex("503019"));
        Plate(badge,0,width,73,Gold);
        Plate(badge,0,width-4,69,Hex("032721"));
        Plate(badge,0,width-12,61,Hex("094439"));
        Plate(badge,-1,width-14,58,Hex("043129"));
        return badge;
    }

    Text Caption(Transform owner,string title,float x,int size)
    {
        Label(owner,title,x,1,size,Ivory);
        return owner.GetChild(owner.childCount-1).GetComponent<Text>();
    }

    void ShopBalance()
    {
        var badge=Badge(column,"Wallet",190);
        badge.anchoredPosition=new Vector2(0,105);
        Art(badge,"coin",-53,0,45);
        Caption(badge,wallet.Balance.ToString(),20,31);
    }

    void BuildHud()
    {
        // Hide only the replaced visuals, retaining the original hint logic and hand.
        foreach (string name in new[]{"LevelDisplay","LivesContainer","HintButton"})
        {
            var old=GameObject.Find(name);
            if (!old) continue;
            if (!old.TryGetComponent(out CanvasGroup group)) group=old.AddComponent<CanvasGroup>();
            group.alpha=0;
            group.blocksRaycasts=false;
            group.interactable=false;
        }
        hud=Box(transform,"Treasure HUD",0,0,0,0);
        hud.SetAsFirstSibling();
        levelBadge=Badge(hud,"Level",214);
        Art(levelBadge,"compass",-69,0,52);
        stage=Caption(levelBadge,"LEVEL 1",24,28);

        int count=GameManager.Instance ? GameManager.Instance.MaximumLives : 3;
        hearts=new TreasureArt[count];
        lifeBadge=Badge(hud,"Lives",count*54+38);
        for(int i=0;i<count;i++)
            hearts[i]=Art(lifeBadge,"heart",(i-(count-1)*.5f)*54,0,46);

        moneyBadge=Badge(hud,"Coins",178);
        Art(moneyBadge,"coin",-51,0,46);
        balance=Caption(moneyBadge,wallet.Balance.ToString(),22,29);
        hintButton=Badge(hud,"Hint",166);
        hudControls=new[]{levelBadge,lifeBadge,moneyBadge,hintButton,launcher};
        var face=Plate(hintButton,0,159,65,Hex("F2C477"));
        face.raycastTarget=true;
        var button=hintButton.gameObject.AddComponent<Button>();
        button.targetGraphic=face;
        button.onClick.AddListener(()=>FindFirstObjectByType<HintManager>()?.ShowNextHint());
        Art(hintButton,"bulb",-45,0,45);
        Caption(hintButton,"Hint",20,30).color=Ink;
    }

    void LayoutHud(float scale)
    {
        if (!hud) return;
        float w=safe.width/scale;
        float factor=Mathf.Min(1,w/1080);
        hud.anchoredPosition=(new Vector2(safe.center.x,safe.yMax)-dimensions/2)/scale;
        hud.localScale=Vector3.one*factor;
        float edge=w/(2*factor)-30;
        levelBadge.anchoredPosition=new Vector2(-edge+107,-62);
        lifeBadge.anchoredPosition=new Vector2(-edge+350,-62);
        moneyBadge.anchoredPosition=new Vector2(edge-275,-62);
        hintButton.anchoredPosition=new Vector2(edge-83,-62);
    }

    void LateUpdate()
    {
        var gm=GameManager.Instance;
        if (!hud || !gm || open) return;
        if (cameraControls) cameraControls.FitHud(dimensions,canvas.scaleFactor,hudControls);
        if (lastLevel!=gm.CurrentLevel)
        {
            lastLevel=gm.CurrentLevel;
            stage.text="LEVEL "+lastLevel;
        }
        if (lastLives!=gm.CurrentLives)
        {
            if (lastLives>gm.CurrentLives) changedAt=Time.time;
            lastLives=gm.CurrentLives;
            for(int i=0;i<hearts.Length;i++)
                hearts[i].SetFull(i<lastLives);
        }
        float pulse=Mathf.Clamp01((Time.time-changedAt)/.38f);
        lifeBadge.localScale=Vector3.one*(1+.09f*Mathf.Sin(pulse*Mathf.PI));
        if (!celebrating && lastCoins!=wallet.Balance)
        {
            lastCoins=wallet.Balance;
            balance.text=lastCoins.ToString();
        }
        hintButton.gameObject.SetActive(!gm.IsLevelCompleted && !gm.IsGameOver && !celebrating && !Previewing);
    }

    Image VictoryArt(Transform parent, Sprite sprite, float width, float height)
    {
        var image=Panel(parent,sprite.name,0,0,width,height,Color.white);
        image.sprite=sprite;
        image.preserveAspect=true;
        return image;
    }

    public IEnumerator Celebrate(int total, System.Action nextLevel = null)
    {
        if (celebrating) yield break;
        bool preview=Previewing;
        celebrating=true;
        launcher.gameObject.SetActive(false);
        var layer=Box(transform,"Treasure celebration",0,0,0,0);
        celebrationLayer=layer;
        var curtain=Panel(layer,"Dim",0,0,10000,10000,Color.clear);
        curtain.raycastTarget=true;
        var rays=Art(layer,"rays",0,8,690);
        var chest=Box(layer,"Open chest",0,-8,455,455).gameObject.AddComponent<RawImage>();
        chest.texture=Resources.Load<Texture2D>("Treasure/OpenChest");
        chest.raycastTarget=false;
        // The brightest point of the sprite is just below its midpoint.
        var mouth=Box(chest.transform,"Coin source",0,-4,0,0);
        var glow=Art(chest.transform,"mouthGlow",0,-4,280);
        var glowAlpha=glow.gameObject.AddComponent<CanvasGroup>();
        var title=Box(layer,"Victory title",0,322,600,112);
        var gameUI=FindFirstObjectByType<GameUI>();
        var titleArt=gameUI ? gameUI.CompletionBannerArt : null;
        if (titleArt)
            VictoryArt(title, titleArt, 590, 190);
        else
        {
            Plate(title,0,556,106,Gold);
            Plate(title,0,546,96,Ink);
            Label(title,"LEVEL COMPLETE",0,1,52,Ivory,true);
        }
        var nextArt=gameUI ? gameUI.NextLevelArt : null;
        Button next;
        if (nextArt)
        {
            var buttonRoot=Box(layer,"Next Level",0,-345,385,100);
            var image=VictoryArt(buttonRoot,nextArt,400,134);
            image.raycastTarget=false;
            var hitArea=Plate(buttonRoot,0,385,100,Color.clear);
            hitArea.raycastTarget=true;
            next=buttonRoot.gameObject.AddComponent<Button>();
            next.targetGraphic=image;
            Label(buttonRoot,"NEXT LEVEL",0,3,39,Hex("231B09"));
        }
        else next=ActionButton(layer,"Next Level",0,-345,400,85,()=>{ },"",true);
        bool advance=false;
        next.onClick.AddListener(()=>advance=true);
        title.gameObject.SetActive(false);
        next.gameObject.SetActive(false);
        var reward=Badge(layer,"Reward",270);
        reward.anchoredPosition=new Vector2(0,-250);
        Art(reward,"coin",-87,0,48);
        Caption(reward,"+"+TreasureWallet.Reward+" COINS",25,32).color=Gold;
        const int waveSize=19, count=waveSize*2;
        var coins=new TreasureArt[count];
        for(int i=0;i<count;i++) coins[i]=Art(layer,"coin",0,0,62);
        title.SetAsLastSibling();
        next.transform.SetAsLastSibling();
        float elapsed=0;
        while(layer && celebrationLayer==layer && !advance && !(preview && cancelPreview))
        {
            elapsed+=Time.unscaledDeltaTime;
            float appear=Mathf.Clamp01(elapsed/.55f);
            float titleIn=Mathf.SmoothStep(0,1,(elapsed-.30f)/.28f);
            title.gameObject.SetActive(elapsed>=.30f);
            title.localScale=Vector3.one*(.84f+.16f*titleIn);
            next.gameObject.SetActive(elapsed>=2.95f);
            float pulse=.5f+.5f*Mathf.Sin(elapsed*5.2f);
            glowAlpha.alpha=appear*(.52f+.33f*pulse);
            glow.rectTransform.localScale=new Vector3(.95f+.16f*pulse,.86f+.22f*pulse,1);
            glow.rectTransform.localRotation=Quaternion.Euler(0,0,7*Mathf.Sin(elapsed*2.2f));
            float burst=Mathf.Clamp01((elapsed-.72f)/.24f);
            float size=1+2.55f*Mathf.Pow(appear-1,3)+1.55f*Mathf.Pow(appear-1,2);
            curtain.color=new Color(.006f,.032f,.024f,.64f*appear);
            chest.transform.localScale=Vector3.one*size;
            chest.color=new Color(1,1,1,Mathf.SmoothStep(0,1,appear));
            rays.rectTransform.localRotation=Quaternion.Euler(0,0,elapsed*15);
            rays.rectTransform.localScale=Vector3.one*burst;
            reward.localScale=Vector3.one*Mathf.SmoothStep(0,1,(elapsed-1.15f)/.32f);
            Vector3 end=layer.InverseTransformPoint(moneyBadge.position);
            for(int i=0;i<count;i++)
            {
                // Two fans with different launch speeds converge on the wallet.
                int j=i%waveSize;
                bool second=i>=waveSize;
                float launch=.8f+j*.019f+(second ? .34f : 0);
                float t=Mathf.Clamp01((elapsed-launch)/(second ? 1.61f : 1.68f));
                float fly=Mathf.SmoothStep(0,1,(t-.62f)/.38f);
                float x=((j*7)%waveSize-9)*(second ? -39f : 46f);
                float height=(second ? 115 : 186)+(i*103%177);
                var arc=mouth.localPosition*chest.transform.localScale.x+chest.transform.localPosition +
                    new Vector3(x*t*1.6f,4*height*t*(1-t)-50*t,0);
                var tr=coins[i].rectTransform;
                tr.localPosition=Vector3.Lerp(arc,end,fly);
                float s=((second ? .64f : .82f)+(i%5)*.09f)*Mathf.Clamp01(t*13)*Mathf.Clamp01((1-t)*10);
                coins[i].Spin(t*(11+i%5)+i*1.71f);
                tr.localScale=Vector3.one*s;
                tr.localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*5+i)*32);
            }
            float collected=Mathf.Clamp01((elapsed-2.28f)/.72f);
            balance.text=(total-TreasureWallet.Reward+Mathf.RoundToInt(TreasureWallet.Reward*collected)).ToString();
            moneyBadge.localScale=Vector3.one*(1+.12f*Mathf.Sin(collected*Mathf.PI));
            yield return null;
        }
        if (celebrationLayer==layer) ClearCelebration();
        if (advance)
        {
            if (preview) EndPreview();
            else nextLevel?.Invoke();
        }
    }
}
