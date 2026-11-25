using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [SerializeField] private RoomManager roomManager;
    [SerializeField] private PlayerSpawn spawner;
    [SerializeField] private Camera cam;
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

    [SerializeField] private Vector3 menuCamPos, gameCamPos;
    [SerializeField] private Vector2 menuUIPos, gameUIPos;
    [SerializeField] private Vector2 menuTellerPos, gameTellerPos;
    private bool busy;
    private readonly List<Button> levelButtons = new List<Button>();

    void Start()
    {
        GameSession.OnGameCompleted += ReturnToMenu;

        BuildLevelButtons();
        SetHud(false);

        Time.timeScale = 1f;
        GameSession.SetPlaying(false);
        if (!GameSession.HasStarted) spawner.Hide();

        roomManager.LoadLevel(GameSession.CurrentLevel, false);
        ShowMain();
    }

    void OnDestroy()
    {
        GameSession.OnGameCompleted -= ReturnToMenu;
    }

    void Update()
    {
        if (GameSession.IsPlaying && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            ReturnToMenu();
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
            //Button b = Instantiate(levelButtonPrefab, levelsContainer);
            //b.onClick.AddListener(() => OnPickLevel(index));
            //levelButtons.Add(b);
        }
    }

    void RefreshLevelButtons()
    {
        for (int i = 0; i < levelButtons.Count; i++)
        {
            levelButtons[i].interactable = i <= GameSession.HighestUnlocked;

            string label = "Уровень " + (i + 1);
            if (GameSession.IsCompleted(i)) label += " (пройден)";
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

        yield return Slide(true);
        menuPanel.gameObject.SetActive(false);
        SetHud(true);

        if (fresh) spawner.Spawn();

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
        Time.timeScale = 0f;
        SetHud(false);
        ShowMain();

        yield return Slide(false);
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
}