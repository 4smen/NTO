using JetBrains.Annotations;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class Player : MonoBehaviour
{
    [SerializeField] private NavMeshAgent agent;

    [SerializeField] private Transform moveAnimation;
    [SerializeField] private LayerMask walkableLayer;

    [SerializeField] private float minDistBetweenDestinations = 2f;

    Pillar currentTile;
    public bool canClick = true;

    [SerializeField] private InputActionReference clickAction;
    public static event Action<RaycastHit> OnDestinationChangeCallback;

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

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("PillarTrigger"))
        {
            Pillar pillar = other.GetComponentInParent<Pillar>();
            if (pillar != null) pillar.AddWeight(transform);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("PillarTrigger"))
        {
            Pillar pillar = other.GetComponentInParent<Pillar>();
            if (pillar != null) pillar.RemoveWeight();
        }
    }

    //void Update()
    //{
    //    if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, 
    //        out RaycastHit hit, 1.0f, walkableLayer, QueryTriggerInteraction.Ignore))
    //    {
    //        Pillar tileUnderFoot = hit.collider.GetComponentInParent<Pillar>();

    //        if (tileUnderFoot != currentTile)
    //        {
    //            if (currentTile != null) currentTile.RemoveWeight();

    //            currentTile = tileUnderFoot;

    //            if (currentTile != null) currentTile.AddWeight(transform);
    //        }
    //    }
    //}

    void Move(InputAction.CallbackContext context)
    {
        if (!canClick || !GameSession.IsPlaying || RewindManager.IsActive) return;

        StartCoroutine(ClickTimer());

        var mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray.origin, ray.direction, out hit, 100f, walkableLayer))
        {
            print(hit.collider.gameObject.name);

            Instantiate(moveAnimation, hit.point, Quaternion.identity);
            SetDestination(hit);
        }
    }

    public void SetDestination(RaycastHit hit)
    {
        agent.destination = hit.point;

        OnDestinationChangeCallback?.Invoke(hit);
    }
    public void ResetDestination() => agent.ResetPath();

    IEnumerator ClickTimer()
    {
        canClick = false;
        yield return new WaitForSeconds(0.1f);
        canClick = true;
    }
}
