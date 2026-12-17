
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

        float innerOffset = gap;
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

        // Sweep a single stepped cross-section. The plinth drops below the
        // playing plane so board dimensions and domino placement stay fixed.
        float depth = frameWidth * 0.86f;
        float crown = yTop + frameWidth * 0.145f;
        float shoulder = frameWidth - outerWidth;
        Vector3[] Loop(float offset, float y) => new[]
        {
            new Vector3(startX - offset, y, startZ - offset),
            new Vector3(endX + offset, y, startZ - offset),
            new Vector3(endX + offset, y, endZ + offset),
            new Vector3(startX - offset, y, endZ + offset)
        };

        var previous = Loop(-gap, yBottom - 0.035f);
        void Step(int material, float offset, float height)
        {
            var next = Loop(offset, height);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                AddQuad(vertices, uv, triangles[material],
                    next[i], next[j], previous[j], previous[i]);
            }
            previous = next;
        }

        // Polished inner bead and recessed stone bed.
        Step(0, 0, yTop);
        Step(0, innerWidth * .26f, crown - .009f);
        Step(0, innerWidth * .52f, crown);
        Step(0, innerWidth * .8f, crown);
        Step(0, innerWidth, crown - .025f);
        Step(1, innerWidth, yTop + .018f);
        Step(1, innerWidth + marbleWidth * .11f, crown - .034f);
        Step(1, shoulder - marbleWidth * .11f, crown - .034f);
        Step(1, shoulder, yTop + .018f);

        // Rolled outer lip, marble fascia, fine brass stringing and foot.
        Step(2, shoulder, crown - .015f);
        Step(2, shoulder + outerWidth * .24f, crown + .008f);
        Step(0, shoulder + outerWidth * .66f, crown + .008f);
        Step(2, frameWidth, crown - .026f);
        Step(2, frameWidth, yBottom - depth * .055f);
        Step(2, frameWidth * .95f, yBottom - depth * .12f);
        Step(1, frameWidth * .95f, yBottom - depth * .65f);
        Step(2, frameWidth, yBottom - depth * .71f);
        Step(0, frameWidth, yBottom - depth * .79f);
        Step(2, frameWidth * .96f, yBottom - depth * .85f);
        Step(1, frameWidth * .91f, yBottom - depth);
        Step(1, -gap, yBottom - depth);

        // The soft contact shadow is expanded in the vertex shader only.
        // Keep the CPU mesh bounds identical to the outer brass rim.
        var shadowData = new List<Vector2>(new Vector2[vertices.Count]);
        previous = Loop(frameWidth * .91f, yBottom - depth);
        Step(1, frameWidth, yBottom - depth);
        for (int i = 0; i < 4; i++)
        {
            shadowData.Add(Vector2.one);
            shadowData.Add(Vector2.one);
            shadowData.Add(Vector2.up);
            shadowData.Add(Vector2.up);
        }

        Mesh mesh = new Mesh();
        mesh.name = "Luxury Board Frame";

        if (vertices.Count > 65535)
            mesh.indexFormat =
                UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, shadowData);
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
