using System;
using System.Collections;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

// Startup hosts the title UI. Gameplay gets a separate pause overlay.
[DefaultExecutionOrder(-500)]
public sealed partial class DominoMenu : MonoBehaviour
{
    enum Page { Home, Shop, Settings, Quit, Leaderboard, Age, NoAds, Events, Achievements }
    const string VolumeKey = "DominoMenu.Volume";
    const string MotionKey = "DominoMenu.Motion";
    static readonly Color Gold = Hex("E8BE78"), Ivory = Hex("FFF1D6"), Ink = Hex("04241F");
    Canvas canvas;
    RectTransform screen, column, launcher;
    Button noAdsShortcut, buyNoAds, restoreNoAds;
    Text buyNoAdsLabel, noAdsStatus;
    RawImage backdrop;
    Image shade;
    Font heading, body;
    Sprite rounded;
    Texture2D corners;
    InputManager controls;
    BoardCameraController cameraControls;
    bool inputWasOn, cameraWasOn, started, open, motion, pointerBlocked;
    float previousTime, openedAt;
    Page page;
    const string GamePath = "Assets/Scenes/SampleScene.unity";
    const string StartupPath = "Assets/Scenes/Startup.unity";

    static bool enteringGame;
    bool startup, loading;
    AsyncOperation preload;
    Rect safe, reportedSafe;
    Vector2 dimensions;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        enteringGame = false;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneReady;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneReady;
        Install();
    }

    static void SceneReady(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) Install();
    }

    static void Install()
    {
        if ((SceneManager.GetActiveScene().path == StartupPath || FindFirstObjectByType<GameManager>())
            && !FindFirstObjectByType<DominoMenu>())
            new GameObject("Domino Menu", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster), typeof(DominoMenu));
    }

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        controls = FindFirstObjectByType<InputManager>();
        cameraControls = FindFirstObjectByType<BoardCameraController>();
        body = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        heading = Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","Noto Serif","serif"}, 100);
        if (!heading) heading = body;
        MakeCorners();
        screen = Box(transform,"Title screen",0,0,0,0);
        screen.anchorMin = Vector2.zero;
        screen.anchorMax = Vector2.one;
        backdrop = Box(screen,"Domino artwork",0,0,0,0).gameObject.AddComponent<RawImage>();
        backdrop.texture = Resources.Load<Texture2D>("DominoMenu/Title");
        shade = Panel(screen,"Shade",0,0,0,0,Color.clear);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.raycastTarget = true;
        if (Application.platform == RuntimePlatform.IPhonePlayer)
        {
            noAdsShortcut = ActionButton(screen,"No ads",0,0,162,62,()=>Draw(Page.NoAds));
            noAdsShortcut.gameObject.SetActive(false);
        }
        launcher = Box(transform,"In game",0,0,162,62);
        ActionButton(launcher,"Menu",0,0,162,62,Show,"menu");
        motion = PlayerPrefs.GetInt(MotionKey,1) != 0;
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey,AudioListener.volume);
        startup = SceneManager.GetActiveScene().path == StartupPath;
        wallet = TreasureWallet.Load();
        if (!startup) { BuildHud(); ApplyBoardTheme(); }
        if (startup) RankingService.Checkpoint(wallet.Level);
        Layout();
        if (enteringGame && !startup)
        {
            enteringGame = false;
            started = true;
            screen.gameObject.SetActive(false);
            return;
        }
        // Direct Play from the gameplay scene remains useful while editing.
        Show();
        StartCoroutine(LoadingScreen());
    }

    IEnumerator LoadingScreen()
    {
        loading = true;
        if (column) { column.gameObject.SetActive(false); Destroy(column.gameObject); }
        column = Box(screen,"Loading",0,0,560,760);
        Layout();
        Ornament(260,110);
        Label(column,"DOMINO",0,166,105,Ivory,true);
        Label(column,"C H A I N",0,65,68,Gold,true);

        var tiles = new RectTransform[7];
        for (int i=0;i<tiles.Length;i++)
        {
            var tile = Box(column,"Domino", (i-3)*46-10, -89, 22, 58);
            tile.pivot = new Vector2(.5f,0);
            Panel(tile,"Gold edge",0,0,22,58,Gold);
            Panel(tile,"Face",0,0,18,54,i%2==0 ? Ivory : Ink);
            Color pip = i%2==0 ? Ink : Gold;
            Panel(tile,"Divider",0,0,16,2,pip);
            Panel(tile,"Pip",0,13,5,5,pip);
            Panel(tile,"Pip",-4,-8,4,4,pip);
            Panel(tile,"Pip",4,-18,4,4,pip);
            tiles[i]=tile;
        }
        Panel(column,"Track",0,-151,438,6,Hex("385047"));
        var fill=Panel(column,"Progress",-219,-151,0,6,Gold).rectTransform;
        fill.pivot=new Vector2(0,.5f);
        Label(column,"L O A D I N G",0,-211,23,Ivory);
        yield return null;

        if (startup)
        {
            if (!Application.CanStreamedLevelBeLoaded(GamePath))
            {
                Label(column,"Gameplay scene missing from build",0,-281,23,Ivory);
                ActionButton(column,"Exit Game",0,-352,250,68,Quit);
                yield break;
            }
            preload = SceneManager.LoadSceneAsync(GamePath,LoadSceneMode.Single);
            preload.allowSceneActivation=false;
        }

        float start=Time.realtimeSinceStartup;
        float shown=0;
        while (true)
        {
            float elapsed=Time.realtimeSinceStartup-start;
            // Unity reports 0.9 when a scene is ready but activation is held.
            float ready=preload==null ? 1 : Mathf.Clamp01(preload.progress/.9f);
            shown=Mathf.MoveTowards(shown,ready,Time.unscaledDeltaTime*1.05f);
            fill.sizeDelta=new Vector2(438*shown,6);
            if (motion)
            {
                for (int i=0;i<tiles.Length;i++)
                {
                    float phase=Mathf.Clamp01((elapsed%1.55f-i*.115f)/.48f);
                    tiles[i].localRotation=Quaternion.Euler(0,0,-36*Mathf.Sin(phase*Mathf.PI));
                }
            }
            if (shown>=1 && elapsed>=(motion ? 1.45f : .35f)) break;
            yield return null;
        }
        loading=false;
        Draw(Page.Home);
    }

    void Layout()
    {
        dimensions = canvas.pixelRect.size;
        reportedSafe = safe = Screen.safeArea;
        if (safe.width < 1 || safe.height < 1 || safe.xMax > dimensions.x || safe.yMax > dimensions.y) safe = new Rect(Vector2.zero,dimensions);
        bool compact = safe.width / safe.height < 1.22f;
        float scale = Mathf.Max(.1f, Mathf.Min(safe.height/900f, safe.width/(compact ? 650f : 1250f)));
        canvas.scaleFactor = scale;
        launcher.anchoredPosition = (new Vector2(safe.xMin,safe.yMin)-dimensions/2)/scale + new Vector2(106,57);
        if (noAdsShortcut)
            noAdsShortcut.GetComponent<RectTransform>().anchoredPosition =
                (new Vector2(safe.xMax,safe.yMax)-dimensions/2)/scale - new Vector2(106,57);
        LayoutHud(scale);
        shade.color = compact ? new Color(0,.055f,.045f,.76f) : Color.clear;
        float aspect = backdrop.texture ? (float)backdrop.texture.width/backdrop.texture.height : 1.78f;
        float height = Mathf.Max(dimensions.y,dimensions.x/aspect)/scale;
        backdrop.rectTransform.sizeDelta = new Vector2(height*aspect,height);
        backdrop.rectTransform.anchoredPosition = new Vector2(compact ? -.16f*height*aspect : 0,0);
        LayoutShortcuts(compact,scale);
        if (column) column.anchoredPosition = (safe.center-dimensions/2)/scale -
            Vector2.right * (compact ? 0 : safe.width*.255f/scale);
    }

    void Show()
    {
        if (open || celebrating || Previewing) return;
        open = true;
        previousTime = Time.timeScale;
        Time.timeScale = 0;
        inputWasOn = controls && (pointerBlocked || controls.enabled);
        cameraWasOn = cameraControls && cameraControls.enabled;
        if (controls) controls.enabled = false;
        if (cameraControls) cameraControls.enabled = false;
        pointerBlocked = false;
        screen.gameObject.SetActive(true);
        launcher.gameObject.SetActive(false);
        if (started) Draw(Page.Home);
    }

    RectTransform playPointer;

    void AddPlayPointer(Transform play)
    {
        playPointer = Box(play,"Tap Play",174,0,80,80);
        playPointer.localRotation = Quaternion.Euler(0,0,55);
        DrawGlove(playPointer);
    }

    void DrawGlove(RectTransform hand)
    {
        // Draw the glove outline first so the overlapping fingers share one border.
        void Part(float x,float y,float w,float h,float border,Color color)
        {
            var part = Plate(hand,y,w+border,h+border,color);
            part.rectTransform.anchoredPosition = new Vector2(x,y);
        }
        void Glove(float border, Color color)
        {
            Part(-15,13,13,47,border,color);
            Part(0,-11,46,35,border,color);
            Part(-23,-8,14,22,border,color);
            for (int i=0;i<3;i++) Part(-3+11*i,2-i*3,11,19,border,color);
        }
        Glove(10,Ink);
        Glove(6,Gold);
        Glove(0,Ivory);
        Part(1,-28,38,13,6,Ink);
        Part(1,-28,38,13,3,Gold);
        Part(1,-28,36,11,0,Hex("08715D"));
        Part(1,-28,7,7,0,Gold);
    }

    void Play()
    {
        if (startup)
        {
            if (loading || preload==null) return;
            loading = true;
            enteringGame = true;
            Time.timeScale = previousTime;
            column.gameObject.SetActive(false);
            Label(screen,"Loading…",0,0,32,Ivory);
            preload.allowSceneActivation = true;
            return;
        }
        started = true;
        open = false;
        screen.gameObject.SetActive(false);
        launcher.gameObject.SetActive(true);
        Time.timeScale = previousTime;
        if (controls) controls.enabled = inputWasOn;
        if (cameraControls) cameraControls.enabled = cameraWasOn;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

#if UNITY_EDITOR
    void StartTutorialTest()
    {
        TreasureWallet.StartTutorialTest();
        if (startup)
        {
            wallet = TreasureWallet.Load();
            Draw(Page.Home);
            return;
        }
        Time.timeScale = 1;
        enteringGame = false;
        SceneManager.LoadScene(GamePath);
    }
#endif

    void Update()
    {
#if UNITY_EDITOR
        // Temporary level browsing uses the same isolated save as F3.
        if (CanPreview && Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame &&
            GameManager.Instance && !GameManager.Instance.IsGameOver)
        {
            GameManager.Instance.SkipLevelForTesting(BoardTheme);
            return;
        }
        if (!loading && Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
        {
            StartTutorialTest();
            return;
        }
#endif
        if (reportedSafe != Screen.safeArea || dimensions != canvas.pixelRect.size)
            Layout();
        if (hud) hud.gameObject.SetActive(!open);
        if (open && playPointer)
        {
            float tap = motion ? Mathf.Sin(Time.unscaledTime * 5f) : 0;
            playPointer.anchoredPosition = new Vector2(174 + 7 * tap, -5 * tap);
        }
        if (open && !loading && page == Page.NoAds) UpdateNoAdsPage();
        if (loading || celebrating || Previewing) return;
        if (open && (page==Page.Home || page==Page.Events) && wallet.DailyDate!=TreasureWallet.Today)
            Draw(page);
        if (!open && controls)
        {
            // The existing game uses physics raycasts independently of the EventSystem.
            var pointer = Pointer.current;
            bool over = pointer != null && RectTransformUtility.RectangleContainsScreenPoint(
                launcher,pointer.position.ReadValue());
            if (pointer != null && hintButton) over |= RectTransformUtility.RectangleContainsScreenPoint(
                hintButton,pointer.position.ReadValue());
            if (pointer != null && speedButton && speedButton.gameObject.activeInHierarchy)
                over |= RectTransformUtility.RectangleContainsScreenPoint(speedButton,pointer.position.ReadValue());
            if (pointer != null && rotateLeft && rotateLeft.gameObject.activeInHierarchy)
            {
                var position = pointer.position.ReadValue();
                over |= RectTransformUtility.RectangleContainsScreenPoint(rotateLeft, position) ||
                        RectTransformUtility.RectangleContainsScreenPoint(rotateRight, position);
            }
            if (over && controls.enabled) { controls.enabled = false; pointerBlocked = true; }
            if (!over && pointerBlocked) { controls.enabled = true; pointerBlocked = false; }
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame &&
            !(open && page == Page.Home && wallet.NeedsTutorial) &&
            !(GameManager.Instance && GameManager.Instance.TutorialActive))
        {
            if (!open) Show();
            else if (page != Page.Home) Draw(Page.Home);
            else if (started) Play();
            else Draw(Page.Quit);
        }
        if (open && motion && column)
        {
            float t = Mathf.Clamp01((Time.unscaledTime-openedAt)/.25f);
            column.localScale = Vector3.one * (1-.035f*Mathf.Pow(1-t,3));
        }
    }

    void Draw(Page next)
    {
        if (!DominoAds.HasAgeSelection) next=Page.Age;
        if (next!=Page.Shop) shopMessage="";
        if (next!=page) listPage=0;
        if (next==Page.Home || next==Page.Shop || next==Page.Events || next==Page.Achievements)
            wallet=TreasureWallet.Load();
        shortcuts=null;
        page = next;
        if (noAdsShortcut) noAdsShortcut.gameObject.SetActive(startup && page == Page.Home);
        openedAt = Time.unscaledTime;
        if (column) { column.gameObject.SetActive(false); Destroy(column.gameObject); }
        column = Box(screen,next.ToString(),0,0,560,760);
        Layout();
        if (page == Page.Age)
        {
            Label(column,"Select your birth year",0,283,51,Ivory,true);
            var viewport=Box(column,"Birth years",0,0,450,420);
            viewport.gameObject.AddComponent<Image>().color=Ink;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            var rows=Box(viewport,"Years",0,0,430,121*62);
            rows.anchorMin=rows.anchorMax=rows.pivot=new Vector2(.5f,1);
            rows.anchoredPosition=Vector2.zero;
            scroll.content=rows;

            var track=Plate(column,0,16,420,Hex("194337"));
            track.rectTransform.anchoredPosition=new Vector2(240,0);
            track.raycastTarget=true;
            var scrollbar=track.gameObject.AddComponent<Scrollbar>();
            var handle=Box(track.transform,"Scroll handle",0,0,16,0);
            handle.sizeDelta=Vector2.zero;
            var thumb=Plate(handle,0,14,34,Gold);
            scrollbar.handleRect=handle;
            scrollbar.targetGraphic=thumb;
            scrollbar.direction=Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar=scrollbar;
            scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            int selected=0;
            var confirm=ActionButton(column,"Continue",0,-320,350,75,()=>SaveAge(selected),"",true);
            confirm.interactable=false;
            Button previous=null;
            for (int i=0;i<=120;i++)
            {
                int year=DateTime.UtcNow.Year-i;
                Button row=null;
                row=ActionButton(rows,year.ToString(),0,0,420,56,()=>{
                    if (previous) previous.targetGraphic.color=Color.white;
                    selected=year;
                    previous=row;
                    row.targetGraphic.color=Gold;
                    confirm.interactable=true;
                });
                var rect=(RectTransform)row.transform;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);
                rect.anchoredPosition=new Vector2(0,-31-i*62);
            }
            scroll.verticalNormalizedPosition=1;
            return;
        }
        if (page == Page.Leaderboard) { DrawRankings(); return; }
        if (page == Page.NoAds)
        {
            DrawNoAdsPage();
            return;
        }
        if (page == Page.Home)
        {
            Ornament(322,100);
            Label(column,"DOMINO",0,228,105,Ivory,true);
            Label(column,"C H A I N",0,127,68,Gold,true);
            Ornament(60,232);
            var play = ActionButton(column,started ? "Resume" : "Play Game",0,-35,464,100,Play,"play",true);
            if (!started && wallet.NeedsTutorial) AddPlayPointer(play.transform);
            ActionButton(column,"Shop",-121,-152,222,82,()=>Draw(Page.Shop),"shop");
            ActionButton(column,"Settings",121,-152,222,82,()=>Draw(Page.Settings),"settings");
            ActionButton(column,"Leaderboard",0,-250,464,74,()=>Draw(Page.Leaderboard));
            HomeShortcuts();
            if (!started && wallet.NeedsTutorial)
            {
                foreach (var action in column.GetComponentsInChildren<Button>(true))
                    action.interactable = action == play;
                if (noAdsShortcut) noAdsShortcut.gameObject.SetActive(false);
            }
            Layout();
            return;
        }
        if (page==Page.Events || page==Page.Achievements || page==Page.Shop)
        {
            if (page==Page.Shop) DrawShop();
            else DrawRewards(page==Page.Events);
            ActionButton(column,"Back",0,-387,232,66,()=>Draw(Page.Home),"back",false,true);
            return;
        }
        Ornament(272,122);
        Label(column,page==Page.Quit ? "Exit Game?" : page.ToString(),0,180,76,Ivory,true);
        if (page == Page.Settings)
        {
            ActionButton(column,"Privacy policy",0,-208,400,62,()=>
                Application.OpenURL("https://lukashavladze.github.io/domino-chain-privacy/"));
            if (DominoAds.IsAdult && DominoAds.PrivacyRequired)
                ActionButton(column,"Privacy choices",0,-286,400,62,DominoAds.Options);
            Label(column,"MASTER   VOLUME",0,76,23,Gold);
            ActionButton(column,"−",-169,-3,96,76,()=>Volume(-.1f));
            Label(column,Mathf.RoundToInt(AudioListener.volume*100)+"%",0,-3,38,Ivory);
            ActionButton(column,"+",169,-3,96,76,()=>Volume(.1f));
            ActionButton(column,"Menu motion    "+(motion?"On":"Off"),0,-112,434,78,()=>
            {
                motion = !motion;
                PlayerPrefs.SetInt(MotionKey,motion?1:0);
                PlayerPrefs.Save();
                Draw(Page.Settings);
            });
        }
        else
        {
            Label(column,"Leave Domino Chain?",0,66,31,Ivory);
            ActionButton(column,"Exit Game",0,-52,434,90,Quit,"exit",true);
        }
        ActionButton(column,page==Page.Quit ? "Cancel" : "Back",0,page==Page.Settings ? (DominoAds.IsAdult && DominoAds.PrivacyRequired ? -378 : -302) : -246,252,76,
            ()=>Draw(Page.Home),"back",false,true);
    }

    void DrawNoAdsPage()
    {
        DominoNoAds.Connect();
        Ornament(272,122);
        Label(column,"No ads",0,180,76,Ivory,true);
        Label(column,"Remove ads between levels",0,76,27,Ivory);
        Label(column,"Continue without watching an ad",0,34,27,Ivory);
        buyNoAds = ActionButton(column,"Buy",0,-56,430,82,DominoNoAds.Buy,"",true);
        buyNoAdsLabel = buyNoAds.GetComponentInChildren<Text>();
        restoreNoAds = ActionButton(column,"Restore purchases",0,-154,430,62,DominoNoAds.Restore);
        noAdsStatus = Label(column,"",0,-227,23,Ivory);
        ActionButton(column,"Back",0,-308,252,66,()=>Draw(Page.Home),"back",false,true);
        UpdateNoAdsPage();
    }

    void UpdateNoAdsPage()
    {
        bool owned = DominoNoAds.Owned;
        string price = DominoNoAds.Price;
        buyNoAdsLabel.text = owned ? "Owned" : string.IsNullOrEmpty(price) ? "Buy" : "Buy · " + price;
        buyNoAds.interactable = DominoNoAds.CanBuy;
        restoreNoAds.interactable = DominoNoAds.CanRestore;
        noAdsStatus.text = owned ? "" : DominoNoAds.Status;
    }

    void SaveAge(int year)
    {
        DominoAds.SelectBirthYear(year);
        Draw(Page.Home);
    }

    void Volume(float delta)
    {
        AudioListener.volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume+delta)*10)/10);
        PlayerPrefs.SetFloat(VolumeKey,AudioListener.volume);
        PlayerPrefs.Save();
        Draw(Page.Settings);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDestroy()
    {
        if (Previewing) EndPreview();
        if (fastForwarding) Time.timeScale = 1;
        else if (open) Time.timeScale = previousTime;
        if (controls && (open || pointerBlocked)) controls.enabled = pointerBlocked || inputWasOn;
        if (open && cameraControls) cameraControls.enabled = cameraWasOn;
        if (shopFinish) { Destroy(shopFinish.texture); Destroy(shopFinish); }
        if (clickSource && clickSource.clip) Destroy(clickSource.clip);
        if (rounded) Destroy(rounded);
        if (corners) Destroy(corners);
        if (heading && heading != body) Destroy(heading);
    }

    static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString("#"+value,out var color);
        return color;
    }

    static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
    {
        var r = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent,false);
        r.sizeDelta = new Vector2(w,h);
        r.anchoredPosition = new Vector2(x,y);
        return r;
    }

    static Image Panel(Transform parent,string name,float x,float y,float w,float h,Color color)
    {
        var img = Box(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    void MakeCorners()
    {
        corners = new Texture2D(48,48,TextureFormat.RGBA32,false);
        corners.wrapMode = TextureWrapMode.Clamp;
        for (int x=0;x<48;x++)
        for (int y=0;y<48;y++)
        {
            var p = new Vector2(Mathf.Max(0,Mathf.Abs(x-23.5f)-7),Mathf.Max(0,Mathf.Abs(y-23.5f)-7));
            corners.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(17-p.magnitude)));
        }
        corners.Apply(false,true);
        rounded = Sprite.Create(corners,new Rect(0,0,48,48),Vector2.one*.5f,100,0,
            SpriteMeshType.FullRect,new Vector4(18,18,18,18));
    }

    Image Plate(Transform parent,float y,float w,float h,Color color)
    {
        var img = Panel(parent,"Plate",0,y,w,h,color);
        img.sprite = rounded;
        img.type = Image.Type.Sliced;
        return img;
    }

    Text Label(Transform parent,string value,float x,float y,int size,Color color,bool title=false)
    {
        var t = Box(parent,value,x,y,600,size*1.6f).gameObject.AddComponent<Text>();
        t.font = title ? heading : body;
        t.fontStyle = FontStyle.Bold;
        t.text = value;
        t.color = color;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        if (title)
        {
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(0,-4);
            shadow.effectColor = Hex("69421E");
        }
        return t;
    }

    void Ornament(float y,float extent)
    {
        foreach (int sign in new[]{-1,1})
        {
            Panel(column,"Fillet",sign*(extent+24)/2,y,extent-24,2,Gold);
            Panel(column,"Diamond",sign*18,y,5,5,Gold).rectTransform.localRotation=Quaternion.Euler(0,0,45);
        }
        Panel(column,"Diamond",0,y,14,14,Gold).rectTransform.localRotation=Quaternion.Euler(0,0,45);
    }

    AudioSource clickSource;

    public void PlayClick()
    {
        if (!clickSource)
        {
            // Short, damped two-tone tap, separate from the shop sound previews.
            const int rate=44100;
            var samples=new float[3528];
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float phase=2*Mathf.PI*t;
                samples[i]=Mathf.Min(1,t*1800)*Mathf.Exp(-95*t)*
                    (.58f*Mathf.Sin(phase*(790-1900*t))+.3f*Mathf.Sin(phase*1290)+.12f*Mathf.Sin(phase*2700));
            }
            clickSource=gameObject.AddComponent<AudioSource>();
            clickSource.playOnAwake=false;
            clickSource.clip=AudioClip.Create("Button tap",samples.Length,1,rate,false);
            clickSource.clip.SetData(samples,0);
            clickSource.volume=.34f;
        }
        clickSource.Play();
    }

    Button ActionButton(Transform parent,string name,float x,float y,float w,float h,
        Action action,string icon="",bool main=false,bool plain=false)
    {
        var rect = Box(parent,name,x,y,w,h);
        if (!plain)
        {
            Plate(rect,-5,w,h,main ? Hex("845620") : Hex("011A16"));
            Plate(rect,0,w,h,main ? Hex("FFF1B4") : Hex("AF925B"));
        }
        var fill = Plate(rect,0,w-4,h-4,plain ? Color.clear : main ? Hex("F2C477") : Hex("07382F"));
        fill.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        var palette = button.colors;
        palette.highlightedColor = new Color(1.26f,1.22f,1.18f);
        palette.pressedColor = new Color(.8f,.74f,.62f);
        button.colors = palette;
        button.onClick.AddListener(()=>{ PlayClick(); action(); });
        Color ink = main ? Ink : plain ? Gold : Ivory;
        int size = icon=="tile" ? 27 : h==62 && w>200 ? 25 : main ? 38 : w<190 ? 24 : w<250 ? 28 : 30;
        Label(rect,name,icon=="" ? 0 : 21,1,size,ink);
        if (icon!="")
        {
            float offset = icon=="tile" ? 191 : main ? 104 : w>400 ? 166 : w<190 ? 43 : name=="Settings" ? 63 : name=="Shop" ? 48 : name=="Back" ? 50 : 76;
            var symbol = Box(rect,icon,-offset,0,34,34).gameObject.AddComponent<MenuSymbol>();
            symbol.kind=icon;
            symbol.color=main ? Ink : Gold;
            symbol.raycastTarget=false;
        }
        return button;
    }
}
