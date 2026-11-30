using UnityEngine;

// Sound effects for the station falling apart, synthesized once at runtime so no audio files are needed.
public static class CatastropheAudio
{
    const int Rate = 44100;

    static AudioClip klaxon, rumble, clang, crackle, hiss, buzz, servo, powerDown;
    static System.Random rng = new System.Random(4621);

    public static AudioClip Klaxon { get { return klaxon != null ? klaxon : (klaxon = MakeKlaxon()); } }
    public static AudioClip Rumble { get { return rumble != null ? rumble : (rumble = MakeRumble()); } }
    public static AudioClip Clang { get { return clang != null ? clang : (clang = MakeClang()); } }
    public static AudioClip Crackle { get { return crackle != null ? crackle : (crackle = MakeCrackle()); } }
    public static AudioClip Hiss { get { return hiss != null ? hiss : (hiss = MakeHiss()); } }
    public static AudioClip Buzz { get { return buzz != null ? buzz : (buzz = MakeBuzz()); } }
    public static AudioClip Servo { get { return servo != null ? servo : (servo = MakeServo()); } }
    public static AudioClip PowerDown { get { return powerDown != null ? powerDown : (powerDown = MakePowerDown()); } }

    static float Noise() { return (float)(rng.NextDouble() * 2.0 - 1.0); }

    static AudioClip Build(string name, float[] data, float peak)
    {
        float max = 0.0001f;
        for (int i = 0; i < data.Length; i++) max = Mathf.Max(max, Mathf.Abs(data[i]));
        float k = peak / max;
        for (int i = 0; i < data.Length; i++) data[i] *= k;
        AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Rising two-tone alarm whoop
    static AudioClip MakeKlaxon()
    {
        int n = (int)(Rate * 1.3f);
        float[] d = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = Mathf.Lerp(380f, 700f, Mathf.SmoothStep(0f, 1f, t / 0.9f));
            phase += 2.0 * Mathf.PI * f / Rate;
            float s = (float)System.Math.Sin(phase);
            float wave = (float)System.Math.Tanh(3.5 * s) * 0.7f + (float)System.Math.Sin(phase * 2.0) * 0.2f;
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((1.3f - t) / 0.25f);
            d[i] = wave * env;
        }
        return Build("Klaxon", d, 0.8f);
    }

    // Deep structural rumble with a metal groan in the middle
    static AudioClip MakeRumble()
    {
        int n = (int)(Rate * 3.6f);
        float[] d = new float[n];
        float brown = 0f, lp = 0f;
        double groan = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            brown = (brown + 0.02f * Noise()) / 1.02f;
            lp += (brown - lp) * 0.08f;
            float env = Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-Mathf.Max(0f, t - 0.4f) * 1.1f);
            float sub = Mathf.Sin(2f * Mathf.PI * (42f + 6f * Mathf.Sin(t * 3.1f)) * t) * 0.35f;

            float gf = Mathf.Lerp(150f, 85f, Mathf.Clamp01((t - 0.9f) / 1.8f));
            groan += 2.0 * Mathf.PI * gf / Rate;
            float gEnv = Mathf.Clamp01((t - 0.9f) / 0.3f) * Mathf.Clamp01((2.9f - t) / 0.8f);
            float g = ((float)System.Math.Sin(groan) + 0.4f * (float)System.Math.Sin(groan * 2.71)) *
                      (0.6f + 0.4f * Mathf.Sin(t * 37f)) * gEnv * 0.25f;

            d[i] = (lp * 9f + sub) * env + g;
        }
        return Build("Rumble", d, 0.9f);
    }

    // Big metallic impact, used when the power dies
    static AudioClip MakeClang()
    {
        int n = (int)(Rate * 2.6f);
        float[] d = new float[n];
        float[] freqs = { 96f, 151f, 263f, 417f, 689f, 1043f };
        float[] decay = { 1.2f, 1.6f, 2.2f, 3.0f, 4.5f, 6f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float s = 0f;
            for (int k = 0; k < freqs.Length; k++)
                s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * Mathf.Exp(-t * decay[k]) / (k + 1f);
            s += Noise() * Mathf.Exp(-t * 30f) * 0.8f;
            d[i] = s;
        }
        return Build("Clang", d, 0.9f);
    }

    // Electrical arcing crackle
    static AudioClip MakeCrackle()
    {
        int n = (int)(Rate * 0.7f);
        float[] d = new float[n];
        float env = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float density = Mathf.Lerp(0.004f, 0.0003f, t / 0.7f);
            if (rng.NextDouble() < density) env = 0.4f + (float)rng.NextDouble() * 0.6f;
            env *= 0.993f;
            float x = Noise() * env;
            d[i] = x - prev; // crude high-pass for a sharp, snappy sound
            prev = x;
        }
        return Build("Crackle", d, 0.8f);
    }

    // Pressurised gas hiss (loops)
    static AudioClip MakeHiss()
    {
        int n = Rate * 2;
        float[] d = new float[n];
        float prev = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = Noise();
            float hp = x - 0.85f * prev;
            prev = x;
            lp += (hp - lp) * 0.6f;
            d[i] = lp * (0.85f + 0.15f * Mathf.Sin(i * 0.0007f));
        }
        return Build("Hiss", d, 0.5f);
    }

    // Failing fluorescent tube hum (loops: 1 second holds whole cycles of every partial)
    static AudioClip MakeBuzz()
    {
        int n = Rate;
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float s = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.6f +
                      Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.3f +
                      Mathf.Sin(2f * Mathf.PI * 360f * t) * 0.2f +
                      Mathf.Sin(2f * Mathf.PI * 1200f * t) * 0.05f;
            d[i] = (float)System.Math.Tanh(s * 2.0) + Noise() * 0.05f;
        }
        return Build("Buzz", d, 0.5f);
    }

    // Robot motor straining to life: rising whine with gear chatter
    static AudioClip MakeServo()
    {
        int n = (int)(Rate * 1.0f);
        float[] d = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = Mathf.Lerp(180f, 520f, Mathf.SmoothStep(0f, 1f, t / 0.7f)) + Mathf.Sin(t * 60f) * 12f;
            phase += 2.0 * Mathf.PI * f / Rate;
            float whine = (float)System.Math.Sin(phase) * 0.6f + (float)System.Math.Sin(phase * 2.0) * 0.25f;
            float chatter = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 32f * t)) * Noise() * 0.25f;
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((1.0f - t) / 0.25f);
            d[i] = (whine + chatter) * env;
        }
        return Build("Servo", d, 0.7f);
    }

    // Electronics dying: falling tone with a last crackle
    static AudioClip MakePowerDown()
    {
        int n = (int)(Rate * 1.3f);
        float[] d = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = Mathf.Lerp(420f, 40f, Mathf.Pow(t / 1.3f, 0.6f));
            phase += 2.0 * Mathf.PI * f / Rate;
            float tone = (float)System.Math.Sin(phase) + 0.3f * (float)System.Math.Sin(phase * 3.0);
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 2.2f);
            d[i] = tone * env * 0.7f + Noise() * Mathf.Exp(-t * 18f) * 0.3f;
        }
        return Build("PowerDown", d, 0.7f);
    }
}
