using System;
using UnityEngine;

public enum AccessorySlot { Main, Trail }

public enum DialogueOverrideMode
{
    Replace,    // вместо оригинального диалога играет replacement
    PlayAfter,  // оригинальный диалог играет как обычно, после него - replacement
    Skip        // диалог не играет вообще (replacement не нужен)
}

[Serializable]
public class DialogueOverride
{
    [Tooltip("Диалог, который хотим подменить (тот самый, что стоит на плитке / в LevelSO)")]
    public DialogueSequenceSO original;
    public DialogueSequenceSO replacement;
    public DialogueOverrideMode mode = DialogueOverrideMode.Replace;
}

[CreateAssetMenu(fileName = "AccessorySO", menuName = "Scriptable Objects/Accessory SO")]
public class AccessorySO : ScriptableObject
{
    [Header("Main")]
    public string displayName;
    [TextArea(2, 5)] public string description;
    public Sprite icon;

    [Header("Links")]
    public AccessorySlot slot;
    public GameObject prefab;
    public GameObject pickupPrefab;

    [Header("Logic")]
    [Tooltip("Теги для своих условий в коде: AccessoryInventory.IsWearingTag(\"Hat\")")]
    public string[] tags;
    public int priority;

    [Header("Dialogues")]
    public DialogueSequenceSO[] equipComments;
    public DialogueSequenceSO pickupComment;
    public DialogueOverride[] dialogueOverrides;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    public bool HasTag(string tag)
    {
        if (tags == null) return false;
        foreach (var t in tags) if (string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public DialogueSequenceSO RandomEquipComment()
    {
        if (equipComments == null || equipComments.Length == 0) return null;
        return equipComments[UnityEngine.Random.Range(0, equipComments.Length)];
    }
}