using UnityEngine;
using TMPro;

public class ObjectiveManager : MonoBehaviour
{
    [Header("Objectives")]
    [SerializeField] private ObjectiveData[] objectives;

    [Header("Startup Settings")]
    [SerializeField] private bool startAutomatically = true;

    [Header("Objective UI")]
    [SerializeField] private GameObject objectivePanel;
    [SerializeField] private TMP_Text objectiveHeader;
    [SerializeField] private TMP_Text objectiveTitle;
    [SerializeField] private TMP_Text objectiveDescription;

    private int currentObjectiveIndex = 0;
    private bool objectivesStarted = false;

    private void Start()
    {
        if (startAutomatically)
        {
            StartObjectives();
        }
        else if (!objectivesStarted)
        {
            objectivePanel.SetActive(false);
        }
    }

    public void StartObjectives()
    {
        if (objectivesStarted)
            return;

        objectivesStarted = true;
        currentObjectiveIndex = 0;

        objectivePanel.SetActive(true);
        DisplayObjective();
    }

    private void DisplayObjective()
    {
        // Check if all objectives have been completed.
        if (currentObjectiveIndex >= objectives.Length)
        {
            objectiveHeader.gameObject.SetActive(true);
            objectiveHeader.text = "MISSION STATUS";
            objectiveHeader.color = Color.green;

            objectiveTitle.text = "Objectives Complete";
            objectiveTitle.color = Color.white;

            objectiveDescription.gameObject.SetActive(false);

            return;
        }

        // Get the currently active objective.
        ObjectiveData objective =
            objectives[currentObjectiveIndex];

        // Update the header.
        objectiveHeader.text = objective.objectiveHeader;
        objectiveHeader.color = objective.headerColor;

        objectiveHeader.gameObject.SetActive(
            objective.showHeader);

        // Update the title.
        objectiveTitle.text = objective.objectiveTitle;
        objectiveTitle.color = objective.titleColor;

        // Update the description.
        objectiveDescription.text =
            objective.objectiveDescription;

        objectiveDescription.color =
            objective.descriptionColor;

        objectiveDescription.gameObject.SetActive(
            objective.showDescription &&
            !string.IsNullOrWhiteSpace(
                objective.objectiveDescription));
    }

    public void CompleteObjective(ObjectiveData objective)
    {
        // Make sure the objective system has started.
        if (!objectivesStarted)
            return;

        // Make sure there are remaining objectives.
        if (currentObjectiveIndex >= objectives.Length)
            return;

        // Make sure the correct objective was completed.
        if (objectives[currentObjectiveIndex] != objective)
            return;

        // Advance to the next objective.
        currentObjectiveIndex++;

        DisplayObjective();
    }
    public void CompleteThroughObjective(ObjectiveData objective)
    {
        if (!objectivesStarted || objective == null)
            return;

        for (int i = currentObjectiveIndex; i < objectives.Length; i++)
        {
            if (objectives[i] == objective)
            {
                currentObjectiveIndex = i + 1;

                DisplayObjective();
                return;
            }
        }
    }
}