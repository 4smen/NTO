using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;

public class RoomManager : MonoBehaviour
{
    [SerializeField] private List<LevelSO> levels;
    [SerializeField] private Transform playerTransform;

    [SerializeField] private Transform floorContainer;     // 49 ������ (7x7)
    [SerializeField] private Transform eastWallContainer;  // 21 ������ (7x3)
    [SerializeField] private Transform westWallContainer;  // 21 ������ (7x3)

    private Dictionary<(RoomSurface, Vector2Int), Pillar> grid = new Dictionary<(RoomSurface, Vector2Int), Pillar>();
    private List<Action> cleanupSubscriptions = new List<Action>();
    private int currentLevelIndex;

    private void Awake()
    {
        RegisterSurface(RoomSurface.Floor, floorContainer);
        RegisterSurface(RoomSurface.WallEast, eastWallContainer);
        RegisterSurface(RoomSurface.WallWest, westWallContainer);
    }

    private void Start()
    {
        if (levels.Count > 0)
        {
            LoadLevel(0);
            print("���������� 1-�� �������");        
        }
    }

    private void RegisterSurface(RoomSurface surface, Transform container)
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

    public void LoadLevel(int index)
    {
        if (index < 0 || index >= levels.Count) return;
        currentLevelIndex = index;
        LevelSO level = levels[index];

        foreach (var unsubscribe in cleanupSubscriptions) unsubscribe?.Invoke();
        cleanupSubscriptions.Clear();

        foreach (var kvp in grid)
        {
            kvp.Value.ClearSources();
            kvp.Value.ConfigureForLevel(Base.PillarType.None, 0, 0, 0, false, false);
        }

        foreach (var tileCfg in level.tiles)
        {
            if (grid.TryGetValue((tileCfg.surface, tileCfg.coord), out Pillar pillar))
            {
                pillar.ConfigureForLevel(
                    tileCfg.type,
                    tileCfg.defaultHeight,
                    tileCfg.activeHeight,
                    tileCfg.rotation,
                    tileCfg.startActive,
                    tileCfg.triggerDialogue,
                    tileCfg.dialogSequence
                );
            }
        }

        foreach (var link in level.links)
        {
            if (grid.TryGetValue((link.triggerSurface, link.triggerCoord), out Pillar trigger) &&
                grid.TryGetValue((link.targetSurface, link.targetCoord), out Pillar target))
            {
                bool invert = link.invertSignal;
                target.AddSource(trigger, invert);
                Action<bool> handler = (isActive) => target.SetActiveState(invert ? !isActive : isActive);

                trigger.OnActivationChangedCallback += handler;
                cleanupSubscriptions.Add(() => trigger.OnActivationChangedCallback -= handler);

                target.SetActiveState(invert ? !trigger.isActive : trigger.isActive);
            }
        }

        if (grid.TryGetValue((RoomSurface.Floor, level.playerStartCoord), out Pillar startPillar) && playerTransform != null)
        {
            playerTransform.position = startPillar.transform.position + Vector3.up * 1f;
        }

        if (level.timedSequence) GetComponent<TimedSequence>().StartTimer(level.timeLeft);

        if (level.introDialogue != null) GetComponent<NarratorManager>().TriggerDialogue(level.introDialogue);
    }

    public void LoadNextLevel() => LoadLevel(currentLevelIndex + 1);
    public void RestartLevel()
    {
        RewindManager.ClearAllHistory();
        GetComponent<TimedSequence>().ResetLasers();
        LoadLevel(currentLevelIndex);
    }


    public void CompleteCurrentLevel()
    {
        LoadNextLevel();
    }
}
