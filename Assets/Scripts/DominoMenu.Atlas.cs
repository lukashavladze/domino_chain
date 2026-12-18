using UnityEngine;

public sealed partial class DominoMenu
{
    const string BoardKey="DominoChain.BoardTheme";
    static readonly int AtlasProperty=Shader.PropertyToID("_MidnightAtlas");
    MaterialPropertyBlock originalDesk;
    // Keep the texture reachable during scene cleanup and UnloadUnusedAssets.
    Texture2D atlasDesk;

    void BoardSelector()
    {
        int theme = PlayerPrefs.GetInt(BoardKey,0);
        Label(column,"BOARD  &  BACKGROUND",0,-163,20,Gold);
        ActionButton(column,"Walnut",-125,-211,218,62,()=>SelectBoard(0,"Walnut"),"",theme==0);
        ActionButton(column,"Midnight Atlas",116,-211,242,62,()=>SelectBoard(1,"Midnight Atlas"),"",theme==1);
        string status = theme==2 ? "Equipped" : wallet.Owns(TreasureWallet.Burgundy) ? "Equip" : "Buy  "+TreasureWallet.BurgundyPrice;
        ActionButton(column,"Burgundy Atlas     "+status,0,-278,470,62,()=>SelectBoard(2,"Burgundy Atlas"),"",theme==2);
    }

    void SelectBoard(int theme,string name)
    {
        if (theme==2 && !wallet.Owns(TreasureWallet.Burgundy))
        {
            if (!wallet.Buy(TreasureWallet.Burgundy))
            {
                shopMessage=$"Earn {TreasureWallet.BurgundyPrice-wallet.Balance} more coins to unlock";
                Draw(Page.Shop);
                return;
            }
            wallet.Save();
        }
        PlayerPrefs.SetInt(BoardKey,theme);
        PlayerPrefs.Save();
        ApplyBoardTheme();
        shopMessage=name+" equipped";
        Draw(Page.Shop);
    }

    void ApplyBoardTheme()
    {
        if (startup) return;
        int theme=PlayerPrefs.GetInt(BoardKey,0);
        if (theme==2 && !TreasureWallet.Load().Owns(TreasureWallet.Burgundy)) theme=0;
        bool atlas=theme==1 || theme==2;
        var desk=GameObject.Find("BackgroundImage")?.GetComponent<Renderer>();
        var surface=GameObject.Find("Ground")?.GetComponent<Renderer>();
        var rim=GameObject.Find("LuxuryFrame")?.GetComponent<Renderer>();
        if (!desk || !surface || !rim) return;
        // Preserve scene materials, reveal render textures and frame geometry.
        if (originalDesk==null)
        {
            originalDesk=new MaterialPropertyBlock();
            desk.GetPropertyBlock(originalDesk);
        }
        var block=new MaterialPropertyBlock();
        if (atlas)
        {
            if (!atlasDesk) atlasDesk=Resources.Load<Texture2D>("Treasure/AtlasDesk");
            var texture=atlasDesk;
            if (!texture) return;
            desk.SetPropertyBlock(originalDesk.isEmpty ? null : originalDesk);
            desk.GetPropertyBlock(block);
            block.SetTexture("_BaseMap",texture);
            block.SetTexture("_MainTex",texture);
            if (theme==2) block.SetColor("_BaseColor", new Color(1f,.46f,.65f));
            desk.SetPropertyBlock(block);
        }
        else desk.SetPropertyBlock(originalDesk.isEmpty ? null : originalDesk);
        surface.GetPropertyBlock(block);
        block.SetFloat(AtlasProperty,atlas?theme:0);
        surface.SetPropertyBlock(block);
        rim.GetPropertyBlock(block,1);
        block.SetFloat(AtlasProperty,atlas?theme:0);
        rim.SetPropertyBlock(block,1);
    }
}
