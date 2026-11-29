using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ScreenFader : MonoBehaviour
{
    public static ScreenFader Instance { get; private set; }

    [SerializeField] private Image image;

    Coroutine routine;

    void Awake()
    {
        Instance = this;
        if (image != null) 
        { 
            image.raycastTarget = false; 
            SetAlpha(0f); 
        }
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void SetAlpha(float a)
    {
        if (image == null) return;
        Color c = image.color; c.a = a; image.color = c;
    }

    public Coroutine FadeTo(float alpha, float duration, Color? color = null)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FadeRoutine(alpha, duration, color));
        return routine;
    }

    public void Flash(Color color, float peak, float up, float down)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FlashRoutine(color, peak, up, down));
    }

    IEnumerator FadeRoutine(float alpha, float duration, Color? color)
    {
        if (image == null) yield break;
        if (color.HasValue) { Color c = color.Value; c.a = image.color.a; image.color = c; }
        float from = image.color.a;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            SetAlpha(Mathf.Lerp(from, alpha, t / duration));
            yield return null;
        }
        SetAlpha(alpha);
        routine = null;
    }

    IEnumerator FlashRoutine(Color color, float peak, float up, float down)
    {
        if (image == null) yield break;
        color.a = 0f; image.color = color;
        for (float t = 0f; t < up; t += Time.unscaledDeltaTime) { SetAlpha(Mathf.Lerp(0f, peak, t / up)); yield return null; }
        for (float t = 0f; t < down; t += Time.unscaledDeltaTime) { SetAlpha(Mathf.Lerp(peak, 0f, t / down)); yield return null; }
        SetAlpha(0f);
        routine = null;
    }
}