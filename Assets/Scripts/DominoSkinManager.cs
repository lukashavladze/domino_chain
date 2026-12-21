
using System.Collections.Generic;
using UnityEngine;

public class DominoSkinManager : MonoBehaviour
{
    public static DominoSkinManager Instance
    {
        get;
        private set;
    }

    [SerializeField] private DominoSkin defaultSkin;
    [SerializeField] private DominoSkin[] availableSkins;



    private readonly Dictionary<string,DominoSkin> rewardSkins = new();
    private readonly List<Material> paletteMaterials = new();

    public DominoSkin CurrentSkin { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        string savedId=TreasureWallet.Load().Equipped;
        CurrentSkin = FindSkin(savedId);

        if (CurrentSkin == null)
            CurrentSkin = defaultSkin;
    }

    private DominoSkin FindSkin(string id)
    {
        if (defaultSkin && (id==TreasureWallet.Ruby || id==TreasureWallet.Sapphire || id==TreasureWallet.Amethyst))
        {
            if (rewardSkins.TryGetValue(id,out var cached)) return cached;
            var skin=ScriptableObject.CreateInstance<DominoSkin>();
            skin.skinId=id;
            skin.displayName=id==TreasureWallet.Ruby ? "Ruby and Gold" : id==TreasureWallet.Sapphire ? "Sapphire" : "Amethyst";
            Color tint=id==TreasureWallet.Ruby ? new Color(.79f,.19f,.34f) :
                id==TreasureWallet.Sapphire ? new Color(.08f,.48f,.95f) : new Color(.64f,.26f,.92f);
            skin.normalMaterials=Palette(defaultSkin.normalMaterials,tint);
            skin.firstDominoMaterials=Palette(defaultSkin.firstDominoMaterials,new Color(.98f,.58f,.22f));
            rewardSkins.Add(id,skin);
            return skin;
        }
        if (defaultSkin != null &&
            defaultSkin.skinId == id)
            return defaultSkin;

        foreach (DominoSkin skin in availableSkins)
        {
            if (skin != null && skin.skinId == id)
                return skin;
        }

        return null;
    }

    private Material[] Palette(Material[] source, Color tint)
    {
        if (source == null) return null;
        var result = new Material[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            if (!source[i]) continue;
            var material = new Material(source[i]);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            result[i] = material;
            paletteMaterials.Add(material);
        }
        return result;
    }

    private void OnDestroy()
    {
        foreach (var material in paletteMaterials) Destroy(material);
        foreach(var skin in rewardSkins.Values) Destroy(skin);
        if (Instance == this) Instance = null;
    }

    public void ApplyToLine(DominoLine line)
    {
        if (line == null || CurrentSkin == null)
            return;

        // Supports both newly generated and saved levels.
        Domino[] dominoes =
            line.GetComponentsInChildren<Domino>(true);

        foreach (Domino domino in dominoes)
        {
            DominoVisual visual =
                domino.GetComponent<DominoVisual>();

            if (visual == null)
                continue;

            bool isFirst = domino == line.firstDomino;

            visual.ApplyMaterials(
                isFirst
                    ? CurrentSkin.firstDominoMaterials
                    : CurrentSkin.normalMaterials);
        }
    }

    public void ApplyToLevel(GameObject levelRoot)
    {
        if (levelRoot == null)
            return;

        DominoLine[] lines =
            levelRoot.GetComponentsInChildren<DominoLine>(true);

        foreach (DominoLine line in lines)
            ApplyToLine(line);
    }

    public bool EquipSkin(string skinId)
    {
        DominoSkin skin = FindSkin(skinId);

        if (skin == null)
            return false;

        var wallet=TreasureWallet.Load();
        if (!wallet.Equip(skinId)) return false;
        CurrentSkin = skin;
        if (PlayerPrefs.GetString(TreasureWallet.EquippedKey)!=skinId) wallet.Save();

        // Update the currently loaded level immediately.
        foreach (DominoLine line in
                 FindObjectsByType<DominoLine>(FindObjectsSortMode.InstanceID))
        {
            ApplyToLine(line);
        }

        return true;
    }
}
