using System;
using UnityEngine;

// One checkpoint per purchase, equipment change or completed run.
// The checksum detects broken writes, it isn't an anti-cheat mechanism.
[Serializable]
public sealed class TreasureWallet
{
    public const int Price = 50, RubyPrice = 75, BurgundyPrice = 100;
    public const string Classic = "domino_default", Emerald = "domino_emerald_1";
    public const string Ruby = "domino_ruby", Burgundy = "board_burgundy";
    public const string EquippedKey = "EquippedDominoSkinId";
    const string LegacyKey = "DominoChain.Wallet.v1";
    const string Key = "DominoChain.Checkpoint.v2";
    public const string DefaultSound = "classic", Wood = "wood", Crystal = "crystal", Pop = "pop";
    [SerializeField] string equippedSound;
    [SerializeField] bool woodOwned, crystalOwned, popOwned;
    public string Sound => IsSound(equippedSound) && Owns(equippedSound) ? equippedSound : DefaultSound;
    static bool IsSound(string id) => id == DefaultSound || id == Wood || id == Crystal || id == Pop;

    [SerializeField] int coins;
    [SerializeField] bool emeraldOwned;
    [SerializeField] bool rubyOwned;
    [SerializeField] bool burgundyOwned;
    [SerializeField] int level = 1;
    [SerializeField] string equipped = Classic;
    public const string Sapphire="domino_sapphire", Amethyst="domino_amethyst";
    [SerializeField] bool sapphireOwned, amethystOwned;
    [SerializeField] int dailyDate, dailyClaims, loginDays, dailyWins, noHintWins, perfectWins;
    [SerializeField] int totalWins, totalHints, achievements;
    public static int Today => (int)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerDay);
    public int DailyDate => dailyDate;
    public int LoginDays => loginDays;

    public void RefreshDay()
    {
        int today=Today;
        if (dailyDate==today) return;
        dailyDate=today;
        dailyClaims=dailyWins=noHintWins=perfectWins=0;
    }

    public enum Goal { Login, Wins, NoHint, Perfect, LifetimeWins, Hints }
    public readonly struct Mission
    {
        public readonly Goal goal;
        public readonly int target, coins;
        public readonly string title, prize;
        public Mission(Goal goal,int target,int coins,string title,string prize=null)
        {
            this.goal=goal; this.target=target; this.coins=coins; this.title=title; this.prize=prize;
        }
    }
    public static readonly Mission[] Daily = {
        new(Goal.Login,1,5,"Daily login"),
        new(Goal.Wins,1,10,"Finish 1 level"),
        new(Goal.NoHint,1,15,"Win without a hint"),
        new(Goal.Perfect,1,20,"Win without losing a life"),
        new(Goal.Wins,2,25,"Finish 2 levels"),
        new(Goal.Wins,3,35,"Finish 3 levels")
    };
    // Append new milestones to preserve saved claim bits.
    public static readonly Mission[] Milestones = {
        new(Goal.LifetimeWins,1,15,"Finish 1 level"),
        new(Goal.LifetimeWins,10,50,"Finish 10 levels",Amethyst),
        new(Goal.LifetimeWins,100,150,"Finish 100 levels",Burgundy),
        new(Goal.LifetimeWins,300,300,"Finish 300 levels"),
        new(Goal.LifetimeWins,500,500,"Finish 500 levels"),
        new(Goal.LifetimeWins,1000,1000,"Finish 1,000 levels"),
        new(Goal.Hints,1,5,"Use 1 hint"),
        new(Goal.Hints,5,15,"Use 5 hints"),
        new(Goal.Hints,10,25,"Use 10 hints"),
        new(Goal.Hints,20,50,"Use 20 hints")
    };
    public int Progress(Goal goal) => goal switch {
        Goal.Login=>1, Goal.Wins=>dailyWins, Goal.NoHint=>noHintWins,
        Goal.Perfect=>perfectWins, Goal.LifetimeWins=>totalWins, _=>totalHints
    };
    public bool Claimed(bool daily,int index) => ((daily?dailyClaims:achievements)&(1<<index))!=0;
    public bool HasReward(bool daily)
    {
        var list=daily?Daily:Milestones;
        for(int i=0;i<list.Length;i++)
            if(!Claimed(daily,i) && Progress(list[i].goal)>=list[i].target) return true;
        return false;
    }
    public bool Claim(bool daily,int index)
    {
        RefreshDay();
        var list=daily?Daily:Milestones;
        if(index<0 || index>=list.Length || Claimed(daily,index)) return false;
        var item=list[index];
        if(Progress(item.goal)<item.target) return false;
        if(daily) dailyClaims|=1<<index;
        else achievements|=1<<index;
        coins+=item.coins;
        if(item.goal==Goal.Login && loginDays<7 && ++loginDays==7) sapphireOwned=true;
        if(item.prize==Amethyst) amethystOwned=true;
        if(item.prize==Burgundy) burgundyOwned=true;
        return true;
    }
    [SerializeField] int hintsSpent, hintsEarned;
    [SerializeField] bool tutorialHintUsed;
    public bool NeedsTutorialHint => NeedsTutorial && !tutorialHintUsed;
    public int HintsRemaining => Mathf.Max(0, 2 + hintsEarned - hintsSpent);

    public void GrantHintPair() => hintsEarned += 2;

    public void RecordHint()
    {
        if (HintsRemaining == 0) return;
        if (NeedsTutorial) tutorialHintUsed = true;
        hintsSpent++;
        totalHints++;
    }
    public bool NeedsTutorial => level == 1 && totalWins == 0;
    public int Balance => coins;
    public int Level => level;
    public string Equipped => equipped;
    public bool Owns(string id) => id == DefaultSound || (id == Wood && woodOwned) ||
        (id == Crystal && crystalOwned) || (id == Pop && popOwned) || id == Classic || (id==Sapphire && sapphireOwned) || (id==Amethyst && amethystOwned) || (id == Emerald && emeraldOwned)
        || (id == Ruby && rubyOwned) || (id == Burgundy && burgundyOwned);

    public static int Cost(string id) => id == Ruby ? RubyPrice : id == Burgundy ? BurgundyPrice : Price;

    static TreasureWallet Decode(string record)
    {
        if (string.IsNullOrEmpty(record) || record.Length<34 || record[32]!=':') return null;
        string json=record.Substring(33);
        if (Hash128.Compute(json).ToString()!=record.Substring(0,32)) return null;
        try
        {
            var w=JsonUtility.FromJson<TreasureWallet>(json);
            return w!=null && w.level>0 && w.coins>=0 && w.Owns(w.equipped) ? w : null;
        }
        catch (ArgumentException) { return null; }
    }

#if UNITY_EDITOR
    static string tutorialSave;
    internal static bool TestingTutorial => Application.isPlaying && tutorialSave != null;
    internal static int TestBoard { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearTestSave() => tutorialSave = null;

    internal static void StartTutorialTest()
    {
        TestBoard = 0;
        tutorialSave = JsonUtility.ToJson(new TreasureWallet());
    }
#endif

    public static TreasureWallet Load()
    {
#if UNITY_EDITOR
        if (TestingTutorial)
        {
            var test = JsonUtility.FromJson<TreasureWallet>(tutorialSave);
            test.RefreshDay();
            return test;
        }
#endif
        var saved=Decode(PlayerPrefs.GetString(Key)) ?? Decode(PlayerPrefs.GetString(Key+".previous"));
        if (saved!=null)
        {
            saved.totalWins=Mathf.Max(saved.totalWins,saved.level-1);
            saved.RefreshDay();
            return saved;
        }
        string legacy=PlayerPrefs.GetString(LegacyKey,"");
        TreasureWallet wallet=null;
        try { if (legacy.Length>0) wallet=JsonUtility.FromJson<TreasureWallet>(legacy); }
        catch (ArgumentException) { Debug.LogWarning("Legacy wallet could not be read."); }
        wallet ??= new TreasureWallet();
        wallet.coins=Mathf.Max(0,wallet.coins);
        wallet.level=Mathf.Max(1,PlayerPrefs.GetInt("SavedLevel",1));
        wallet.equipped=PlayerPrefs.GetString(EquippedKey,Classic)==Emerald ? Emerald : Classic;
        wallet.emeraldOwned |= wallet.equipped==Emerald;
        wallet.totalWins=wallet.level-1;
        wallet.RefreshDay();
        wallet.Save();
        return wallet;
    }

    public void Save()
    {
        string json=JsonUtility.ToJson(this);
#if UNITY_EDITOR
        if (TestingTutorial)
        {
            tutorialSave = json;
            return;
        }
#endif
        string record=Hash128.Compute(json).ToString()+":"+json;
        string previous=PlayerPrefs.GetString(Key);
        if (Decode(previous)!=null) PlayerPrefs.SetString(Key+".previous",previous);
        else if (!PlayerPrefs.HasKey(Key+".previous")) PlayerPrefs.SetString(Key+".previous",record);
        PlayerPrefs.SetString(Key,record);
        bool advanced=PlayerPrefs.GetInt("SavedLevel",1)!=level;
        PlayerPrefs.SetInt("SavedLevel",level);
        PlayerPrefs.SetString(EquippedKey,equipped);
        PlayerPrefs.SetString(LegacyKey,json);
        PlayerPrefs.Save();
        if(advanced) RankingService.Checkpoint(level);
    }

    public void SetLevel(int value)
    {
        level = Mathf.Max(1, value);
    }
    public static int LevelReward(int completedLevel)
    {
        int n=Mathf.Max(1,completedLevel);
        int bonus=n%50==0?15:n%10==0?8:n%5==0?3:0;
        return 10+Mathf.FloorToInt(5f*Mathf.Log(n,2f))+bonus;
    }

    public void CreditClear(int completedLevel,bool usedHint,bool lostLife)
    {
        RefreshDay();
        coins+=LevelReward(completedLevel);
        totalWins++;
        dailyWins++;
        if(!usedHint) noHintWins++;
        if(!lostLife) perfectWins++;
    }
    public bool Equip(string id)
    {
        if (id == Burgundy || !Owns(id)) return false;
        if (IsSound(id)) equippedSound = id;
        else equipped=id;
        return true;
    }
    public bool Buy(string id)
    {
        if ((id != Emerald && id != Ruby && id != Burgundy && !IsSound(id)) || Owns(id) || coins < Cost(id))
            return false;
        coins -= Cost(id);
        if (id == Emerald) emeraldOwned = true;
        if (id == Ruby) rubyOwned = true;
        if (id == Burgundy) burgundyOwned = true;
        if (id == Wood) woodOwned = true;
        if (id == Crystal) crystalOwned = true;
        if (id == Pop) popOwned = true;
        return true;
    }
}
