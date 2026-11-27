using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAccessories : MonoBehaviour
{
    [Serializable]
    struct Socket
    {
        public AccessorySlot slot;
        public Transform anchor;
    }

    [SerializeField] private Socket[] sockets;

    readonly Dictionary<AccessorySlot, GameObject> spawned = new Dictionary<AccessorySlot, GameObject>();
    readonly Dictionary<AccessorySlot, AccessorySO> shown = new Dictionary<AccessorySlot, AccessorySO>();
    readonly Dictionary<AccessorySlot, AccessorySO> preview = new Dictionary<AccessorySlot, AccessorySO>();

    void OnEnable()
    {
        AccessoryInventory.OnEquippedChanged += HandleEquippedChanged;
        RefreshAll();
    }

    void OnDisable() => AccessoryInventory.OnEquippedChanged -= HandleEquippedChanged;

    #region Accessory Preview

    public void SetPreview(AccessorySO accessory)
    {
        if (accessory == null) return;
        preview[accessory.slot] = accessory;
        Refresh(accessory.slot);
    }

    public void ClearPreview()
    {
        if (preview.Count == 0) return;
        var slots = new List<AccessorySlot>(preview.Keys);
        preview.Clear();
        foreach (var s in slots) Refresh(s);
    }
    #endregion

    #region Main Logic

    void HandleEquippedChanged(AccessorySlot slot, AccessorySO now)
    {
        Refresh(slot);

        if (now != null && NarratorManager.Singletone != null)
        {
            var comment = now.RandomEquipComment();
            if (comment != null) NarratorManager.Singletone.TriggerDialogue(comment, true);
        }
    }

    void RefreshAll()
    {
        foreach (AccessorySlot slot in Enum.GetValues(typeof(AccessorySlot))) Refresh(slot);
    }

    void Refresh(AccessorySlot slot)
    {
        AccessorySO desired = preview.TryGetValue(slot, out var p) ? p : AccessoryInventory.GetEquipped(slot);

        shown.TryGetValue(slot, out var current);
        if (current == desired) return;

        if (spawned.TryGetValue(slot, out var old) && old != null) Destroy(old);
        spawned.Remove(slot);
        shown[slot] = desired;

        if (desired == null || desired.prefab == null) return;

        Transform anchor = FindAnchor(slot);
        if (anchor == null)
        {
            Debug.LogWarning($"Для слота {slot} не назначен сокет в PlayerAccessories");
            return;
        }

        GameObject go = Instantiate(desired.prefab, anchor, false);
        SetLayerRecursive(go.transform, anchor.gameObject.layer);

        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);

        spawned[slot] = go;
    }

    Transform FindAnchor(AccessorySlot slot)
    {
        foreach (var s in sockets) if (s.slot == slot) return s.anchor;
        return null;
    }

    static void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayerRecursive(child, layer);
    }
    #endregion
}