using System.Collections;
using TMPro;
using UnityEngine;

public class TimedSequence : MonoBehaviour
{
    [SerializeField] private float timeForCell;
    [SerializeField] private Transform laserPillars;
    [SerializeField] private Transform Destination;
    [SerializeField] private Vector3 startPosition;
    [SerializeField] private GameObject timer;
    [SerializeField] private TextMeshProUGUI timerText;
    bool updateTime = false;

    public float time;
    float timeLeft;

    Coroutine sequenceRoutine;

    void Update()
    {
        if (updateTime)
        {
            time -= Time.deltaTime;
            timerText.SetText($"{(int)((time % 3600f) / 60f):00}:{(int)(time % 60f):00}");
            if (time <= 0f)
            {
                sequenceRoutine = StartCoroutine(Sequence());
                updateTime = false;
            }
        }
    }

    public void StartTimer(float newTime)
    {
        if (timeLeft <= 0f) return;
        timeLeft = newTime;
        time = timeLeft;
        updateTime = true;
        timer.SetActive(true);
    }

    public void StopTimer()
    {
        updateTime = false;
        if (sequenceRoutine != null) StopCoroutine(sequenceRoutine);
        laserPillars.localPosition = startPosition;
    }

    public IEnumerator Sequence()
    {
        Vector3 currentStart = laserPillars.localPosition;
        float distance = Vector3.Distance(currentStart, Destination.position);
        float duration = distance / Mathf.Max(0.01f, 2 / timeForCell);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            laserPillars.localPosition = Vector3.Lerp(currentStart, Destination.position, progress);
            yield return null;
        }

        laserPillars.localPosition = Destination.position;
    }
}
