using UnityEngine;
using System.Collections;

public class PurifierSecure : MonoBehaviour
{
    [SerializeField] private ValveControl[] valves = new ValveControl[4];
    [SerializeField] private ParticleSystem geyser;
    [SerializeField] private Transform puddle;
    [SerializeField] private float drainSeconds = 3f;
    [SerializeField] private ObjectiveManager objectiveManager;
    [SerializeField] private ObjectiveData purifierObjective;
   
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
        objectiveManager.CompleteObjective(purifierObjective);
       

        if (puddle != null)
            StartCoroutine(DrainPuddle());

        enabled = false;
    }



private IEnumerator DrainPuddle()
{
    Vector3 startScale = puddle.localScale;
    float elapsed = 0f;

    while (elapsed < drainSeconds)
    {
        float remaining = 1f - elapsed / drainSeconds;
        puddle.localScale = new Vector3(
            startScale.x * remaining,
            startScale.y,
            startScale.z * remaining
        );

        yield return null;
        elapsed += Time.deltaTime;
    }

    puddle.gameObject.SetActive(false);
}
}
