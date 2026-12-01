using System.Collections;
using UnityEngine;
using static UnityEditor.PlayerSettings;

public class VFXManager : MonoBehaviour
{
    public static VFXManager Singletone;

    [System.Serializable]
    public struct BeamSettings
    {
        [Range(8, 64)] public int beamPoints;
        [Range(12, 64)] public int ringPoints;
        public float fadeInDuration;
        public float fadeOutDuration;
        public float baseWidth;
        public float pulseAmplitude;
        public float pulseSpeed;
        public float scrollSpeed;
        [Range(0f, 1f)] public float baseAlpha;
        public float arcHeightMultiplier;
    }

    [SerializeField] private GameObject deathPrefab;
    [SerializeField] private GameObject rewindPastPrefab;
    [SerializeField] private GameObject rewindPresentPrefab;
    [SerializeField] private GameObject teleportInPrefab;
    [SerializeField] private GameObject pickupPrefab;

    [Header("Materials")]
    [SerializeField] private Material particleMaterial;
    [SerializeField] private Material ringMaterial;
    [SerializeField] private Material beamMaterial;

    [Header("Colors")]
    public Color accent = new Color(0.29f, 0.84f, 0.94f);
    public Color warm = new Color(1f, 0.72f, 0.3f);

    [Header("Link Beam Settings")]
    public BeamSettings beamSettings = new BeamSettings
    {
        beamPoints = 28,
        ringPoints = 40,
        fadeInDuration = 0.12f,
        fadeOutDuration = 0.15f,
        baseWidth = 0.17f,
        pulseAmplitude = 0.05f,
        pulseSpeed = 9f,
        scrollSpeed = 0.9f,
        baseAlpha = 0.55f,
        arcHeightMultiplier = 0.12f
    };

    [Header("Procedural Effects Settings")]
    [SerializeField, Range(12, 64)] private int ringSegments = 48;
    [SerializeField] private float ringStartWidth = 0.16f;
    [SerializeField] private float ringEndWidth = 0.02f;
    [SerializeField] private int particlesSortingOrder = 50;

    bool warned;

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(gameObject);
    }

    public static void PlayDeath(Vector3 pos) { var v = Singletone; if (v != null) v.DoDeath(pos); }
    public static void PlayTeleportIn(Vector3 pos) { var v = Singletone; if (v != null) v.DoTeleportIn(pos); }
    public static void PlayPickup(Vector3 pos) { var v = Singletone; if (v != null) v.DoPickup(pos); }
    public static void PlayRewind(Vector3 from, Vector3 to) { var v = Singletone; if (v != null) v.DoRewind(from, to); }

    void DoDeath(Vector3 pos) => SpawnPrefab(deathPrefab, pos);

    void DoTeleportIn(Vector3 pos) => SpawnPrefab(teleportInPrefab, pos);

    void DoPickup(Vector3 pos) => SpawnPrefab(pickupPrefab, pos);

    void DoRewind(Vector3 from, Vector3 to)
    {
        SpawnPrefab(rewindPresentPrefab, to);
        SpawnPrefab(rewindPastPrefab, from);
    }

    bool SpawnPrefab(GameObject prefab, Vector3 pos)
    {
        if (prefab == null) return false;
        Destroy(Instantiate(prefab, pos, Quaternion.identity), 4f);
        return true;
    }

    public Material ParticleMat => Checked(particleMaterial, "particleMaterial");
    public Material BeamMat => Checked(beamMaterial, "beamMaterial");
    public Material RingMat => ringMaterial != null ? ringMaterial : BeamMat;

    Material Checked(Material m, string field)
    {
        if (m == null && !warned)
        {
            warned = true;
            Debug.LogWarning($"VfxManager: не назначен материал {field}. Ёффекты, которым он нужен, не рисуютс€.", this);
        }
        return m;
    }
}
