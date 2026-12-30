namespace Terrace.Application;

/// <summary>A static illustration can hold the middle frame. An explicit
/// timeline must still enter and leave cleanly when motion is suppressed.</summary>
public readonly record struct StandCueFrame(float Pose, float Strength, bool Timed)
{
    public const int MaxSites = 10;
    public const int MaxMotesPerSite = 4;
    public static StandCueFrame At(float? progress, float intensity, bool moving)
    {
        const float still = .52f;
        bool timed = moving && progress.HasValue;
        var phase = Math.Clamp(progress ?? still, 0, 1);
        static float Ease(float x)
        {
            x = Math.Clamp(x, 0, 1);
            return x*x*(3-2*x);
        }
        float weight = Ease(phase/.12f) * Ease((1-phase)/.22f);
        return new(timed ? phase : still, Math.Clamp(intensity, 0, 1)*weight, timed);
    }

    // Flight height as a fraction of body height. One take-off, landing and
    // short pause per cycle. The shadow and the place stay on the original tread.
    public static float Jump(float phase, float delay, float strength, float cycles)
    {
        if (phase <= 0 || phase >= 1 || strength <= 0 || cycles <= 0) return 0;
        float age = phase * cycles - delay;
        if (age <= 0) return 0;
        float flight = (age - MathF.Floor(age)) / .61f;
        if (flight >= 1) return 0;
        return .094f * Math.Clamp(strength, 0, 1) * 4 * flight * (1 - flight);
    }

    public int Sites(int people) => people <= 0 || Strength <= 0 ? 0 :
        Math.Min(MaxSites, 1 + (int)(MathF.Sqrt(people)*.32f));
}
