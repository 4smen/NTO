using System.Collections;
using TMPro;
using UnityEngine;

public class TimedSequence : MonoBehaviour
{
    [SerializeField] private float timeForCell = 1f;
    [SerializeField] private Transform laserPillars;
    [SerializeField] private Transform destination;
    [SerializeField] private Vector3 startPosition;
    [SerializeField] private GameObject timer;
    [SerializeField] private TextMeshProUGUI timerText;

    bool updateTime;
    public float time;
    Coroutine sequenceRoutine;

    void Awake()
    {
        if (laserPillars != null && startPosition == Vector3.zero)
            startPosition = laserPillars.localPosition;
    }

    void Update()
    {
        if (!updateTime) return;

        time -= Time.deltaTime;
        float displayTime = Mathf.Max(0f, time);
        if (timerText != null)
            timerText.SetText($"{(int)((displayTime % 3600f) / 60f):00}:{(int)(displayTime % 60f):00}");

        if (time <= 0f)
        {
            updateTime = false;
            sequenceRoutine = StartCoroutine(Sequence());
        }
    }

    public void StartTimer(float newTime)
    {
        if (newTime <= 0f) return;
        time = newTime;
        updateTime = true;
        if (timer != null) timer.SetActive(true);
    }

    public void StopTimer()
    {
        updateTime = false;
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }
        if (timer != null) timer.SetActive(false);
        if (laserPillars != null) laserPillars.localPosition = startPosition;
    }

    public IEnumerator Sequence()
    {
        if (laserPillars == null || destination == null) yield break;

        Vector3 currentStart = laserPillars.localPosition;
        Vector3 targetLocal = laserPillars.parent != null
            ? laserPillars.parent.InverseTransformPoint(destination.position)
            : destination.position;

        float distance = Vector3.Distance(currentStart, targetLocal);
        float speed = Mathf.Max(0.01f, 2f / Mathf.Max(0.01f, timeForCell));
        float duration = distance / speed;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            laserPillars.localPosition = Vector3.Lerp(currentStart, targetLocal, progress);
            yield return null;
        }

        laserPillars.localPosition = targetLocal;
    }
}
