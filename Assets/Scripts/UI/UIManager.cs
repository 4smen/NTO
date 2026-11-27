using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("Main")]
    [SerializeField] private RoomManager roomManager;
    [SerializeField] private PlayerSpawn spawner;
    [SerializeField] private Camera cam;

    [Header("Main Menu and Level Menu")]
    [SerializeField] private Transform cameraRig;
    [SerializeField] private float menuOffset = 4f;
    [SerializeField] private float slideDuration = 1.2f;
    [SerializeField] private AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private RectTransform teller;
    [SerializeField] private RectTransform menuPanel;
    [SerializeField] private GameObject mainButtons;
    [SerializeField] private GameObject levelsPanel;
    [SerializeField] private TextMeshProUGUI playLabel;
    [SerializeField] private Transform levelsContainer;
    [SerializeField] private Button levelButtonPrefab;
    [Tooltip("Игровой интерфейс (кулдаун отката, таймер): скрывается в меню")]
    [SerializeField] private GameObject[] hudObjects;

    [SerializeField] private Color lockedLevelColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);
    [SerializeField] private Color unlockedLevelColor = Color.white;
    [SerializeField] private Color completedLevelColor = new Color(0.4f, 0.85f, 0.45f, 1f);

    [SerializeField] private Vector3 menuCamPos, gameCamPos;
    [SerializeField] private Vector2 menuUIPos, gameUIPos;
    [SerializeField] private Vector2 menuTellerPos, gameTellerPos;

    [Header("Accessories Menu and Changing Room")]
    [SerializeField] private PlayerAccessories playerAcc;
    [SerializeField] private List<AccessorySO> accessories = new List<AccessorySO>();
    [SerializeField] private RectTransform accPanel;
    [SerializeField] private Transform accContainer;
    [SerializeField] private AccessoryButton accButtonPrefab;
    [SerializeField] private string lockedHint = "Этот аксессуар ещё не найден. Ищи его на уровнях.";
    [SerializeField] private float tryOnSideShift = 0.6f;
    [SerializeField] private float tryOnDistance = 3f;
    [SerializeField] private float tryOnOrthoSize = 1.3f;
    [SerializeField] private float tryOnSpinSpeed = 25f;
    [SerializeField] private float tryOnDuration = 0.8f;
    [Range(0f, 0.2f)][SerializeField] private float leftEdgeFraction = 0.02f;
    [SerializeField] private float leftEdgeDelay = 0.35f;

    [SerializeField] private Vector2 accHiddenPos, accShownPos;
    [SerializeField] private Vector2 descHiddenPos, descShownPos;
    [SerializeField] private LayerMask tryOnMask;
    [SerializeField] private Color tryOnBackground = new Color(0.08f, 0.08f, 0.1f, 1f);
    [SerializeField] private Vector3 tryOnFocusOffset = new Vector3(0f, 0.9f, 0f);

    bool busy;

    bool inTryOn;
    bool edgeArmed;
    float edgeTimer;

    bool playerWasHidden;
    Quaternion savedPlayerRotation;
    Vector3 savedCamPos;
    Quaternion savedCamRot;
    float savedOrtho;
    int savedCullingMask;
    CameraClearFlags savedClearFlags;
    Color savedBackground;

    readonly List<Button> levelButtons = new List<Button>();
    readonly List<AccessoryButton> accessoryButtons = new List<AccessoryButton>();

    Coroutine descriptionRoutine;

    void OnEnable() => GameSession.OnGameCompleted += ReturnToMenu;

    void OnDisable() => GameSession.OnGameCompleted -= ReturnToMenu;

    void Start()
    {
        BuildLevelButtons();
        SetHud(false);

        if (accPanel != null) accPanel.gameObject.SetActive(false);

        Time.timeScale = 1f;
        GameSession.SetPlaying(false);
        if (!GameSession.HasStarted) spawner.Hide();

        roomManager.LoadLevel(GameSession.CurrentLevel, false);
        ShowMain();
    }

    void Update()
    {
        bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        if (esc && GameSession.IsPlaying) ReturnToMenu();

        else if (esc && inTryOn && !busy) CloseAccessories();

        if (inTryOn && playerAcc != null)
            playerAcc.transform.Rotate(0f, tryOnSpinSpeed * Time.unscaledDeltaTime, 0f, Space.World);

        UpdateLeftEdgeReturn();
    }

    void UpdateLeftEdgeReturn()
    {
        if (!GameSession.IsPlaying || busy || Mouse.current == null)
        {
            edgeTimer = 0f;
            return;
        }

        Vector2 m = Mouse.current.position.ReadValue();
        bool inside = m.x >= 0f && m.y >= 0f && m.x <= Screen.width && m.y <= Screen.height;
        bool inEdge = inside && m.x <= Screen.width * leftEdgeFraction;

        if (!inEdge)
        {
            edgeArmed = true;
            edgeTimer = 0f;
            return;
        }
        if (!edgeArmed) return;

        edgeTimer += Time.unscaledDeltaTime;
        if (edgeTimer >= leftEdgeDelay)
        {
            edgeTimer = 0f;
            ReturnToMenu();
        }
    }

    public void OnPlay() => StartGame(GameSession.CurrentLevel);

    void OnPickLevel(int index) => StartGame(index);

    public void OpenLevels()
    {
        RefreshLevelButtons();
        mainButtons.SetActive(false);
        levelsPanel.SetActive(true);
    }

    void ShowMain()
    {
        mainButtons.SetActive(true);
        levelsPanel.SetActive(false);
        playLabel.text = GameSession.HasStarted ? "Продолжить" : "Играть";
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif //прикольная шняжность
    }


    void BuildLevelButtons()
    {
        for (int i = 0; i < roomManager.LevelCount; i++)
        {
            int index = i;
            Button b = Instantiate(levelButtonPrefab, levelsContainer);
            b.onClick.AddListener(() => OnPickLevel(index));
            levelButtons.Add(b);
        }
    }

    void RefreshLevelButtons()
    {
        for (int i = 0; i < levelButtons.Count; i++)
        {
            bool isUnlocked = i <= GameSession.HighestUnlocked;
            bool isCompleted = GameSession.IsCompleted(i);

            levelButtons[i].interactable = isUnlocked;

            if (levelButtons[i].TryGetComponent(out Image btnImage))
            {
                if (isCompleted) btnImage.color = completedLevelColor;
                else if (isUnlocked) btnImage.color = unlockedLevelColor;
                else btnImage.color = lockedLevelColor;
            }

            string label = $"{i + 1}";
            levelButtons[i].GetComponentInChildren<TextMeshProUGUI>().text = label;
        }
    }


    void StartGame(int levelIndex)
    {
        if (busy) return;

        bool levelChanged = levelIndex != GameSession.CurrentLevel;
        if (levelChanged) roomManager.LoadLevel(levelIndex, false);

        bool fresh = !GameSession.HasStarted || levelChanged;
        StartCoroutine(PlayRoutine(fresh));
    }

    IEnumerator PlayRoutine(bool fresh)
    {
        busy = true;
        Time.timeScale = 1f;
        edgeArmed = false;
        edgeTimer = 0f;

        yield return Slide(true);
        menuPanel.gameObject.SetActive(false);
        SetHud(true);

        spawner.Spawn();

        GameSession.MarkStarted();
        GameSession.SetPlaying(true);
        if (fresh) roomManager.BeginLevelLogic();

        busy = false;
    }

    public void ReturnToMenu()
    {
        if (busy || !GameSession.IsPlaying) return;
        StartCoroutine(ReturnRoutine());
    }

    IEnumerator ReturnRoutine()
    {
        busy = true;
        GameSession.SetPlaying(false);
        SetHud(false);
        spawner.Hide();
        ShowMain();

        yield return Slide(false);
        Time.timeScale = 0f;
        busy = false;
    }


    IEnumerator Slide(bool toGame)
    {
        menuPanel.gameObject.SetActive(true);

        float from = toGame ? 0f : 1f;
        float to = toGame ? 1f : 0f;

        for (float t = 0f; t < slideDuration; t += Time.unscaledDeltaTime)
        {
            ApplySlide(Mathf.Lerp(from, to, ease.Evaluate(t / slideDuration)));
            yield return null;
        }
        ApplySlide(to);
    }

    void ApplySlide(float p)
    {
        cameraRig.position = Vector3.Lerp(menuCamPos, gameCamPos, p);
        menuPanel.anchoredPosition = Vector2.Lerp(menuUIPos, gameUIPos, p);
        teller.anchoredPosition = Vector2.Lerp(menuTellerPos, gameTellerPos, p);
    }

    void SetHud(bool value)
    {
        foreach (var go in hudObjects) go.SetActive(value);
    }

    #region Accessories

    public void OpenAccessories()
    {
        if (busy || inTryOn || GameSession.IsPlaying) return;
        StartCoroutine(EnterTryOn());
    }

    public void CloseAccessories()
    {
        if (busy || !inTryOn) return;
        StartCoroutine(ExitTryOn());
    }

    void BuildAccessoryButtons()
    {
        if (accessoryButtons.Count == 0)
        {
            foreach (var data in accessories)
            {
                if (data == null) continue;
                AccessoryButton b = Instantiate(accButtonPrefab, accContainer);
                b.Bind(data);
                b.Entered += OnAccessoryEntered;
                b.Exited += OnAccessoryExited;
                b.Clicked += OnAccessoryClicked;
                accessoryButtons.Add(b);
            }
        }
        foreach (var b in accessoryButtons) b.Refresh();
    }

    void OnAccessoryEntered(AccessoryButton b)
    {
        if (b.IsUnlocked) playerAcc.SetPreview(b.Data);
    }

    void OnAccessoryExited(AccessoryButton b) => playerAcc.ClearPreview();

    void OnAccessoryClicked(AccessoryButton b)
    {
        if (!b.IsUnlocked) return;

        playerAcc.ClearPreview();
        if (AccessoryInventory.IsEquipped(b.Data)) AccessoryInventory.Unequip(b.Data.slot);
        else AccessoryInventory.Equip(b.Data);

        foreach (var x in accessoryButtons) x.Refresh();
    }

    IEnumerator SlideRect(RectTransform rt, Vector2 from, Vector2 to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            rt.anchoredPosition = Vector2.Lerp(from, to, ease.Evaluate(t / duration));
            yield return null;
        }
        rt.anchoredPosition = to;
    }

    IEnumerator EnterTryOn()
    {
        busy = true;
        inTryOn = true;

        mainButtons.SetActive(false);
        levelsPanel.SetActive(false);
        BuildAccessoryButtons();

        accPanel.anchoredPosition = accHiddenPos;
        accPanel.gameObject.SetActive(true);

        Transform character = playerAcc.transform;
        playerWasHidden = !character.gameObject.activeSelf;
        if (playerWasHidden) spawner.ShowSilently();
        savedPlayerRotation = character.rotation;

        Transform ct = cam.transform;
        savedCamPos = ct.position;
        savedCamRot = ct.rotation;
        savedOrtho = cam.orthographicSize;
        savedCullingMask = cam.cullingMask;
        savedClearFlags = cam.clearFlags;
        savedBackground = cam.backgroundColor;

        cam.cullingMask = tryOnMask;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = tryOnBackground;

        Vector3 focus = character.position + tryOnFocusOffset - ct.right * tryOnSideShift;
        float depth = cam.orthographic
            ? Mathf.Max(0.1f, Vector3.Dot(focus - ct.position, ct.forward))
            : tryOnDistance;
        Vector3 toPos = focus - ct.forward * depth;

        Vector3 fromPos = ct.position;
        float fromOrtho = cam.orthographicSize;

        for (float t = 0f; t < tryOnDuration; t += Time.unscaledDeltaTime)
        {
            float p = ease.Evaluate(t / tryOnDuration);
            ct.position = Vector3.Lerp(fromPos, toPos, p);
            if (cam.orthographic) cam.orthographicSize = Mathf.Lerp(fromOrtho, tryOnOrthoSize, p);
            accPanel.anchoredPosition = Vector2.Lerp(accHiddenPos, accShownPos, p);
            yield return null;
        }
        ct.position = toPos;
        if (cam.orthographic) cam.orthographicSize = tryOnOrthoSize;
        accPanel.anchoredPosition = accShownPos;

        busy = false;
    }

    IEnumerator ExitTryOn()
    {
        busy = true;

        playerAcc.ClearPreview();

        cam.cullingMask = savedCullingMask;
        cam.clearFlags = savedClearFlags;
        cam.backgroundColor = savedBackground;

        Transform character = playerAcc.transform;
        character.rotation = savedPlayerRotation;
        if (playerWasHidden) spawner.Hide();

        Transform ct = cam.transform;
        Vector3 fromPos = ct.position;
        float fromOrtho = cam.orthographicSize;

        for (float t = 0f; t < tryOnDuration; t += Time.unscaledDeltaTime)
        {
            float p = ease.Evaluate(t / tryOnDuration);
            ct.position = Vector3.Lerp(fromPos, savedCamPos, p);
            if (cam.orthographic) cam.orthographicSize = Mathf.Lerp(fromOrtho, savedOrtho, p);
            accPanel.anchoredPosition = Vector2.Lerp(accShownPos, accHiddenPos, p);
            yield return null;
        }
        ct.SetPositionAndRotation(savedCamPos, savedCamRot);
        if (cam.orthographic) cam.orthographicSize = savedOrtho;

        accPanel.gameObject.SetActive(false);
        inTryOn = false;
        ShowMain();
        busy = false;
    }
    #endregion
}