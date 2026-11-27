using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum PillarType { None, Target, Elevator, Controller, Button, LaserReceiver, LaserSender }

struct Source
{
    public Pillar trigger;
    public bool invert;
}

public class Pillar : MonoBehaviour
{
    [Header("Main")]
    [SerializeField] private PillarSO pillarSO;
    [SerializeField] private DialogueSequenceSO dialogueSequenceSO;
    public Pillar link;

    [Header("Settings")]
    [SerializeField] private float markerChangeDelay = 0.4f;
    public Vector3 extendDirection = Vector3.up;
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    public float cellSize = 1f;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float rotationSpeed = 180f; //градусы в секунду
    [SerializeField] private float anticipationDepth = 0.12f;
    [SerializeField] private float anticipationTime = 0.12f;
    [SerializeField] private Transform laserOrigin;
    [SerializeField] private float maxLaserDistance = 10f;
    [SerializeField] private LayerMask laserHitLayers;
    [SerializeField] private Transform receiverFront;
    [SerializeField] private float maxReceiveAngle = 30f;

    readonly List<Source> sources = new List<Source>();

    [Header("Links")]
    [SerializeField] private MeshRenderer[] markers;
    public GameObject trigger;
    [SerializeField] private ParticleSystem highlightVFX;
    [SerializeField] private Transform rotatableContent;
    [SerializeField] private LineRenderer laserRenderer;
    [SerializeField] private Animator animator;

    [Header("States")]
    public bool isActive;
    public bool isHighlighted;
    public PillarType currentType => pillarSO != null ? pillarSO.type : PillarType.None;
    public Vector2Int GridCoord { get; private set; }

    Vector3 baseLocalPos;
    Pillar currentHitReceiver;
    public int currentHeightCells;
    public bool elevatorAtTop;
    bool isDialogue;
    int inactiveHeightCells;
    int activeHeightCells;

    Coroutine moveRoutine;
    Coroutine rotateRoutine;
    Coroutine resyncRoutine;

    public event Action<bool> OnActivationChangedCallback;

    void Awake() => baseLocalPos = transform.localPosition;

    void Update()
    {
        if (currentType == PillarType.LaserSender && isActive)
        {
            UpdateLaserRaycast();
        }
        else if (currentHitReceiver != null)
        {
            currentHitReceiver.SetActiveState(false);
            currentHitReceiver = null;
        }
    }

    #region Player Interaction

    public void AddWeight(Transform player)
    {
        print("оооо зашли");
        if (isDialogue) GameEvents.InvokeDialogueTriggered(dialogueSequenceSO);
        switch (currentType)
        {
            case PillarType.Target:
                GameEvents.InvokeTargetReached();
                break;
            case PillarType.Elevator:
                elevatorAtTop = !elevatorAtTop;
                int targetHeight = elevatorAtTop ? activeHeightCells : inactiveHeightCells;
                MoveToHeight(targetHeight, carriedPassenger: player);
                break;
            case PillarType.Button:
                SetActiveState(true);
                break;
        }
    }

    public void RemoveWeight()
    {
        print("оооо вышли");
        if (currentType == PillarType.Button) SetActiveState(false);
    }

    public void Highlight(bool state)
    {
        if (highlightVFX == null) return;

        bool finalState = (currentType == PillarType.Target) ? true : state;

        if (isHighlighted == finalState) return;
        isHighlighted = finalState;

        if (finalState) highlightVFX.Play();
        else highlightVFX.Stop();

        if (link != null) link.Highlight(finalState);
    }

    #endregion

    #region State Change 

    public void InitializeGridCoord(Vector2Int coord) => GridCoord = coord;

    public void ConfigureForLevel(PillarSO data, int baseHeight, int targetActiveHeight, int rotation = 0, 
        bool startActive = false, bool triggerDialogue = false, DialogueSequenceSO dialogueSequence = null)
    {
        inactiveHeightCells = baseHeight;
        activeHeightCells = targetActiveHeight;
        isActive = startActive;
        elevatorAtTop = false;

        if (data == null)
        {
            Debug.LogWarning($"Ќе найден PillarSO в настройках уровн€");
            return;
        }

        if (pillarSO != null && pillarSO.type != PillarType.None && pillarSO.type == data.type)
        {
            UpdateTypeAnimations(data.type);
            UpdateLaserState();
            print("нич€го не мен€ли");
            return;
        }
        pillarSO = data;

        UpdateTypeAnimations(data.type);
        StartCoroutine(UpdateMarkers());

        int initialHeight = isActive ? activeHeightCells : inactiveHeightCells;
        MoveToHeight(initialHeight, instant: false);
        RotateToQuaternion(rotation, instant: false);

        UpdateLaserState();

        if (pillarSO.type == PillarType.Target) Highlight(true);
        else Highlight(false);

        if (pillarSO.type == PillarType.None && !triggerDialogue) trigger.SetActive(false);
        else trigger.SetActive(true);

        isDialogue = triggerDialogue;
        if (isDialogue) dialogueSequenceSO = dialogueSequence;
        else dialogueSequenceSO = null;

        print($"∆естоко проконфигурировали {name}: помен€ли тип на {data.type}");
    }

    public void SetActiveState(bool active)
    {
        if (isActive == active) return;

        isActive = active;

        if (currentType == PillarType.Controller) MoveToHeight(isActive ? activeHeightCells : inactiveHeightCells);

        UpdateTypeAnimations(currentType);
        UpdateLaserState();

        OnActivationChangedCallback?.Invoke(isActive);
    }

    #endregion

    #region Pillar Movement

    public void MoveToHeight(int heightInCells, bool instant = false, Transform carriedPassenger = null)
    {
        if (!instant && heightInCells == currentHeightCells) return;

        currentHeightCells = heightInCells;
        Vector3 targetPos = baseLocalPos + extendDirection.normalized * (heightInCells * cellSize);

        if (moveRoutine != null) StopCoroutine(moveRoutine);

        if (instant)
        {
            transform.localPosition = targetPos;
            GameEvents.InvokeNavMeshExpired();
            return;
        }

        moveRoutine = StartCoroutine(SmoothMove(targetPos, carriedPassenger));
    }

    IEnumerator SmoothMove(Vector3 targetPos, Transform passenger)
    {
        if (passenger != null)
        {
            passenger.GetComponent<NavMeshAgent>().enabled = false;
            //passenger.position = new Vector3(transform.position.x, passenger.position.y, transform.position.z);
        }

        Vector3 startPos = transform.localPosition;
        Vector3 moveDir = (targetPos - startPos).normalized;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Vector3 anticipationPos = startPos - moveDir * anticipationDepth;
            float t = 0f;
            while (t < anticipationTime)
            {
                t += Time.deltaTime;
                Vector3 prevPos = transform.position;
                transform.localPosition = Vector3.Lerp(startPos, anticipationPos, t / anticipationTime);
                yield return null;
            }
        }

        Vector3 currentStart = transform.localPosition;
        float distance = Vector3.Distance(currentStart, targetPos);
        float duration = distance / Mathf.Max(0.01f, moveSpeed);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            Vector3 prevPos = transform.position;
            transform.localPosition = Vector3.Lerp(currentStart, targetPos, progress);
            if (passenger != null) passenger.position += (transform.position - prevPos);
            yield return null;
        }

        transform.localPosition = targetPos;

        GameEvents.InvokeNavMeshExpired();
        if (passenger != null)
        {
            yield return new WaitForSeconds(0.1f);
            passenger.GetComponent<NavMeshAgent>().enabled = true;
            yield return null;
        }
    }

    public void RotateToQuaternion(int rotation, bool instant = false)
    {
        Quaternion targetQuat = Quaternion.AngleAxis(rotation, rotationAxis.normalized);

        if (rotateRoutine != null) StopCoroutine(rotateRoutine);

        if (instant)
        {
            rotatableContent.localRotation = targetQuat;
            return;
        }

        rotateRoutine = StartCoroutine(SmoothRotation(targetQuat));
    }

    IEnumerator SmoothRotation(Quaternion targetQuat)
    {
        Quaternion startQuat = rotatableContent.localRotation;
        float angle = Quaternion.Angle(startQuat, targetQuat);

        if (angle < 0.01f)
        {
            rotatableContent.localRotation = targetQuat;
            yield break;
        }

        float duration = angle / Mathf.Max(0.01f, rotationSpeed);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            rotatableContent.localRotation = Quaternion.Slerp(startQuat, targetQuat, t);
            yield return null;
        }

        rotatableContent.localRotation = targetQuat;
    }

    #endregion

    #region Laser

    void UpdateLaserRaycast()
    {
        Vector3 origin = laserOrigin.position;
        Vector3 direction = -laserOrigin.up;
        Vector3 endWorldPoint = new Vector3();
        float hitDistance = maxLaserDistance;
        Pillar hitReceiver = null;

        if (Physics.Raycast(origin, direction, out RaycastHit hit, maxLaserDistance, laserHitLayers))
        {
            endWorldPoint = hit.point;

            hitDistance = hit.distance;
            print($"попали в {hit.collider.name}, дистанци€: {hit.distance}");

            Pillar targetPillar = hit.collider.GetComponentInParent<Pillar>();
            if (targetPillar != null && targetPillar.currentType == PillarType.LaserReceiver)
            {
                if (targetPillar.CanReceiveLaserFrom(-direction, hit.distance)) hitReceiver = targetPillar;
            }
            else if (hit.collider.CompareTag("Player") && GameSession.IsPlaying)
            {
                GameEvents.InvokePlayerKilledByLaser();
            }
        }
        else
        {
            endWorldPoint = (origin + direction * maxLaserDistance);
        }

        laserRenderer.SetPosition(0, laserRenderer.transform.InverseTransformPoint(origin));
        laserRenderer.SetPosition(1, laserRenderer.transform.InverseTransformPoint(endWorldPoint));

        if (hitReceiver != currentHitReceiver)
        {
            if (currentHitReceiver != null) currentHitReceiver.SetActiveState(false);
            currentHitReceiver = hitReceiver;
            if (currentHitReceiver != null) currentHitReceiver.SetActiveState(true); //смешно выгл€дит
        }
    }

    public bool CanReceiveLaserFrom(Vector3 incomingDirectionToReceiver, float distance)
    {
        if (currentType != PillarType.LaserReceiver) return false;
        if (distance > maxLaserDistance) return false;

        Vector3 receiverForward = receiverFront != null ? -receiverFront.up : rotatableContent.forward;

        float angle = Vector3.Angle(receiverForward, incomingDirectionToReceiver);
        return angle <= maxReceiveAngle;
    }

    #endregion

    #region Rewind

    public Vector3 LocalPosForHeight(int h) => baseLocalPos + extendDirection.normalized * (h * cellSize);

    public void RestoreFromRewind(int height, bool wasElevatorAtTop, Transform passenger = null)
    {
        elevatorAtTop = wasElevatorAtTop;
        MoveToHeight(height, carriedPassenger: passenger, instant: true);
        ResyncAfterRewind();
    }

    public void ClearSources() => sources.Clear();

    public void AddSource(Pillar trigger, bool invert) => sources.Add(new Source { trigger = trigger, invert = invert });

    public void ResyncAfterRewind()
    {
        if (resyncRoutine != null) StopCoroutine(resyncRoutine);
        resyncRoutine = StartCoroutine(ResyncRoutine());
    }

    IEnumerator ResyncRoutine()
    {
        //yield return new WaitForSeconds(resyncDelay);
        ApplyDesiredState();
        resyncRoutine = null;
        yield return null;
    }

    public void ApplyDesiredState()
    {
        bool desired = isActive;

        if (sources.Count > 0)
        {
            desired = false;
            foreach (var s in sources)
            {
                if (s.trigger != null && (s.trigger.isActive ^ s.invert))
                {
                    desired = true;
                    break;
                }
            }
        }

        if (isActive != desired) SetActiveState(desired);

        if (currentType == PillarType.Controller)
        {
            int h = isActive ? activeHeightCells : inactiveHeightCells;
            if (currentHeightCells != h) MoveToHeight(h);
        }
    }

    #endregion

    #region Updates

    IEnumerator UpdateMarkers()
    {
        for (int i = 0; i < markers.Length; i++)
        {
            Material startMat = new Material(markers[i].sharedMaterial);
            Material currentMat = markers[i].material;

            float time = 0f;
            while (time < markerChangeDelay)
            {
                time += Time.deltaTime;
                float t = time / markerChangeDelay;
                currentMat.Lerp(startMat, pillarSO.markersMaterials[i], t);
                yield return null;
            }

            markers[i].material = pillarSO.markersMaterials[i];
        }
        yield return null;
    }

    void UpdateLaserState()
    {
        bool showLaser = (currentType == PillarType.LaserSender) && isActive;
        laserRenderer.gameObject.SetActive(showLaser);
    }

    public void UpdateTypeAnimations(PillarType newType)
    {
        string animName = $"is{newType}";
        print(animName);

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.type == AnimatorControllerParameterType.Bool && param.name != animName)
            {
                animator.SetBool(param.nameHash, false);
            }
        }
        animator.SetBool(animName, true);
        animator.SetBool("IsActive", isActive);
    }

    #endregion
}
