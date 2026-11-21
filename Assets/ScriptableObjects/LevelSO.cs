using System;
using System.Collections.Generic;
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
    public RoomSurface surface;
    public Vector2Int coord;
    public int rotation;
    public Base.PillarType type;
    public int defaultHeight; 
    public int activeHeight;
    public bool startActive;
    public bool triggerDialogue;
    public DialogueSequenceSO dialogSequence;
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

[CreateAssetMenu(fileName = "LevelSO", menuName = "Scriptable Objects/LevelSO")]
public class LevelSO : ScriptableObject
{
    public Vector2Int playerStartCoord = new Vector2Int(3, 0);

    public List<TileConfig> tiles = new List<TileConfig>();

    public List<TileLink> links = new List<TileLink>();

    public DialogueSequenceSO introDialogue;

    public bool timedSequence = false;
    public float timeLeft;
}
