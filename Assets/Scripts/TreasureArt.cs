using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class TreasureArt : MaskableGraphic
{
    public string kind;
    bool full=true;
    static Texture2D coinFace;
    float angle;
    public override Texture mainTexture
    {
        get
        {
            if (kind!="coin") return base.mainTexture;
            if (!coinFace) coinFace=Resources.Load<Texture2D>("Treasure/Crown");
            return coinFace;
        }
    }

    public void Spin(float radians)
    {
        angle=radians;
        SetVerticesDirty();
    }

    // Orthographically project the visible half of a milled cylinder rim.
    void Mint(VertexHelper mesh,float scale)
    {
        float width=Mathf.Abs(Mathf.Cos(angle))*50*scale;
        float r=50*scale,side=8*scale*Mathf.Sin(angle);
        if(Mathf.Abs(side)>.01f)
        {
            for(int j=0;j<24;j++)
            {
                int k=mesh.currentVertCount;
                float a=j*Mathf.PI/24,b=(j+1)*Mathf.PI/24;
                Vector2 Pos(float t,float offset)=>new Vector2(offset-Mathf.Sign(side)*width*.94f*Mathf.Sin(t),r*.94f*Mathf.Cos(t));
                Color32 c=j%2==0 ? C(0xffcb38):C(0xae5306);
                var uv=new Vector2(.52f,.54f);
                mesh.AddVert(Pos(a,-side),c,uv); mesh.AddVert(Pos(a,side),c,uv);
                mesh.AddVert(Pos(b,side),c,uv); mesh.AddVert(Pos(b,-side),c,uv);
                mesh.AddTriangle(k,k+1,k+2); mesh.AddTriangle(k,k+2,k+3);
            }
        }
        int n=mesh.currentVertCount;
        mesh.AddVert(new Vector2(side-width,-r),Color.white,Vector2.zero);
        mesh.AddVert(new Vector2(side-width,r),Color.white,Vector2.up);
        mesh.AddVert(new Vector2(side+width,r),Color.white,Vector2.one);
        mesh.AddVert(new Vector2(side+width,-r),Color.white,Vector2.right);
        mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
    }

    public void SetFull(bool value)
    {
        if (full==value) return;
        full=value;
        SetVerticesDirty();
    }
    static Color32 C(uint rgb,byte a=255) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,a);

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float scale=rectTransform.rect.width/100;
        void Tri(Vector2 a,Vector2 b,Vector2 c,Color32 ca,Color32 cb,Color32 cc)
        {
            int i=mesh.currentVertCount;
            mesh.AddVert(a*scale,ca,Vector2.zero);
            mesh.AddVert(b*scale,cb,Vector2.zero);
            mesh.AddVert(c*scale,cc,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
        }
        Vector2 Dir(float angle)=>new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
        void Disk(float x,float y,float radius,Color32 center,Color32 outer)
        {
            Vector2 m=new Vector2(x,y);
            for(int i=0;i<40;i++)
                Tri(m,m+radius*Dir(i*Mathf.PI/20),m+radius*Dir((i+1)*Mathf.PI/20),center,outer,outer);
        }
        void Star(int sides,float r,float inner,Color32 light,Color32 dark)
        {
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides;
                Tri(Vector2.zero,Dir(a-Mathf.PI/sides)*inner,Dir(a)*r,light,light,light);
                Tri(Vector2.zero,Dir(a)*r,Dir(a+Mathf.PI/sides)*inner,dark,dark,dark);
            }
        }
        Color32 cream=C(0xfff6bf), gold=C(0xffcb50), brass=C(0xad5913), ink=C(0x052b26);
        switch(kind)
        {
            case "coin":
                Mint(mesh,scale);
                break;
            case "compass":
                Disk(0,0,43,gold,cream); Disk(0,0,37,ink,C(0x126059));
                Star(8,35,9,gold,brass); Star(4,49,12,cream,gold);
                Disk(0,0,7,C(0xff7b60),C(0xb31021)); break;
            case "heart":
                Vector2 Heart(float t,float k)=>new Vector2(16*Mathf.Pow(Mathf.Sin(t),3),
                    13*Mathf.Cos(t)-5*Mathf.Cos(2*t)-2*Mathf.Cos(3*t)-Mathf.Cos(4*t)+2)*k;
                for(int j=0;j<2;j++)
                {
                    float k=j==0 ? 2.92f : 2.55f;
                    for(int i=0;i<48;i++)
                    {
                        var a=Heart(i*Mathf.PI/24,k);
                        var b=Heart((i+1)*Mathf.PI/24,k);
                        var edge=j==0 ? gold : !full ? ink : a.y>8 ? C(0xff4957) : C(0xb10828);
                        Tri(Vector2.zero,a,b,j==0?cream:full?C(0xff5363):C(0x15534c),edge,edge);
                    }
                }
                if(full) Disk(-21,23,6,cream,C(0xffb9b3));
                break;
            case "bulb":
                Disk(0,9,32,ink,ink); Disk(0,9,25,cream,C(0xffe685));
                for(int i=0;i<3;i++)
                {
                    float y=-17-i*9;
                    Tri(new Vector2(-13,y),new Vector2(13,y),new Vector2(13,y-6),ink,ink,ink);
                    Tri(new Vector2(-13,y),new Vector2(13,y-6),new Vector2(-13,y-6),ink,ink,ink);
                }
                Disk(-8,17,7,Color.white,cream); break;
            case "mouthGlow":
                Disk(0,0,20,C(0xfff6b2,210),C(0xffb817,0));
                for(int i=0;i<5;i++)
                {
                    float angle=(i-2)*.29f;
                    Vector2 tip=Dir(angle)*(i%2==0?49:43);
                    var edge=Vector2.Perpendicular(tip).normalized*8;
                    var source=new Vector2((i-2)*3,-3);
                    Tri(source,tip-edge,tip,C(0xfff0a1,130),C(0xffb817,0),C(0xffd051,24));
                    Tri(source,tip,tip+edge,C(0xfff0a1,130),C(0xffd051,24),C(0xffb817,0));
                }
                break;
            case "rays":
                Disk(0,0,42,C(0xffdb38,240),C(0xffb40b,0));
                for(int i=0;i<26;i++)
                {
                    float a=i*Mathf.PI/13,r=i%2==0 ? 50 : 37;
                    Tri(Vector2.zero,Dir(a-.095f)*r,Dir(a+.095f)*r,cream,C(0xffda26,0),C(0xffc620,0));
                }
                break;
        }
    }
}
