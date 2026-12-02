using UnityEngine;
using UnityEngine.InputSystem;

public class KeypadDoorButton : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private float interactionDistance = 2.5f;

    [Header("References")]
    [SerializeField] private GameObject interactionPrompt;
    [SerializeField] private KeypadController keypadController;
    [SerializeField] private GameObject keypadPanel;

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            Debug.Log("Keypad E key detected.");
        }
        Camera playerCamera = Camera.main;

        if (playerCamera == null)
            return;

        // Do not interact while the keypad is open.
        if (keypadPanel != null && keypadPanel.activeInHierarchy)
        {
            if (interactionPrompt != null)
                interactionPrompt.SetActive(false);

            return;
        }

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        bool lookingAtConsole = false;

        // Ignore trigger colliders.
        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            interactionDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            lookingAtConsole =
                hit.collider.GetComponentInParent<KeypadDoorButton>()
                == this;
        }

        if (interactionPrompt != null)
            interactionPrompt.SetActive(lookingAtConsole);

        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            // Debug which object the raycast hits.
            if (hit.collider != null)
            {
                Debug.Log("Keypad raycast hit: " +
                    hit.collider.gameObject.name);
            }
            else
            {
                Debug.Log("Keypad raycast hit nothing.");
            }

            if (lookingAtConsole)
                OpenKeypad();
        }
    }

    private void OpenKeypad()
    {
        Debug.Log("Security console accessed.");

        if (interactionPrompt != null)
            interactionPrompt.SetActive(false);

        if (keypadController != null)
            keypadController.OpenKeypad();
    }
}