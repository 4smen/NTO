using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

struct Source
{
    public Pillar trigger;
    public bool invert;
}

public class Pillar : MonoBehaviour
{
    [SerializeField] private PillarSO pillarSO;

    [SerializeField] private MeshRenderer[] markers;
    [SerializeField] private Transform rotatableContent;
    [SerializeField] private DialogueTrigger trigger;

    [SerializeField] private float markerChangeDelay = 0.4f;

    public Vector3 extendDirection = Vector3.up;
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    public float cellSize = 1f;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float rotationSpeed = 180f; //градусы в секунду
    [SerializeField] private float anticipationDepth = 0.12f;
    [SerializeField] private float anticipationTime = 0.12f;

    [SerializeField] private LineRenderer laserRenderer;
    [SerializeField] private Transform laserOrigin;
    [SerializeField] private float maxLaserDistance = 10f;
    [SerializeField] private LayerMask laserHitLayers;
    [SerializeField] private Transform receiverFront;
    [SerializeField] private float maxReceiveAngle = 30f;

    //[SerializeField] private float resyncDelay = 0.6f;

    readonly List<Source> sources = new List<Source>();

    [SerializeField] private Animator animator;

    public Base.PillarType currentType => pillarSO != null ? pillarSO.type : Base.PillarType.None;
    public bool isActive;
    public Vector2Int GridCoord { get; private set; }

    Vector3 baseLocalPos;
    Pillar currentHitReceiver;
    public int currentHeightCells;
    public bool elevatorAtTop;
    int weightsCount = 0;
    int inactiveHeightCells;
    int activeHeightCells;

    Coroutine moveRoutine;
    Coroutine rotateRoutine;
    Coroutine resyncRoutine;


    public event Action<bool> OnActivationChangedCallback;
    public static event Action OnMovedCallback;

    private void Awake()
    {
        baseLocalPos = transform.localPosition;
    }

    void Update()
    {
        //для теста
        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            var values = Enum.GetValues(typeof(Base.PillarType));
            ChangeState((Base.PillarType)values.GetValue(UnityEngine.Random.Range(0, 9)));
        }

        if (currentType == Base.PillarType.LaserSender && isActive)
        {
            UpdateLaserRaycast();
        }
        else if (currentHitReceiver != null)
        {
            currentHitReceiver.SetActiveState(false);
            currentHitReceiver = null;
        }
    }

    //void FixedUpdate()
    //{
    //    if (CurrentType != Base.PillarType.Button) return;

    //    Vector3 checkCenter = transform.TransformPoint(detectionOffset);

    //    bool hasWeightOnTop = Physics.CheckBox(
    //        checkCenter,
    //        detectionHalfExtents,
    //        transform.rotation,
    //        pressureLayer,
    //        QueryTriggerInteraction.Ignore
    //    );

    //    if (isActive != hasWeightOnTop)
    //    {
    //        SetActiveState(hasWeightOnTop);
    //    }
    //}

    public void AddWeight(Transform player)
    {
        print("оооо зашли");
        weightsCount++;
        if (currentType == Base.PillarType.Button) SetActiveState(weightsCount > 0);
        OnPlayerStepOn(player);
    }

    public void RemoveWeight()
    {
        print("оооо вышли");
        weightsCount = Mathf.Max(0, weightsCount - 1);
        if (currentType == Base.PillarType.Button) SetActiveState(weightsCount > 0);
    }


    public void InitializeGridCoord(Vector2Int coord)
    {
        GridCoord = coord;
        print($"жестоко проинициализировали {name}");
    }

    public void ConfigureForLevel(Base.PillarType newType, int baseHeight, int targetActiveHeight, int rotation = 0, 
        bool startActive = false, bool triggerDialogue = false, DialogueSequenceSO dialogSequence = null)
    {
        inactiveHeightCells = baseHeight;
        activeHeightCells = targetActiveHeight;
        isActive = startActive;
        elevatorAtTop = false;
        weightsCount = 0;

        ChangeState(newType);

        int initialHeight = isActive ? activeHeightCells : inactiveHeightCells;
        MoveToHeight(initialHeight, instant: false);
        RotateToQuaternion(rotation, instant: false);

        UpdateLaserState();

        if (triggerDialogue)
        {
            trigger.gameObject.SetActive(true);
            trigger.dialogueSequence = dialogSequence;
        }

        print($"жестоко проконфигурировали {name}: поменяли тип на {newType}");
    }


    public void ChangeState(Base.PillarType newType)
    {
        pillarSO = Base.Singletone.pillars.Find(v => v.type == newType);
        UpdateTypeAnimations(newType);

        StartCoroutine(UpdateMarkers());
    }

    public void SetActiveState(bool active)
    {
        if (isActive == active) return;
        isActive = active;

        if (currentType == Base.PillarType.Controller)
        {
            MoveToHeight(isActive ? activeHeightCells : inactiveHeightCells);
        }

        UpdateTypeAnimations(currentType);
        UpdateLaserState();

        OnActivationChangedCallback?.Invoke(isActive);
    }

    public void OnPlayerStepOn(Transform player)
    {
        if (currentType == Base.PillarType.Elevator)
        {
            elevatorAtTop = !elevatorAtTop;
            int targetHeight = elevatorAtTop ? activeHeightCells : inactiveHeightCells;
            MoveToHeight(targetHeight, carriedPassenger: player);
        }
        else if (currentType == Base.PillarType.Target)
        {
            Base.Singletone.GetComponent<RoomManager>().CompleteCurrentLevel();
        }
    }


    public void MoveToHeight(int heightInCells, bool instant = false, Transform carriedPassenger = null)
    {
        currentHeightCells = heightInCells;
        Vector3 targetPos = baseLocalPos + extendDirection.normalized * (heightInCells * cellSize);

        if (moveRoutine != null) StopCoroutine(moveRoutine);

        if (instant)
        {
            transform.localPosition = targetPos;
            OnMovedCallback?.Invoke();
            return;
        }

        moveRoutine = StartCoroutine(SmoothMove(targetPos, carriedPassenger));
    }

    IEnumerator SmoothMove(Vector3 targetPos, Transform passenger)
    {
        if (passenger != null)
        {
            passenger.position = new Vector3(transform.position.x, passenger.position.y, transform.position.z);
            passenger.GetComponent<NavMeshAgent>().enabled = false;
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

        OnMovedCallback?.Invoke();

        if (passenger != null) passenger.GetComponent<NavMeshAgent>().enabled = true;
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
            print($"попали в {hit.collider.name}, дистанция: {hit.distance}");

            Pillar targetPillar = hit.collider.GetComponentInParent<Pillar>();
            if (targetPillar != null && targetPillar.currentType == Base.PillarType.LaserReceiver)
            {
                if (targetPillar.CanReceiveLaserFrom(-direction, hit.distance)) hitReceiver = targetPillar;
            }
            else if (hit.collider.CompareTag("Player")) Base.Singletone.GetComponent<RoomManager>().RestartLevel();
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
            if (currentHitReceiver != null) currentHitReceiver.SetActiveState(true); //смешно выглядит
        }
    }

    public bool CanReceiveLaserFrom(Vector3 incomingDirectionToReceiver, float distance)
    {
        if (currentType != Base.PillarType.LaserReceiver) return false;
        if (distance > maxLaserDistance) return false;

        Vector3 receiverForward = receiverFront != null ? -receiverFront.up : rotatableContent.forward;

        float angle = Vector3.Angle(receiverForward, incomingDirectionToReceiver);
        return angle <= maxReceiveAngle;
    }


    public Vector3 LocalPosForHeight(int h) => baseLocalPos + extendDirection.normalized * (h * cellSize);

    public void RestoreFromRewind(int height, bool wasElevatorAtTop, Transform passenger = null)
    {
        elevatorAtTop = wasElevatorAtTop;
        MoveToHeight(height, carriedPassenger: passenger, instant: true);
        ResyncAfterRewind();
    }

    public void ClearSources() => sources.Clear();

    public void AddSource(Pillar trigger, bool invert) =>
        sources.Add(new Source { trigger = trigger, invert = invert });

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

        if (currentType == Base.PillarType.Controller)
        {
            int h = isActive ? activeHeightCells : inactiveHeightCells;
            if (currentHeightCells != h) MoveToHeight(h);
        }
    }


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
    }

    void UpdateLaserState()
    {
        bool showLaser = (currentType == Base.PillarType.LaserSender) && isActive;
        laserRenderer.gameObject.SetActive(showLaser);
    }

    public void UpdateTypeAnimations(Base.PillarType newType)
    {
        animator.SetInteger("PillarType", (int)newType);
        animator.SetBool("IsActive", isActive);
    }
}
