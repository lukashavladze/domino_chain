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
            if (left) cameraControls.RotateRight();
            else cameraControls.RotateLeft();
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
        bool accelerate = game && !game.IsGameOver && !celebrating && Domino.AnyFalling;
        // Keep the physics step constant so collision detection has the same resolution at up to 8× real time.
        if (accelerate || fastForwarding) Time.timeScale = accelerate ? 2 * fallSpeed : 1;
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
        int payout=TreasureWallet.LevelReward(GameManager.Instance ? GameManager.Instance.CurrentLevel : wallet.Level);
        yield return Celebrate(wallet.Balance+payout,payout);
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

    Sprite shopFinish;

    // One sliced highlight shared by the cards and miniature enamel pieces.
    Image ShopPlate(Transform parent,float y,float w,float h,Color tint)
    {
        if (!shopFinish)
        {
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;
            for(int yPixel=0;yPixel<64;yPixel++)
            for(int x=0;x<64;x++)
            {
                float dx=Mathf.Max(0,Mathf.Abs(x-31.5f)-19);
                float dy=Mathf.Max(0,Mathf.Abs(yPixel-31.5f)-19);
                float light=.66f+.34f*yPixel/63f;
                tex.SetPixel(x,yPixel,new Color(light,light,light,Mathf.Clamp01(13-Mathf.Sqrt(dx*dx+dy*dy))));
            }
            tex.Apply(false,true);
            shopFinish=Sprite.Create(tex,new Rect(0,0,64,64),Vector2.one*.5f,100,0,
                SpriteMeshType.FullRect,new Vector4(13,13,13,13));
        }
        var image=Plate(parent,y,w,h,tint);
        image.sprite=shopFinish;
        return image;
    }

    void ShopBalance()
    {
        var badge=Badge(column,"Wallet",222);
        badge.anchoredPosition=new Vector2(161,355);
        Art(badge,"coin",-72,0,49);
        var value=Caption(badge,wallet.Balance.ToString("N0"),27,32);
        value.color=Hex("FFE5A1");
        value.rectTransform.sizeDelta=new Vector2(139,46);
        value.horizontalOverflow=HorizontalWrapMode.Wrap;
        value.resizeTextForBestFit=true;
        value.resizeTextMinSize=13;
        value.resizeTextMaxSize=32;
    }

    void ShopTiles(RectTransform sample,Color enamel,Color pip)
    {
        foreach(int j in new[]{-1,1,0})
        {
            var tile=Box(sample,"Domino",j*44,j==0?4:-3,44,82);
            tile.localRotation=Quaternion.Euler(0,0,-j*19);
            ShopPlate(tile,-7,45,83,new Color(0,0,0,.32f));
            ShopPlate(tile,-4,44,82,Color.Lerp(enamel,Color.black,.46f));
            ShopPlate(tile,0,44,82,Color.Lerp(enamel,Color.white,.6f));
            ShopPlate(tile,-1,41,79,enamel);
            Panel(tile,"Groove",0,-1,35,2,Color.Lerp(enamel,Ink,.6f));
            for(int side=-1;side<=1;side+=2)
            {
                int count=2+j+side;
                for(int k=0;k<count;k++)
                {
                    bool center=k==count-1 && count%2==1;
                    float x=center?0:k%2==0?-8:8;
                    float y=side*19+(center?0:k==0 || k==3?8:-8);
                    Plate(tile,y,8,8,pip).rectTransform.anchoredPosition=new Vector2(x,y);
                }
            }
        }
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

    RectTransform RewardFrame(string title,float y,float height,bool highlight)
    {
        var frame=Box(column,title,0,y,548,height);
        Plate(frame,-4,550,height+2,new Color(0,0,0,.35f));
        ShopPlate(frame,0,548,height,highlight?Gold:Hex("B6955D"));
        ShopPlate(frame,0,544,height-4,highlight?Hex("11684E"):Hex("084237"));
        return frame;
    }

    void DrawRewards(bool daily)
    {
        Label(column,daily?"Daily Rewards":"Achievements",-115,355,39,Ivory,true);
        ShopBalance();
        var items=daily?TreasureWallet.Daily:TreasureWallet.Milestones;
        if(daily)
        {
            var login=RewardFrame("Login rewards",227,144,true);
            Label(login,"7-Day Login",-72,44,29,Ivory,true);
            var preview=Box(login,"Sapphire",201,12,140,90);
            preview.localScale=Vector3.one*.72f;
            ShopTiles(preview,Hex("147AF2"),Gold);
            Label(login,wallet.LoginDays>=7?"Unlocked":"Sapphire skin",201,-41,19,Gold);
            for(int i=0;i<7;i++)
            {
                var slot=Box(login,"Day "+(i+1),(i-3)*54-70,-6,48,50);
                bool done=i<wallet.LoginDays;
                bool next=i==wallet.LoginDays;
                ShopPlate(slot,0,48,50,done || next?Gold:Hex("377566"));
                if(!done) ShopPlate(slot,0,44,46,next?Hex("126448"):Hex("052E26"));
                Label(slot,(i+1).ToString(),0,0,25,done?Ink:next?Gold:Hex("A2C1B6"));
            }
            Label(login,"Claim daily   •   Reset 00:00 UTC",-70,-49,19,Ivory);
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
            var row=RewardFrame(item.title,daily?106-(i-start)*82:244-(i-start)*113,daily?74:102,ready);
            var icon=Box(row,"Reward",-225,0,76,70);
            ShopPlate(icon,0,72,daily?60:78,Hex("042E28"));
            if(item.goal==TreasureWallet.Goal.Hints) Art(icon,"bulb",0,0,50);
            else if(item.prize==TreasureWallet.Burgundy)
            {
                ShopPlate(icon,0,60,44,Gold);
                ShopPlate(icon,0,56,40,Hex("982F50"));
                Art(icon,"compass",0,0,34);
            }
            else
            {
                var tiles=Box(icon,"Dominoes",0,0,150,90);
                tiles.localScale=Vector3.one*.39f;
                var skin=Skins[item.prize==TreasureWallet.Amethyst?4:i%4];
                ShopTiles(tiles,Hex(skin.color),skin.id==TreasureWallet.Classic?Ink:Gold);
            }
            var title=Label(row,item.title,-32,daily?15:22,daily?23:26,Ivory);
            title.rectTransform.sizeDelta=new Vector2(288,36);
            title.alignment=TextAnchor.MiddleLeft;
            title.horizontalOverflow=HorizontalWrapMode.Wrap;
            title.resizeTextForBestFit=true;
            title.resizeTextMinSize=17;
            title.resizeTextMaxSize=daily?23:26;
            float rewardY=daily?-15:-19;
            Art(row,"coin",-161,rewardY,31);
            string reward="+"+item.coins;
            if(item.prize==TreasureWallet.Amethyst) reward+="   +   Amethyst skin";
            if(item.prize==TreasureWallet.Burgundy) reward+="   +   Burgundy board";
            var payout=Label(row,reward,5,rewardY,21,Gold); payout.alignment=TextAnchor.MiddleLeft;
            payout.rectTransform.sizeDelta=new Vector2(286,32);
            if(ready)
            {
                var claim=ActionButton(row,"Claim",190,0,142,54,()=>{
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
            else if(done)
            {
                ShopPlate(Box(row,"Collected",190,0,142,48),0,142,48,Hex("075E46"));
                Label(row,"Claimed",190,0,22,Hex("9FFFD4"));
            }
            else
            {
                Label(row,$"{value} / {item.target}",190,10,21,Ivory);
                var track=Box(row,"Progress",190,-14,136,14);
                ShopPlate(track,0,136,14,Hex("927643"));
                Plate(track,0,133,11,Hex("021E19"));
                float width=131f*value/item.target;
                if(width>0) ShopPlate(track,0,width,10,Gold).rectTransform.anchoredPosition=new Vector2((width-131)/2,0);
            }
        }
        int pages=(items.Length+count-1)/count;
        if(pages<=1) return;
        ShopPlate(column,-305,312,60,Hex("06382F"));
        Label(column,$"{listPage+1}  /  {pages}",0,-305,24,Gold);
        if(listPage>0) ActionButton(column,"<",-111,-304,88,54,()=>{listPage--; Draw(page);});
        if(listPage+1<pages) ActionButton(column,">",111,-304,88,54,()=>{listPage++; Draw(page);});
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
        Label(column,"Shop",-188,355,56,Ivory,true);
        ShopBalance();
        ShopPlate(column,269,550,72,Hex("042721"));
        foreach (ShopTab section in System.Enum.GetValues(typeof(ShopTab)))
        {
            bool active=shopTab==section;
            var tab=ActionButton(column,section.ToString(),((int)section-1)*180,270,174,58,()=>{
                shopTab=section; listPage=0; shopMessage=""; Draw(Page.Shop);
            },"",active,!active);
            var title=tab.GetComponentInChildren<Text>();
            title.fontSize=25;
            if(!active) title.color=Hex("C0DCD0");
        }
        bool boardTab = shopTab == ShopTab.Boards;
        bool soundTab = shopTab == ShopTab.Sounds;
        var items = soundTab ? Sounds : boardTab ? Boards : Skins;
        for(int i=listPage*4;i<Mathf.Min(items.Length,listPage*4+4);i++)
        {
            int index=i;
            var item=items[i];
            bool owned=item.id==null || wallet.Owns(item.id);
            bool equipped=soundTab ? wallet.Sound==item.id : boardTab?BoardTheme==i:wallet.Equipped==item.id;
            bool locked=!owned && (item.id==TreasureWallet.Sapphire || item.id==TreasureWallet.Amethyst);
            var card=Box(column,item.name,items.Length-listPage*4==1?0:i%2==0?-140:140,109-(i%4/2)*232,266,218);
            Plate(card,-6,270,222,new Color(0,0,0,.18f));
            Plate(card,-5,266,218,new Color(0,0,0,.32f));
            ShopPlate(card,0,266,218,equipped?Gold:locked?Hex("78837B"):Hex("CDA867"));
            ShopPlate(card,0,262,214,equipped?Hex("11755A"):locked?Hex("233E3B"):Hex("105044"));
            var sample=Box(card,"Preview",0,52,200,96);
            if (soundTab)
            {
                var preview=ActionButton(sample,"Listen",0,0,170,62,()=>PlayMenuSound(item.id),"play");
                preview.GetComponentInChildren<Text>().color=Hex(item.color);
            }
            else if(boardTab)
            {
                sample.localRotation=Quaternion.Euler(26,0,-6);
                ShopPlate(sample,-7,166,90,Hex("41281A"));
                ShopPlate(sample,0,166,90,Gold);
                ShopPlate(sample,0,158,82,Ink);
                ShopPlate(sample,0,154,78,Hex(item.color));
                ShopPlate(sample,0,139,63,Gold);
                ShopPlate(sample,0,136,60,Hex(item.color));
                Art(sample,"compass",0,0,48);
            }
            else ShopTiles(sample,Hex(item.color),item.id==TreasureWallet.Classic?Ink:Ivory);
            Label(card,item.name,0,-14,25,Ivory);
            if(locked || equipped)
            {
                ShopPlate(card,-64,232,56,equipped?Hex("074F3F"):Hex("142F2E"));
                if(equipped)
                    Label(card,"Equipped",0,-64,24,Hex("8AFFCB"));
                else
                {
                    Label(card,"LOCKED",0,-52,16,Hex("B4C7C2"));
                    Label(card,item.id==TreasureWallet.Sapphire?"7 login days":"10 wins • Claim",0,-74,20,Gold);
                }
                continue;
            }
            var button=ActionButton(card,owned?"Equip":"Buy",0,-63,226,56,()=>{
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
            var action=button.GetComponentInChildren<Text>();
            action.fontSize=24;
            if(!owned)
            {
                action.text="Buy";
                action.rectTransform.anchoredPosition=new Vector2(-59,1);
                Art((RectTransform)button.transform,"coin",0,1,36);
                Label(button.transform,TreasureWallet.Cost(item.id).ToString(),53,1,24,Ink);
            }
        }
        Label(column,shopMessage,0,-255,21,Ivory);
        int pages=(items.Length+3)/4;
        if(pages>1)
        {
            ShopPlate(column,-305,312,60,Hex("06382F"));
            Label(column,$"{listPage+1}  /  {pages}",0,-305,24,Gold);
            foreach(int step in new[]{-1,1})
            {
                var nav=ActionButton(column,step<0?"<":">",step*111,-304,88,54,()=>{listPage+=step; Draw(Page.Shop);});
                var colors=nav.colors;
                colors.disabledColor=Hex("849A92");
                nav.colors=colors;
                nav.interactable=listPage+step>=0 && listPage+step<pages;
                nav.GetComponentInChildren<Text>().color=nav.interactable?Gold:Hex("66887D");
            }
        }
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
        hintAction.onClick.AddListener(PlayClick);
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

    public IEnumerator Celebrate(int total, int payout, System.Action nextLevel = null)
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
        next.onClick.AddListener(()=>{ PlayClick(); advance=true; });
        title.gameObject.SetActive(false);
        next.gameObject.SetActive(false);
        var reward=Badge(layer,"Reward",270);
        reward.anchoredPosition=new Vector2(0,-250);
        Art(reward,"coin",-87,0,48);
        Caption(reward,"+"+payout+" COINS",25,32).color=Gold;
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
            balance.text=(total-payout+Mathf.RoundToInt(payout*collected)).ToString();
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
