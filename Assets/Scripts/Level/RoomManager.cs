using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.VFX;
using UnityEngine.Video;

public class RoomManager : MonoBehaviour
{
    [SerializeField] private List<LevelSO> levels;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PlayerSpawn spawner;

    [SerializeField] private Transform floorContainer;
    [SerializeField] private Transform eastWallContainer;
    [SerializeField] private Transform westWallContainer;
    [SerializeField] private PillarSO pillarNone;

    [SerializeField] private Color deathFlash = new Color(0.08f, 0.08f, 0.1f, 1f);
    [SerializeField] private Color fadeColor = new Color(0.08f, 0.08f, 0.1f, 1f);

    [SerializeField] private float deathDelay = 0.9f;
    [SerializeField] private float fadeInDelay = 0.9f;
    [SerializeField] private float fadeOutDelay = 0.9f;

    public int LevelCount => levels != null ? levels.Count : 0;
    public int CurrentLevelIndex => currentLevelIndex;
    public LevelSO CurrentLevel => levels != null && currentLevelIndex >= 0 && currentLevelIndex < levels.Count ? levels[currentLevelIndex] : null;

    Dictionary<(RoomSurface, Vector2Int), Pillar> grid = new Dictionary<(RoomSurface, Vector2Int), Pillar>();
    List<Action> cleanupSubscriptions = new List<Action>();
    readonly List<string> firedStoryTriggers = new List<string>();
    int currentLevelIndex;
    bool restarting;
    bool levelCompleting;

    [SerializeField] private TimedSequence timed;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Player player;

    public static RoomManager Singletone;

    void OnEnable()
    {
        GameEvents.OnTargetReachedCallback += CompleteCurrentLevel;
        GameEvents.OnPlayerKilledByLaserCallback += RestartLevel;
        GameEvents.OnStoryTriggerCallback += HandleStoryTrigger;
    }

    void OnDisable()
    {
        GameEvents.OnTargetReachedCallback -= CompleteCurrentLevel;
        GameEvents.OnPlayerKilledByLaserCallback -= RestartLevel;
        GameEvents.OnStoryTriggerCallback -= HandleStoryTrigger;
    }

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);

        TryGetComponent(out timed);
        if (playerTransform != null)
        {
            playerTransform.TryGetComponent(out agent);
            playerTransform.TryGetComponent(out player);
        }

        RegisterSurface(RoomSurface.Floor, floorContainer);
        RegisterSurface(RoomSurface.WallEast, eastWallContainer);
        RegisterSurface(RoomSurface.WallWest, westWallContainer);
    }

    void RegisterSurface(RoomSurface surface, Transform container)
    {
        if (container == null) return;

        Pillar[] pillars = container.GetComponentsInChildren<Pillar>(true);
        foreach (var pillar in pillars)
        {
            Vector3 posInContainer = container.InverseTransformPoint(pillar.transform.position);
            float size = Mathf.Max(0.01f, pillar.cellSize);

            int x = 0;
            int y = 0;
            if (pillar.extendDirection == Vector3.up)
            {
                x = Mathf.RoundToInt(posInContainer.x / size);
                y = Mathf.RoundToInt(-posInContainer.z / size);
            }
            else if (pillar.extendDirection == -Vector3.forward)
            {
                x = Mathf.RoundToInt(posInContainer.x / size);
                y = Mathf.RoundToInt(posInContainer.y / size);
            }
            else
            {
                x = Mathf.RoundToInt(-posInContainer.z / size);
                y = Mathf.RoundToInt(posInContainer.y / size);
            }

            Vector2Int coord = new Vector2Int(x, y);
            pillar.InitializeGridCoord(coord);
            grid[(surface, coord)] = pillar;
        }
    }

    public void LoadLevel(int index, bool beginLogic = true)
    {
        if (levels == null || index < 0 || index >= levels.Count || levels[index] == null)
        {
            Debug.LogWarning($"Некорректный индекс уровня или пустой LevelSO: {index}");
            if (index != 0 && levels != null && levels.Count > 0 && levels[0] != null) LoadLevel(0, beginLogic);
            return;
        }

        currentLevelIndex = index;
        levelCompleting = false;
        LevelSO level = levels[index];

        if (TutorialManager.Singletone != null) TutorialManager.Singletone.Stop();
        FindFirstObjectByType<StoryLocationModifier>()?.ResetTriggers();
        firedStoryTriggers.Clear();
        if (timed != null) timed.StopTimer();
        if (player != null) player.ResetDestination();

        foreach (var unsubscribe in cleanupSubscriptions) unsubscribe?.Invoke();
        cleanupSubscriptions.Clear();

        foreach (var kvp in grid)
        {
            kvp.Value.link = null;
            kvp.Value.ClearSources();
        }

        HashSet<Pillar> configured = new HashSet<Pillar>();

        foreach (var tileCfg in level.tiles)
        {
            if (!grid.TryGetValue((tileCfg.surface, tileCfg.coord), out Pillar pillar))
            {
                Debug.LogWarning($"Уровень {index}: на сцене нет колонны {tileCfg.surface} {tileCfg.coord}");
                continue;
            }
            if (!configured.Add(pillar))
                Debug.LogWarning($"Уровень {index}: колонна {tileCfg.surface} {tileCfg.coord} настроена дважды, действует последняя запись");

            PillarSO data = tileCfg.pillarData != null ? tileCfg.pillarData : pillarNone;
            pillar.ConfigureForLevel(
                data,
                tileCfg.defaultHeight,
                tileCfg.activeHeight,
                tileCfg.rotation,
                tileCfg.startActive,
                tileCfg.dialogSequence,
                tileCfg.accessory,
                $"{index}:{tileCfg.surface}:{tileCfg.coord.x},{tileCfg.coord.y}",
                tileCfg.storyTriggerId
            );
        }

        //tileCfg.upgrade

        foreach (var kvp in grid)
        {
            if (configured.Contains(kvp.Value)) continue;
            kvp.Value.ConfigureForLevel(pillarNone, 0, 0, 0, false);
        }

        foreach (var link in level.links)
        {
            if (link.triggerSurface == link.targetSurface && link.triggerCoord == link.targetCoord) continue;
            if (grid.TryGetValue((link.triggerSurface, link.triggerCoord), out Pillar trigger) &&
                grid.TryGetValue((link.targetSurface, link.targetCoord), out Pillar target))
            {
                bool invert = link.invertSignal;
                target.AddSource(trigger, invert);
                Action<bool> handler = (isActive) => target.SetActiveState(invert ? !isActive : isActive);

                trigger.link = target;
                target.link = trigger;

                trigger.OnActivationChangedCallback += handler;
                cleanupSubscriptions.Add(() => trigger.OnActivationChangedCallback -= handler);

                target.SetActiveState(invert ? !trigger.isActive : trigger.isActive);
            }
            else
            {
                Debug.LogWarning($"Уровень {index}: связь {link.triggerSurface} {link.triggerCoord} → {link.targetSurface} {link.targetCoord} пропущена, колонны нет на сцене");
            }
        }

        PlacePlayerAtStart(level, index);

        RewindManager.ClearAllHistory();

        GameSession.SetCurrent(index);
        if (beginLogic) BeginLevelLogic();
    }

    void PlacePlayerAtStart(LevelSO level, int index)
    {
        if (playerTransform == null) return;
        if (!grid.TryGetValue((RoomSurface.Floor, level.playerStartCoord), out Pillar startPillar))
        {
            Debug.LogWarning($"Уровень {index}: нет стартовой колонны {level.playerStartCoord}");
            return;
        }

        Vector3 startPos = startPillar.transform.position + Vector3.up * 1f;

        if (agent != null)
        {
            if (!agent.enabled) agent.enabled = true;
            if (agent.isActiveAndEnabled && agent.isOnNavMesh && index != 0) agent.ResetPath();
            if (!agent.isActiveAndEnabled || !agent.Warp(startPos)) playerTransform.position = startPos;
        }
        else playerTransform.position = startPos;
    }

    public void BeginLevelLogic(bool playIntro = true)
    {
        LevelSO level = CurrentLevel;
        if (level == null) return;

        if (level.timedSequence && timed != null) timed.StartTimer(level.timeLeft);
        if (playIntro && level.introDialogue != null && NarratorManager.Singletone != null)
            NarratorManager.Singletone.TriggerDialogue(level.introDialogue);
        if (TutorialManager.Singletone != null) TutorialManager.Singletone.StartFor(level, currentLevelIndex);
        GameEvents.InvokeNavMeshExpired();
    }

    public void LoadNextLevel()
    {
        LoadLevel(currentLevelIndex + 1);
        if (GameSession.IsPlaying && playerTransform != null)
        {
            AudioManager.Play(Sfx.PlayerTeleport);
            VFXManager.PlayTeleportIn(playerTransform.position);
        }
    }


    public void RestartLevel()
    {
        if (restarting || !GameSession.IsPlaying) return;
        StartCoroutine(StartRestartRoutine());
    }

    IEnumerator StartRestartRoutine()
    {
        restarting = true;
        GameSession.InputLocked = true;

        Vector3 deathPos = playerTransform != null ? playerTransform.position + Vector3.up * 0.6f : Vector3.zero;
        if (player != null) player.ResetDestination();
        AudioManager.Play(Sfx.PlayerDeath);
        VFXManager.PlayDeath(deathPos);
        if (spawner != null) spawner.HideModel();
        ScreenFader.Instance.Flash(deathFlash, 0.55f, 0.08f, 0.5f);

        yield return new WaitForSeconds(deathDelay);

        yield return ScreenFader.Instance.FadeTo(1f, fadeInDelay, fadeColor);

        AudioManager.Play(Sfx.PlayerTeleport);
        LoadLevel(currentLevelIndex, false);

        yield return ScreenFader.Instance.FadeTo(0f, fadeOutDelay, fadeColor);

        if (playerTransform != null) VFXManager.PlayTeleportIn(playerTransform.position);
        if (spawner != null) spawner.Respawn();

        yield return new WaitForSeconds(0.6f);

        BeginLevelLogic(false);
        GameSession.InputLocked = false;
        restarting = false;
    }


    public bool TryGetPillar(RoomSurface surface, Vector2Int coord, out Pillar pillar)
    => grid.TryGetValue((surface, coord), out pillar);

    void HandleStoryTrigger(string triggerId)
    {
        print("истоооория");
        if (string.IsNullOrEmpty(triggerId)) return;
        LevelSO level = CurrentLevel;
        if (level == null || level.storyEvents == null) return;

        bool changed = false;
        int evIndex = -1;
        foreach (var ev in level.storyEvents)
        {
            evIndex++;
            if (ev.triggerId != triggerId) continue;
            if (ev.oneTimeOnly)
            {
                string fireKey = $"{triggerId}#{evIndex}";
                if (firedStoryTriggers.Contains(fireKey)) continue;
                firedStoryTriggers.Add(fireKey);
            }
            if (ev.startTimer && timed != null) timed.StartTimer(level.timeLeft);

            foreach (var mod in ev.modifications)
            {
                if (!grid.TryGetValue((mod.surface, mod.coord), out Pillar pillar)) continue;
                PillarSO data = mod.pillarData != null ? mod.pillarData : pillarNone;

                Pillar.ConfigSnapshot cur = pillar.CurrentConfig;
                pillar.ConfigureForLevel(
                    data,
                    mod.defaultHeight,
                    mod.activeHeight,
                    mod.rotation,
                    mod.startActive,
                    cur.dialogue,
                    cur.accessory,
                    cur.pickupKey,
                    cur.storyTrigger,
                    keepOccupancy: true
                );
                changed = true;
            }
        }

        if (changed) GameEvents.InvokeNavMeshExpired();
    }


    public void CompleteCurrentLevel()
    {
        if (levelCompleting || restarting) return;
        levelCompleting = true;

        LevelSO level = CurrentLevel;
        bool firstTime = !GameSession.IsCompleted(currentLevelIndex);
        GameSession.MarkCompleted(currentLevelIndex);
        if (firstTime) GameSession.AddRewindUpgrade();

        AudioManager.Play(Sfx.LevelComplete);
        if (level != null && level.outroDialogue != null && NarratorManager.Singletone != null)
            GameEvents.InvokeDialogueTriggered(level.outroDialogue);

        if (currentLevelIndex + 1 < LevelCount) LoadNextLevel();
        else GameSession.RaiseGameCompleted();
    }

    public void CompleteFinale()
    {
        GameSession.MarkCompleted(currentLevelIndex);
    }
}