using System;
using System.Collections.Concurrent;
using UnityEngine;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;

// Keep one ad cache across the startup menu and gameplay scenes.
public sealed class DominoAds : MonoBehaviour
{
    const string Test = "ca-app-pub-3940256099942544/";
    const string Live = "ca-app-pub-9219903637701882/";
#if DOMINO_LIVE_ADS && !UNITY_EDITOR && !DEVELOPMENT_BUILD && (UNITY_ANDROID || UNITY_IOS)
    const bool Production = true;
#else
    const bool Production = false;
#endif
#if UNITY_IOS
    const string LifeId = Production ? Live+"1103673886" : Test+"1712485313";
    const string BreakId = Production ? Live+"6356000565" : Test+"4411468910";
#else
    const string LifeId = Production ? Live+"1678388954" : Test+"5224354917";
    const string BreakId = Production ? Live+"2384965962" : Test+"1033173712";
#endif
    const string AgeKey = "DominoChain.BirthYear";
    const string PersonalizationKey = "DominoChain.AllowAdPersonalization";
    static int BirthYear => PlayerPrefs.GetInt(AgeKey);

    public static bool HasAgeSelection => BirthYear > 0;
    public static bool IsAdult => HasAgeSelection && DateTime.UtcNow.Year - BirthYear > 18;
#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int DominoTrackingAuthorized();
#endif

    public static void SelectBirthYear(int year)
    {
        if (HasAgeSelection) return;
        int latest=DateTime.UtcNow.Year;
        if (year>latest || year<latest-120) return;
        PlayerPrefs.SetInt(AgeKey,year);
        PlayerPrefs.Save();
    }

    static bool MayPersonalize()
    {
        // UMP governs serving eligibility. Preserve an explicit opt-out from older versions.
        bool personalized = IsAdult && PlayerPrefs.GetInt(PersonalizationKey,1)==1;
#if !UNITY_EDITOR
        personalized &= ConsentInformation.CanRequestAds();
#endif
#if UNITY_IOS && !UNITY_EDITOR
        personalized &= DominoTrackingAuthorized() == 1;
#endif
        return personalized;
    }

    static AdRequest CreateRequest(bool mayPersonalize)
    {
        var request = new AdRequest();
        // UMP signals still determine whether Google may serve personalized, limited or no ads.
        if (!mayPersonalize) request.Extras.Add("npa", "1");
        return request;
    }

    static DominoAds instance;
    readonly ConcurrentQueue<Action> queue = new();
    RewardedAd life;
    InterstitialAd pauseAd;
    bool ready, busy, lifeLoading, breakLoading, privacy;
    float nextLife, nextBreak, lifeExpiry, breakExpiry, nextConsent;
    bool requestingConsent, initialized;
    bool cacheMayPersonalize;
    static float Now => Time.realtimeSinceStartup;
    public static bool PrivacyRequired => instance && instance.privacy;
    public static bool LifeAvailable => DominoNoAds.Owned || RewardAvailable;
    public static bool RewardAvailable =>
        (IsAdult && instance && instance.ready && !instance.busy &&
        instance.cacheMayPersonalize == MayPersonalize() &&
        instance.life != null && Now < instance.lifeExpiry && instance.life.CanShowAd());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
        if (!instance) new GameObject("Domino Ads").AddComponent<DominoAds>();
#endif
    }

    void Awake()
    {
        instance=this;
        DontDestroyOnLoad(gameObject);
    }

    void RefreshConsent()
    {
        requestingConsent=true;
        ConsentInformation.Update(new ConsentRequestParameters(), error => queue.Enqueue(()=>{
            if(error!=null) { ConsentComplete(); return; }
            ConsentForm.LoadAndShowConsentFormIfRequired(e=>queue.Enqueue(ConsentComplete));
        }));
    }

    void ConsentComplete()
    {
        privacy=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
        nextConsent=Now+120;
        requestingConsent=false;
        if (ConsentInformation.CanRequestAds())
        {
            if (initialized) ready=true;
            else InitializeAds();
        }
    }

    public static void Options()
    {
        var ads=instance;
        if(!ads || ads.busy || !ads.privacy) return;
        ads.busy=true;
        ConsentForm.ShowPrivacyOptionsForm(e=>ads.queue.Enqueue(()=>{
            ads.busy=false;
            ads.ClearAds();
            ads.ready=ads.initialized && ConsentInformation.CanRequestAds();
        }));
    }

    int generation;
    void InitializeAds()
    {
        requestingConsent=true;
        MobileAds.Initialize(status=>queue.Enqueue(()=>{
            initialized=ready=status!=null;
            requestingConsent=false;
            nextConsent=Now+120;
        }));
    }

    void Update()
    {
        while(queue.TryDequeue(out var action)) action();
        if (DominoNoAds.Owned && pauseAd != null)
        {
            pauseAd.Destroy();
            pauseAd = null;
        }
        if (!IsAdult) return;
        if (!ready && !requestingConsent && Now>=nextConsent)
        {
#if UNITY_EDITOR
            InitializeAds();
#else
            RefreshConsent();
#endif
        }
        if(!ready || busy) return;
        if(life!=null && Now>=lifeExpiry){life.Destroy();life=null;}
        if(pauseAd!=null && Now>=breakExpiry){pauseAd.Destroy();pauseAd=null;}
        bool mayPersonalize = MayPersonalize();
        if (cacheMayPersonalize != mayPersonalize)
        {
            ClearAds();
            cacheMayPersonalize = mayPersonalize;
        }
        int version=generation;
        if(life==null && !lifeLoading && Now>=nextLife)
        {
            lifeLoading=true;
            RewardedAd.Load(LifeId,CreateRequest(mayPersonalize),(ad,error)=>queue.Enqueue(()=>{
                if(version!=generation){ad?.Destroy();return;}
                lifeLoading=false;
                life=ad;
                lifeExpiry=Now+3300;
                nextLife=Now+(ad==null ? 30 : 0);
                if(error!=null) Debug.LogWarning("Continue ad: "+error.GetMessage());
            }));
        }
        if(!DominoNoAds.Owned && pauseAd==null && !breakLoading && Now>=nextBreak)
        {
            breakLoading=true;
            InterstitialAd.Load(BreakId,CreateRequest(mayPersonalize),(ad,error)=>queue.Enqueue(()=>{
                if(version!=generation){ad?.Destroy();return;}
                breakLoading=false;
                pauseAd=ad;
                breakExpiry=Now+3300;
                nextBreak=Now+(ad==null ? 30 : 0);
                if(error!=null) Debug.LogWarning("Level break ad: "+error.GetMessage());
            }));
        }
    }

    public static void Watch(Action award)
    {
        if (DominoNoAds.Owned)
        {
            award();
            return;
        }
        WatchRewarded(award);
    }

    public static void WatchRewarded(Action award)
    {
        if(!RewardAvailable) return;
        var ads=instance;
        var ad=ads.life;
        ads.life=null;
        ads.busy=true;
        bool finished=false, earned=false, granted=false;
        void Grant()
        {
            if(!finished || !earned || granted) return;
            granted=true;
            award();
        }
        void Finish()
        {
            if(finished) return;
            finished=true;
            ads.busy=false;
            ad.Destroy();
            Grant();
        }
        ad.OnAdFullScreenContentClosed+=()=>ads.queue.Enqueue(Finish);
        ad.OnAdFullScreenContentFailed+=e=>ads.queue.Enqueue(Finish);
        try { ad.Show(reward=>ads.queue.Enqueue(()=>{earned=true;Grant();})); }
        catch(Exception e){ Debug.LogException(e); Finish(); }
    }

    public static void LevelBreak(int level,Action advance)
    {
        var ads=instance;
        if(DominoNoAds.Owned || level<=10 || (level-10)%4!=0 || !IsAdult || !ads || !ads.ready || ads.busy ||
            ads.cacheMayPersonalize != MayPersonalize() ||
            ads.pauseAd==null || Now>=ads.breakExpiry || !ads.pauseAd.CanShowAd())
        { advance(); return; }
        var ad=ads.pauseAd;
        ads.pauseAd=null;
        ads.busy=true;
        bool done=false;
        void Finish()
        {
            if(done) return;
            done=true;
            ads.busy=false;
            ad.Destroy();
            advance();
        }
        ad.OnAdFullScreenContentClosed+=()=>ads.queue.Enqueue(Finish);
        ad.OnAdFullScreenContentFailed+=e=>ads.queue.Enqueue(Finish);
        try { ad.Show(); }
        catch(Exception e){ Debug.LogException(e); Finish(); }
    }

    void ClearAds()
    {
        generation++;
        lifeLoading=breakLoading=false;
        life?.Destroy();
        pauseAd?.Destroy();
        life=null;
        pauseAd=null;
    }

    void OnApplicationQuit()
    {
        // Release ads before Unity starts destroying the SDK's scene objects.
        ClearAds();
    }

    void OnDestroy()
    {
#if !UNITY_EDITOR
        ClearAds();
#endif
        if(instance==this) instance=null;
    }
}
