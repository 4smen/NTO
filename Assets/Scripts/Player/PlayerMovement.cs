using JetBrains.Annotations;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private NavMeshAgent agent;

    [SerializeField] private Transform moveAnimation;
    [SerializeField] private LayerMask walkableLayer;

    [SerializeField] private float minDistBetweenDestinations = 2f;

    Pillar currentTile;
    public bool canClick = true;

    [SerializeField] private InputActionReference clickAction;
    public static event Action<RaycastHit> OnDestinationChangeCallback;

    //создаём ссылки
    private void OnEnable()
    {
        clickAction.action.Enable();
        clickAction.action.performed += Move;
    }

    private void OnDisable()
    {
        clickAction.action.performed -= Move;
        clickAction.action.Disable();
    }

    void Update()
    {
        if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 1.0f))
        {
            Pillar tileUnderFoot = hit.collider.GetComponentInParent<Pillar>();

            if (tileUnderFoot != currentTile)
            {
                if (currentTile != null)
                {
                    currentTile.RemoveWeight();
                }

                currentTile = tileUnderFoot;

                if (currentTile != null)
                {
                    currentTile.AddWeight(transform);
                }
            }
        }
    }

    void Move(InputAction.CallbackContext context)
    {
        if (!canClick) return;

        StartCoroutine(ClickTimer());

        //берём корды мышки и превращаем их в луч в пространстве
        var mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray.origin, ray.direction, out hit, 100f, walkableLayer))
        {
            if (hit.collider.gameObject.TryGetComponent<RewindablePillar>(out var h))
            {
                //if (h.CanRewind) return;
            }

            print(hit.collider.gameObject.name);

            Instantiate(moveAnimation, hit.point, Quaternion.identity); //тестовая анимация указания точки
            SetDestination(hit); //указываем цель передвижения
        }
    }

    public void SetDestination(RaycastHit hit)
    {
        //if (Vector3.Distance(agent.destination, hit.point) >= minDistBetweenDestinations) agent.velocity = Vector3.zero;

        agent.destination = hit.point;

        ////поворот
        //Vector3 direction = hit.point - agent.transform.position;
        //direction.y = 0f;

        //if (direction.sqrMagnitude >= 0.0001f) agent.transform.rotation = Quaternion.LookRotation(direction);

        OnDestinationChangeCallback?.Invoke(hit);
    }

    IEnumerator ClickTimer()
    {
        canClick = false;
        yield return new WaitForSeconds(0.1f);
        canClick = true;
    }
}
