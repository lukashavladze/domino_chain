
using UnityEngine;

public class CrackPainter : MonoBehaviour
{
    public static CrackPainter Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Renderer crackRenderer;
    [SerializeField] private Renderer groundRenderer;

    [Header("Crack Settings")]
    [SerializeField] private int textureResolution = 1024;
    [SerializeField] private float crackLength = 0.45f;
    [SerializeField] private float crackWidth = 2.5f;
    [SerializeField] private int segments = 9;
    [SerializeField] private float jaggedness = 0.12f;
    [SerializeField] private float branchChance = 0.35f;

    private Texture2D crackTexture;
    private Color32[] pixels;
    private Material crackMaterial;
    private bool dirty;

    private void Awake()
    {
        Instance = this;

        crackTexture = new Texture2D(
            textureResolution,
            textureResolution,
            TextureFormat.RGBA32,
            false,
            true
        );

        crackTexture.wrapMode = TextureWrapMode.Clamp;
        crackTexture.filterMode = FilterMode.Bilinear;

        pixels = new Color32[textureResolution * textureResolution];

        ClearCracks();

        crackMaterial = crackRenderer.material;
        crackMaterial.SetTexture("_CrackMask", crackTexture);
    }

    public void PaintCrack(Vector3 worldPosition, Vector3 direction)
    {
        Bounds bounds = groundRenderer.bounds;

        float u = Mathf.InverseLerp(
            bounds.min.x,
            bounds.max.x,
            worldPosition.x
        );

        float v = Mathf.InverseLerp(
            bounds.min.z,
            bounds.max.z,
            worldPosition.z
        );

        Vector2 start = new Vector2(
            u * textureResolution,
            v * textureResolution
        );

        Vector2 forward = new Vector2(
            direction.x,
            direction.z
        ).normalized;

        if (forward.sqrMagnitude < 0.001f)
            forward = Vector2.up;

        float lengthPixels =
            crackLength / Mathf.Max(bounds.size.x, 0.001f)
            * textureResolution;

        Vector2 end = start +
            forward * lengthPixels;

        DrawJaggedCrack(start, end, true);

        dirty = true;
    }

    private void DrawJaggedCrack(
        Vector2 start,
        Vector2 end,
        bool allowBranches)
    {
        Vector2 previous = start;
        Vector2 direction = (end - start).normalized;
        Vector2 perpendicular = new Vector2(
            -direction.y,
            direction.x
        );

        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;

            Vector2 point = Vector2.Lerp(start, end, t);

            if (i < segments)
            {
                point += perpendicular *
                    Random.Range(-jaggedness, jaggedness) *
                    Vector2.Distance(start, end);
            }

            DrawLine(previous, point, crackWidth);

            if (allowBranches && Random.value < branchChance)
            {
                Vector2 branchDirection =
                    Quaternion.Euler(
                        0,
                        0,
                        Random.Range(-65f, 65f)
                    ) * direction;

                Vector2 branchEnd = point +
                    branchDirection *
                    Vector2.Distance(start, end) *
                    Random.Range(0.2f, 0.45f);

                DrawJaggedCrackBranch(point, branchEnd);
            }

            previous = point;
        }
    }

    private void DrawJaggedCrackBranch(Vector2 start, Vector2 end)
    {
        Vector2 middle = Vector2.Lerp(start, end, 0.5f);

        middle += Random.insideUnitCircle * 4f;

        DrawLine(start, middle, crackWidth * 0.65f);
        DrawLine(middle, end, crackWidth * 0.4f);
    }

    private void DrawLine(Vector2 start, Vector2 end, float width)
    {
        int steps = Mathf.Max(
            1,
            Mathf.CeilToInt(Vector2.Distance(start, end) * 2f)
        );

        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(
                start,
                end,
                i / (float)steps
            );

            DrawCircle(
                Mathf.RoundToInt(p.x),
                Mathf.RoundToInt(p.y),
                Mathf.Max(1, Mathf.RoundToInt(width))
            );
        }
    }

    private void DrawCircle(int cx, int cy, int radius)
    {
        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                if (x * x + y * y > radius * radius)
                    continue;

                int px = cx + x;
                int py = cy + y;

                if (px < 0 || py < 0 ||
                    px >= textureResolution ||
                    py >= textureResolution)
                    continue;

                pixels[py * textureResolution + px] =
                    new Color32(255, 255, 255, 255);
            }
        }
    }

    private void LateUpdate()
    {
        if (!dirty)
            return;

        crackTexture.SetPixels32(pixels);
        crackTexture.Apply(false);

        dirty = false;
    }

    public void ClearCracks()
    {
        if (pixels == null)
            return;

        System.Array.Clear(pixels, 0, pixels.Length);

        crackTexture.SetPixels32(pixels);
        crackTexture.Apply(false);

        dirty = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (crackTexture != null)
            Destroy(crackTexture);
    }
}
