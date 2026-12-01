using System;
using System.Collections.Generic;
using UnityEngine;

public class StoryLocationModifier : MonoBehaviour
{
    [Serializable]
    public struct TileModification
    {
        public RoomSurface surface;
        public Vector2Int coord;
        public PillarSO newPillarData;
        public int defaultHeight;
        public int activeHeight;
        public int rotation;
        public bool startActive;
    }

    [Serializable]
    public class StoryEventReaction
    {
        public string triggerId;
        public bool oneTimeOnly = true;
        public List<TileModification> modifications = new List<TileModification>();
        [HideInInspector] public bool triggered;
    }

    [SerializeField] private List<StoryEventReaction> reactions = new List<StoryEventReaction>();

    void OnEnable() => GameEvents.OnStoryTriggerCallback += HandleStoryTrigger;
    void OnDisable() => GameEvents.OnStoryTriggerCallback -= HandleStoryTrigger;

    public void ResetTriggers()
    {
        foreach (var r in reactions) r.triggered = false;
    }

    void HandleStoryTrigger(string id)
    {
        if (RoomManager.Singletone == null) return;

        bool changed = false;
        foreach (var reaction in reactions)
        {
            if (reaction.triggerId != id) continue;
            if (reaction.oneTimeOnly && reaction.triggered) continue;
            //if (reaction.startTimer) RoomManager.Singletone.GetComponent<TimedSequence>().StartTimer(RoomManager.Singletone.CurrentLevel.timeLeft);

            reaction.triggered = true;
            foreach (var mod in reaction.modifications)
            {
                if (RoomManager.Singletone.TryGetPillar(mod.surface, mod.coord, out Pillar pillar))
                {
                    pillar.ConfigureForLevel(
                        mod.newPillarData,
                        mod.defaultHeight,
                        mod.activeHeight,
                        mod.rotation,
                        mod.startActive
                    );
                    changed = true;
                }
            }
        }

        if (changed) GameEvents.InvokeNavMeshExpired();
    }
}
