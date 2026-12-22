using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public sealed partial class DominoMenu
{
    TreasureWallet wallet;
    RectTransform hud, levelBadge, lifeBadge, moneyBadge, hintButton;
    Text stage, balance, hintCount;
    Button hintAction;
    HintManager hints;
    GameObject tutorialPrompt, adOffer;
    RectTransform hintPointer;
    Text adLabel;
    RectTransform hintContents;
    int displayedHints = -1;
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
    RectTransform speedButton, rotateLeft, rotateRight;

    RectTransform RotationButton(bool left)
    {
        var button = ActionButton(transform, left ? "Rotate left" : "Rotate right", 0, 0, 80, 62, () =>
        {
            if (!cameraControls || !cameraControls.isActiveAndEnabled) return;
            if (left) cameraControls.RotateLeft();
            else cameraControls.RotateRight();
        });
        button.GetComponentInChildren<Text>().enabled = false;
        var arrow = Box(button.transform, "Rotation arrow", 0, 0, 42, 42).gameObject.AddComponent<MenuSymbol>();
        arrow.kind = "rotate";
        arrow.color = Gold;
        arrow.raycastTarget = false;
        if (left) arrow.rectTransform.localScale = new Vector3(-1, 1, 1);
        button.gameObject.SetActive(false);
        return (RectTransform)button.transform;
    }
    Text speedLabel;
    int fallSpeed = 1;
    bool fastForwarding;

    void CycleSpeed()
    {
        fallSpeed = fallSpeed == 4 ? 1 : fallSpeed * 2;
        speedLabel.text = fallSpeed + "×";
        UpdateFallSpeed();
    }

    void UpdateFallSpeed()
    {
        if (open || Previewing || Time.timeScale == 0) return;
        var game = GameManager.Instance;
        bool accelerate = game && !game.IsGameOver && !celebrating && Domino.AnyFalling && fallSpeed > 1;
        // Keep the physics step constant so collision detection has the same resolution at 4×.
        if (accelerate || fastForwarding) Time.timeScale = accelerate ? fallSpeed : 1;
        fastForwarding = accelerate;
    }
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
        badge.anchoredPosition=new Vector2(163,350);
        Art(badge,"coin",-53,0,45);
        Caption(badge,wallet.Balance.ToString(),20,31);
    }

    RectTransform shortcuts,exitButton;
    int listPage;
    enum ShopTab { Dominoes, Boards, Sounds }
    ShopTab shopTab;
    AudioSource menuAudio;

    void PlayMenuSound(string id)
    {
        var clip = DominoSoundManager.LoadSound(id);
        if (!clip) return;
        if (!menuAudio)
        {
            menuAudio = gameObject.AddComponent<AudioSource>();
            menuAudio.playOnAwake = false;
            menuAudio.spatialBlend = 0;
        }
        menuAudio.Stop();
        menuAudio.clip = clip;
        menuAudio.volume = id == "confetti" ? .55f : .44f;
        menuAudio.Play();
    }

    void HomeShortcuts()
    {
        exitButton=(RectTransform)ActionButton(column,"Exit Game",0,-343,270,66,()=>Draw(Page.Quit),"exit",false,true).transform;
        shortcuts=Box(column,"Rewards",0,0,0,0);
        foreach(bool daily in new[]{true,false})
        {
            var button=ActionButton(shortcuts,daily?"Events":"Achievements",0,0,244,72,
                ()=>Draw(daily?Page.Events:Page.Achievements));
            button.GetComponentInChildren<Text>().fontSize=24;
            if(wallet.HasReward(daily))
            {
                var dot=Plate(button.transform,30,25,25,Hex("FF374B"));
                dot.rectTransform.anchoredPosition=new Vector2(111,30);
                dot.type=Image.Type.Simple;
                Panel(dot.transform,"Glint",-3,4,5,4,Ivory);
            }
        }
    }

    void LayoutShortcuts(bool compact,float scale)
    {
        if (!shortcuts) return;
        shortcuts.anchoredPosition=compact ? new Vector2(0,-345) :
            new Vector2(safe.width*.755f/scale-155,32);
        for(int i=0;i<2;i++)
            ((RectTransform)shortcuts.GetChild(i)).anchoredPosition=compact ?
                new Vector2(i==0?-129:129,0) : new Vector2(0,51-i*102);
        exitButton.anchoredPosition=new Vector2(0,compact?-417:-343);
    }

    void Pager(int pages)
    {
        if(pages<=1) return;
        Label(column,$"{listPage+1}  /  {pages}",0,-278,24,Gold);
        if(listPage>0) ActionButton(column,"<",-118,-278,84,54,()=>{listPage--; Draw(page);});
        if(listPage+1<pages) ActionButton(column,">",118,-278,84,54,()=>{listPage++; Draw(page);});
    }

    void DrawRewards(bool daily)
    {
        Label(column,daily?"Events":"Achievements",-105,350,daily?54:39,Ivory,true);
        ShopBalance();
        var items=daily?TreasureWallet.Daily:TreasureWallet.Milestones;
        if(daily)
        {
            Label(column,"7-day login   /   Sapphire skin",0,279,26,Gold);
            for(int i=0;i<7;i++)
            {
                var slot=Box(column,"Day "+(i+1),(i-3)*74,219,66,64);
                bool done=i<wallet.LoginDays;
                Plate(slot,0,66,64,done?Gold:Hex("105346"));
                Label(slot,(i+1).ToString(),0,0,27,done?Ink:Ivory);
            }
            Label(column,wallet.LoginDays==7?"Sapphire unlocked   •   Daily reset 00:00 UTC":"Claim login each day   •   Reset 00:00 UTC",0,159,21,Ivory);
        }
        int count=daily?6:5;
        int start=listPage*count;
        for(int i=start;i<Mathf.Min(start+count,items.Length);i++)
        {
            int index=i;
            var item=items[i];
            bool done=wallet.Claimed(daily,i);
            int value=Mathf.Min(wallet.Progress(item.goal),item.target);
            bool ready=!done && value>=item.target;
            var row=Box(column,item.title,0,daily?92-(i-start)*78:220-(i-start)*99,534,74);
            Plate(row,0,534,daily?72:90,Hex("07382F"));
            Label(row,item.title,-85,14,24,Ivory);
            string reward="+"+item.coins+" coins";
            if(item.prize==TreasureWallet.Amethyst) reward+="  +  Amethyst skin";
            if(item.prize==TreasureWallet.Burgundy) reward+="  +  Burgundy board";
            Label(row,reward,-85,-15,20,Gold);
            if(ready)
            {
                var claim=ActionButton(row,"Claim",178,0,146,55,()=>{
                    var latest=TreasureWallet.Load();
                    if(latest.Claim(daily,index))
                    {
                        latest.Save();
                        DominoAnalytics.Reward(daily,index,item.coins);
                    }
                    Draw(page);
                },"",true);
                claim.GetComponentInChildren<Text>().fontSize=26;
            }
            else Label(row,done?"Claimed":$"{value} / {item.target}",178,0,22,done?Gold:Ivory);
        }
        Pager((items.Length+count-1)/count);
    }

    static readonly (string name,string id,string color)[] Skins={
        ("Classic",TreasureWallet.Classic,"FFF1D6"),("Emerald",TreasureWallet.Emerald,"24BA82"),
        ("Ruby and Gold",TreasureWallet.Ruby,"CA3057"),("Sapphire",TreasureWallet.Sapphire,"147AF2"),
        ("Amethyst",TreasureWallet.Amethyst,"A342EB")
    };
    static readonly (string name,string id,string color)[] Boards={
        ("Walnut",null,"995934"),("Midnight Atlas",null,"204579"),("Burgundy Atlas",TreasureWallet.Burgundy,"982F50")
    };

    static readonly (string name,string id,string color)[] Sounds = {
        ("Classic",TreasureWallet.DefaultSound,"FFDF85"), ("Rosewood",TreasureWallet.Wood,"FFB17D"),
        ("Crystal",TreasureWallet.Crystal,"80E5FF"), ("Bubble Pop",TreasureWallet.Pop,"A8EDAC")
    };

    void DrawShop()
    {
        Label(column,"Shop",-105,350,56,Ivory,true);
        ShopBalance();
        foreach (ShopTab section in System.Enum.GetValues(typeof(ShopTab)))
        {
            var tab=ActionButton(column,section.ToString(),((int)section-1)*173,256,164,62,()=>{
                shopTab=section; listPage=0; shopMessage=""; Draw(Page.Shop);
            },"",shopTab==section);
            tab.GetComponentInChildren<Text>().fontSize=24;
        }
        bool boardTab = shopTab == ShopTab.Boards;
        bool soundTab = shopTab == ShopTab.Sounds;
        var items = soundTab ? Sounds : boardTab ? Boards : Skins;
        for(int i=listPage*4;i<Mathf.Min(items.Length,listPage*4+4);i++)
        {
            int index=i;
            var item=items[i];
            var card=Box(column,item.name,i%2==0?-129:129,112-(i%4/2)*210,244,198);
            Plate(card,0,244,198,Hex("063129"));
            var sample=Box(card,"Preview",0,49,140,70);
            if (soundTab)
            {
                var preview = ActionButton(sample,"Listen",0,0,170,54,()=>PlayMenuSound(item.id),"play");
                preview.GetComponentInChildren<Text>().color = Hex(item.color);
            }
            else if(boardTab)
            {
                Plate(sample,0,132,72,Gold);
                Plate(sample,0,124,64,Hex(item.color));
            }
            else for(int j=-1;j<=1;j++)
            {
                var tile=Box(sample,"Domino",j*42,0,34,68);
                tile.localRotation=Quaternion.Euler(0,0,-j*12);
                Plate(tile,0,34,68,Hex(item.color));
                Color pip=item.id==TreasureWallet.Classic?Ink:Ivory;
                Panel(tile,"Line",0,0,27,2,pip);
                Panel(tile,"Pip",0,15,6,6,pip);
                Panel(tile,"Pip",-6,-10,6,6,pip);
                Panel(tile,"Pip",6,-21,6,6,pip);
            }
            Label(card,item.name,0,-6,23,Ivory);
            bool owned=item.id==null || wallet.Owns(item.id);
            bool equipped=soundTab ? wallet.Sound==item.id : boardTab?BoardTheme==i:wallet.Equipped==item.id;
            if(!owned && (item.id==TreasureWallet.Sapphire || item.id==TreasureWallet.Amethyst))
            {
                Label(card,item.id==TreasureWallet.Sapphire?"7 login days":"10 wins • Claim",0,-57,22,Gold);
                continue;
            }
            var button=ActionButton(card,equipped?"Equipped":owned?"Equip":"Buy  "+TreasureWallet.Cost(item.id),0,-57,202,56,()=>{
                wallet=TreasureWallet.Load();
                if(!owned)
                {
                    if(wallet.Buy(item.id))
                    {
                        wallet.Save();
                        DominoAnalytics.Purchase(item.id,TreasureWallet.Cost(item.id));
                        shopMessage=item.name+" unlocked";
                    }
                    else shopMessage=$"Earn {TreasureWallet.Cost(item.id)-wallet.Balance} more coins";
                }
                else if (soundTab && wallet.Equip(item.id))
                {
                    wallet.Save();
                    if (DominoSoundManager.Instance) DominoSoundManager.Instance.EquipSound(wallet.Sound);
                    PlayMenuSound(item.id);
                    shopMessage=item.name+" equipped";
                }
                else if(boardTab)
                {
                    BoardTheme = index;
                    ApplyBoardTheme();
                    shopMessage=item.name+" equipped";
                }
                else if(startup ? wallet.Equip(item.id) : DominoSkinManager.Instance && DominoSkinManager.Instance.EquipSkin(item.id))
                {
                    if(startup) wallet.Save();
                    shopMessage=item.name+" equipped";
                }
                Draw(Page.Shop);
            },"",!owned);
            button.interactable=!equipped;
            button.GetComponentInChildren<Text>().fontSize=24;
        }
        Label(column,shopMessage,0,-229,22,Ivory);
        Pager((items.Length+3)/4);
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
        var speed = ActionButton(transform,"1×",0,0,162,62,CycleSpeed,"fast");
        speedButton = (RectTransform)speed.transform;
        speedLabel = speed.GetComponentInChildren<Text>();
        speedLabel.fontSize = 30;
        speedButton.gameObject.SetActive(false);
        rotateLeft = RotationButton(true);
        rotateRight = RotationButton(false);
        hudControls=new[]{levelBadge,lifeBadge,moneyBadge,hintButton,launcher,speedButton,rotateLeft,rotateRight};
        hints = FindFirstObjectByType<HintManager>();
        if (hints && hints.Indicator)
        {
            foreach (var old in hints.Indicator.GetComponentsInChildren<Graphic>(true))
                old.enabled = false;
            var hand = Box(hints.Indicator,"Guide hand",-15,0,80,80);
            hand.localRotation = Quaternion.Euler(0,0,180);
            hand.localScale = Vector3.one * .8f;
            DrawGlove(hand);
        }
        var face = Plate(hintButton,0,158,64,Hex("E9A12F"));
        face.raycastTarget = true;
        hintAction = hintButton.gameObject.AddComponent<Button>();
        hintAction.targetGraphic = face;
        hintAction.onClick.AddListener(() =>
        {
            var game = GameManager.Instance;
            if (!game || !hints) return;
            if (game.HintsRemaining > 0) hints.ShowNextHint();
            else if (!game.TutorialActive) DominoAds.WatchRewarded(game.RewardHints);
        });
        hintContents = Box(hintButton,"Hints",0,0,158,64);
        Plate(hintContents,2,154,56,Hex("FFDF85"));
        Art(hintContents,"bulb",-54,1,39);
        Caption(hintContents,"Hint",-7,25).color = Ink;
        var counter = Box(hintContents,"Remaining",51,1,44,44);
        Plate(counter,0,46,46,Gold);
        Plate(counter,0,41,41,Hex("043129"));
        hintCount = Caption(counter,"",0,25);

        hintPointer = Box(hintButton,"Tap Hint",0,-73,80,80);
        DrawGlove(hintPointer);
        adOffer = Box(hintButton,"Rewarded hints",0,0,158,64).gameObject;
        Plate(adOffer.transform,0,158,64,Hex("FFDF85"));
        adLabel = Label(adOffer.transform,"Watch ad",0,13,20,Ink);
        Label(adOffer.transform,"+2 hints",0,-12,22,Ink);

        tutorialPrompt = Box(hintButton,"First move",0,0,158,64).gameObject;
        Plate(tutorialPrompt.transform,0,158,64,Hex("FFDF85"));
        Label(tutorialPrompt.transform,"Tap the",0,13,21,Ink);
        Label(tutorialPrompt.transform,"starter",0,-12,23,Ink);
    }

    void LayoutHud(float scale)
    {
        if (!hud) return;
        speedButton.anchoredPosition = (new Vector2(safe.xMax,safe.yMin)-dimensions/2)/scale + new Vector2(-106,57);
        rotateLeft.anchoredPosition = launcher.anchoredPosition + Vector2.right * 139;
        rotateRight.anchoredPosition = speedButton.anchoredPosition + Vector2.left * 139;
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
        if (!hud || !gm) return;
        UpdateFallSpeed();
        bool canRotate = cameraControls && !open && !Previewing && !celebrating &&
            !gm.IsGameOver && !gm.IsLevelCompleted && !gm.TutorialActive;
        rotateLeft.gameObject.SetActive(canRotate);
        rotateRight.gameObject.SetActive(canRotate);
        speedButton.gameObject.SetActive(!open && !Previewing && !celebrating && !gm.IsGameOver &&
            !gm.TutorialActive && (!gm.IsLevelCompleted || Domino.AnyFalling));
        if (open) return;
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
        bool playing = !gm.IsLevelCompleted && !gm.IsGameOver && !celebrating && !Previewing;
        hintButton.gameObject.SetActive(playing);
        if (!playing) return;

        bool guide = gm.TutorialActive && !gm.WaitingForTutorialHint;
        bool offer = !gm.TutorialActive && gm.HintsRemaining == 0;
        launcher.gameObject.SetActive(!gm.TutorialActive);
        hintPointer.gameObject.SetActive(gm.WaitingForTutorialHint);
        if (gm.WaitingForTutorialHint)
            hintPointer.anchoredPosition = new Vector2(15,-71 + Mathf.Sin(Time.unscaledTime*5)*6);
        tutorialPrompt.SetActive(guide);
        adOffer.SetActive(offer);
        hintContents.gameObject.SetActive(!guide && !offer);
        if (guide && hints) hints.GuideFirstLevel();
        if (offer) adLabel.text = DominoAds.RewardAvailable ? "Watch ad" : "Ad unavailable";
        hintAction.interactable = !guide && hints && !hints.Showing &&
            (!offer || DominoAds.RewardAvailable);
        if (displayedHints != gm.HintsRemaining)
        {
            displayedHints = gm.HintsRemaining;
            hintCount.text = displayedHints.ToString();
        }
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
            if (!title.gameObject.activeSelf && elapsed >= .30f) PlayMenuSound("confetti");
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
