using UnityEngine;

public class ObjectiveCompletion : MonoBehaviour
{
    public enum CompletionType
    {
        Manual,
        EnterTrigger,
        ExitTrigger
    }

    [Header("Objective Settings")]

    [SerializeField] private ObjectiveManager objectiveManager;
    [SerializeField] private ObjectiveData objective;

    [Header("Completion Settings")]

    [SerializeField] private CompletionType completionType;

    [SerializeField] private string playerTag = "Player";

    private void OnTriggerEnter(Collider other)
    {
        if (completionType == CompletionType.EnterTrigger &&
            other.CompareTag(playerTag))
        {
            Complete();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (completionType == CompletionType.ExitTrigger &&
            other.CompareTag(playerTag))
        {
            Complete();
        }
    }

    public void Complete()
    {
        if (objectiveManager != null && objective != null)
        {
            objectiveManager.CompleteObjective(objective);
        }
    }
}