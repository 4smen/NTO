using System;
using UnityEngine;

public enum AccessorySlot { Head, Face, Neck, Body, Back }

public enum DialogueOverrideMode
{
    Replace,
    PlayAfter,
    Skip
}

[Serializable]
public class DialogueOverride
{
    public DialogueSequenceSO original;
    public DialogueSequenceSO replacement;
    public DialogueOverrideMode mode = DialogueOverrideMode.Replace;
}

[CreateAssetMenu(menuName = "Game/Accessory", fileName = "Accessory")]
public class AccessorySO : ScriptableObject
{
    [Header("Отображение")]
    public string displayName;
    public Sprite icon;

    [Header("Модель")]
    public AccessorySlot slot;
    public GameObject prefab;
    public GameObject pickupPrefab;

    [Header("Логика")]
    public string[] tags;
    public int priority;

    [Header("Комментарии ведущего")]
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