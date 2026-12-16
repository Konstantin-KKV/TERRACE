using Godot;
using System;
using Terrace.Application;

public partial class StandSectionProof
{
    // Bit mask at the client boundary. The caller has already resolved permissions,
    // expense and participation. A projection never writes to the campaign.
    [Flags]
    private enum Cue
    {
        Glow = 1, Smoke = 2, Paper = 4, Streamers = 8, Scarves = 16, Flags = 32, Lamps = 64, Haze = 128
    }

    private enum Mood
    {
        Ordinary, Anticipation, Cheering, Applause, Scarves, Flags, Disappointment, Quiet, Celebration, Whistle
    }

    private Cue _cues;
    private Mood _mood;
    private int _quality = 2;
    private float _cueProgress = -1, _intensity = 1;
    private float _publicFraction = -1;
    private bool _closed;
    private bool Has(Cue cue) => (_cues & cue) != 0;

    // Negative progress follows the existing rehearsal/replay clock.
    // Otherwise the caller may step through a cue or hold a historical still.
    internal void PresentAtmosphere(int cues, int mood, float progress, int quality, float intensity = 1f)
    {
        _cues = (Cue)(cues & 255);
        _mood = (Mood)Math.Clamp(mood, 0, 9);
        _cueProgress = progress < 0 ? -1 : Math.Clamp(progress, 0, 1);
        _quality = Math.Clamp(quality, 0, 2);
        _intensity = Math.Clamp(intensity, 0, 1);
        SetMeta("atmosphere_cues", (int)_cues);
        SetMeta("crowd_mood", (int)_mood);
        SetMeta("crowd_intensity", _intensity);
        SetMeta("atmosphere_quality", _quality);
        QueueRedraw();
    }

    // Unknown occupancy retains the existing seeded illustration. A closed
    // public sector does not erase the separately recorded party and grips.
    internal void SetPublicOccupancy(float fraction, bool closed)
    {
        _publicFraction = fraction < 0 ? -1 : Math.Clamp(fraction, 0, 1);
        _closed = closed;
        SetMeta("public_fraction", _publicFraction);
        SetMeta("public_closed", _closed);
        QueueRedraw();
    }

    private float PublicDensity(EndAtmosphere house, EndPhase phase)
    {
        if (_closed) return 0;
        if (_publicFraction < 0) return house.Density(phase, _visitorSide);
        return _publicFraction * (phase switch
        {
            EndPhase.Arrival => .39f,
            EndPhase.Departure => .22f,
            EndPhase.Match => 1,
            _ => 0
        });
    }
}
