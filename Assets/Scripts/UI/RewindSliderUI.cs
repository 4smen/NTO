using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ползунок длины отката. Виден только в режиме отката и только после первой прокачки.
/// Делений столько, сколько прокачек: 1 прокачка = 1 деление (2 позиции: база и база+шаг), и т.д.
///
/// Сцена:  RewindSlider (этот скрипт, должен быть АКТИВЕН)
///           └ Root (его включаем/выключаем)  - слева Text, справа Slider
///               ├ ValueText (TMP)
///               └ Slider (Whole Numbers включится сам)
///                   └ Ticks (RectTransform, растянут по Handle Slide Area) + префаб риски
/// </summary>
public class RewindSliderUI : MonoBehaviour
{
    [SerializeField] private RewindManager manager;
    [SerializeField] private GameObject root;
    [SerializeField] private Slider slider;
    [SerializeField] private TextMeshProUGUI valueText;
    [SerializeField] private RectTransform ticksContainer;
    [SerializeField] private RectTransform tickPrefab;
    [SerializeField] private string format = "0.0";
    [SerializeField] private string suffix = " с";

    RewindManager mgr;
    bool bound;
    int builtFor = -1;

    void OnEnable()
    {
        TryBind();
        Refresh();
    }

    void Start()
    {
        TryBind();
        Refresh();
    }

    void OnDisable() => Unbind();

    void TryBind()
    {
        if (bound) return;
        mgr = manager != null ? manager : RewindManager.Singletone;
        if (mgr == null) return;

        mgr.OnModeChanged += OnMode;
        mgr.OnStepChanged += OnStep;
        GameSession.OnRewindUpgradesChangedCallback += OnUpgrades;
        slider.onValueChanged.AddListener(OnSliderChanged);
        bound = true;
    }

    void Unbind()
    {
        if (!bound) return;
        if (mgr != null)
        {
            mgr.OnModeChanged -= OnMode;
            mgr.OnStepChanged -= OnStep;
        }
        GameSession.OnRewindUpgradesChangedCallback -= OnUpgrades;
        slider.onValueChanged.RemoveListener(OnSliderChanged);
        bound = false;
    }

    void OnMode(bool active) => Refresh();
    void OnStep(int step) => Refresh();
    void OnUpgrades(int upgrades) => Refresh();

    void OnSliderChanged(float value) => mgr.SetStep(Mathf.RoundToInt(value));

    void Refresh()
    {
        if (mgr == null) return;

        int n = mgr.Upgrades;
        root.SetActive(n >= 1 && RewindManager.IsActive);

        if (n != builtFor) RebuildTicks(n);

        slider.wholeNumbers = true;
        slider.minValue = 0;
        slider.maxValue = Mathf.Max(1, n);
        slider.SetValueWithoutNotify(mgr.SelectedStep);

        if (valueText != null) valueText.text = mgr.RewindSeconds.ToString(format) + suffix;
    }

    void RebuildTicks(int n)
    {
        builtFor = n;
        if (ticksContainer == null || tickPrefab == null) return;

        for (int i = ticksContainer.childCount - 1; i >= 0; i--)
            Destroy(ticksContainer.GetChild(i).gameObject);

        if (n < 1) return;

        for (int i = 0; i <= n; i++)
        {
            RectTransform tick = Instantiate(tickPrefab, ticksContainer, false);
            float x = i / (float)n;
            tick.anchorMin = tick.anchorMax = new Vector2(x, 0.5f);
            tick.anchoredPosition = Vector2.zero;
        }
    }
}