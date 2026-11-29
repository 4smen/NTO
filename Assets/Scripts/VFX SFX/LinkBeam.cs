using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

public class LinkBeam : MonoBehaviour
{
    Pillar a, b;
    LineRenderer beam, ringA, ringB;
    float age, dieTimer;
    bool dying;

    const int BeamPoints = 28;
    const int RingPoints = 40;
    const float FadeOut = 0.15f;

    public static LinkBeam Create(Pillar a, Pillar b)
    {
        VFXManager vfx = VFXManager.Singletone;
        if (vfx == null) return null;
        Material beamMat = vfx.BeamMat;
        Material ringMat = vfx.RingMat;
        if (ringMat == null || (b != null && beamMat == null)) return null;

        var go = new GameObject("LinkBeam");
        var lb = go.AddComponent<LinkBeam>();
        lb.a = a; lb.b = b;
        if (b != null) lb.beam = lb.MakeLine("Beam", BeamPoints, false, beamMat);
        lb.ringA = lb.MakeLine("RingA", RingPoints, true, ringMat);
        if (b != null) lb.ringB = lb.MakeLine("RingB", RingPoints, true, ringMat);
        return lb;
    }

    LineRenderer MakeLine(string n, int count, bool loop, Material mat)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.positionCount = count;
        lr.sharedMaterial = mat;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 2;
        lr.alignment = LineAlignment.View;
        return lr;
    }

    public void Stop()
    {
        if (dying) return;
        dying = true;
        dieTimer = 0f;
    }

    void Update()
    {
        if (a == null || (b == null && beam != null)) { Destroy(gameObject); return; }

        age += Time.unscaledDeltaTime;
        float fade = Mathf.Clamp01(age / 0.12f);
        if (dying)
        {
            dieTimer += Time.unscaledDeltaTime;
            fade *= 1f - Mathf.Clamp01(dieTimer / FadeOut);
            if (dieTimer >= FadeOut) { Destroy(gameObject); return; }
        }

        Color accent = VFXManager.Singletone.accent;

        if (beam != null) DrawBeam(accent, fade);
        DrawRing(ringA, a, 0f, accent, fade);
        if (ringB != null && b != null) DrawRing(ringB, b, 0.5f, accent, fade);
    }

    void DrawBeam(Color accent, float fade)
    {
        Vector3 p0 = a.EffectPoint, p1 = b.EffectPoint;
        float arc = 0.5f + Vector3.Distance(p0, p1) * 0.12f;
        var pts = new Vector3[BeamPoints];
        for (int i = 0; i < BeamPoints; i++)
        {
            float t = i / (float)(BeamPoints - 1);
            pts[i] = Vector3.Lerp(p0, p1, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arc);
        }
        beam.SetPositions(pts);
        beam.widthMultiplier = (0.17f + 0.05f * Mathf.Sin(age * 9f)) * fade;

        float p = Mathf.Repeat(age * 0.9f, 1f);
        float t1 = Mathf.Clamp(p - 0.14f, 0.01f, 0.97f);
        float t2 = Mathf.Clamp(p, t1 + 0.005f, 0.99f);
        float t3 = Mathf.Clamp(p + 0.14f, t2 + 0.005f, 0.995f);
        const float baseA = 0.55f;

        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(accent, 0f), new GradientColorKey(Color.white, t2), new GradientColorKey(accent, 1f) },
            new[]
            {
                new GradientAlphaKey(baseA * fade, 0f), new GradientAlphaKey(baseA * fade, t1),
                new GradientAlphaKey(fade, t2), new GradientAlphaKey(baseA * fade, t3), new GradientAlphaKey(baseA * fade, 1f)
            });
        beam.colorGradient = g;
    }

    void DrawRing(LineRenderer lr, Pillar pillar, float phase, Color color, float fade)
    {
        float k = Mathf.Repeat(age / 0.9f + phase, 1f);
        float radius = Mathf.Lerp(0.15f, 0.85f, 1f - (1f - k) * (1f - k));
        Color c = color; c.a = (1f - k) * fade;
        lr.startColor = c; lr.endColor = c;
        lr.widthMultiplier = Mathf.Lerp(0.1f, 0.02f, k);

        Vector3 center = pillar.EffectPoint;
        Vector3 n = pillar.EffectNormal;
        Vector3 u = Vector3.Cross(n, Vector3.up);
        if (u.sqrMagnitude < 0.01f) u = Vector3.Cross(n, Vector3.right);
        u.Normalize();
        Vector3 v = Vector3.Cross(n, u);

        var pts = new Vector3[RingPoints];
        for (int i = 0; i < RingPoints; i++)
        {
            float ang = i / (float)RingPoints * Mathf.PI * 2f;
            pts[i] = center + (u * Mathf.Cos(ang) + v * Mathf.Sin(ang)) * radius;
        }
        lr.SetPositions(pts);
    }
}