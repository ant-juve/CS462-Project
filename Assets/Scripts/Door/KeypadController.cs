using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class KeypadController : MonoBehaviour
{
    [Header("Security Settings")]
    [SerializeField] private string accessCode = "4827";

    [Header("Keypad UI")]
    [SerializeField] private GameObject keypadPanel;
    [SerializeField] private TMP_InputField codeInput;
    [SerializeField] private TMP_Text statusMessage;

    [Header("Player Controls")]
    [SerializeField] private MonoBehaviour firstPersonController;

    [Header("Events")]
    [SerializeField] private UnityEvent onAccessGranted;

    private bool controllerWasEnabled;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private bool keypadOpen;

    public void OpenKeypad()
    {
        if (keypadOpen)
            return;

        keypadOpen = true;

        codeInput.text = "";
        statusMessage.text = "AWAITING AUTHORIZATION";
        statusMessage.color = new Color(1f, 0.75f, 0.3f);

        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        if (firstPersonController != null)
        {
            controllerWasEnabled =
                firstPersonController.enabled;

            firstPersonController.enabled = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        keypadPanel.SetActive(true);

        codeInput.Select();
        codeInput.ActivateInputField();
    }

    public void SubmitCode()
    {
        if (!keypadOpen)
            return;

        string enteredCode = codeInput.text;

        if (enteredCode.Length != 4)
        {
            statusMessage.text = "ENTER A FOUR-DIGIT CODE";
            statusMessage.color = Color.red;
            return;
        }

        if (enteredCode == accessCode)
        {
            Debug.Log("Security access granted.");

            CloseKeypad();
            onAccessGranted?.Invoke();
        }
        else
        {
            statusMessage.text = "ACCESS DENIED";
            statusMessage.color = Color.red;

            codeInput.text = "";
            codeInput.Select();
            codeInput.ActivateInputField();
        }
    }

    public void CloseKeypad()
    {
        if (!keypadOpen)
            return;

        keypadOpen = false;

        keypadPanel.SetActive(false);

        if (firstPersonController != null)
        {
            firstPersonController.enabled =
                controllerWasEnabled;
        }

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }
}
