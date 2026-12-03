using UnityEngine;

public class ValveControl : MonoBehaviour
{
     private bool valveOpen = true;
     public bool IsOpen => valveOpen;
    [SerializeField] private Light valveLight; 
    [SerializeField] private GameObject lightOnVisual; 

   
    void Start()
    {
        valveLight.enabled = valveOpen;
        lightOnVisual.SetActive(valveOpen);
    }
   
    void Update()
    {
        
        if (!Input.GetKeyDown(KeyCode.K) || Camera.main == null)
            return;

        Transform cameraTransform = Camera.main.transform;
        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, 2.5f) && hit.collider.CompareTag("Valve") && hit.collider.gameObject == gameObject)
        {
            TurnValve();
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
