using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AccessoryButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private Image icon;
    [SerializeField] private GameObject equippedMark;
    [SerializeField] private GameObject lockedMark;
    [SerializeField] private Color lockedTint = new Color(0.15f, 0.15f, 0.15f, 1f);

    public AccessorySO Data { get; private set; }
    public bool IsUnlocked { get; private set; }

    public event Action<AccessoryButton> Entered;
    public event Action<AccessoryButton> Exited;
    public event Action<AccessoryButton> Clicked;

    public void Bind(AccessorySO data)
    {
        Data = data;
        if (icon != null) icon.sprite = data.icon;
        Refresh();
    }

    public void Refresh()
    {
        IsUnlocked = AccessoryInventory.IsUnlocked(Data);
        if (icon != null) icon.color = IsUnlocked ? Color.white : lockedTint;
        if (lockedMark != null) lockedMark.SetActive(!IsUnlocked);
        if (equippedMark != null) equippedMark.SetActive(IsUnlocked && AccessoryInventory.IsEquipped(Data));
    }

    public void OnPointerEnter(PointerEventData e) => Entered?.Invoke(this);
    public void OnPointerExit(PointerEventData e) => Exited?.Invoke(this);
    public void OnPointerClick(PointerEventData e) => Clicked?.Invoke(this);
}