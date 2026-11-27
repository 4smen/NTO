using System;
using UnityEngine;

public static class GameEvents
{
    public static event Action OnTargetReachedCallback;
    public static event Action OnPlayerKilledByLaserCallback;
    public static event Action OnNavMeshExpiredCallback;
    public static event Action<DialogueSequenceSO> OnDialogueTriggeredCallback;

    public static void InvokeTargetReached() => OnTargetReachedCallback?.Invoke();
    public static void InvokePlayerKilledByLaser() => OnPlayerKilledByLaserCallback?.Invoke();
    public static void InvokeNavMeshExpired() => OnNavMeshExpiredCallback?.Invoke();
    public static void InvokeDialogueTriggered(DialogueSequenceSO seq) => OnDialogueTriggeredCallback?.Invoke(seq);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        OnTargetReachedCallback = null;
        OnPlayerKilledByLaserCallback = null;
        OnNavMeshExpiredCallback = null;
        OnDialogueTriggeredCallback = null;
    }
}
