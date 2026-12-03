using UnityEngine;

public class ValveControl : MonoBehaviour
{
     private bool valveOpen = true;
     public bool IsOpen => valveOpen;
    [SerializeField] private Light valveLight; 
    [SerializeField] private GameObject lightOnVisual; 

    private float interactionDistance = 2.5f;
    [SerializeField] private GameObject interactionPrompt;
    void Start()
    {
        valveLight.enabled = valveOpen;
        lightOnVisual.SetActive(valveOpen);
    }
   
    void Update()
    {


        if (Camera.main == null)
            return;

        Ray ray = new Ray(
            Camera.main.transform.position,
            Camera.main.transform.forward
        );

         bool lookingAtValve = false;

         if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance) && hit.collider.CompareTag("Valve") && hit.collider.gameObject == gameObject)
            {  
                if (hit.transform == transform ||
                hit.transform.IsChildOf(transform))
            {
                lookingAtValve = true;
            
            if (Input.GetKeyDown(KeyCode.K)){
        

                TurnValve();
            }
            }

            }
              
            if (interactionPrompt != null)
            {
            interactionPrompt.SetActive(lookingAtValve);
            }
        }

        public void TurnValve()
        {
        if (valveOpen)
        {
            valveOpen = false;
            valveLight.enabled = false;
        }
        else
        {
            valveOpen = true;
            valveLight.enabled = true;
        }
        lightOnVisual.SetActive(valveOpen);
        Debug.Log($"Frame {Time.frameCount} | {name} | valveOpen={valveOpen} | lightEnabled={valveLight.enabled}", this);
       
        }

}
