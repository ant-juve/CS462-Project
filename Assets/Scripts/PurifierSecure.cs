using UnityEngine;

public class PurifierSecure : MonoBehaviour
{
    [SerializeField] private ValveControl[] valves = new ValveControl[4];
    [SerializeField] private ParticleSystem geyser;

   
    // Update is called once per frame
    void Update()
    {
        if (valves.Length != 4 || geyser == null)
            return;

        foreach (ValveControl valve in valves)
        {
            if (valve == null || valve.IsOpen)
                return;
        }

        geyser.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        enabled = false;
    }
}
