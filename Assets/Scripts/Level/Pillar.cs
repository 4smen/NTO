using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class Pillar : MonoBehaviour
{
    [SerializeField] private PillarSO pillarSO;

    [SerializeField] private MeshRenderer[] markers;

    [SerializeField] private float markerChangeDelay = 0.4f;

    public Vector3 extendDirection = Vector3.up;
    public float cellSize = 1f;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float anticipationDepth = 0.12f;
    [SerializeField] private float anticipationTime = 0.12f;

    [SerializeField] private LineRenderer laserBeam;

    public Base.PillarType CurrentType => pillarSO != null ? pillarSO.type : Base.PillarType.None;
    public bool isActive { get; private set; }
    public Vector2Int GridCoord { get; private set; }

    [SerializeField] private LayerMask pressureLayer;
    [SerializeField] private Vector3 detectionOffset = new Vector3(0f, 0.6f, 0f);
    [SerializeField] private Vector3 detectionHalfExtents = new Vector3(0.4f, 0.2f, 0.4f);

    Vector3 baseLocalPos;
    int currentHeightCells;
    int inactiveHeightCells;
    int activeHeightCells;
    bool elevatorAtTop;
    Coroutine moveRoutine;
    Coroutine markerRoutine;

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
    }

    void FixedUpdate()
    {
        if (CurrentType != Base.PillarType.Button) return;

        Vector3 checkCenter = transform.TransformPoint(detectionOffset);

        bool hasWeightOnTop = Physics.CheckBox(
            checkCenter,
            detectionHalfExtents,
            transform.rotation,
            pressureLayer,
            QueryTriggerInteraction.Ignore
        );

        if (isActive != hasWeightOnTop)
        {
            SetActiveState(hasWeightOnTop);
        }
    }


    public void InitializeGridCoord(Vector2Int coord)
    {
        GridCoord = coord;
        print($"жестоко проинициализировали {name}");
    }

    public void ConfigureForLevel(Base.PillarType newType, int baseHeight, int targetActiveHeight, bool startActive = false)
    {
        inactiveHeightCells = baseHeight;
        activeHeightCells = targetActiveHeight;
        isActive = startActive;
        elevatorAtTop = false;

        ChangeState(newType);

        int initialHeight = isActive ? activeHeightCells : inactiveHeightCells;
        MoveToHeight(initialHeight, instant: false);
        //UpdateLaserState();
        print($"жестоко проконфигурировали {name}: поменяли тип на {newType}");
    }


    public void ChangeState(Base.PillarType newType)
    {
        pillarSO = Base.Singletone.pillars.Find(v => v.type == newType);
        StartCoroutine(UpdateMarkers());
    }

    public void SetActiveState(bool active)
    {
        if (isActive == active) return;
        isActive = active;

        if (CurrentType == Base.PillarType.Controller)
        {
            MoveToHeight(isActive ? activeHeightCells : inactiveHeightCells);
        }

        UpdateLaserState();
        OnActivationChangedCallback?.Invoke(isActive);
    }

    public void ToggleActiveState() => SetActiveState(!isActive);

    public void OnPlayerStepOn(Transform player)
    {
        if (CurrentType == Base.PillarType.Elevator ||
            CurrentType == Base.PillarType.ElevatorUp ||
            CurrentType == Base.PillarType.ElevatorDown)
        {
            elevatorAtTop = !elevatorAtTop;
            int targetHeight = elevatorAtTop ? activeHeightCells : inactiveHeightCells;
            MoveToHeight(targetHeight, carriedPassenger: player);
        }
        else if (CurrentType == Base.PillarType.Target)
        {
            Base.Singletone.GetComponent<RoomManager>().CompleteCurrentLevel();
        }
    }

    public void Interact()
    {
        if (CurrentType == Base.PillarType.Button)
        {
            ToggleActiveState();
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
            return;
        }

        moveRoutine = StartCoroutine(MoveWithAnticipationRoutine(targetPos, carriedPassenger));
    }

    private IEnumerator MoveWithAnticipationRoutine(Vector3 targetPos, Transform passenger)
    {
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
                if (passenger != null) passenger.position += (transform.position - prevPos);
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

    private void UpdateLaserState()
    {
        if (laserBeam == null) return;
        bool showLaser = (CurrentType == Base.PillarType.LaserSender) && isActive;
        laserBeam.gameObject.SetActive(showLaser);
    }


    private void OnDrawGizmosSelected()
    {
        if (CurrentType != Base.PillarType.Button) return;

        Gizmos.color = Color.cyan;
        Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(detectionOffset), transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, detectionHalfExtents * 2f);
    }
}
