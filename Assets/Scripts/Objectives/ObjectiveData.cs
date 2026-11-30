using UnityEngine;

[CreateAssetMenu(
    fileName = "NewObjective",
    menuName = "Containment/Objective")]
public class ObjectiveData : ScriptableObject
{
    [Header("Objective Content")]

    public string objectiveHeader = "CURRENT OBJECTIVE";

    public string objectiveTitle;

    [TextArea(2, 6)]
    public string objectiveDescription;

    [Header("Appearance")]

    public Color headerColor =
        new Color32(232, 182, 91, 255);

    public Color titleColor = Color.white;

    public Color descriptionColor = Color.white;

    [Header("Display Settings")]

    public bool showHeader = true;

    public bool showDescription = true;
}