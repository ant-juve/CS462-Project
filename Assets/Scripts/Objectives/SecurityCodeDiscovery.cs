using UnityEngine;

public class SecurityCodeDiscovery : MonoBehaviour
{
    [Header("Discovery Settings")]
    [SerializeField] private float discoveryDistance = 2.5f;
    [SerializeField] private float requiredLookTime = 1.5f;

    [Header("Objective Settings")]
    [SerializeField] private ObjectiveManager objectiveManager;
    [SerializeField] private ObjectiveData objectiveToComplete;

    private float lookTimer;
    private bool discovered;

    private void Update()
    {
        if (discovered)
            return;

        Camera playerCamera = Camera.main;

        if (playerCamera == null)
            return;

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        bool lookingAtMonitor = false;

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            discoveryDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            lookingAtMonitor =
                hit.collider.GetComponentInParent
                    <SecurityCodeDiscovery>() == this;
        }

        if (lookingAtMonitor)
        {
            lookTimer += Time.deltaTime;

            if (lookTimer >= requiredLookTime)
            {
                DiscoverCode();
            }
        }
        else
        {
            lookTimer = 0f;
        }
    }

    private void DiscoverCode()
    {
        if (objectiveManager == null ||
            objectiveToComplete == null)
            return;

        discovered = true;

        objectiveManager.CompleteObjective(
            objectiveToComplete
        );

        Debug.Log("Security access code discovered.");
    }
}