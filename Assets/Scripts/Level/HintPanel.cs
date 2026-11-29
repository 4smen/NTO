using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public class HintPanel : MonoBehaviour
{
    [SerializeField] private RectTransform panel;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image image;
    [SerializeField] private TextMeshProUGUI textField;
    [SerializeField] private RawImage videoImage;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private Vector2 hiddenPos = new Vector2(-500f, 0f);
    [SerializeField] private Vector2 shownPos = new Vector2(40f, 0f);
    [SerializeField] private float fadeTime = 0.6f;
    [SerializeField] private Vector2Int videoResolution = new Vector2Int(640, 360);

    RenderTexture rt;
    Coroutine routine;

    //void Awake() => HideImmediate();

    public void Show(Sprite sprite, string text, VideoClip clip)
    {
        bool isVideo = clip != null && videoPlayer != null && videoImage != null;

        if (image != null) 
        { 
            image.gameObject.SetActive(!isVideo); 
            image.sprite = sprite; 
        }
        if (videoImage != null) videoImage.gameObject.SetActive(isVideo);
        if (text != "") textField.SetText(text);

        if (isVideo)
        {
            if (rt == null) rt = new RenderTexture(videoResolution.x, videoResolution.y, 0);
            videoPlayer.clip = clip;
            videoPlayer.isLooping = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = rt;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            videoImage.texture = rt;
            videoPlayer.Play();
        }
        else if (videoPlayer != null) videoPlayer.Stop();

        StartAnim(1f, shownPos);
    }

    public void Hide() => StartAnim(0f, hiddenPos);

    public void HideImmediate()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        if (videoPlayer != null) videoPlayer.Stop();
        if (group != null) group.alpha = 0f;
        if (panel != null) panel.anchoredPosition = hiddenPos;
    }

    void StartAnim(float alpha, Vector2 pos)
    {
        if (!isActiveAndEnabled) { HideImmediate(); return; }
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(alpha, pos));
    }

    IEnumerator Animate(float alpha, Vector2 pos)
    {
        float a0 = group != null ? group.alpha : 0f;
        Vector2 p0 = panel != null ? panel.anchoredPosition : Vector2.zero;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeTime);
            if (group != null) group.alpha = Mathf.Lerp(a0, alpha, k);
            if (panel != null) panel.anchoredPosition = Vector2.Lerp(p0, pos, k);
            yield return null;
        }
        if (group != null) group.alpha = alpha;
        if (panel != null) panel.anchoredPosition = pos;
        if (alpha <= 0f && videoPlayer != null) videoPlayer.Stop();
        routine = null;
    }
}