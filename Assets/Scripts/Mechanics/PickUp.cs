using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class PickUp : MonoBehaviour
{
    [SerializeField] private GameObject item;
    [SerializeField] private float pickUpDist = 5f;
    [SerializeField] private float pickUpTime = 1f;
    [SerializeField] private Transform pickUpSlot;

    [SerializeField] private InputActionReference clickAction;

    private void OnEnable()
    {
        clickAction.action.Enable();
        clickAction.action.performed += PickUpItem;
    }

    private void OnDisable()
    {
        clickAction.action.performed -= PickUpItem;
        clickAction.action.Disable();
    }

    void PickUpItem(InputAction.CallbackContext context)
    {
        //берём корды мышки и превращаем их в луч в пространстве
        var mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray.origin, ray.direction, out hit, 100f))
        {
            if (!hit.collider.CompareTag("Pickable")) return;

            print($"подобрали: {hit.collider.gameObject.name}");

            StartCoroutine(StartPickUp(hit.collider.transform));
        }
    }

    IEnumerator StartPickUp(Transform newItem)
    {
        newItem.SetParent(gameObject.transform);
        newItem.GetComponent<BoxCollider>().enabled = false;

        Vector3 startPos = item.transform.position;

        float t = 0f;
        while (t < pickUpTime)
        {
            t += Time.deltaTime;
            newItem.localPosition = Vector3.Lerp(startPos, pickUpSlot.position, t / pickUpTime);
            yield return null;
        }

        item = newItem.gameObject;
    }
}
