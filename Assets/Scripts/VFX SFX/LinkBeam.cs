using UnityEngine;

public class LinkBeam : MonoBehaviour
{
    Pillar a, b;
    LineRenderer beam;
    float age, dieTimer, showDelay;
    bool dying;

    readonly Gradient gradient = new Gradient();
    readonly GradientColorKey[] colorKeys = new GradientColorKey[3];
    readonly GradientAlphaKey[] alphaKeys = new GradientAlphaKey[5];

    const int Points = 28;
    const float FadeIn = 0.12f;
    const float FadeOut = 0.15f;

    public static LinkBeam Create(Pillar a, Pillar b, float delay = 0f)
    {
        var vfx = VFXManager.Singletone;
        if (vfx == null || a == null || b == null || vfx.BeamMat == null) return null;

        var go = new GameObject("LinkBeam");
        var lb = go.AddComponent<LinkBeam>();
        lb.a = a;
        lb.b = b;
        lb.showDelay = Mathf.Max(0f, delay);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = Points;
        lr.sharedMaterial = vfx.BeamMat;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 2;
        lr.alignment = LineAlignment.View;
        lr.enabled = false;
        lb.beam = lr;

        return lb;
    }

    public void Stop()
    {
        if (dying) return;
        dying = true;
        dieTimer = 0f;
    }

    void Update()
    {
        if (a == null || b == null || VFXManager.Singletone == null)
        {
            Destroy(gameObject);
            return;
        }

        float dt = Time.unscaledDeltaTime;

        if (dying && age < showDelay)
        {
            Destroy(gameObject);
            return;
        }

        age += dt;
        if (age < showDelay) return;

        if (!beam.enabled) beam.enabled = true;

        float fade = Mathf.Clamp01((age - showDelay) / FadeIn);
        if (dying)
        {
            dieTimer += dt;
            fade *= 1f - Mathf.Clamp01(dieTimer / FadeOut);
            if (dieTimer >= FadeOut) { Destroy(gameObject); return; }
        }

        DrawBeam(VFXManager.Singletone.accent, fade);
    }

    void DrawBeam(Color accent, float fade)
    {
        Vector3 p0 = a.effectsOrigin.position;
        Vector3 p1 = b.effectsOrigin.position;
        float arc = 0.5f + Vector3.Distance(p0, p1) * 0.12f;

        for (int i = 0; i < Points; i++)
        {
            float t = i / (float)(Points - 1);
            Vector3 pos = Vector3.Lerp(p0, p1, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arc);
            beam.SetPosition(i, pos);
        }

        beam.widthMultiplier = (0.17f + 0.05f * Mathf.Sin(age * 9f)) * fade;

        float p = Mathf.Repeat(age * 0.9f, 1f);
        float t1 = Mathf.Clamp(p - 0.14f, 0.01f, 0.97f);
        float t2 = Mathf.Clamp(p, t1 + 0.005f, 0.99f);
        float t3 = Mathf.Clamp(p + 0.14f, t2 + 0.005f, 0.995f);
        float baseA = 0.55f * fade;

        colorKeys[0] = new GradientColorKey(accent, 0f);
        colorKeys[1] = new GradientColorKey(Color.white, t2);
        colorKeys[2] = new GradientColorKey(accent, 1f);

        alphaKeys[0] = new GradientAlphaKey(baseA, 0f);
        alphaKeys[1] = new GradientAlphaKey(baseA, t1);
        alphaKeys[2] = new GradientAlphaKey(fade, t2);
        alphaKeys[3] = new GradientAlphaKey(baseA, t3);
        alphaKeys[4] = new GradientAlphaKey(baseA, 1f);

        gradient.SetKeys(colorKeys, alphaKeys);
        beam.colorGradient = gradient;
    }
}
