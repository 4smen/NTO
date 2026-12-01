using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class RewindManager : MonoBehaviour
{
    public static bool IsActive => Singletone != null && Singletone.active;

    [SerializeField] private Player player;
    [SerializeField] private float startRewindSeconds = 3f;
    [SerializeField] private float hardCapSeconds = 20f;
    [SerializeField] private float cooldown = 8f;
    [SerializeField] private float minCooldown = 1f;
    [SerializeField] private float upgradeStepSeconds = 0.2f;

    [SerializeField] private Camera cam;
    [SerializeField] private LayerMask rewindableMask;
    [SerializeField] private int highlightLayer;

    [SerializeField] private Volume grayVolume;
    //[SerializeField] private Image cooldownImage;
    [SerializeField] private float fadeSpeed = 6f;
    [SerializeField] private Material ghostMaterial;

    public int Upgrades => GameSession.RewindUpgrades;
    public int SelectedStep { get; private set; }
    public bool SliderUnlocked => Upgrades >= 1;
    public float RewindSeconds => StepToSeconds(SelectedStep);
    public float MaxRewindSeconds => StepToSeconds(Upgrades);
    public float StepToSeconds(int step) => Mathf.Min(startRewindSeconds + step * upgradeStepSeconds, hardCapSeconds);
    public float CooldownRemaining => Mathf.Max(0f, cooldownEnd - Time.time);
    public float CooldownDuration => Mathf.Max(minCooldown, cooldown - GameSession.CooldownReduction);
    public bool IsReady => CooldownRemaining <= 0f;

    [SerializeField] private InputActionReference clickAction;

    public event Action<bool> OnModeChanged;
    public event Action<Rewindable> OnRewound;
    public event Action<int> OnStepChanged;

    bool active;
    Rewindable debugBlocked;
    float cooldownEnd;
    Rewindable hovered;

    public static RewindManager Singletone;

    readonly Dictionary<Transform, int> savedLayers = new Dictionary<Transform, int>();
    readonly Dictionary<Rewindable, GameObject> ghosts = new Dictionary<Rewindable, GameObject>();

    void OnEnable()
    {
        clickAction.action.Enable();
        clickAction.action.performed += ToggleState;
        GameSession.OnRewindUpgradesChangedCallback += HandleUpgrade;
    }

    void OnDisable()
    {
        clickAction.action.performed -= ToggleState;
        clickAction.action.Disable();
        GameSession.OnRewindUpgradesChangedCallback -= HandleUpgrade;
    }

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);

        DontDestroyOnLoad(Singletone);

        SelectedStep = Upgrades;
        Rewindable.HistorySeconds = hardCapSeconds;
    }

    void Update()
    {
        if (!GameSession.IsPlaying || GameSession.InputLocked)
        {
            if (active) SetMode(false);
            return;
        }
        if (active)
        {
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            UpdateHover(Mouse.current, overUI);
            if (!overUI)
            {
                HandleWheel();
                if (Mouse.current.leftButton.wasPressedThisFrame) TryRewindHovered();
            }
        }

        if (grayVolume != null) grayVolume.weight = Mathf.MoveTowards(grayVolume.weight, active ? 1f : 0f, fadeSpeed * Time.deltaTime);
    }

    void ToggleState(InputAction.CallbackContext context)
    {
        if (GameSession.InputLocked) return;
        if (active) SetMode(false);
        else if (IsReady) SetMode(true);
    }


    void SetMode(bool value)
    {
        if (active == value) return;
        active = value;
        print($"ѕомен€ли состо€ние времени на {value}");

        if (!active)
        {
            SetHighlight(hovered, false);
            hovered = null;
            foreach (var g in ghosts.Values) g.SetActive(false);
        }

        OnModeChanged?.Invoke(active);
    }


    void UpdateHover(Mouse mouse, bool overUI)
    {
        Rewindable found = overUI ? hovered : null;
        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());

        int mask = rewindableMask | (1 << highlightLayer);
        if (!overUI && Physics.Raycast(ray, out RaycastHit hit, 200f, mask, QueryTriggerInteraction.Ignore))
        {
            var r = hit.collider.GetComponentInParent<Rewindable>();
            if (r != null && r.CanRewind) found = r;
        }

        if (found != hovered)
        {
            SetHighlight(hovered, false);
            if (hovered != null && ghosts.TryGetValue(hovered, out var old)) old.SetActive(false);

            hovered = found;
            SetHighlight(hovered, true);
        }

        UpdateGhost();
    }

    void UpdateGhost()
    {
        if (hovered == null) return;

        bool show = hovered.TryGetPast(RewindSeconds, out RewindState past) && hovered.Differs(past);

        if (!ghosts.TryGetValue(hovered, out GameObject ghost))
        {
            ghost = BuildGhost(hovered);
            ghosts[hovered] = ghost;
        }

        ghost.SetActive(show);
        if (show)
        {
            Pose pose = hovered.GetGhostPose(past);
            ghost.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }


    void TryRewindHovered()
    {
        if (hovered == null) return;
        if (!IsReady) return;
        if (!hovered.CanRewind) return;
        if (!hovered.TryGetPast(RewindSeconds, out RewindState past)) return;
        if (!hovered.Differs(past)) return;
        if (!hovered.Restore(past)) return;

        AudioManager.Play(Sfx.RewindExecute);
        cooldownEnd = Time.time + CooldownDuration;
        OnRewound?.Invoke(hovered);
        SetMode(false);
    }


    public void UpgradeRewindTime(float addSeconds) => GameSession.AddRewindUpgrade();

    void HandleUpgrade(int upgrades)
    {
        SelectedStep = upgrades;
        OnStepChanged?.Invoke(SelectedStep);
    }

    public void SetStep(int step)
    {
        step = Mathf.Clamp(step, 0, Upgrades);
        if (step == SelectedStep) return;
        SelectedStep = step;
        OnStepChanged?.Invoke(SelectedStep);
    }

    void HandleWheel()
    {
        if (!SliderUnlocked) return;
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (scroll > 0f) SetStep(SelectedStep + 1);
        else if (scroll < 0f) SetStep(SelectedStep - 1);
    }

    public static void ClearAllHistory()
    {
        foreach (var r in FindObjectsByType<Rewindable>(FindObjectsSortMode.None)) r.ClearHistory();
        if (Singletone != null) Singletone.ClearGhosts();
        print("минус истори€");
    }

    void ClearGhosts()
    {
        SetHighlight(hovered, false);
        hovered = null;
        foreach (var g in ghosts.Values) if (g != null) Destroy(g);
        ghosts.Clear();
    }

    void SetHighlight(Rewindable r, bool on)
    {
        if (on && r != null)
        {
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
            {
                savedLayers[t] = t.gameObject.layer;
                t.gameObject.layer = highlightLayer;
            }
        }
        else
        {
            foreach (var kv in savedLayers)
                if (kv.Key != null) kv.Key.gameObject.layer = kv.Value;
            savedLayers.Clear();
        }
    }

    GameObject BuildGhost(Rewindable source)
    {
        var root = new GameObject("Ghost_" + source.name) { layer = highlightLayer };
        Transform src = source.transform;
        Quaternion invRot = Quaternion.Inverse(src.rotation);

        foreach (var mr in source.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            AddGhostPart(root.transform, mr.transform, mf.sharedMesh, src, invRot);
        }

        foreach (var sr in source.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (sr.sharedMesh == null) continue;
            AddGhostPart(root.transform, sr.transform, sr.sharedMesh, src, invRot);
        }

        root.SetActive(false);
        return root;
    }

    void AddGhostPart(Transform ghostRoot, Transform part, Mesh mesh, Transform src, Quaternion invRot)
    {
        var go = new GameObject(part.name) { layer = highlightLayer };
        go.transform.SetParent(ghostRoot, false);
        go.transform.localPosition = invRot * (part.position - src.position);
        go.transform.localRotation = invRot * part.rotation;
        go.transform.localScale = part.lossyScale;

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = ghostMaterial;
    }
}