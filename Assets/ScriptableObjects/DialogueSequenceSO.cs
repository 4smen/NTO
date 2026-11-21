using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "DialogueSequenceSO", menuName = "Scriptable Objects/Dialogue Sequence SO")]
public class DialogueSequenceSO : ScriptableObject
{
    public List<string> lines = new List<string>();
    public bool playOnlyOnce = true;
}
