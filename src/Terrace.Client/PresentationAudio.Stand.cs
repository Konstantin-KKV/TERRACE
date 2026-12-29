using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

// Reuses the screen ambience and its stereo mixer. Separate players allow a crowd-only, effects-only,
// or silent stand. Stems contain no scene or simulation references and are rendered off the game thread.
public partial class PresentationAudio
{
    internal enum Reaction { Attendance, Anticipation, Cheering, Applause, Scarves, Flags, Disappointment, Quiet, Celebration, FullTime }
    internal readonly record struct Stand(int Cues, Reaction Mood, float Progress, float Intensity, bool Away,
        int Participants, bool Echo, float SongLevel)
    {
        internal Guid? PlayFixture { get; init; }
    }

    private enum Stem { Home, Visitors, Pulse, Echo, Drums, Applause, Air, Paper, Cloth, Whistle }
    private sealed class Track(Stem stem, Channel channel, AudioStreamPlayer player)
    {
        internal readonly Stem Stem = stem;
        internal readonly Channel Channel = channel;
        internal readonly AudioStreamPlayer Player = player;
        internal Task<Loop> Render;
        internal int PcmBytes;
        internal float Gain;
        internal bool Failed;
    }

    private readonly List<Track> _tracks = new();
    private Stand _stand;
    private double _pulseClock;
    private Guid? _clockFixture;
    private bool _whistled, _standPlaying;
    private const int BeatSamples = 7938; // 0.36 s at 22050 Hz
    private const int Bar = BeatSamples * 8;

    private void InstallStand()
    {
        foreach (var stem in Enum.GetValues<Stem>())
        {
            var channel = stem switch
            {
                Stem.Home or Stem.Visitors => Channel.Stadium,
                Stem.Pulse or Stem.Echo => Channel.Chants,
                Stem.Drums => Channel.Percussion,
                Stem.Applause or Stem.Whistle => Channel.Reactions,
                _ => Channel.Atmosphere
            };
            var player = new AudioStreamPlayer { Name = $"StandSound{stem}", Bus = BusName(channel), VolumeDb = SilentDb };
            AddChild(player);
            _tracks.Add(new Track(stem, channel, player));
        }
    }

    private void ReleaseStand()
    {
        foreach (var track in _tracks)
        {
            if (!IsInstanceValid(track.Player)) continue;
            track.Player.Stop();
            var stream = track.Player.Stream;
            track.Player.Stream = null;
            stream?.Dispose();
        }
        _tracks.Clear();
    }

    private static bool Prepare(Track track)
    {
        if (track.Failed) return false;
        if (track.Player.Stream != null) return true;
        track.Render ??= Task.Run(() => RenderStem(track.Stem));
        if (!track.Render.IsCompleted) return false;
        if (!track.Render.IsCompletedSuccessfully)
        {
            GD.PushWarning($"Skipping unavailable stand layer {track.Stem}: {track.Render.Exception?.GetBaseException().Message}");
            track.Failed = true;
            return false;
        }
        track.PcmBytes = track.Render.Result.Pcm.Length;
        track.Player.Stream = StandStream(track.Render.Result, track.Stem != Stem.Whistle);
        track.Render = null;
        return true;
    }

    private static AudioStreamWav StandStream(Loop loop, bool repeat) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = loop.Rate, Stereo = loop.Stereo,
        Data = loop.Pcm, LoopMode = repeat ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
        LoopBegin = 0, LoopEnd = loop.Frames
    };

    private static readonly bool TraceMix = System.Environment.GetEnvironmentVariable("TERRACE_TRACE_BENCH") == "1";

    // Measures the client-side mix controls. No PCM copies or audio-thread timing.
    private void UpdateStandMix(float delta)
    {
        if (!TraceMix) { MixStand(delta); return; }
        ulong start = Time.GetTicksUsec();
        MixStand(delta);
        var elapsed = Time.GetTicksUsec() - start;
        int active = 0, bytes = 0;
        foreach (var track in _tracks)
        {
            if (track.Player.Playing) active++;
            bytes += track.PcmBytes;
        }
        SetMeta("stand_mix_us", (long)elapsed);
        SetMeta("stand_sources", active);
        SetMeta("stand_pcm_bytes", bytes);
    }

    private void MixStand(float delta)
    {
        var active = _context == Context.Stadium && !PresentationSettingsDialog.MuteAmbience;
        var enteringPlay = _stand.PlayFixture.HasValue && _clockFixture != _stand.PlayFixture;
        _clockFixture = _stand.PlayFixture;
        if (!active && !_standPlaying) return;
        var tempo = Terrace.Application.StandChorus.Rate(_stand.Intensity);
        _pulseClock = _clockFixture.HasValue
            ? Terrace.Application.StandChorus.PlayPosition(_stand.Progress, _stand.Intensity)
            : _pulseClock + delta * tempo;
        bool final = active && _stand.Mood == Reaction.FullTime;
        if (!final) _whistled = false;
        _standPlaying = active;
        foreach (var track in _tracks)
        {
            var player = track.Player;
            float target = active ? Target(track.Stem) * (_ducked ? DuckGain : 1f) : 0f;
            if (target <= 0f && track.Gain == 0f) continue;
            bool beat = track.Stem is Stem.Pulse or Stem.Echo or Stem.Drums;
            if (PresentationSettingsDialog.MuteAmbience || !IsAudible(track.Channel))
            {
                if (track.Gain > 0) player.Stop();
                track.Gain = 0;
                if (final && track.Stem == Stem.Whistle) _whistled = true;
                continue;
            }
            if (!Prepare(track)) continue;
            if (beat)
            {
                player.PitchScale = tempo;
                // The entrance or a quick return from pause can leave the
                // same performer running. Align once, never on every frame.
                if (enteringPlay && player.Playing && target > 0) player.Seek((float)_pulseClock);
            }
            if (!player.Playing && target > 0f)
            {
                if (track.Stem == Stem.Whistle)
                {
                    if (_whistled) continue;
                    _whistled = true;
                }
                // Follow the same musical clock even if a layer was muted or rendered late.
                var offset = beat ? _pulseClock % player.Stream.GetLength() : 0;
                player.Play((float)offset);
            }
            float rate = target < track.Gain ? 5f : track.Stem == Stem.Whistle ? 42f : 8f;
            track.Gain = Mathf.Lerp(track.Gain, target, 1f - MathF.Exp(-rate * delta));
            if (target == 0f && track.Gain < .0005f)
            {
                track.Gain = 0;
                player.Stop();
                continue;
            }
            player.VolumeDb = track.Gain > .0001f ? Mathf.LinearToDb(track.Gain) : SilentDb;
            _standPlaying = true;
        }
    }

    private float Target(Stem stem)
    {
        var (cues, mood, progress, intensity, away, count, echo, song) = _stand;
        var energy = (.34f + .66f * intensity) * (mood switch
        {
            Reaction.Attendance => .18f + .55f * progress,
            Reaction.Anticipation => .32f + .45f * progress,
            Reaction.Cheering => 1.24f,
            Reaction.Applause => .8f,
            Reaction.Celebration => 1.09f,
            Reaction.Disappointment => .34f,
            Reaction.Quiet => .16f,
            Reaction.FullTime => .95f - .62f * progress,
            _ => .78f
        });
        var support = count <= 0 ? 0f : Math.Min(1f, .52f + .075f * MathF.Log2(1f + count));
        var singing = mood is not (Reaction.Quiet or Reaction.FullTime or Reaction.Anticipation or Reaction.Attendance);
        var rival = mood == Reaction.Disappointment ? .94f : .45f - energy * .24f;
        return stem switch
        {
            Stem.Home => .19f * (away ? rival : energy),
            Stem.Visitors => .14f * (away ? energy : rival),
            Stem.Pulse or Stem.Echo when singing && echo == (stem == Stem.Echo) => .45f * song * support * energy,
            Stem.Drums when singing => .15f * support * energy,
            Stem.Applause when mood is Reaction.Cheering or Reaction.Applause or Reaction.Celebration => .17f * energy,
            Stem.Air when (cues & 195) != 0 => .10f * energy,
            Stem.Paper when (cues & 12) != 0 => .13f * energy,
            Stem.Cloth when (cues & 48) != 0 => .12f * energy,
            Stem.Whistle when mood == Reaction.FullTime => .10f,
            _ => 0
        };
    }

    private static Loop RenderStem(Stem stem)
    {
        var noise = new Noise(0xBEA7_1211 + (uint)stem);
        var frames = stem switch
        {
            Stem.Pulse or Stem.Echo or Stem.Drums => 4 * Bar,
            Stem.Whistle => MixRate,
            _ => MixRate * (7 + (int)stem)
        };
        var signal = new float[frames];
        switch (stem)
        {
            case Stem.Home:
            case Stem.Visitors:
            case Stem.Air:
                var source = new float[frames + MixRate];
                var mouth = Biquad.BandPass(stem == Stem.Home ? 515 : 670, .86);
                var edge = Biquad.BandPass(stem == Stem.Visitors ? 1650 : 1250, 1);
                var wind = Biquad.BandPass(190, .8);
                var pink = new Pink();
                for (int i = 0; i < source.Length; i++)
                {
                    float sample = pink.Next(noise.Next());
                    double t = (double)i / MixRate;
                    var swell = .69 + .18 * Math.Sin(2.4 * t) + .13 * Math.Cos(5.3 * t + .8 * Math.Sin(4.2 * t));
                    source[i] = (float)swell * (stem == Stem.Air ? wind.Process(sample) :
                        mouth.Process(sample) + .46f * edge.Process(sample));
                }
                signal = CrossfadeLoop(source, 1, frames, MixRate);
                break;
            case Stem.Pulse:
            case Stem.Echo:
                for (int i = 0; i < 3; i++)
                    Sing(signal, i * Bar, BeatSamples, stem == Stem.Echo, i, 4, true);
                break;
            case Stem.Drums:
                foreach (var beat in new[] { 0, 3, 4, 8, 11, 12, 14, 16, 20, 23, 24, 28 })
                {
                    double gain = beat % 4 == 0 ? 1 : .53;
                    AddEvent(signal, beat * BeatSamples / (double)MixRate, .38, (t, _) =>
                        (Math.Sin(Math.Tau * (76 * t + .55 * (1 - Math.Exp(-24 * t)))) + .08 * noise.Next())
                            * Math.Min(1, t * 280) * Math.Exp(-t * 16) * gain);
                }
                break;
            case Stem.Applause:
            case Stem.Paper:
            case Stem.Cloth:
                bool clap = stem == Stem.Applause, paper = stem == Stem.Paper;
                var band = Biquad.BandPass(clap ? 1720 : paper ? 3300 : 460, .77);
                for (int i = 0; i < (clap ? 550 : paper ? 120 : 37); i++)
                {
                    double at = (.5 + .5 * noise.Next()) * frames / MixRate;
                    double duration = (clap ? .067 : paper ? .17 : .69) * (1.0 + .38 * noise.Next());
                    double gain = .65 + .35 * noise.Next();
                    AddEvent(signal, at, duration, (t, _) => band.Process(noise.Next()) * gain *
                        (clap ? Math.Min(1, t * 900) * Math.Exp(-t * 87) : Math.Sin(Math.PI * t / duration)));
                }
                break;
            case Stem.Whistle:
                foreach (double start in new[] { .01, .28 })
                {
                    double length = start < .1 ? .17 : .48;
                    AddEvent(signal, start, length, (t, _) =>
                        Math.Sin(Math.Tau * 1980 * t + 1.3 * Math.Sin(Math.Tau * 36 * t))
                        * Math.Sin(Math.PI * t / length) * (.8 + .2 * noise.Next()));
                }
                break;
        }
        return Pan(signal, stem == Stem.Home ? -.58f : stem == Stem.Visitors ? .64f : 0f);
    }

    private static Loop Pan(float[] samples, float pan)
    {
        var stereo = new float[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            var reflection = samples[(i + samples.Length - 331) % samples.Length];
            stereo[2 * i] = (.88f - .38f * pan) * samples[i] + .12f * reflection;
            stereo[2 * i + 1] = (.84f + .38f * pan) * samples[i] + .16f * samples[(i + samples.Length - 519) % samples.Length];
        }
        return Encode(stereo, 2, MixRate, "procedural", 64);
    }

    internal static AudioStreamWav ChantReplay(bool echo, int intensity, int voices, bool coordinated)
    {
        float strength = Math.Clamp(intensity / 100f, 0, 1);
        int beat = (int)(MixRate * (.44 - .16 * strength));
        var signal = new float[8 * beat];
        Sing(signal, 0, beat, echo, 0, Math.Clamp(voices, 1, 6), coordinated);
        return StandStream(Pan(signal, 0), false);
    }

    // Original open vowel responses. The accents on the printed score determine note lengths and rests.
    // Slightly different entries and vowel resonances keep a pair distinct from a larger, practised group.
    private static void Sing(float[] output, int offset, int beat, bool echo, int phrase, int singers, bool coordinated)
    {
        var accents = MainScene.ChantAccents(echo);
        var noise = new Noise((uint)(0xCA70 + phrase));
        for (int singer = 0; singer < singers; singer++)
        for (int n = 0; n < accents.Length; n++)
        {
            if (accents[n] == 0 || !coordinated && (n + singer) % 4 == 2) continue;
            int delay = (int)((1 + noise.Next()) * (coordinated ? .025 : .14) * beat);
            int length = Math.Max(1, beat - delay);
            double tone = (echo && n >= 4 ? 153 : 132) * (1 + .029 * noise.Next() + .014 * phrase);
            var formant = Biquad.BandPass(n % 3 == 0 ? 530 : 720, 1.35);
            for (int i = 0; i < length; i++)
            {
                double position = (double)i / length;
                double phase = Math.Tau * tone * i / MixRate + .71 * Math.Sin(position * 5 + singer);
                double envelope = Math.Min(1, position * 12) * Math.Min(1, (1 - position) * 4);
                double wave = Math.Sin(phase);
                var vowel = formant.Process((float)(wave * wave * (3 - 4 * wave * wave) + .26 * noise.Next()));
                output[offset + n * beat + delay + i] += (float)((.45 * wave + vowel) * accents[n] * envelope / singers);
            }
        }
    }
}
