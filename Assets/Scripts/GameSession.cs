using System;
using System.Collections.Generic;
using UnityEngine;

public static class GameSession
{
    public static bool IsPlaying { get; private set; }
    public static bool HasStarted { get; private set; }
    public static int CurrentLevel { get; private set; }
    public static int HighestUnlocked { get; private set; }
    public static int RewindUpgrades { get; private set; }
    public static float CooldownReduction { get; private set; }
    public static bool InputLocked { get; set; }

    private static readonly List<int> completed = new List<int>();
    private static readonly List<string> collectedPickups = new List<string>();

    public static event Action<bool> OnPlayingChangedCallback;
    public static event Action OnGameCompletedCallback;
    public static event Action<int> OnRewindUpgradesChangedCallback;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsPlaying = false;
        HasStarted = false;
        CurrentLevel = 0;
        HighestUnlocked = 0;
        RewindUpgrades = 0;
        CooldownReduction = 0f;
        InputLocked = false;
        completed.Clear();
        collectedPickups.Clear();
        OnPlayingChangedCallback = null;
        OnGameCompletedCallback = null;
        OnRewindUpgradesChangedCallback = null;
    }

    public static void SetPlaying(bool value)
    {
        if (IsPlaying == value) return;
        IsPlaying = value;
        OnPlayingChangedCallback?.Invoke(value);
    }

    public static void MarkStarted() => HasStarted = true;
    public static void ClearStarted() => HasStarted = false;

    public static void SetCurrent(int index)
    {
        CurrentLevel = index;
        HighestUnlocked = Mathf.Max(HighestUnlocked, index);
    }

    public static void MarkCompleted(int index)
    {
        if (!completed.Contains(index)) completed.Add(index);
        HighestUnlocked = Mathf.Max(HighestUnlocked, index + 1);
    }

    public static bool IsCompleted(int index) => completed.Contains(index);

    public static void RaiseGameCompleted() => OnGameCompletedCallback?.Invoke();

    public static bool IsPickupCollected(string key) => !string.IsNullOrEmpty(key) && collectedPickups.Contains(key);
    public static void MarkPickupCollected(string key) 
    { 
        if (!string.IsNullOrEmpty(key)) collectedPickups.Add(key); 
    }

    public static void AddCooldownReduction(float seconds) => CooldownReduction += Mathf.Max(0f, seconds);

    public static void AddRewindUpgrade()
    {
        RewindUpgrades++;
        OnRewindUpgradesChangedCallback?.Invoke(RewindUpgrades);
    }
}