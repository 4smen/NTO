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
    [SerializeField] private float hintDelay = 1.2f;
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
    public Transform effectsOrigin;
    [SerializeField] private LineRenderer laserRenderer;
    [SerializeField] private Animator animator;

    [Header("Accessory")]
    public Transform accessoryAnchor;
    [SerializeField] private Vector3 pickupOffset = Vector3.zero;

    [Header("Lever")]
    [SerializeField] private float leverPressTime = 0.12f;
    [SerializeField] private Material pressedMaterial;
    [SerializeField] private Material noneMaterial;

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
    string storyTriggerId;
    int inactiveHeightCells;
    int activeHeightCells;

    Coroutine moveRoutine;
    Coroutine rotateRoutine;
    Coroutine resyncRoutine;
    Coroutine leverRoutine;
    Coroutine markersRoutine;

    AccessorySO tileAccessory;
    GameObject accessoryDisplay;
    int weightCount;

    UpgradeSO tileUpgrade;
    string upgradeKey;
    bool pickupAvailable;
    bool pickupTaken;

    Transform currentPassenger;
    NavMeshAgent ridingAgent;
    LinkBeam beam;
    bool laserWasOn;

    public bool IsMoving { get; private set; }
    public bool HasPassenger => weightCount > 0;

    public event Action<bool> OnActivationChangedCallback;

    [SerializeField] private bool resyncControllersAfterRewind = false;

    int configuredRotation;
    ConfigSnapshot cachedConfig;

    public sealed class ConfigSnapshot
    {
        public PillarSO data;
        public int inactiveHeight, activeHeight, rotation;
        public DialogueSequenceSO dialogue;
        public AccessorySO accessory;
        public UpgradeSO upgrade;
        public string pickupKey, storyTrigger;

        public bool SameAs(ConfigSnapshot o) =>
            o != null && data == o.data && inactiveHeight == o.inactiveHeight && activeHeight == o.activeHeight
            && rotation == o.rotation && dialogue == o.dialogue && accessory == o.accessory && upgrade == o.upgrade
            && pickupKey == o.pickupKey && storyTrigger == o.storyTrigger;
    }

    public ConfigSnapshot CurrentConfig => cachedConfig ??= new ConfigSnapshot
    {
        data = pillarSO,
        inactiveHeight = inactiveHeightCells,
        activeHeight = activeHeightCells,
        rotation = configuredRotation,
        dialogue = dialogueSequenceSO,
        accessory = tileAccessory,
        upgrade = tileUpgrade,
        pickupKey = upgradeKey,
        storyTrigger = storyTriggerId
    };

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
        if (!string.IsNullOrEmpty(storyTriggerId)) GameEvents.InvokeStoryTrigger(storyTriggerId);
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
                    PressLever();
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
        else if (currentType == PillarType.Lever && weightCount == 0) PressLever();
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
            if (beam != null)
            {
                beam.Stop();
                beam = null;
            }
            return;
        }
        if (beam != null) return;

        if (link != null)
        {
            if (link.beam == null)
            {
                beam = LinkBeam.Create(this, link, hintDelay);
                if (beam != null) AudioManager.Play(Sfx.LinkShow);
            }
        }
        else beam = LinkBeam.Create(this, null);
    }

    void ForceHighlightOff()
    {
        if (beam != null)
        {
            beam.Stop();
            beam = null;
        }
        if (highlightVFX != null) highlightVFX.Stop();
        isHighlighted = false;
    }

    #endregion

    #region State Change 

    public void InitializeGridCoord(Vector2Int coord) => GridCoord = coord;

    public void ConfigureForLevel(PillarSO data, int baseHeight, int targetActiveHeight, int rotation = 0,
        bool startActive = false, DialogueSequenceSO dialogueSequence = null,
        AccessorySO accessory = null, UpgradeSO upgrade = null, string pickupKey = null, string storyTrigger = null,
        bool keepOccupancy = false)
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
        storyTriggerId = storyTrigger;
        isActive = startActive;
        elevatorAtTop = false;
        if (!keepOccupancy)
        {
            weightCount = 0;
            currentPassenger = null;
        }
        currentHitReceiver = null;
        configuredRotation = rotation;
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

        bool hasTrigger = data.type != PillarType.None || dialogueSequence != null || !string.IsNullOrEmpty(storyTriggerId);
        if (trigger != null) trigger.SetActive(hasTrigger);

        isDialogue = dialogueSequence != null;
        dialogueSequenceSO = dialogueSequence;

        if (data.type == PillarType.Lever) ApplyLeverVisual();
        cachedConfig = null;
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
        VFXManager.PlayPickup(effectsOrigin.position);

        if (tileAccessory.pickupComment != null && NarratorManager.Singletone != null)
            GameEvents.InvokeDialogueTriggered(tileAccessory.pickupComment);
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
        VFXManager.PlayPickup(effectsOrigin.position);

        if (tileUpgrade.pickupComment != null && NarratorManager.Singletone != null)
            GameEvents.InvokeDialogueTriggered(tileUpgrade.pickupComment);
    }

    #endregion

    #region Lever

    void PressLever()
    {
        if (leverRoutine != null) StopCoroutine(leverRoutine);
        leverRoutine = StartCoroutine(LeverCapRoutine());
    }

    void ApplyLeverVisual()
    {
        if (markers == null || markers.Length < 2 || markers[1] == null) return;
        Material m = isActive ? pressedMaterial : noneMaterial;
        if (m != null) markers[1].material = m;
    }

    void ResetLeverCap()
    {
        if (leverRoutine != null) StopCoroutine(leverRoutine);
        leverRoutine = null;
    }

    IEnumerator LeverCapRoutine()
    {
        if (markers == null || markers.Length < 2 || markers[1] == null) yield break;
        Material neededMaterial = isActive ? pressedMaterial : noneMaterial;

        Material startMat = new Material(markers[1].sharedMaterial);
        Material currentMat = markers[1].material;

        float time = 0f;
        while (time < markerChangeDelay)
        {
            time += Time.deltaTime;
            float t = time / markerChangeDelay;
            currentMat.Lerp(startMat, neededMaterial, t);
            yield return null;
        }

        markers[1].material = neededMaterial;
    }

    #endregion

    #region Rewind

    public Vector3 LocalPosForHeight(int h) => baseLocalPos + extendDirection.normalized * (h * cellSize);

    public void RestoreFromRewind(ConfigSnapshot config, int height, bool wasElevatorAtTop, bool wasActive, Transform passenger = null)
    {
        bool activeBefore = isActive;
        bool reconfigured = false;

        if (config != null && config.data != null && !config.SameAs(CurrentConfig))
        {
            ConfigureForLevel(config.data, config.inactiveHeight, config.activeHeight, config.rotation, wasActive,
                config.dialogue, config.accessory, config.upgrade, config.pickupKey, config.storyTrigger,
                keepOccupancy: true);
            reconfigured = true;
        }

        isActive = wasActive;
        elevatorAtTop = wasElevatorAtTop;
        MoveToHeight(height, instant: true, carriedPassenger: passenger);
        if (reconfigured) RotateToQuaternion(config.rotation, instant: true);

        UpdateTypeAnimations(currentType);
        UpdateLaserState();
        if (currentType == PillarType.Lever) ApplyLeverVisual();

        if (activeBefore != isActive) OnActivationChangedCallback?.Invoke(isActive);

        if (resyncControllersAfterRewind) ResyncAfterRewind();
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
        if (markers == null) yield break;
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
        if (currentType == PillarType.Lever) ApplyLeverVisual();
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