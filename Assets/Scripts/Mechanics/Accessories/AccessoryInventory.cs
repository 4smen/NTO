using System;
using System.Collections.Generic;
using UnityEngine;

public static class AccessoryInventory
{
    private static readonly HashSet<AccessorySO> unlocked = new HashSet<AccessorySO>();
    private static readonly Dictionary<AccessorySlot, AccessorySO> equipped = new Dictionary<AccessorySlot, AccessorySO>();

    public static event Action<AccessorySO> OnUnlockedCallback;
    public static event Action<AccessorySlot, AccessorySO> OnEquippedChangedCallback;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        unlocked.Clear();
        equipped.Clear();
        OnUnlockedCallback = null;
        OnEquippedChangedCallback = null;
    }

    public static bool IsUnlocked(AccessorySO a) => a != null && unlocked.Contains(a);

    public static bool Unlock(AccessorySO a)
    {
        if (a == null || !unlocked.Add(a)) return false;
        OnUnlockedCallback?.Invoke(a);
        return true;
    }

    public static AccessorySO GetEquipped(AccessorySlot slot) =>
        equipped.TryGetValue(slot, out var a) ? a : null;

    public static bool IsEquipped(AccessorySO a) => a != null && GetEquipped(a.slot) == a;

    public static void Equip(AccessorySO a)
    {
        if (a == null || !IsUnlocked(a) || IsEquipped(a)) return;
        equipped[a.slot] = a;
        OnEquippedChangedCallback?.Invoke(a.slot, a);
    }

    public static void Unequip(AccessorySlot slot)
    {
        if (!equipped.Remove(slot)) return;
        OnEquippedChangedCallback?.Invoke(slot, null);
    }

    public static IEnumerable<AccessorySO> Equipped => equipped.Values;


    public static bool IsWearing(AccessorySO a) => IsEquipped(a);

    public static bool IsWearingTag(string tag)
    {
        foreach (var a in equipped.Values) if (a != null && a.HasTag(tag)) return true;
        return false;
    }

    public static bool TryGetOverride(DialogueSequenceSO original, out DialogueOverride result)
    {
        result = null;
        if (original == null) return false;

        int bestPriority = int.MinValue;
        foreach (var a in equipped.Values)
        {
            if (a == null || a.dialogueOverrides == null) continue;
            foreach (var o in a.dialogueOverrides)
            {
                if (o == null || o.original != original) continue;
                if (a.priority > bestPriority)
                {
                    bestPriority = a.priority;
                    result = o;
                }
            }
        }
        return result != null;
    }
}
