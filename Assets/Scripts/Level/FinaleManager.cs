using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TextCore.Text;

public class FinaleController : MonoBehaviour
{
    [SerializeField] private RoomManager room;
    [SerializeField] private UIManager ui;
    [SerializeField] private CinemachineCamera finaleCamera;
    [SerializeField] private Vector3 originCamPos;
    [SerializeField] private Transform player;
    [SerializeField] private CanvasGroup creditsGroup;
    [SerializeField] private DialogueSequenceSO finalDialogue;
    [SerializeField] private float extraRideTime = 5f;
    [SerializeField] private float fadeToBlack = 1.5f;
    [SerializeField] private float creditsFade = 1.2f;
    [SerializeField] private float creditsHold = 6f;
    [SerializeField] private float fadeFromBlack = 2.5f;
    [SerializeField] private Color fadeColor = Color.black;
    [SerializeField] private Vector3 fadeFocusOffset = new Vector3(0f, 0.9f, 0f);
    [SerializeField] private float fadeSideShift = 0.6f;
    [SerializeField] private float fadeOrthoSize = 1.3f;
    [SerializeField] private float fadeSpinSpeed = 25f;
    [SerializeField] private float fadeDuration = 0.8f;
    [SerializeField] private AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    bool running;

    Coroutine cameraRun;

    void OnEnable() => GameEvents.OnElevatorBoardedCallback += OnBoarded;
    void OnDisable() => GameEvents.OnElevatorBoardedCallback -= OnBoarded;

    void Start()
    {
        if (creditsGroup != null) { creditsGroup.alpha = 0f; creditsGroup.gameObject.SetActive(true); }
        if (finaleCamera != null) finaleCamera.gameObject.SetActive(false);
    }

    void OnBoarded(Pillar elevator, Transform rider)
    {
        if (running || room == null) return;
        LevelSO level = room.CurrentLevel;
        if (level == null || !level.isFinale) return;
        StartCoroutine(Run(elevator));
        cameraRun = StartCoroutine(CameraRun());
    }

    IEnumerator CameraRun()
    {
        if (finaleCamera != null)
        {
            finaleCamera.gameObject.SetActive(true);
            finaleCamera.transform.position = originCamPos;

            var ct = finaleCamera.transform;

            Vector3 focus = player.position + fadeFocusOffset - ct.right * fadeSideShift;
            float depth = Mathf.Max(0.1f, Vector3.Dot(focus - ct.position, ct.forward));
            Vector3 toPos = focus - ct.forward * depth;

            Vector3 fromPos = ct.position;
            float fromOrtho = finaleCamera.Lens.OrthographicSize;

            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                float p = ease.Evaluate(t / fadeDuration);
                ct.position = Vector3.Lerp(fromPos, toPos, p);
                SetVcamOrtho(Mathf.Lerp(fromOrtho, fadeOrthoSize, p));
                yield return null;
            }
            ct.position = toPos;
            SetVcamOrtho(fadeOrthoSize);
            finaleCamera.transform.SetParent(player);
        }
    }

    IEnumerator Run(Pillar elevator)
    {
        running = true;
        GameSession.InputLocked = true;
        AudioManager.Play(Sfx.FinaleStart);

        GameEvents.InvokeDialogueTriggered(finalDialogue);

        //float guard = 0f;
        //while (!elevator.IsMoving && guard < 1.5f) { guard += Time.deltaTime; yield return null; }
        //while (elevator.IsMoving) yield return null;
        yield return new WaitForSeconds(extraRideTime);

        ScreenFader fader = ScreenFader.Instance;
        if (fader != null) yield return fader.FadeTo(1f, fadeToBlack, fadeColor);

        AudioManager.Play(Sfx.CreditsIn);
        yield return Fade(creditsGroup, 1f, creditsFade);
        yield return new WaitForSecondsRealtime(creditsHold);
        yield return Fade(creditsGroup, 0f, creditsFade);

        if (finaleCamera != null) finaleCamera.gameObject.SetActive(false);
        room.CompleteFinale();
        ui.ResetToMenuAfterFinale();
        elevator.MoveToHeight(0, true);

        if (finaleCamera != null)
        {
            StopCoroutine(cameraRun);
            finaleCamera.transform.parent = null;
            finaleCamera.gameObject.SetActive(false);
        }


        if (fader != null) yield return fader.FadeTo(0f, fadeFromBlack);

        GameSession.InputLocked = false;
        running = false;
    }

    void SetVcamOrtho(float size)
    {
        var lens = finaleCamera.Lens;
        lens.OrthographicSize = size;
        finaleCamera.Lens = lens;
    }

    IEnumerator Fade(CanvasGroup g, float to, float duration)
    {
        if (g == null) yield break;
        float from = g.alpha;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        g.alpha = to;
    }
}