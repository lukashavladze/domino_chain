using UnityEngine;

// A single local save keeps the price debit and unlock together.
[System.Serializable]
public sealed class TreasureWallet
{
    public const int Reward = 25, Price = 50;
    public const string Classic = "domino_default", Emerald = "domino_emerald_1";
    public const string EquippedKey = "EquippedDominoSkinId";
    const string SaveKey = "DominoChain.Wallet.v1";
    [SerializeField] int coins;
    [SerializeField] bool emeraldOwned;
    public int Balance => coins;
    public bool Owns(string id) => id == Classic || (id == Emerald && emeraldOwned);

    public static TreasureWallet Load()
    {
        var data = PlayerPrefs.GetString(SaveKey,"");
        if (!string.IsNullOrEmpty(data)) return JsonUtility.FromJson<TreasureWallet>(data);
        // Honor an equipped skin from the original free shop on first migration.
        var wallet = new TreasureWallet { emeraldOwned = PlayerPrefs.GetString(EquippedKey,Classic)==Emerald };
        wallet.Save();
        return wallet;
    }

    public void Save()
    {
        PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }

    public void CreditClear() => coins += Reward;

    public bool BuyEmerald()
    {
        if (emeraldOwned || coins < Price) return false;
        coins -= Price;
        emeraldOwned = true;
        return true;
    }
}
