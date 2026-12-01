using UnityEngine;

public class ObjectiveTrigger : MonoBehaviour
{
    [Header("Objective Settings")]
    [SerializeField] private ObjectiveManager objectiveManager;
    [SerializeField] private ObjectiveData objectiveToComplete;
    [SerializeField] private bool allowSkipping = false;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (objectiveManager == null ||
            objectiveToComplete == null)
            return;

        if (allowSkipping)
        {
            objectiveManager.CompleteThroughObjective(
                objectiveToComplete
            );
        }
        else
        {
            objectiveManager.CompleteObjective(
                objectiveToComplete
            );
        }
    }
}