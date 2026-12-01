using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public enum RoomSurface
{
    Floor,
    WallEast,
    WallWest
}

[Serializable]
public struct TileConfig
{
    public PillarSO pillarData;
    public RoomSurface surface;
    public Vector2Int coord;
    public int rotation;
    public int defaultHeight; 
    public int activeHeight;
    public bool startActive;
    public string storyTriggerId;
    public DialogueSequenceSO dialogSequence;
    public AccessorySO accessory;
    //public UpgradeSO upgrade;
}

[Serializable]
public struct TileLink
{
    public RoomSurface triggerSurface;
    public Vector2Int triggerCoord;
    public RoomSurface targetSurface;
    public Vector2Int targetCoord;
    public bool invertSignal;
}

[Serializable]
public struct StoryTileModification
{
    public RoomSurface surface;
    public Vector2Int coord;
    public PillarSO pillarData;
    public int defaultHeight;
    public int activeHeight;
    public int rotation;
    public bool startActive;
}

[Serializable]
public class StoryTriggerEvent
{
    public string triggerId;
    public bool oneTimeOnly = true;
    public bool startTimer = false;
    public List<StoryTileModification> modifications = new List<StoryTileModification>();
}

[CreateAssetMenu(fileName = "LevelSO", menuName = "Scriptable Objects/Level SO")]
public class LevelSO : ScriptableObject
{
    public Vector2Int playerStartCoord = new Vector2Int(3, 0);

    public List<TileConfig> tiles = new List<TileConfig>();

    public List<TileLink> links = new List<TileLink>();

    public DialogueSequenceSO introDialogue;
    public DialogueSequenceSO outroDialogue;

    public List<StoryTriggerEvent> storyEvents = new List<StoryTriggerEvent>();

    public bool timedSequence = false;
    public float timeLeft;

    public List<TutorialStep> tutorialSteps = new List<TutorialStep>();

    public bool isFinale;

#if UNITY_EDITOR
    private const string DefaultPillarPath = "Assets/ScriptableObjects/Pillars/None.asset";

    private void OnValidate()
    {
        if (tiles == null || tiles.Count == 0) return;

        PillarSO defaultPillar = AssetDatabase.LoadAssetAtPath<PillarSO>(DefaultPillarPath);
        if (defaultPillar == null) return;

        for (int i = 0; i < tiles.Count; i++)
        {
            if (tiles[i].pillarData == null)
            {
                TileConfig tile = tiles[i];
                tile.pillarData = defaultPillar;
                tiles[i] = tile;
            }
        }
    }
#endif
}
