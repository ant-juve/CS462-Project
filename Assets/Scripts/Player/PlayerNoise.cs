using UnityEngine;

// Noises the player makes that enemies can hear. Whatever makes the noise calls Emit with where it
// happened and how far it carries; listeners (RobotController) decide whether they're close enough
// to hear it.
public static class PlayerNoise
{
    // (where, how far it carries in meters)
    public static event System.Action<Vector3, float> Made;

    public static void Emit(Vector3 position, float radius)
    {
        if (radius > 0f)
            Made?.Invoke(position, radius);
    }
}
