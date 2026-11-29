using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

public enum TutorialCondition
{
    MoveClick,
    RewindModeOn,
    PlayerRewound,
    AnyRewound,
    Seconds
}

[Serializable]
public struct TutorialStep
{
    public float delay;
    public Sprite image;
    public string text;
    public VideoClip video;
    public TutorialCondition completeOn;
    public float seconds;
    public float minShowSeconds;
    public DialogueSequenceSO dialogueAfter;
}

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    [SerializeField] private HintPanel hint;

    Coroutine routine;
    readonly List<Action> unsubscribe = new List<Action>();

    void Awake() => Instance = this;

    void OnDestroy() { if (Instance == this) Instance = null; }

    public void StartFor(LevelSO level, int levelIndex)
    {
        Stop();
        if (level == null || level.tutorialSteps == null || level.tutorialSteps.Count == 0) return;
        if (GameSession.IsCompleted(levelIndex)) return;
        routine = StartCoroutine(Run(level.tutorialSteps));
    }

    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        ClearSubscriptions();
        if (hint != null) hint.HideImmediate();
    }

    IEnumerator Run(List<TutorialStep> steps)
    {
        foreach (var step in steps)
        {
            for (float t = 0f; t < step.delay;)
            {
                if (GameSession.IsPlaying && !GameSession.InputLocked) t += Time.deltaTime;
                yield return null;
            }

            bool done = false;
            Subscribe(step.completeOn, () => done = true);

            if (hint != null) hint.Show(step.image, step.text, step.video);
            AudioManager.Play(Sfx.HintShow);

            float shown = 0f;
            float need = step.completeOn == TutorialCondition.Seconds ? Mathf.Max(step.seconds, step.minShowSeconds) : step.minShowSeconds;
            while (true)
            {
                if (GameSession.IsPlaying) shown += Time.deltaTime;
                bool conditionOk = step.completeOn == TutorialCondition.Seconds || done;
                if (conditionOk && shown >= need) break;
                yield return null;
            }

            ClearSubscriptions();
            if (hint != null) hint.Hide();
            AudioManager.Play(Sfx.HintHide);

            if (step.dialogueAfter != null && NarratorManager.Singletone != null)
                NarratorManager.Singletone.TriggerDialogue(step.dialogueAfter);
        }
        routine = null;
    }

    void Subscribe(TutorialCondition condition, Action onDone)
    {
        ClearSubscriptions();
        switch (condition)
        {
            case TutorialCondition.MoveClick:
                {
                    Action<Vector3> h = _ => onDone();
                    Player.OnDestinationChangeCallback += h;
                    unsubscribe.Add(() => Player.OnDestinationChangeCallback -= h);
                    break;
                }
            case TutorialCondition.RewindModeOn:
                {
                    RewindManager rm = RewindManager.Singletone;
                    if (rm == null) break;
                    Action<bool> h = on => { if (on) onDone(); };
                    rm.OnModeChanged += h;
                    unsubscribe.Add(() => { if (rm != null) rm.OnModeChanged -= h; });
                    break;
                }
            case TutorialCondition.PlayerRewound:
            case TutorialCondition.AnyRewound:
                {
                    RewindManager rm = RewindManager.Singletone;
                    if (rm == null) break;
                    bool onlyPlayer = condition == TutorialCondition.PlayerRewound;
                    Action<Rewindable> h = r => { if (!onlyPlayer || r is RewindablePlayer) onDone(); };
                    rm.OnRewound += h;
                    unsubscribe.Add(() => { if (rm != null) rm.OnRewound -= h; });
                    break;
                }
        }
    }

    void ClearSubscriptions()
    {
        foreach (var u in unsubscribe) u();
        unsubscribe.Clear();
    }
}