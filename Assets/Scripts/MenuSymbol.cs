using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class MenuSymbol : MaskableGraphic
{
    public string kind;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int i=mesh.currentVertCount;
            foreach(var v in new[]{a,b,c,d}) mesh.AddVert(v,color,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }
        void Line(float x,float y,float u,float v,float width=3)
        {
            var a=new Vector2(x,y);
            var b=new Vector2(u,v);
            var n=Vector2.Perpendicular(b-a).normalized*width*.5f;
            Quad(a+n,b+n,b-n,a-n);
        }
        switch(kind)
        {
            case "rotate":
                // Clockwise arc with a triangular head. Mirror for counterclockwise.
                Vector2 previous = new Vector2(0, -15);
                for (int segment = 1; segment <= 30; segment++)
                {
                    float angle = (-90f - segment * 9f) * Mathf.Deg2Rad;
                    var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 15;
                    Line(previous.x, previous.y, point.x, point.y, 4);
                    previous = point;
                }
                Quad(new Vector2(6, 3), new Vector2(24, 3), new Vector2(15, -10), new Vector2(6, 3));
                break;
            case "fast":
                for (int x = -15; x <= 1; x += 16)
                    Quad(new Vector2(x,13),new Vector2(x+15,0),new Vector2(x,-13),new Vector2(x,13));
                break;
            case "play":
                Quad(new Vector2(-10,15),new Vector2(14,0),new Vector2(-10,-15),new Vector2(-10,15));
                break;
            case "shop":
                Line(-12,-12,12,-12); Line(-11,7,11,7);
                Line(-12,-13,-10,8); Line(12,-13,10,8);
                Line(-5,4,-5,11); Line(5,4,5,11);
                Line(-5,11,0,15); Line(5,11,0,15);
                break;
            case "menu":
                for(int i=-1;i<=1;i++) Line(-12,i*8,12,i*8);
                break;
            case "settings":
                for(int i=-1;i<=1;i++)
                {
                    int x=i==0 ? 6 : -5;
                    Line(-14,i*10,14,i*10,2);
                    Line(x-3,i*10,x+3,i*10,7);
                }
                break;
            case "exit":
                Line(-12,-13,-12,13); Line(-13,12,1,12); Line(-13,-12,1,-12);
                Line(-5,0,14,0); Line(7,7,14,0); Line(7,-7,14,0);
                break;
            case "back":
                Line(-12,0,13,0); Line(-13,0,-3,10); Line(-13,0,-3,-10);
                break;
            case "tile":
                Line(-9,15,-9,-15); Line(9,15,9,-15);
                Line(-9,14,9,14); Line(-9,-14,9,-14); Line(-9,0,9,0,2);
                Line(-2,7,2,7,4); Line(-2,-7,2,-7,4);
                break;
        }
    }
}
