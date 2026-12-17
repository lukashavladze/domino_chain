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
        bool atlas=PlayerPrefs.GetInt(BoardKey,0)==1;
        Label(column,"BOARD  &  BACKGROUND",0,-159,20,Gold);
        ActionButton(column,"Walnut",-125,-210,218,62,()=>SelectBoard(false),"",!atlas);
        ActionButton(column,"Midnight Atlas",116,-210,242,62,()=>SelectBoard(true),"",atlas);
    }

    void SelectBoard(bool atlas)
    {
        PlayerPrefs.SetInt(BoardKey,atlas?1:0);
        PlayerPrefs.Save();
        ApplyBoardTheme();
        shopMessage=atlas ? "Midnight Atlas equipped" : "Walnut equipped";
        Draw(Page.Shop);
    }

    void ApplyBoardTheme()
    {
        if (startup) return;
        bool atlas=PlayerPrefs.GetInt(BoardKey,0)==1;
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
            desk.GetPropertyBlock(block);
            block.SetTexture("_BaseMap",texture);
            block.SetTexture("_MainTex",texture);
            desk.SetPropertyBlock(block);
        }
        else desk.SetPropertyBlock(originalDesk.isEmpty ? null : originalDesk);
        surface.GetPropertyBlock(block);
        block.SetFloat(AtlasProperty,atlas?1:0);
        surface.SetPropertyBlock(block);
        rim.GetPropertyBlock(block,1);
        block.SetFloat(AtlasProperty,atlas?1:0);
        rim.SetPropertyBlock(block,1);
    }
}
