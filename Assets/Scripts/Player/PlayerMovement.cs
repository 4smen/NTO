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

    [SerializeField] private float moveSpeed;
    [SerializeField] private float angularSpeed;

    public bool canClick = true;

    public InputActionReference clickAction;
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

    void Start()
    {
        SetSpeed(moveSpeed);
        agent.updateRotation = false;
    }

    void Update()
    {
        if (agent.pathPending || !agent.hasPath) return;

        Vector3 dir = agent.desiredVelocity;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir);
        agent.transform.rotation = Quaternion.RotateTowards(
            agent.transform.rotation, targetRot, angularSpeed * Time.deltaTime);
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
            print(hit.collider.gameObject.name);

            Instantiate(moveAnimation, hit.point, Quaternion.identity); //тестовая анимация указания точки
            SetDestination(hit); //указываем цель передвижения
        }
    }

    public void SetSpeed(float newSpeed)
    {
        agent.speed = newSpeed;
    }

    public void SetDestination(RaycastHit hit)
    {
        agent.velocity = Vector3.zero;
        agent.destination = hit.point;

        //поворот
        Vector3 direction = hit.point - agent.transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude >= 0.0001f) agent.transform.rotation = Quaternion.LookRotation(direction);

        OnDestinationChangeCallback.Invoke(hit);
    }

    IEnumerator ClickTimer()
    {
        canClick = false;
        yield return new WaitForSeconds(0.1f);
        canClick = true;
    }
}
