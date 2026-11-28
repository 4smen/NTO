using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class RoomManager : MonoBehaviour
{
    [SerializeField] private List<LevelSO> levels;
    [SerializeField] private Transform playerTransform;

    [SerializeField] private Transform floorContainer;
    [SerializeField] private Transform eastWallContainer;
    [SerializeField] private Transform westWallContainer;
    [SerializeField] private PillarSO pillarNone;
    //public ParticleSystem spawnVFX;

    public int LevelCount => levels.Count;

    Dictionary<(RoomSurface, Vector2Int), Pillar> grid = new Dictionary<(RoomSurface, Vector2Int), Pillar>();
    List<Action> cleanupSubscriptions = new List<Action>();
    int currentLevelIndex;

    public static RoomManager Singletone;

    void OnEnable()
    {
        GameEvents.OnTargetReachedCallback += CompleteCurrentLevel;
        GameEvents.OnPlayerKilledByLaserCallback += RestartLevel;
    }

    void OnDisable()
    {
        GameEvents.OnTargetReachedCallback -= CompleteCurrentLevel;
        GameEvents.OnPlayerKilledByLaserCallback -= RestartLevel;
    }

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);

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
            return;
        }
        currentLevelIndex = index;
        LevelSO level = levels[index];

        GetComponent<TimedSequence>().StopTimer();
        playerTransform.GetComponent<Player>().ResetDestination();

        foreach (var unsubscribe in cleanupSubscriptions) unsubscribe?.Invoke();
        cleanupSubscriptions.Clear();

        List<Pillar> configured = new List<Pillar>();

        foreach (var tileCfg in level.tiles)
        {
            if (!grid.TryGetValue((tileCfg.surface, tileCfg.coord), out Pillar pillar)) continue;
            pillar.ClearSources();
            pillar.ConfigureForLevel(
                    tileCfg.pillarData,
                    tileCfg.defaultHeight,
                    tileCfg.activeHeight,
                    tileCfg.rotation,
                    tileCfg.startActive,
                    tileCfg.triggerDialogue,
                    tileCfg.dialogSequence,
                    tileCfg.accessory,
                    tileCfg.upgrade,
                    $"{currentLevelIndex}:{tileCfg.surface}:{tileCfg.coord.x},{tileCfg.coord.y}"
                );
            configured.Add(pillar);
        }

        foreach (var kvp in grid)
        {
            if (configured.Contains(kvp.Value)) continue;
            kvp.Value.link = null;
            kvp.Value.ClearSources();
            kvp.Value.ConfigureForLevel(pillarNone, 0, 0, 0, false, false);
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
        }

        if (grid.TryGetValue((RoomSurface.Floor, level.playerStartCoord), out Pillar startPillar) && playerTransform != null)
        {
            NavMeshAgent agent = playerTransform.GetComponent<NavMeshAgent>();
            Vector3 startPos = startPillar.transform.position + Vector3.up * 1f;

            if (agent != null)
            {
                if (index != 0) agent.ResetPath();
                agent.Warp(startPos);
            }
        }

        GameSession.SetCurrent(index);
        if (beginLogic) BeginLevelLogic();
    }

    public void BeginLevelLogic()
    {
        LevelSO level = levels[currentLevelIndex];
        if (level.timedSequence) GetComponent<TimedSequence>().StartTimer(level.timeLeft);
        if (level.introDialogue != null) GameEvents.InvokeDialogueTriggered(level.introDialogue);
        GameEvents.InvokeNavMeshExpired();
    }


    public void LoadNextLevel() => LoadLevel(currentLevelIndex + 1);

    public void RestartLevel()
    {
        RewindManager.ClearAllHistory();
        GetComponent<TimedSequence>().StopTimer();
        LoadLevel(currentLevelIndex);
    }

    public void CompleteCurrentLevel()
    {
        bool firstTime = !GameSession.IsCompleted(currentLevelIndex);
        GameSession.MarkCompleted(currentLevelIndex);
        if (firstTime) GameSession.AddRewindUpgrade();

        if (currentLevelIndex + 1 < levels.Count) LoadNextLevel();
        else GameSession.RaiseGameCompleted();
    }
}