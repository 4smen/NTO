using System.Collections;
using UnityEngine;

public class VFXManager : MonoBehaviour
{
    public static VFXManager Singletone;

    [System.Serializable]
    public struct BeamSettings
    {
        [Tooltip("Количество сегментов луча")]
        [Range(8, 64)] public int beamPoints;
        [Tooltip("Количество сегментов колец")]
        [Range(12, 64)] public int ringPoints;
        [Tooltip("Время появления луча (сек)")]
        public float fadeInDuration;
        [Tooltip("Время затухания луча (сек)")]
        public float fadeOutDuration;
        [Tooltip("Базовая толщина луча")]
        public float baseWidth;
        [Tooltip("Амплитуда пульсации толщины")]
        public float pulseAmplitude;
        [Tooltip("Частота пульсации толщины")]
        public float pulseSpeed;
        [Tooltip("Скорость бегущего блика по лучу")]
        public float scrollSpeed;
        [Tooltip("Базовая прозрачность луча")]
        [Range(0f, 1f)] public float baseAlpha;
        [Tooltip("Высота дуги прогиба луча")]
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
    public static void PlayRewind(Vector3 from, Vector3 to, float size) { var v = Singletone; if (v != null) v.DoRewind(from, to, size); }

    void DoDeath(Vector3 pos)
    {
        if (SpawnPrefab(deathPrefab, pos)) return;
        Burst(pos, accent, Color.white, 80, 4.5f, 0.22f, 0.8f, 0.15f, false);
        Burst(pos, warm, Color.white, 30, 2.2f, 0.3f, 1.0f, 0.2f, false);
        StartCoroutine(Ring(pos, Vector3.up, accent, 0.2f, 2.6f, 0.6f));
        StartCoroutine(Ring(pos, Vector3.up, Color.white, 0.1f, 1.6f, 0.45f));
    }

    void DoTeleportIn(Vector3 pos)
    {
        if (SpawnPrefab(teleportInPrefab, pos)) return;
        Burst(pos, accent, Color.white, 70, 3.2f, 0.2f, 0.5f, 1.6f, true);
        StartCoroutine(Ring(pos, Vector3.up, accent, 2.2f, 0.15f, 0.5f));
        StartCoroutine(AfterDelay(0.5f, () =>
        {
            Burst(pos, Color.white, accent, 40, 2.4f, 0.18f, 0.5f, 0.15f, false);
            StartCoroutine(Ring(pos, Vector3.up, Color.white, 0.2f, 1.4f, 0.4f));
        }));
    }

    void DoPickup(Vector3 pos)
    {
        if (SpawnPrefab(pickupPrefab, pos)) return;
        Burst(pos, warm, Color.white, 40, 2.8f, 0.16f, 0.7f, 0.1f, false);
        StartCoroutine(Ring(pos, Vector3.up, warm, 0.1f, 1.1f, 0.45f));
    }

    void DoRewind(Vector3 from, Vector3 to, float size)
    {
        size = Mathf.Max(0.4f, size);
        if (!SpawnPrefab(rewindPresentPrefab, from))
        {
            Burst(from, warm, Color.white, Mathf.RoundToInt(40 * size), 3.2f * size, 0.2f, 0.6f, 0.3f * size, false);
            StartCoroutine(Ring(from, Vector3.up, warm, 0.2f, 1.4f * size, 0.45f));
        }
        if (!SpawnPrefab(rewindPastPrefab, to))
        {
            Burst(to, accent, Color.white, Mathf.RoundToInt(50 * size), 3.0f * size, 0.2f, 0.55f, 1.3f * size, true);
            StartCoroutine(Ring(to, Vector3.up, accent, 1.6f * size, 0.2f, 0.5f));
        }
    }

    bool SpawnPrefab(GameObject prefab, Vector3 pos)
    {
        if (prefab == null) return false;
        Destroy(Instantiate(prefab, pos, Quaternion.identity), 4f);
        return true;
    }

    IEnumerator AfterDelay(float t, System.Action a)
    {
        yield return new WaitForSeconds(t);
        a?.Invoke();
    }

    void Burst(Vector3 pos, Color c1, Color c2, int count, float speed, float size, float life, float radius, bool inward)
    {
        Material mat = ParticleMat;
        if (mat == null) return;

        var go = new GameObject("VFX_Burst");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = life;
        main.startSpeed = inward ? -(radius / Mathf.Max(0.1f, life * 0.9f)) : speed;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        main.maxParticles = count + 8;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = radius;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = particlesSortingOrder;

        ps.Play();
        Destroy(go, life + 1.5f);
    }

    IEnumerator Ring(Vector3 pos, Vector3 normal, Color color, float r0, float r1, float duration)
    {
        Material mat = RingMat;
        if (mat == null) yield break;

        var go = new GameObject("VFX_Ring");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = ringSegments;
        lr.sharedMaterial = mat;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 2;

        Vector3 u = Vector3.Cross(normal, Vector3.up);
        if (u.sqrMagnitude < 0.01f) u = Vector3.Cross(normal, Vector3.right);
        u.Normalize();
        Vector3 v = Vector3.Cross(normal, u);

        var pts = new Vector3[ringSegments];
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float e = 1f - (1f - k) * (1f - k);
            float rad = Mathf.Lerp(r0, r1, e);
            lr.widthMultiplier = Mathf.Lerp(ringStartWidth, ringEndWidth, k);
            Color c = color; c.a = 1f - k;
            lr.startColor = c; lr.endColor = c;
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i / (float)pts.Length * Mathf.PI * 2f;
                pts[i] = pos + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * rad;
            }
            lr.SetPositions(pts);
            yield return null;
        }
        Destroy(go);
    }

    public Material ParticleMat => Checked(particleMaterial, "particleMaterial");
    public Material BeamMat => Checked(beamMaterial, "beamMaterial");
    public Material RingMat => ringMaterial != null ? ringMaterial : BeamMat;

    Material Checked(Material m, string field)
    {
        if (m == null && !warned)
        {
            warned = true;
            Debug.LogWarning($"VfxManager: не назначен материал {field}. Эффекты, которым он нужен, не рисуются.", this);
        }
        return m;
    }

#if UNITY_EDITOR
    [ContextMenu("Test/Play Death")] void TestDeath() => DoDeath(transform.position);
    [ContextMenu("Test/Play Teleport In")] void TestTeleport() => DoTeleportIn(transform.position);
    [ContextMenu("Test/Play Pickup")] void TestPickup() => DoPickup(transform.position);
#endif
}
