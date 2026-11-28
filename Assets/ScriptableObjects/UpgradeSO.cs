using UnityEngine;

public enum UpgradeKind
{
    RewindLength,      // +amount делений ползунка длины отката (по умолчанию +1)
    CooldownReduction  // кулдаун отката меньше на amount секунд
}

[CreateAssetMenu(fileName = "Upgrade SO", menuName = "Scriptable Objects/Upgrade SO")]
public class UpgradeSO : ScriptableObject
{
    public string displayName;
    public UpgradeKind kind;
    public float amount = 1f;

    public GameObject pickupPrefab;
    public DialogueSequenceSO pickupComment;

    public void Apply()
    {
        switch (kind)
        {
            case UpgradeKind.RewindLength:
                int steps = Mathf.Max(1, Mathf.RoundToInt(amount));
                for (int i = 0; i < steps; i++) GameSession.AddRewindUpgrade();
                break;
            case UpgradeKind.CooldownReduction:
                GameSession.AddCooldownReduction(amount);
                break;
        }
    }
}