
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class BoardFrame : MonoBehaviour
{
    [Header("Ground")]
    [SerializeField] private Renderer groundRenderer;

    [Header("Generated Frame")]
    [SerializeField] private MeshFilter frameMeshFilter;
    [SerializeField] private MeshRenderer frameMeshRenderer;

    [Header("Materials")]
    [SerializeField] private Material innerGold;
    [SerializeField] private Material emeraldMarble;
    [SerializeField] private Material outerGold;

    [Header("Dimensions")]
    [Min(0.01f)]
    [SerializeField] private float frameWidth = 0.33f;

    [Min(0.001f)]
    [SerializeField] private float frameHeight = 0.12f;

    [Min(0f)]
    [SerializeField] private float gap = 0.02f;

    [Header("Border Proportions")]
    [Range(0.01f, 0.4f)]
    [SerializeField] private float innerGoldRatio = 0.10f;

    [Range(0.01f, 0.4f)]
    [SerializeField] private float outerGoldRatio = 0.10f;

    [Header("Height")]
    [SerializeField] private float topHeightOffset = 0f;

    public const float DeckMargin = .48f;
    private Mesh generatedMesh;

    private void OnEnable()
    {
        if (groundRenderer && frameMeshFilter && frameMeshRenderer)
            Resize();
    }

    public void Resize()
    {
        if (groundRenderer == null ||
            frameMeshFilter == null ||
            frameMeshRenderer == null)
        {
            Debug.LogWarning(
                "BoardFrame: Assign Ground and LuxuryFrame components.");
            return;
        }

        // Measure in frame space even while the board is rotated for victory.
        var toFrame = frameMeshFilter.transform.worldToLocalMatrix *
                      groundRenderer.localToWorldMatrix;
        Bounds ground = groundRenderer.localBounds;
        var bounds = new Bounds(toFrame.MultiplyPoint3x4(ground.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var signs = new Vector3((i & 1) == 0 ? -1 : 1,
                                    (i & 2) == 0 ? -1 : 1,
                                    (i & 4) == 0 ? -1 : 1);
            bounds.Encapsulate(toFrame.MultiplyPoint3x4(
                ground.center + Vector3.Scale(signs, ground.extents)));
        }
        float minX = bounds.min.x, maxX = bounds.max.x;
        float minZ = bounds.min.z, maxZ = bounds.max.z;
        float groundTop = bounds.max.y;

        // Extend only the rendered surface. The level grid, collider, reveal mask
        // and bounds used by the generator still refer to the original ground.
        var properties = new MaterialPropertyBlock();
        groundRenderer.GetPropertyBlock(properties);
        properties.SetFloat("_DeckMargin",DeckMargin);
        groundRenderer.SetPropertyBlock(properties);
        float innerOffset = gap + DeckMargin;
        float innerWidth = frameWidth * innerGoldRatio;
        float outerWidth = frameWidth * outerGoldRatio;
        float marbleWidth =
            frameWidth - innerWidth - outerWidth;

        if (marbleWidth <= 0f)
        {
            Debug.LogWarning("Invalid border proportions.");
            return;
        }

        float yBottom = groundTop + topHeightOffset;
        float yTop = yBottom + frameHeight;

        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();

        var triangles = new List<int>[]
        {
            new List<int>(),
            new List<int>(),
            new List<int>()
        };

        float startX = minX - innerOffset;
        float endX = maxX + innerOffset;
        float startZ = minZ - innerOffset;
        float endZ = maxZ + innerOffset;

        float depth = frameWidth * .97f;
        float crown = yTop + frameWidth * .147f;
        float shoulder = frameWidth - outerWidth;
        const int segments = 16;
        // A common centre for each corner keeps the curved mouldings concentric.
        Vector3[] Loop(float offset,float height)
        {
            float radius=Mathf.Max(0,offset+gap);
            var points=new Vector3[4*(segments+1)];
            for(int corner=0;corner<4;corner++)
            {
                float x=corner==0 || corner==3 ? startX+gap : endX-gap;
                float z=corner<2 ? startZ+gap : endZ-gap;
                for(int j=0;j<=segments;j++)
                {
                    float angle=Mathf.PI*(1+.5f*(corner+j/(float)segments));
                    points[corner*(segments+1)+j]=new Vector3(
                        x+radius*Mathf.Cos(angle),height,z+radius*Mathf.Sin(angle));
                }
            }
            return points;
        }
        var previous=Loop(-gap,yBottom-.025f);
        void Step(int material,float offset,float height)
        {
            var next=Loop(offset,height);
            for(int i=0;i<next.Length;i++)
            {
                int j=(i+1)%next.Length;
                AddQuad(vertices,uv,triangles[material],next[i],next[j],previous[j],previous[i]);
            }
            previous=next;
        }

        // Polished inner bead and recessed stone bed.
        Step(0, 0, yTop);
        Step(0, innerWidth * .26f, crown - .009f);
        Step(0, innerWidth * .52f, crown);
        Step(0, innerWidth * .8f, crown);
        Step(0, innerWidth, crown - .025f);
        Step(1, innerWidth, yTop + .018f);
        Step(1, innerWidth + marbleWidth * .11f, crown - .034f);
        Step(1, innerWidth + marbleWidth * .32f, crown - .021f);
        Step(1, innerWidth + marbleWidth * .70f, crown - .021f);
        // A thin bevelled gold wire set into the outer edge of the stone.
        Step(1, innerWidth + marbleWidth * .75f, crown - .029f);
        Step(2, innerWidth + marbleWidth * .78f, crown - .019f);
        Step(0, innerWidth + marbleWidth * .83f, crown - .019f);
        Step(2, innerWidth + marbleWidth * .86f, crown - .032f);
        Step(1, shoulder - marbleWidth * .11f, crown - .034f);
        Step(1, shoulder, yTop + .018f);

        // Rounded gilt shoulder, recessed side panel and narrow pinstripe.
        Step(2,shoulder,crown-.015f);
        Step(2,shoulder+outerWidth*.24f,crown+.008f);
        Step(0,shoulder+outerWidth*.66f,crown+.008f);
        Step(2,frameWidth,crown-.026f);
        Step(2,frameWidth,yBottom-depth*.04f);
        Step(1,frameWidth*.97f,yBottom-depth*.12f);
        Step(1,frameWidth*.96f,yBottom-depth*.54f);
        Step(2,frameWidth*.965f,yBottom-depth*.56f);
        Step(2,frameWidth*.965f,yBottom-depth*.62f);
        Step(1,frameWidth*.96f,yBottom-depth*.64f);
        Step(1,frameWidth*.96f,yBottom-depth*.80f);
        Step(1,frameWidth*.86f,yBottom-depth*.91f);
        Step(1,frameWidth*.86f,yBottom-depth);
        Step(1,-gap,yBottom-depth);

        // Expand the shadow in the shader, outside the camera-fit bounds.
        var shadowData=new List<Vector2>(new Vector2[vertices.Count]);
        var foot=Loop(frameWidth*.86f,yBottom-depth);
        var edge=Loop(frameWidth,yBottom-depth);
        for(int i=0;i<edge.Length;i++)
        {
            int j=(i+1)%edge.Length;
            AddQuad(vertices,uv,triangles[1],edge[i],edge[j],foot[j],foot[i]);
            // A radial direction at every corner keeps the penumbra round.
            Vector2 Direction(int k)
            {
                float a=Mathf.PI*(1+.5f*(k/(segments+1)+
                    (k%(segments+1))/(float)segments));
                return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
            shadowData.Add(Direction(i));
            shadowData.Add(Direction(j));
            shadowData.Add(Vector2.zero);
            shadowData.Add(Vector2.zero);
        }

        Mesh mesh = new Mesh();
        mesh.name = "Luxury Board Frame";

        if (vertices.Count > 65535)
            mesh.indexFormat =
                UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, shadowData);
        var profile=new List<Vector2>(vertices.Count);
        int firstShadow=vertices.Count-4*edge.Length;
        for(int i=0;i<vertices.Count;i++)
            profile.Add(new Vector2((yBottom-vertices[i].y)/depth,i>=firstShadow?1:0));
        mesh.SetUVs(4,profile); // BoardStone reads TEXCOORD4.
        mesh.subMeshCount = 3;

        for (int i = 0; i < 3; i++)
            mesh.SetTriangles(triangles[i], i);

        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        if (generatedMesh != null)
        {
            if (Application.isPlaying)
                Destroy(generatedMesh);
            else
                DestroyImmediate(generatedMesh);
        }

        // Satin brass keeps a grazing reflection from blooming across a whole rail.
        var brass=new MaterialPropertyBlock();
        frameMeshRenderer.GetPropertyBlock(brass,2);
        brass.SetFloat("_Smoothness",.54f);
        frameMeshRenderer.SetPropertyBlock(brass,2);
        generatedMesh = mesh;
        frameMeshFilter.sharedMesh = generatedMesh;

        frameMeshRenderer.sharedMaterials = new Material[]
        {
            innerGold,
            emeraldMarble,
            outerGold
        };
    }

    private void AddQuad(
        List<Vector3> vertices,
        List<Vector2> uv,
        List<int> triangles,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d)
    {
        int start = vertices.Count;

        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);

        // Continue stone veins over the bevels instead of stretching
        // the last row of texels down the vertical faces.
        Vector2 StoneUV(Vector3 p) =>
            new Vector2(p.x + p.y * .8f, p.z + p.y * .65f) * .19f;
        uv.Add(StoneUV(a));
        uv.Add(StoneUV(b));
        uv.Add(StoneUV(c));
        uv.Add(StoneUV(d));

        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 1);

        triangles.Add(start);
        triangles.Add(start + 3);
        triangles.Add(start + 2);
    }

    [ContextMenu("Resize Board Frame")]
    private void ResizeFromInspector()
    {
        Resize();
    }
}
