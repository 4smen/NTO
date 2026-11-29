using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.VFX;

public enum PillarType { None, Target, Elevator, Controller, Button, LaserReceiver, LaserSender, Accessory, Lever, Upgrade }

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

    [Header("Accessory")]
    public Transform accessoryAnchor;
    [SerializeField] private Vector3 pickupOffset = Vector3.zero;

    [Header("Lever")]
    [SerializeField] private float leverPressTime = 0.12f;
    [SerializeField] private Material pressedMaterial;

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

    AccessorySO tileAccessory;
    GameObject accessoryDisplay;
    Vector3 leverCapRestPos;
    Coroutine leverRoutine;
    int weightCount;

    UpgradeSO tileUpgrade;
    string upgradeKey;
    bool pickupAvailable;
    bool pickupTaken;

    Transform currentPassenger;
    NavMeshAgent ridingAgent;
    LinkBeam beam;
    Coroutine markersRoutine;
    bool laserWasOn;

    public bool IsMoving { get; private set; }
    public bool HasPassenger => weightCount > 0;

    public event Action<bool> OnActivationChangedCallback;

    void Awake()
    {
        baseLocalPos = transform.localPosition;
    }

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
        weightCount++;
        currentPassenger = player;
        if (isDialogue) GameEvents.InvokeDialogueTriggered(dialogueSequenceSO);
        switch (currentType)
        {
            case PillarType.Target:
                AudioManager.Play(Sfx.TargetReached);
                GameEvents.InvokeTargetReached();
                break;
            case PillarType.Elevator:
                elevatorAtTop = !elevatorAtTop;
                int targetHeight = elevatorAtTop ? activeHeightCells : inactiveHeightCells;
                AudioManager.Play(Sfx.ElevatorBoard);
                GameEvents.InvokeElevatorBoarded(this, player);
                MoveToHeight(targetHeight, carriedPassenger: player);
                break;
            case PillarType.Button:
                AudioManager.Play(Sfx.ButtonDown);
                SetActiveState(true);
                break;
            case PillarType.Accessory:
                CollectAccessory();
                break;
            case PillarType.Upgrade:
                CollectUpgrade();
                break;
            case PillarType.Lever:
                if (weightCount == 1)
                {
                    PressLever(true);
                    AudioManager.Play(isActive ? Sfx.LeverOff : Sfx.LeverOn);
                    SetActiveState(!isActive);
                }
                break;
        }
    }

    public void RemoveWeight()
    {
        weightCount = Mathf.Max(0, weightCount - 1);
        if (weightCount == 0) currentPassenger = null;

        if (currentType == PillarType.Button)
        {
            AudioManager.Play(Sfx.ButtonUp);
            SetActiveState(false);
        }
        else if (currentType == PillarType.Lever && weightCount == 0) PressLever(false);
    }

    public void Highlight(bool state)
    {
        bool alwaysOn = currentType == PillarType.Target
                        || ((currentType == PillarType.Accessory || currentType == PillarType.Upgrade) && pickupAvailable);
        bool finalState = alwaysOn ? true : state;

        if (isHighlighted == finalState) return;
        isHighlighted = finalState;

        if (highlightVFX != null)
        {
            if (finalState) highlightVFX.Play();
            else highlightVFX.Stop();
        }
        UpdateHighlightFx(finalState);

        if (link != null) link.Highlight(finalState);
    }

    void UpdateHighlightFx(bool on)
    {
        if (!on)
        {
            if (beam != null) { beam.Stop(); beam = null; }
            return;
        }
        if (beam != null) return;

        if (link != null)
        {
            if (link.beam == null)
            {
                beam = LinkBeam.Create(this, link);
                if (beam != null) AudioManager.Play(Sfx.LinkShow);
            }
        }
        else beam = LinkBeam.Create(this, null);
    }

    void ForceHighlightOff()
    {
        if (beam != null) { beam.Stop(); beam = null; }
        if (highlightVFX != null) highlightVFX.Stop();
        isHighlighted = false;
    }

    #endregion

    #region State Change 

    public void InitializeGridCoord(Vector2Int coord) => GridCoord = coord;

    public void ConfigureForLevel(PillarSO data, int baseHeight, int targetActiveHeight, int rotation = 0,
        bool startActive = false, DialogueSequenceSO dialogueSequence = null,
        AccessorySO accessory = null, UpgradeSO upgrade = null, string pickupKey = null)
    {
        if (data == null)
        {
            Debug.LogWarning($"Не найден PillarSO в настройках уровня ({name})");
            return;
        }

        bool assetChanged = pillarSO != data;
        pillarSO = data;

        inactiveHeightCells = baseHeight;
        activeHeightCells = targetActiveHeight;
        isActive = startActive;
        elevatorAtTop = false;
        weightCount = 0;
        currentPassenger = null;
        currentHitReceiver = null;
        ForceHighlightOff();
        ResetLeverCap();
        SetupPickup(data.type, accessory, upgrade, pickupKey);

        if (assetChanged)
        {
            if (markersRoutine != null) StopCoroutine(markersRoutine);
            markersRoutine = StartCoroutine(UpdateMarkers());
        }

        UpdateTypeAnimations(data.type);

        int initialHeight = isActive ? activeHeightCells : inactiveHeightCells;
        MoveToHeight(initialHeight, instant: false);
        RotateToQuaternion(rotation, instant: false);

        UpdateLaserState();

        if (data.type == PillarType.Target || pickupAvailable) Highlight(true);

        if (trigger != null) trigger.SetActive(!(data.type == PillarType.None && !(dialogueSequenceSO != null)));

        isDialogue = !(dialogueSequenceSO == null);
        dialogueSequenceSO = isDialogue ? dialogueSequence : null;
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

        Transform passenger = carriedPassenger != null ? carriedPassenger : (weightCount > 0 ? currentPassenger : null);

        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }
        ReleaseRider();

        if (instant)
        {
            Vector3 before = transform.position;
            transform.localPosition = targetPos;
            IsMoving = false;

            if (passenger != null) CarryInstant(passenger, transform.position - before);
            else GameEvents.InvokeNavMeshExpired();
            return;
        }

        moveRoutine = StartCoroutine(SmoothMove(targetPos, passenger));
    }

    void ReleaseRider()
    {
        if (ridingAgent == null) return;
        ridingAgent.enabled = true;
        ridingAgent = null;
    }

    void CarryInstant(Transform passenger, Vector3 delta)
    {
        NavMeshAgent agent = passenger.GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        passenger.position += delta;
        GameEvents.InvokeNavMeshExpired();
        StartCoroutine(EnableAgentLater(agent));
    }

    IEnumerator EnableAgentLater(NavMeshAgent agent)
    {
        yield return new WaitForSeconds(0.1f);
        if (agent != null) agent.enabled = true;
    }

    IEnumerator SmoothMove(Vector3 targetPos, Transform passenger)
    {
        IsMoving = true;
        PlayMoveSfx(Sfx.PillarMoveStart);

        if (passenger != null)
        {
            ridingAgent = passenger.GetComponent<NavMeshAgent>();
            if (ridingAgent != null) ridingAgent.enabled = false;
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
        IsMoving = false;
        PlayMoveSfx(Sfx.PillarMoveEnd);
        GameEvents.InvokeNavMeshExpired();

        if (ridingAgent != null)
        {
            NavMeshAgent a = ridingAgent;
            yield return new WaitForSeconds(0.1f);
            if (a != null) a.enabled = true;
            if (ridingAgent == a) ridingAgent = null;
            yield return null;
        }
        moveRoutine = null;
    }

    void PlayMoveSfx(Sfx id)
    {
        if (GameSession.IsPlaying) AudioManager.Play(id);
    }

    public void RotateToQuaternion(int rotation, bool instant = false)
    {
        if (rotatableContent == null) return;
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
            print($"попали в {hit.collider.name}, дистанция: {hit.distance}");

            Pillar targetPillar = hit.collider.GetComponentInParent<Pillar>();
            if (targetPillar != null && targetPillar.currentType == PillarType.LaserReceiver)
            {
                if (targetPillar.CanReceiveLaserFrom(-direction, hit.distance)) hitReceiver = targetPillar;
            }
            else if (hit.collider.CompareTag("Player") && GameSession.IsPlaying && !GameSession.InputLocked)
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
            if (currentHitReceiver != null) currentHitReceiver.SetActiveState(true); //смешно выглядит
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

    #region Pickups

    void SetupPickup(PillarType newType, AccessorySO accessory, UpgradeSO upgrade, string key)
    {
        tileAccessory = newType == PillarType.Accessory ? accessory : null;
        tileUpgrade = newType == PillarType.Upgrade ? upgrade : null;
        upgradeKey = key;
        pickupTaken = false;

        bool hadDisplay = accessoryDisplay != null;
        ClearPickupDisplay();

        GameObject prefab = null;
        pickupAvailable = false;

        if (tileAccessory != null && !AccessoryInventory.IsUnlocked(tileAccessory))
        {
            pickupAvailable = true;
            prefab = tileAccessory.pickupPrefab != null ? tileAccessory.pickupPrefab : tileAccessory.prefab;
        }
        else if (tileUpgrade != null && !GameSession.IsPickupCollected(upgradeKey))
        {
            pickupAvailable = true;
            prefab = tileUpgrade.pickupPrefab;
        }

        if (pickupAvailable && prefab != null)
        {
            Transform anchor = accessoryAnchor != null ? accessoryAnchor : transform;
            accessoryDisplay = Instantiate(prefab, anchor, false);
            accessoryDisplay.transform.localPosition += pickupOffset;

            foreach (var c in accessoryDisplay.GetComponentsInChildren<Collider>()) Destroy(c);
            if (!accessoryDisplay.TryGetComponent<PickupVisual>(out _))
                accessoryDisplay.AddComponent<PickupVisual>();
        }

        // диагностика: почему на плитке ничего не видно
        if (newType == PillarType.Accessory || newType == PillarType.Upgrade)
        {
            if (!pickupAvailable)
                Debug.LogWarning($"[{name}] Плитка {newType}: показывать нечего - в LevelSO не назначен предмет (accessory/upgrade) или он уже подобран", this);
            else if (prefab == null)
                Debug.LogWarning($"[{name}] Плитка {newType}: у предмета не задан префаб модели (pickupPrefab)", this);
        }

        // подсветка колонны, пока на ней что-то лежит
        if (tileAccessory != null || tileUpgrade != null || hadDisplay) Highlight(pickupAvailable);
    }

    void ClearPickupDisplay()
    {
        if (accessoryDisplay == null) return;
        Destroy(accessoryDisplay);
        accessoryDisplay = null;
    }

    void CollectAccessory()
    {
        if (tileAccessory == null || !AccessoryInventory.Unlock(tileAccessory)) return;

        pickupAvailable = false;
        ClearPickupDisplay();
        Highlight(false);
        AudioManager.Play(Sfx.AccessoryPickup);
        VFXManager.PlayPickup(EffectPoint);

        if (tileAccessory.pickupComment != null && NarratorManager.Singletone != null)
            NarratorManager.Singletone.TriggerDialogue(tileAccessory.pickupComment);
    }

    void CollectUpgrade()
    {
        if (tileUpgrade == null || pickupTaken || GameSession.IsPickupCollected(upgradeKey)) return;

        pickupTaken = true;
        GameSession.MarkPickupCollected(upgradeKey);
        tileUpgrade.Apply();

        pickupAvailable = false;
        ClearPickupDisplay();
        Highlight(false);
        AudioManager.Play(Sfx.UpgradePickup);
        VFXManager.PlayPickup(EffectPoint);

        if (tileUpgrade.pickupComment != null && NarratorManager.Singletone != null)
            NarratorManager.Singletone.TriggerDialogue(tileUpgrade.pickupComment);
    }

    #endregion

    #region Lever

    void PressLever(bool pressed)
    {
        if (leverRoutine != null) StopCoroutine(leverRoutine);
        leverRoutine = StartCoroutine(LeverCapRoutine());
    }

    void ResetLeverCap()
    {
        if (leverRoutine != null) StopCoroutine(leverRoutine);
        leverRoutine = null;
    }

    IEnumerator LeverCapRoutine()
    {
        Material startMat = new Material(markers[1].sharedMaterial);
        Material currentMat = markers[1].material;

        float time = 0f;
        while (time < markerChangeDelay)
        {
            time += Time.deltaTime;
            float t = time / leverPressTime;
            currentMat.Lerp(startMat, pressedMaterial, t);
            yield return null;
        }

        markers[1].material = pressedMaterial;
    }

    #endregion

    #region Points

    public Vector3 EffectPoint =>
        accessoryAnchor != null ? accessoryAnchor.position
        : (trigger != null ? trigger.transform.position : transform.position);

    public Vector3 WalkTarget => EffectPoint;

    public Vector3 EffectNormal
    {
        get
        {
            Vector3 n = extendDirection.sqrMagnitude > 0.001f ? extendDirection.normalized : Vector3.up;
            return transform.parent != null ? transform.parent.TransformDirection(n) : n;
        }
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
            if (markers[i] == null || pillarSO == null || pillarSO.markersMaterials == null || i >= pillarSO.markersMaterials.Length) continue;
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
        if (laserRenderer != null) laserRenderer.gameObject.SetActive(showLaser);
        if (showLaser != laserWasOn)
        {
            laserWasOn = showLaser;
            PlayMoveSfx(showLaser ? Sfx.LaserOn : Sfx.LaserOff);
        }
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