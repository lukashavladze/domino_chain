using UnityEngine;

public class DominoSoundManager : MonoBehaviour
{
    public static DominoSoundManager Instance { get; private set; }

    [Header("Collision Sounds")]
    [SerializeField] private AudioClip[] collisionClips;

    [Header("Settings")]
    [SerializeField, Range(0f, 1f)]
    private float masterVolume = 0.55f;

    [SerializeField] private float minImpactSpeed = 0.25f;
    [SerializeField] private float maxImpactSpeed = 2.5f;

    [SerializeField] private int poolSize = 16;

    private AudioSource[] sources;
    private int nextSource;
    private int[] attackSamples;
    private AudioClip equippedClip;

    public static AudioClip LoadSound(string id) => Resources.Load<AudioClip>("DominoSounds/" + id);

    public void EquipSound(string id)
    {
        equippedClip = id == TreasureWallet.DefaultSound ? null : LoadSound(id);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EquipSound(TreasureWallet.Load().Sound);

        attackSamples = new int[collisionClips?.Length ?? 0];
        for (int i = 0; i < attackSamples.Length; i++)
            attackSamples[i] = FindAttack(collisionClips[i]);

        sources = new AudioSource[poolSize];

        for (int i = 0; i < poolSize; i++)
        {
            AudioSource source =
                gameObject.AddComponent<AudioSource>();

            source.playOnAwake = false;
            source.spatialBlend = 0f;

            sources[i] = source;
        }
    }

    // Skip quiet pre-roll without editing the assigned asset. Keep 1 ms of attack.
    private static int FindAttack(AudioClip clip)
    {
        if (!clip || clip.loadType != AudioClipLoadType.DecompressOnLoad ||
            clip.loadState != AudioDataLoadState.Loaded) return 0;

        int frames = Mathf.Min(clip.samples, clip.frequency / 40);
        var samples = new float[frames * clip.channels];
        if (!clip.GetData(samples, 0)) return 0;
        for (int i = 0; i < samples.Length; i++)
            if (Mathf.Abs(samples[i]) >= 0.1f)
                return Mathf.Max(0, i / clip.channels - clip.frequency / 1000);
        return 0;
    }

    public void PlayCollision(float impactSpeed)
    {
        if (collisionClips == null ||
            collisionClips.Length == 0)
            return;

        int index = Random.Range(0, collisionClips.Length);
        AudioClip clip = equippedClip ? equippedClip : collisionClips[index];
        if (!clip) return;

        AudioSource source = sources[nextSource];

        nextSource =
            (nextSource + 1) % sources.Length;

        float impactStrength =
            Mathf.InverseLerp(
                minImpactSpeed,
                maxImpactSpeed,
                impactSpeed
            );

        source.Stop();

        source.clip = clip;
        source.timeSamples = equippedClip ? 0 : attackSamples[index];

        source.pitch =
            Random.Range(0.94f, 1.06f);

        source.volume =
            masterVolume *
            Mathf.Lerp(0.35f, 1f, impactStrength);

        source.Play();
    }
}