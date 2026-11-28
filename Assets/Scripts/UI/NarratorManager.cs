using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class NarratorManager : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private TextMeshProUGUI dialogueWindow;

    [SerializeField] private float typingSpeed = 0.03f;
    [SerializeField] private float displayDuration = 3f;

    readonly Queue<string> linesQueue = new Queue<string>();
    readonly List<DialogueSequenceSO> playedSequences = new List<DialogueSequenceSO>();
    bool isPlaying;

    Coroutine dialogueRoutine;

    public static NarratorManager Singletone;


    void OnEnable() => GameEvents.OnDialogueTriggeredCallback += TriggerDialogue;

    void OnDisable() => GameEvents.OnDialogueTriggeredCallback -= TriggerDialogue;


    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);
    }

    public void TriggerDialogue(DialogueSequenceSO sequence, bool interruptCurrent = false)
    {
        if (sequence == null || sequence.lines.Count == 0)
        {
            Debug.LogWarning($"Не найден DialogueSequenceSO или диалог пустой");
            return;
        }
        if (sequence.playOnlyOnce && playedSequences.Contains(sequence))
        {
            Debug.LogWarning($"Диалог уже был проигран");
            return;
        }

        if (interruptCurrent)
        {
            if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
            linesQueue.Clear();
            isPlaying = false;
        }

        playedSequences.Add(sequence);

        foreach (string line in sequence.lines) linesQueue.Enqueue(line);

        if (!isPlaying) dialogueRoutine = StartCoroutine(ProcessDialogueQueue());
    }

    private IEnumerator ProcessDialogueQueue()
    {
        isPlaying = true;
        if (dialogueWindow != null) dialogueWindow.text = "";

        animator.SetBool("dialogue", true);
        yield return new WaitForSeconds(0.25f);

        while (linesQueue.Count > 0)
        {
            string currentLine = linesQueue.Dequeue();

            dialogueWindow.text = "";
            foreach (char letter in currentLine)
            {
                dialogueWindow.text += letter;
                yield return new WaitForSeconds(typingSpeed);
            }

            yield return new WaitForSeconds(displayDuration);
        } 

        animator.SetBool("dialogue", false);
        dialogueWindow.text = "";
        isPlaying = false;
    }
}
