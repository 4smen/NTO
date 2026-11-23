using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static UnityEngine.Rendering.DebugUI;

public class RewindManager : MonoBehaviour
{
    public static bool IsActive => Singletone != null && Singletone.active;

    [SerializeField] private PlayerMovement player;
    [SerializeField] private float startRewindSeconds = 3f;
    [SerializeField] private float hardCapSeconds = 20f;
    [SerializeField] private float cooldown = 8f;

    [SerializeField] private Camera cam;
    [SerializeField] private LayerMask rewindableMask;
    [SerializeField] private int highlightLayer;

    [SerializeField] private Volume grayVolume;
    [SerializeField] private Image cooldownImage;
    [SerializeField] private float fadeSpeed = 6f;
    [SerializeField] private Material ghostMaterial;

    public float RewindSeconds { get; private set; }
    public float CooldownRemaining => Mathf.Max(0f, cooldownEnd - Time.time);
    public float CooldownDuration => cooldown;
    public bool IsReady => CooldownRemaining <= 0f;

    [SerializeField] private InputActionReference clickAction;

    public event Action<bool> OnModeChanged;
    public event Action<Rewindable> OnRewound;

    bool active;
    float cooldownEnd;
    Rewindable hovered;

    public static RewindManager Singletone;

    readonly Dictionary<Transform, int> savedLayers = new Dictionary<Transform, int>();
    readonly Dictionary<Rewindable, GameObject> ghosts = new Dictionary<Rewindable, GameObject>();

    void OnEnable()
    {
        clickAction.action.Enable();
        clickAction.action.performed += ToggleState;
    }

    void OnDisable()
    {
        clickAction.action.performed -= ToggleState;
        clickAction.action.Disable();
    }

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);

        DontDestroyOnLoad(Singletone);

        RewindSeconds = startRewindSeconds;
        Rewindable.HistorySeconds = hardCapSeconds;
    }

    void Update()
    {
        if (!GameSession.IsPlaying)
        {
            if (active) SetMode(false);
            return;
        }
        if (active)
        {
            UpdateHover(Mouse.current);
            if (Mouse.current.leftButton.wasPressedThisFrame) TryRewindHovered();
        }

        if (grayVolume != null) grayVolume.weight = Mathf.MoveTowards(grayVolume.weight, active ? 1f : 0f, fadeSpeed * Time.deltaTime);
    }

    void ToggleState(InputAction.CallbackContext context)
    {
        if (active) SetMode(false);
        else if (IsReady) SetMode(true);
    }


    void SetMode(bool value)
    {
        if (active == value) return;
        active = value;
        print($"поменяли состояние времени на {value}");

        if (!active)
        {
            SetHighlight(hovered, false);
            hovered = null;
            foreach (var g in ghosts.Values) g.SetActive(false);
        }

        OnModeChanged?.Invoke(active);
    }


    void UpdateHover(Mouse mouse)
    {
        Rewindable found = null;
        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());

        int mask = rewindableMask | (1 << highlightLayer);
        if (Physics.Raycast(ray, out RaycastHit hit, 200f, mask, QueryTriggerInteraction.Ignore))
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
        if (hovered == null || !IsReady) return;
        if (!hovered.TryGetPast(RewindSeconds, out RewindState past) || !hovered.Differs(past)) return;
        if (!hovered.Restore(past)) return;

        cooldownEnd = Time.time + cooldown;
        OnRewound?.Invoke(hovered);
        SetMode(false);
    }


    public void UpgradeRewindTime(float addSeconds)
    {
        RewindSeconds = Mathf.Min(RewindSeconds + addSeconds, hardCapSeconds);
        print($"апнулись до {RewindSeconds + addSeconds}");
    }

    public static void ClearAllHistory()
    {
        foreach (var r in FindObjectsByType<Rewindable>(FindObjectsSortMode.None)) r.ClearHistory();
        print("минус история");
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