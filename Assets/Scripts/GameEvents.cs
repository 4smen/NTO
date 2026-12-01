using System;
using UnityEngine;

public static class GameEvents
{
    public static event Action OnTargetReachedCallback;
    public static event Action OnPlayerKilledByLaserCallback;
    public static event Action OnNavMeshExpiredCallback;
    public static event Action<DialogueSequenceSO, bool> OnDialogueTriggeredCallback;
    public static event Action<Pillar, Transform> OnElevatorBoardedCallback;
    public static event Action<string> OnStoryTriggerCallback;

    public static void InvokeTargetReached() => OnTargetReachedCallback?.Invoke();
    public static void InvokePlayerKilledByLaser() => OnPlayerKilledByLaserCallback?.Invoke();
    public static void InvokeNavMeshExpired() => OnNavMeshExpiredCallback?.Invoke();
    public static void InvokeDialogueTriggered(DialogueSequenceSO seq, bool interrupt = false) => OnDialogueTriggeredCallback?.Invoke(seq, interrupt);
    public static void InvokeElevatorBoarded(Pillar elevator, Transform rider) => OnElevatorBoardedCallback?.Invoke(elevator, rider);
    public static void InvokeStoryTrigger(string triggerId) => OnStoryTriggerCallback?.Invoke(triggerId);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        OnTargetReachedCallback = null;
        OnPlayerKilledByLaserCallback = null;
        OnNavMeshExpiredCallback = null;
        OnDialogueTriggeredCallback = null;
    }
}
