using System;
using System.Collections.Generic;
using UnityEngine;

public static class GameSession
{
    public static bool IsPlaying { get; private set; }
    public static bool HasStarted { get; private set; }
    public static int CurrentLevel { get; private set; }
    public static int HighestUnlocked { get; private set; }

    private static readonly List<int> completed = new List<int>();

    public static event Action<bool> OnPlayingChanged;
    public static event Action OnGameCompleted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsPlaying = false;
        HasStarted = false;
        CurrentLevel = 0;
        HighestUnlocked = 0;
        completed.Clear();
        OnPlayingChanged = null;
        OnGameCompleted = null;
    }

    public static void SetPlaying(bool value)
    {
        if (IsPlaying == value) return;
        IsPlaying = value;
        OnPlayingChanged?.Invoke(value);
    }

    public static void MarkStarted() => HasStarted = true;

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

    public static void RaiseGameCompleted() => OnGameCompleted?.Invoke();
}