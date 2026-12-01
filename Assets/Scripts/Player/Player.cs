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

    [SerializeField] private Rigidbody rb;
    [SerializeField] private float fallCheckDistance = 0.6f;
    [SerializeField] private float landingCheckDistance = 0.35f;
    [SerializeField] private float minDistBetweenDestinations = 2f;

    Pillar currentPillar;
    public bool canClick = true;
    bool isGround;
    bool isFalling;

    [SerializeField] private InputActionReference clickAction;
    public static event Action<Vector3> OnDestinationChangeCallback;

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

    void Update()
    {
        if (!GameSession.IsPlaying || RewindManager.IsActive)
        {
            ClearHighlight();
            return;
        }

        var mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 100f, walkableLayer))
        {
            Pillar pillar = hit.collider.GetComponentInParent<Pillar>();

            if (pillar != null && pillar.link != null && pillar.currentType != PillarType.Target)
            {
                if (currentPillar != pillar)
                {
                    ClearHighlight();
                    currentPillar = pillar;
                    currentPillar.Highlight(true);
                }
                return;
            }
        }

        ClearHighlight();
    }

    void FixedUpdate()
    {
        if (!isFalling)
        {
            if (!agent.enabled) return;

            bool hasGround = Physics.Raycast(
                transform.position + Vector3.up * 0.25f,
                Vector3.down,
                fallCheckDistance,
                walkableLayer,
                QueryTriggerInteraction.Ignore
            );

            if (!hasGround)
            {
                StartFalling();
            }
        }
        else
        {
            if (Physics.Raycast(
                transform.position + Vector3.up * 0.2f,
                Vector3.down,
                out RaycastHit hit,
                landingCheckDistance,
                walkableLayer,
                QueryTriggerInteraction.Ignore))
            {
                if (NavMesh.SamplePosition(hit.point, out NavMeshHit navHit, 0.5f, NavMesh.AllAreas))
                {
                    LandOnNavMesh(navHit.position);
                    return;
                }
            }
        }
    }

    private void StartFalling()
    {
        isFalling = true;
        canClick = false;
        agent.ResetPath();
        agent.enabled = false;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }
    }

    private void LandOnNavMesh(Vector3 landPoint)
    {
        isFalling = false;
        canClick = true;

        if (rb != null)
        {
            rb.useGravity = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        transform.position = landPoint;
        agent.enabled = true;
        agent.Warp(landPoint);
    }

    void ClearHighlight()
    {
        if (currentPillar != null)
        {
            currentPillar.Highlight(false);
            currentPillar = null;
        }
    }

    void Move(InputAction.CallbackContext context)
    {
        if (!canClick || !GameSession.IsPlaying || RewindManager.IsActive || !agent.enabled) return;

        StartCoroutine(ClickTimer());

        var mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray.origin, ray.direction, out hit, 100f, walkableLayer))
        {
            print(hit.collider.gameObject.name);

            Pillar pillar = hit.collider.GetComponentInParent<Pillar>();
            if (pillar != null)
            {
                NavMeshPath path = new NavMeshPath();
                agent.CalculatePath(pillar.accessoryAnchor.transform.position, path);
                if (path.status != NavMeshPathStatus.PathComplete) return;

                Instantiate(moveAnimation, hit.point, Quaternion.identity);
                SetDestination(pillar.accessoryAnchor.transform.position);
            }
        }
    }

    public void SetDestination(Vector3 point)
    {
        agent.destination = point;

        OnDestinationChangeCallback?.Invoke(point);
    }
    public void ResetDestination() => agent.ResetPath();

    IEnumerator ClickTimer()
    {
        canClick = false;
        yield return new WaitForSeconds(0.1f);
        canClick = true;
    }
}
