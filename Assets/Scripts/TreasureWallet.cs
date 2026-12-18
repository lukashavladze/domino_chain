using System;
using UnityEngine;

// One checkpoint per purchase, equipment change or completed run.
// The checksum detects broken writes, it isn't an anti-cheat mechanism.
[Serializable]
public sealed class TreasureWallet
{
    public const int Reward = 25, Price = 50, RubyPrice = 75, BurgundyPrice = 100;
    public const string Classic = "domino_default", Emerald = "domino_emerald_1";
    public const string Ruby = "domino_ruby", Burgundy = "board_burgundy";
    public const string EquippedKey = "EquippedDominoSkinId";
    const string LegacyKey = "DominoChain.Wallet.v1";
    const string Key = "DominoChain.Checkpoint.v2";
    [SerializeField] int coins;
    [SerializeField] bool emeraldOwned;
    [SerializeField] bool rubyOwned;
    [SerializeField] bool burgundyOwned;
    [SerializeField] int level = 1;
    [SerializeField] string equipped = Classic;
    public int Balance => coins;
    public int Level => level;
    public string Equipped => equipped;
    public bool Owns(string id) => id == Classic || (id == Emerald && emeraldOwned)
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

    public static TreasureWallet Load()
    {
        var saved=Decode(PlayerPrefs.GetString(Key)) ?? Decode(PlayerPrefs.GetString(Key+".previous"));
        if (saved!=null) return saved;
        string legacy=PlayerPrefs.GetString(LegacyKey,"");
        TreasureWallet wallet=null;
        try { if (legacy.Length>0) wallet=JsonUtility.FromJson<TreasureWallet>(legacy); }
        catch (ArgumentException) { Debug.LogWarning("Legacy wallet could not be read."); }
        wallet ??= new TreasureWallet();
        wallet.coins=Mathf.Max(0,wallet.coins);
        wallet.level=Mathf.Max(1,PlayerPrefs.GetInt("SavedLevel",1));
        wallet.equipped=PlayerPrefs.GetString(EquippedKey,Classic)==Emerald ? Emerald : Classic;
        wallet.emeraldOwned |= wallet.equipped==Emerald;
        wallet.Save();
        return wallet;
    }

    public void Save()
    {
        string json=JsonUtility.ToJson(this);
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

    public void SetLevel(int value) => level=Mathf.Max(1,value);
    public void CreditClear() => coins += Reward;
    public bool Equip(string id)
    {
        if (id == Burgundy || !Owns(id)) return false;
        equipped=id;
        return true;
    }
    public bool Buy(string id)
    {
        if ((id != Emerald && id != Ruby && id != Burgundy) || Owns(id) || coins < Cost(id))
            return false;
        coins -= Cost(id);
        if (id == Emerald) emeraldOwned = true;
        if (id == Ruby) rubyOwned = true;
        if (id == Burgundy) burgundyOwned = true;
        return true;
    }
}
