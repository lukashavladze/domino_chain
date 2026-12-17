using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A short-lived orthographic pass keeps the chest independent of board zoom and lighting.
public sealed class TreasureChest : MonoBehaviour
{
    Transform pivot,lid;
    GameObject studio;
    RenderTexture target;
    Material gilt;
    Mesh baseMesh,lidMesh;
    static Color Metal(float red,float green,float blue)=>new Color(red,green,blue,1);
    static readonly Color Emerald=Metal(.006f,.18f,.117f), Gold=Metal(1,.53f,.055f), Highlight=Metal(1,.79f,.26f),
        Brass=Metal(.48f,.155f,.016f), Dark=new Color(.055f,.013f,.007f,0);

    void Awake()
    {
        studio=new GameObject("Chest preview studio");
        studio.transform.position=new Vector3(0,-800,0);
        var cam=Child("Reward camera",studio.transform).gameObject.AddComponent<Camera>();
        cam.orthographic=true;
        cam.orthographicSize=3.35f;
        cam.nearClipPlane=.1f;
        cam.farClipPlane=22;
        cam.cullingMask=1<<31;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=Color.clear;
        cam.allowHDR=false;
        cam.transform.localPosition=new Vector3(0,3,-10);
        cam.transform.LookAt(studio.transform.position);
        target=new RenderTexture(768,768,24,RenderTextureFormat.ARGB32);
        cam.targetTexture=target;
        var view=gameObject.AddComponent<RawImage>();
        view.texture=target;
        view.raycastTarget=false;
        pivot=Child("Walnut chest",studio.transform);
        lid=Child("Hinged lid",pivot);
        lid.localPosition=new Vector3(0,0,.95f);
        gilt=new Material(Resources.Load<Shader>("Treasure/Gilt"));
        baseMesh=Base().Build(pivot,gilt);
        lidMesh=Lid().Build(lid,gilt);
    }

    static Transform Child(string name,Transform parent)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.gameObject.layer=31;
        return t;
    }

    public void Pose(float t)
    {
        float p=Mathf.Clamp01((t-.63f)/.6f);
        float swing=1+2.35f*Mathf.Pow(p-1,3)+1.35f*Mathf.Pow(p-1,2);
        lid.localRotation=Quaternion.Euler(108*swing,0,0);
        float bounce=Mathf.Sin(Mathf.Clamp01(t/.68f)*Mathf.PI);
        pivot.localPosition=new Vector3(0,.4f*bounce-.18f,0);
        pivot.localRotation=Quaternion.Euler(0,17+6*Mathf.Sin(t*2),4*bounce);
    }

    static Geometry Base()
    {
        var m=new Geometry();
        m.Box(0,-.76f,0,3.52f,1.52f,1.91f,Dark);
        for(int i=0;i<4;i++)
            m.Box(0,-.23f-i*.35f,0,3.6f,.332f,1.98f,new Color(.13f+i*.018f,.029f,.009f,0));
        foreach(float y in new[]{-.08f,-1.44f})
        {
            m.Box(0,y,0,3.78f,.2f,2.1f,Brass);
            m.Box(0,y+.026f,0,3.8f,.138f,2.13f,Gold);
            m.Box(0,y+.083f,0,3.81f,.023f,2.14f,Highlight);
        }
        foreach(int side in new[]{-1,1})
        {
            float x=side*1.47f;
            m.Box(x,-.76f,0,.33f,1.36f,2.05f,Brass);
            m.Box(x,-.76f,0,.25f,1.36f,2.086f,Gold);
            for(int i=0;i<4;i++)
                m.Jewel(new Vector3(x,-.25f-i*.33f,-1.065f),.063f,Highlight);
            m.Box(side*1.81f,-.77f,0,.06f,.44f,.58f,Brass);
            m.Box(side*1.86f,-.77f,0,.07f,.27f,.47f,Gold);
            for(int i=0;i<4;i++)
                m.Jewel(new Vector3(side*(.48f+.31f*i),-1.43f,-1.083f),.045f,Highlight);
        }
        // Brass corner shoes and a recessed enamel band across the front.
        m.Box(0,-.73f,-1.005f,2.68f,.31f,.035f,Emerald);
        foreach(float y in new[]{-.9f,-.56f})
            m.Box(0,y,-1.034f,2.68f,.035f,.035f,Gold);
        foreach(int side in new[]{-1,1})
        {
            foreach(float y in new[]{-1.29f,-.27f})
            {
                m.Box(side*1.575f,y,0,.54f,.32f,2.14f,Brass);
                m.Box(side*1.575f,y+.015f,0,.49f,.26f,2.17f,Gold);
                m.Jewel(new Vector3(side*1.575f,y,-1.103f),.079f,Highlight);
            }
            for(int i=0;i<3;i++)
                m.Jewel(new Vector3(side*(.57f+i*.28f),-.73f,-1.03f),.056f,Highlight);
        }
        // Eight-sided gold bezel, compass points and a table-cut green stone.
        m.Seal(new Vector3(0,-.59f,-1.09f),.59f,Brass);
        m.Seal(new Vector3(0,-.59f,-1.18f),.55f,Gold);
        m.Seal(new Vector3(0,-.59f,-1.25f),.45f,Dark);
        m.Seal(new Vector3(0,-.59f,-1.30f),.414f,Highlight);
        m.Seal(new Vector3(0,-.59f,-1.37f),.338f,Metal(.002f,.64f,.31f));
        foreach(int side in new[]{-1,1})
        {
            m.Box(side*1.46f,-1.54f,0,.56f,.18f,2.13f,Brass);
            m.Box(side*1.46f,-1.61f,0,.48f,.1f,2.05f,Gold);
            m.Box(side*1.46f,-.72f,-1.053f,.15f,.63f,.04f,Emerald);
            m.Box(side*1.47f,-.74f,-1.074f,.031f,.6f,.022f,Highlight);
            // Gold marquetry either side of the clasp.
            foreach(float y in new[]{-.35f,-1.14f})
            {
                m.Box(side*.92f,y,-1.03f,.75f,.035f,.038f,Gold);
                for(int j=0;j<3;j++)
                    m.Seal(new Vector3(side*(.74f+j*.17f),y,-1.061f),j==1?.083f:.045f,Highlight);
            }
        }
        m.Box(0,.033f,0,3.49f,.04f,1.85f,Dark);
        // Coin pile nested between the rim and the curved lid.
        for(int i=0;i<102;i++)
        {
            float x=(i%11-5)*.295f+.08f*Mathf.Sin(i*13f);
            float z=((i/11)%5-2)*.32f+.08f*Mathf.Cos(i*8f);
            float y=.095f+.035f*Mathf.Sin(i*12f);
            if (i>=55) y+=.082f+.19f*Mathf.Max(0,1-Mathf.Abs(x)*.5f-Mathf.Abs(z)*.8f);
            m.Coin(new Vector3(x,y,z),.187f,Quaternion.Euler(17*Mathf.Sin(i),0,24*Mathf.Cos(i*5f)));
        }
        return m;
    }

    static Geometry Lid()
    {
        var m=new Geometry();
        Vector3 Arc(float x,float radius,float theta)=>new Vector3(x,radius*Mathf.Sin(theta),-.95f-radius*Mathf.Cos(theta));
        const int steps=24;
        for(int i=0;i<steps;i++)
        {
            float a=i*Mathf.PI/steps,b=(i+1)*Mathf.PI/steps;
            void Strip(float x,float w,float r,Color color)
            {
                m.Quad(Arc(x,r,a),Arc(x+w,r,a),Arc(x+w,r,b),Arc(x,r,b),color);
            }
            Strip(-1.8f,3.6f,1,new Color(.32f+(i/3%2)*.07f,.09f,.023f,0));
            Strip(-1.79f,3.58f,.95f,Dark);
            Strip(-1.65f,3.3f,.944f,new Color(.004f,.12f,.064f,.5f));
            if(i%4==2)
            {
                for(int j=-3;j<=3;j++)
                    if((i/4+j)%2==0) m.Jewel(Arc(j*.38f,.93f,a),.038f,Gold);
            }
            if(i==12)
            {
                m.Jewel(Arc(0,.853f,a),.21f,Gold);
                m.Jewel(Arc(0,.756f,a),.158f,Emerald);
            }
            foreach(int side in new[]{-1,1})
            {
                Strip(side*1.58f-.045f,.09f,.928f,Gold);
                Strip(side*1.43f-.014f,.028f,.93f,Highlight);
                if(i%4==1) m.Jewel(Arc(side*1.58f,.913f,a),.049f,Highlight);
            }
            foreach(int side in new[]{-1,1})
            {
                float x=side*1.47f;
                Strip(x-.17f,.34f,1.013f,Brass);
                Strip(x-.13f,.26f,1.025f,Gold);
                Strip(x-.13f,.027f,1.032f,Highlight);
                if(i%4==2) m.Jewel(Arc(x,1.04f,a),.055f,Highlight);
                float end=side*1.8f;
                m.Quad(Arc(end,0,0),Arc(end,1,a),Arc(end,1,b),Arc(end,0,0),Dark);
                m.Quad(Arc(end*1.006f,1,a),Arc(end*1.006f,1,b),
                    Arc(end*1.006f,.86f,b),Arc(end*1.006f,.86f,a),Gold);
            }
        }
        m.Box(0,.05f,-1.95f,3.68f,.13f,.1f,Gold);
        m.Box(0,.1f,-1.95f,3.7f,.023f,.12f,Highlight);
        m.Box(0,.05f,0,3.68f,.13f,.1f,Gold);
        return m;
    }

    sealed class Geometry
    {
        readonly List<Vector3> positions=new List<Vector3>();
        readonly List<int> indices=new List<int>();
        readonly List<Color> colors=new List<Color>();
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
        {
            int j=positions.Count;
            positions.AddRange(new[]{a,b,c,d});
            for(int i=0;i<4;i++) colors.Add(color);
            indices.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
        }
        public void Box(float x,float y,float z,float w,float h,float d,Color color)
        {
            // Chamfer both faces and all four vertical corners.
            float cut=Mathf.Min(.06f,Mathf.Min(w,Mathf.Min(h,d))*.23f);
            Vector3 Point(int index,float inset,float zPos)
            {
                int corner=(index/2)%4;
                float sx=corner==0||corner==3?-1:1, sy=corner<2?-1:1;
                bool even=(index%2==0)==(corner%2==0);
                return new Vector3(x+sx*(w*.5f-(even?cut:inset)),y+sy*(h*.5f-(even?inset:cut)),zPos);
            }
            for(int i=0;i<8;i++)
            {
                int j=i+1;
                Vector3 V(int ix,int sign,bool edge)=>Point(ix,edge?0:cut*.78f,z+sign*(d*.5f-(edge?cut:0)));
                Quad(V(i,-1,true),V(j,-1,true),V(j,1,true),V(i,1,true),color);
                Quad(V(i,-1,false),V(j,-1,false),V(j,-1,true),V(i,-1,true),color);
                Quad(V(j,1,false),V(i,1,false),V(i,1,true),V(j,1,true),color);
                Vector3 front=new Vector3(x,y,z-d*.5f),back=new Vector3(x,y,z+d*.5f);
                Quad(front,V(j,-1,false),V(i,-1,false),front,color);
                Quad(back,V(i,1,false),V(j,1,false),back,color);
            }
        }

        public void Seal(Vector3 center,float r,Color color)
        {
            Vector3 Point(int j,float size,float depth)
            {
                float a=j*Mathf.PI/4;
                return center+r*new Vector3(size*Mathf.Cos(a),size*1.1f*Mathf.Sin(a),-depth);
            }
            for(int i=0;i<8;i++)
            {
                Quad(Point(i,1,0),Point(i,.78f,.18f),Point(i+1,.78f,.18f),Point(i+1,1,0),color);
                Quad(Point(i,.78f,.18f),Point(i,.58f,.24f),Point(i+1,.58f,.24f),Point(i+1,.78f,.18f),color);
                Quad(Point(i,.58f,.24f),Point(i,0,.25f),Point(i+1,0,.25f),Point(i+1,.58f,.24f),color);
            }
        }
        public void Coin(Vector3 center,float radius,Quaternion rotation)
        {
            Vector3 P(int i,float r,float y)
            {
                float a=i*Mathf.PI/6;
                return center+rotation*new Vector3(Mathf.Cos(a)*r*radius,y,Mathf.Sin(a)*r*radius);
            }
            for(int i=0;i<12;i++)
            {
                Quad(P(i,1,0),P(i,1,.054f),P(i+1,1,.054f),P(i+1,1,0),Brass);
                Quad(P(i,1,.054f),P(i,.8f,.062f),P(i+1,.8f,.062f),P(i+1,1,.054f),Highlight);
                Quad(P(i,.8f,.062f),P(i,0,.062f),P(i+1,0,.062f),P(i+1,.8f,.062f),Gold);
            }
        }

        public void Jewel(Vector3 center,float r,Color color,float height=1)
        {
            Vector3 P(int i,float y,float scale)
            {
                float a=i*Mathf.PI/5;
                return center+r*new Vector3(Mathf.Cos(a)*scale,y*height,Mathf.Sin(a)*scale);
            }
            for(int i=0;i<10;i++)
            {
                Quad(P(i,0,1),P(i,.76f,.63f),P(i+1,.76f,.63f),P(i+1,0,1),color);
                Quad(P(i,0,1),P(i+1,0,1),P(i+1,-1,0),P(i,-1,0),color);
                Quad(P(i,.76f,.63f),P(i,1,0),P(i+1,1,0),P(i+1,.76f,.63f),color);
            }
        }
        public Mesh Build(Transform parent,Material material)
        {
            var mesh=new Mesh { name="Treasure geometry" };
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            parent.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            return mesh;
        }
    }

    void OnDestroy()
    {
        if(studio) { studio.SetActive(false); Destroy(studio); }
        if(target) { target.Release(); Destroy(target); }
        if(baseMesh) Destroy(baseMesh);
        if(lidMesh) Destroy(lidMesh);
        if(gilt) Destroy(gilt);
    }
}
