using UnityEngine;

public class DialogueTrigger : MonoBehaviour
{
    public DialogueSequenceSO dialogueSequence;
    [SerializeField] private bool interruptCurrent = false;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) NarratorManager.Singletone.TriggerDialogue(dialogueSequence, interruptCurrent);
    }
}