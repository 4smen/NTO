using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UiSfx : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    Button button;

    void Awake() => button = GetComponent<Button>();

    public void OnPointerEnter(PointerEventData e)
    {
        if (button == null || button.interactable) AudioManager.Play(Sfx.UiHover);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (button == null || button.interactable) AudioManager.Play(Sfx.UiClick);
    }
}