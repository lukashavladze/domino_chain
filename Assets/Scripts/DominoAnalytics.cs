using System;
using System.Threading.Tasks;
using Firebase;
using Firebase.Analytics;
using UnityEngine;

internal static class DominoAnalytics
{
    // Rankings and analytics can start together. Firebase allows one dependency check at a time.
    static Task<DependencyStatus> check;
    internal static Task<DependencyStatus> Dependencies()
    {
        if (check==null || check.IsCanceled || check.IsFaulted ||
            (check.IsCompleted && check.Result!=DependencyStatus.Available))
            check=FirebaseApp.CheckAndFixDependenciesAsync();
        return check;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize() => Send(()=> { _ = FirebaseApp.DefaultInstance; });

    static async void Send(Action log)
    {
        if (Application.isEditor || !Application.isMobilePlatform) return;
        try
        {
            if (await Dependencies()==DependencyStatus.Available) log();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Firebase Analytics unavailable: "+ex.GetType().Name);
        }
    }

    static Parameter Level(int number) => new Parameter("level_name",number.ToString());

    internal static void Registered() => Send(()=>
        FirebaseAnalytics.LogEvent("sign_up","method","anonymous"));

    internal static void Start(int level) => Send(()=>
    {
        const string key="DominoChain.HighestLevel";
        int highest=PlayerPrefs.GetInt(key,0);
        if (level>highest)
        {
            PlayerPrefs.SetInt(key,level);
            highest=level;
        }
        FirebaseAnalytics.SetUserProperty("highest_level",highest.ToString());
        FirebaseAnalytics.LogEvent("level_start",Level(level),new Parameter("level",(long)level));
    });

    internal static void LevelEvent(string name,int level) => Send(()=>
        FirebaseAnalytics.LogEvent(name,Level(level)));

    internal static void End(int level,string outcome,bool hint,bool mistake,bool continued) => Send(()=>
        FirebaseAnalytics.LogEvent("level_end",Level(level),new Parameter("success",outcome=="win"?1L:0L),
            new Parameter("outcome",outcome),new Parameter("used_hint",hint?1L:0L),
            new Parameter("lost_life",mistake?1L:0L),new Parameter("continued",continued?1L:0L)));

    internal static void PlayTime(int level,float seconds) => Send(()=>
        FirebaseAnalytics.LogEvent("gameplay_time",Level(level),new Parameter("play_seconds",(double)seconds)));

    internal static void Reward(bool daily,int index,int coins) => Send(()=>
        FirebaseAnalytics.LogEvent("earn_virtual_currency",new Parameter("virtual_currency_name","coins"),
            new Parameter("value",(double)coins),new Parameter("reward_id",(daily?"daily_":"achievement_")+index)));

    internal static void Purchase(string id,int price) => Send(()=>
        FirebaseAnalytics.LogEvent("spend_virtual_currency",new Parameter("virtual_currency_name","coins"),
            new Parameter("value",(double)price),new Parameter("item_name",id)));
}
