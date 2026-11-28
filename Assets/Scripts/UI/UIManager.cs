using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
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
    [SerializeField] private RectTransform descWindow;
    [SerializeField] private TextMeshProUGUI descTitle;
    [SerializeField] private TextMeshProUGUI descText;
    [SerializeField] private string lockedHint = "Этот аксессуар ещё не найден. Ищи его на уровнях.";
    [SerializeField] private float tryOnSideShift = 0.6f;
    [Tooltip("Виртуальная камера Cinemachine: зум делаем через её Lens")]
    [SerializeField] private CinemachineCamera vcam;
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

    Coroutine descRoutine;


    void OnEnable() => GameSession.OnGameCompletedCallback += ReturnToMenu;

    void OnDisable() => GameSession.OnGameCompletedCallback -= ReturnToMenu;


    void Start()
    {
        BuildLevelButtons();
        SetHud(false);

        if (accPanel != null) accPanel.gameObject.SetActive(false);
        if (descWindow != null) descWindow.anchoredPosition = descHiddenPos;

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

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif //прикольная шняжность
    }

    #region Levels

    public void OpenLevels()
    {
        RefreshLevelButtons();
        mainButtons.SetActive(false);
        levelsPanel.SetActive(true);
    }

    public void CloseLevels()
    {
        if (busy || !levelsPanel.activeSelf) return;
        ShowMain();
    }

    void ShowMain()
    {
        mainButtons.SetActive(true);
        levelsPanel.SetActive(false);
        playLabel.text = GameSession.HasStarted ? "Продолжить" : "Играть";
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

            Image icon = levelButtons[i].GetComponentsInChildren<Image>()[1];
            if (icon != null)
            {
                if (isCompleted) icon.color = completedLevelColor;
                else if (isUnlocked) icon.color = unlockedLevelColor;
                else icon.color = lockedLevelColor;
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

    #endregion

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
        if (b.IsUnlocked)
        {
            playerAcc.SetPreview(b.Data);
            ShowDescription(b.Data.DisplayName, b.Data.description);
        }
        else ShowDescription("???", lockedHint);
    }

    void OnAccessoryExited(AccessoryButton b)
    {
        playerAcc.ClearPreview();
        SetDescriptionVisible(false);
    }

    void OnAccessoryClicked(AccessoryButton b)
    {
        if (!b.IsUnlocked) return;

        playerAcc.ClearPreview();
        if (AccessoryInventory.IsEquipped(b.Data)) AccessoryInventory.Unequip(b.Data.slot);
        else AccessoryInventory.Equip(b.Data);

        foreach (var x in accessoryButtons) x.Refresh();
    }

    void ShowDescription(string title, string text)
    {
        if (descTitle == null || descText == null)
            Debug.LogWarning("descTitle / descText не назначены в инспекторе");
        if (descTitle != null) descTitle.text = title;
        if (descText != null) descText.text = text;
        SetDescriptionVisible(true);
    }

    void SetDescriptionVisible(bool visible)
    {
        if (descWindow == null)
        {
            Debug.LogWarning("descWindow не назначен в инспекторе");
            return;
        }
        if (descRoutine != null) StopCoroutine(descRoutine);

        if (visible) descWindow.gameObject.SetActive(true);
        descRoutine = StartCoroutine(SlideDescription(visible));
    }

    IEnumerator SlideDescription(bool visible)
    {
        yield return SlideRect(descWindow, descWindow.anchoredPosition, visible ? descShownPos : descHiddenPos, 0.2f);
        if (!visible) descWindow.gameObject.SetActive(false);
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

    void SetVcamOrtho(float size)
    {
        var lens = vcam.Lens;
        lens.OrthographicSize = size;
        vcam.Lens = lens;
    }

    IEnumerator EnterTryOn()
    {
        busy = true;
        inTryOn = true;

        mainButtons.SetActive(false);
        levelsPanel.SetActive(false);
        BuildAccessoryButtons();

        if (descWindow != null) descWindow.anchoredPosition = descHiddenPos;
        accPanel.anchoredPosition = accHiddenPos;
        accPanel.gameObject.SetActive(true);

        Transform character = playerAcc.transform;
        playerWasHidden = !character.gameObject.activeSelf;
        if (playerWasHidden) spawner.ShowSilently();
        savedPlayerRotation = character.rotation;

        Transform ct = cameraRig.transform;
        savedCamPos = ct.position;
        savedCamRot = ct.rotation;
        savedOrtho = vcam.Lens.OrthographicSize;
        savedCullingMask = cam.cullingMask;
        savedClearFlags = cam.clearFlags;
        savedBackground = cam.backgroundColor;

        cam.cullingMask = tryOnMask;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = tryOnBackground;

        Vector3 focus = character.position + tryOnFocusOffset - ct.right * tryOnSideShift;
        float depth = Mathf.Max(0.1f, Vector3.Dot(focus - ct.position, ct.forward));
        Vector3 toPos = focus - ct.forward * depth;

        Vector3 fromPos = ct.position;
        float fromOrtho = vcam.Lens.OrthographicSize;

        for (float t = 0f; t < tryOnDuration; t += Time.unscaledDeltaTime)
        {
            float p = ease.Evaluate(t / tryOnDuration);
            ct.position = Vector3.Lerp(fromPos, toPos, p);
            SetVcamOrtho(Mathf.Lerp(fromOrtho, tryOnOrthoSize, p));
            accPanel.anchoredPosition = Vector2.Lerp(accHiddenPos, accShownPos, p);
            yield return null;
        }
        ct.position = toPos;
        SetVcamOrtho(tryOnOrthoSize);
        accPanel.anchoredPosition = accShownPos;

        busy = false;
    }

    IEnumerator ExitTryOn()
    {
        busy = true;

        playerAcc.ClearPreview();
        SetDescriptionVisible(false);

        cam.cullingMask = savedCullingMask;
        cam.clearFlags = savedClearFlags;
        cam.backgroundColor = savedBackground;

        Transform character = playerAcc.transform;
        character.rotation = savedPlayerRotation;
        if (playerWasHidden) spawner.Hide();

        Transform ct = cameraRig.transform;
        Vector3 fromPos = ct.position;
        float fromOrtho = vcam.Lens.OrthographicSize;

        for (float t = 0f; t < tryOnDuration; t += Time.unscaledDeltaTime)
        {
            float p = ease.Evaluate(t / tryOnDuration);
            ct.position = Vector3.Lerp(fromPos, savedCamPos, p);
            SetVcamOrtho(Mathf.Lerp(fromOrtho, savedOrtho, p));
            accPanel.anchoredPosition = Vector2.Lerp(accShownPos, accHiddenPos, p);
            yield return null;
        }
        ct.SetPositionAndRotation(savedCamPos, savedCamRot);
        SetVcamOrtho(savedOrtho);

        accPanel.gameObject.SetActive(false);
        inTryOn = false;
        ShowMain();
        busy = false;
    }
    #endregion
}