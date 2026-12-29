using System.Linq;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The screen bed, independent stand layers and short interface cues are client-only.
/// Channel gains are persisted in presentation.cfg. No mixer state enters campaign saves.
///
/// The host node lives under the root window, so it survives scene changes. It follows the visible screen by itself (see
/// <see cref="FollowScreens"/>). Root code may also call <see cref="Enter"/> directly. Silence is a valid context: the
/// start menu is silent, and any bus at 0 stops its players rather than playing them inaudibly. No sound carries
/// information that is not also shown on screen.
///
/// In editor runs of a Debug build, a staged Production Kit loop replaces a procedural bed. It is used only when the file and its
/// SHA-256 match the selection.json written by tools/qa/stage_design_kit.py. Exported builds never read the kit and always use
/// the procedural beds. Kit audio is never copied into the project.
/// </summary>
public partial class PresentationAudio : Node
{
    // Godot sends only to earlier buses. The two musical feeds share Music,
    // while applause and the final whistle use a separate direct return.
    internal enum Channel { Music, Interface, Environment, Stadium, Travel, Chants, Percussion, Atmosphere, Reactions }

    internal enum Context { Silence, Headquarters, Stadium, Travel, Workshop, Archive, Council, Publications, Road }

    internal enum Cue { Press, Toggle, Unavailable, Confirm, Cancel, Page, Cloth, Stamp, Till, Print }

    internal const string NodeName = "presentation-audio";
    internal const float DefaultIntensity = 0.5f;
    internal const string ProceduralArgument = "--procedural-audio";

    private const float SilentDb = -80f;
    private const int MixRate = 22050;
    // The foreground animation reads this clock without changing the registered stand mixer.
    internal const double StandBeatSeconds = (double)BeatSamples / MixRate;
    private const int LoopSeconds = 12;
    private const float FadeSeconds = 1.6f;
    private const double PollSeconds = 0.35;
    private const float DuckGain = 0.35f;
    private const double TargetRms = 0.126; // about -18 dBFS, the level measured on the kit loops
    private const long MaxKitBytes = 24L * 1024 * 1024;

    private static readonly string[] BusNames = Enum.GetNames<Channel>();
    private static readonly int[] DefaultGains = { 100, 60, 80, 100, 80, 85, 75, 65, 65 };

    private static PresentationAudio _host;
    private static Context _context = Context.Silence;
    private static float _intensity = DefaultIntensity;
    private static bool _ducked;
    private static readonly Dictionary<Context, AudioStreamWav> Beds = new();
    private static readonly Dictionary<Context, Task<Loop>> Renders = new();
    private static readonly Dictionary<Cue, AudioStreamWav> Cues = new();

    private readonly AudioStreamPlayer[] _beds = new AudioStreamPlayer[2];
    private readonly Context[] _bedContext = { Context.Silence, Context.Silence };
    private readonly float[] _bedLevel = new float[2];
    private readonly float[] _bedTarget = new float[2];
    private readonly Dictionary<Cue, AudioStreamPlayer> _cuePlayers = new();
    private readonly Dictionary<Cue, ulong> _cueTimes = new();
    private int _front;
    private bool _closing;
    private bool _ownsCloseRequest;
    private double _pollClock = PollSeconds;
    private (Context Context, int Level) _observed = (Context.Silence, -1);

    private sealed record Loop(byte[] Pcm, int Rate, bool Stereo, int Frames, string Source, string Warning);

    /// <summary>When true (default), the host derives the context from the current scene periodically and changes it only
    /// when that observation changes. Set it to false if root code drives <see cref="Enter"/> itself.</summary>
    internal static bool FollowScreens { get; set; } = true;

    /// <summary>The context last requested, for tests and for screens that want to describe what is playing.</summary>
    internal static Context Current => _context;

    /// <summary>"procedural", "kit" or "none" for the bed of the current context; "pending" while it is being prepared.</summary>
    internal static string CurrentSource =>
        _context == Context.Silence ? "none" : Beds.TryGetValue(_context, out var bed) ? (string)bed.GetMeta("source", "procedural") : "pending";

    private static bool SendsToMusic(Channel channel) => channel is Channel.Chants or Channel.Percussion;

    internal static string BusName(Channel channel) => BusNames[(int)channel];

    internal static int DefaultGain(Channel channel) => DefaultGains[(int)channel];

    internal static Channel ChannelOf(Context context) => context switch
    {
        Context.Stadium => Channel.Stadium,
        Context.Travel or Context.Road => Channel.Travel,
        _ => Channel.Environment
    };

    /// <summary>Creates the sound buses once, after Master, at their default gains. Existing buses are left alone.</summary>
    internal static void EnsureBuses()
    {
        for (var index = 0; index < BusNames.Length; index++)
        {
            if (AudioServer.GetBusIndex(BusNames[index]) >= 0) continue;
            var bus = AudioServer.GetBusCount();
            AudioServer.AddBus(bus);
            AudioServer.SetBusName(bus, BusNames[index]);
            AudioServer.SetBusSend(bus, SendsToMusic((Channel)index) ? BusName(Channel.Music) : "Master");
            AudioServer.SetBusMute(bus, false);
            AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(DefaultGains[index] / 100f));
        }
    }

    /// <summary>Sets one bus gain in percent. 0 mutes the bus and stops anything that would play on it.</summary>
    internal static void SetGain(Channel channel, int percent)
    {
        EnsureBuses();
        percent = Math.Clamp(percent, 0, 100);
        var bus = AudioServer.GetBusIndex(BusName(channel));
        AudioServer.SetBusMute(bus, percent == 0);
        AudioServer.SetBusVolumeDb(bus, percent == 0 ? SilentDb : Mathf.LinearToDb(percent / 100f));
        Refresh();
    }

    /// <summary>The live gain of a bus in percent, rounded to the settings step. Defaults apply before the bus exists.</summary>
    internal static int Gain(Channel channel)
    {
        var bus = AudioServer.GetBusIndex(BusName(channel));
        if (bus < 0) return DefaultGain(channel);
        if (AudioServer.IsBusMute(bus)) return 0;
        var linear = Mathf.DbToLinear(AudioServer.GetBusVolumeDb(bus));
        return Math.Clamp((int)Math.Round(linear * 20f) * 5, 0, 100);
    }

    /// <summary>True when sound sent to this channel can reach the speakers through Master.</summary>
    internal static bool IsAudible(Channel channel)
    {
        if (SendsToMusic(channel) && !IsAudible(Channel.Music)) return false;
        if (AudioServer.IsBusMute(0) || AudioServer.GetBusVolumeDb(0) <= SilentDb) return false;
        var bus = AudioServer.GetBusIndex(BusName(channel));
        return bus < 0 || (!AudioServer.IsBusMute(bus) && AudioServer.GetBusVolumeDb(bus) > SilentDb);
    }

    /// <summary>Adds the persistent host under the root window. Safe to call repeatedly and from _Ready.</summary>
    internal static void Install(Node anyNodeInTree)
    {
        EnsureBuses();
        if (IsInstanceValid(_host) && !_host.IsQueuedForDeletion()) return;
        if (!IsInstanceValid(anyNodeInTree) || !anyNodeInTree.IsInsideTree()) return;
        var root = anyNodeInTree.GetTree().Root;
        if (root.GetNodeOrNull<PresentationAudio>(NodeName) is { } existing)
        {
            _host = existing;
            return;
        }
        _host = new PresentationAudio { Name = NodeName };
        // Deferred: the root may be busy adding the first scene.
        root.CallDeferred(Node.MethodName.AddChild, _host);
    }

    /// <summary>Crossfades to the bed for <paramref name="context"/>. Intensity (0..1) sets the stadium crowd level.</summary>
    internal static void Enter(Context context, float intensity = DefaultIntensity)
    {
        _context = context;
        _intensity = Math.Clamp(float.IsFinite(intensity) ? intensity : DefaultIntensity, 0f, 1f);
        Refresh();
    }

    /// <summary>Plays one interface cue on the Interface bus. Does nothing while that bus or Master is silent.</summary>
    internal static void Play(Cue cue)
    {
        if (!IsInstanceValid(_host) || _host._closing || !_host.IsInsideTree() || !IsAudible(Channel.Interface)) return;
        _host.PlayCue(cue);
    }

    /// <summary>Lowers the ambience bed while a recorded performance plays, and restores it afterwards.</summary>
    internal static void Duck(bool ducked)
    {
        if (_ducked == ducked) return;
        _ducked = ducked;
        Refresh();
    }

    /// <summary>Re-reads bus state and the requested context. Called after gains change.</summary>
    internal static void Refresh()
    {
        if (IsInstanceValid(_host) && !_host._closing && _host.IsInsideTree()) _host.UpdateBeds();
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var tree = GetTree();
        if (tree.AutoAcceptQuit)
        {
            _ownsCloseRequest = true;
            tree.AutoAcceptQuit = false;
            tree.Root.CloseRequested += CloseWithAudio;
        }
        foreach (var cue in Enum.GetValues<Cue>())
        {
            var player = new AudioStreamPlayer
            {
                Name = $"PresentationCue{cue}", Bus = BusName(Channel.Interface), MaxPolyphony = 2, Stream = CueStream(cue)
            };
            AddChild(player);
            _cuePlayers[cue] = player;
        }
        for (var index = 0; index < _beds.Length; index++)
        {
            _beds[index] = new AudioStreamPlayer { Name = $"PresentationAmbience{index + 1}", VolumeDb = SilentDb };
            AddChild(_beds[index]);
        }
        InstallStand();
        UpdateBeds();
    }

    // Stop voices while the audio thread can still consume the stop and release its playback references.
    // Once SceneTree.Quit starts tearing down the engine there is no further mix/update guarantee.
    private void CloseWithAudio()
    {
        if (_closing) return;
        _closing = true;
        SetProcess(false);
        SetProcessInput(false);
        var tree = GetTree();
        foreach (var node in tree.Root.FindChildren("*", "AudioStreamPlayer", true, false))
            if (node is AudioStreamPlayer player && player.Playing) player.Stop();

        var mixPeriod = AudioServer.GetTimeSinceLastMix() + AudioServer.GetTimeToNextMix();
        var drainSeconds = Math.Clamp(3 * mixPeriod, 0.075, 0.4);
        tree.CreateTimer(drainSeconds, processAlways: true, ignoreTimeScale: true).Timeout += () => tree.Quit();
    }

    public override void _ExitTree()
    {
        if (_ownsCloseRequest)
        {
            GetTree().Root.CloseRequested -= CloseWithAudio;
            GetTree().AutoAcceptQuit = true;
        }
        if (_host != this) return;
        _host = null;
        ReleaseStand();
        foreach (var player in _cuePlayers.Values.Concat(_beds))
        {
            if (!IsInstanceValid(player)) continue;
            player.Stop();
            player.Stream = null;
        }
        foreach (var sound in Cues.Values.Concat(Beds.Values)) sound.Dispose();
        _cuePlayers.Clear();
        Cues.Clear();
        Beds.Clear();
        Renders.Clear();
        _ducked = false;
        _context = Context.Silence;
    }

    internal static bool TraceReview => TraceMix;

    internal static void ReviewChanged()
    {
        if (IsInstanceValid(_host)) _host._pollClock = PollSeconds;
    }

    public override void _Process(double delta)
    {
        _pollClock += delta;
        if (FollowScreens && (_stand.PlayFixture.HasValue || _pollClock >= (_context == Context.Stadium ? 0.08 : PollSeconds)))
        {
            _pollClock = 0;
            FollowCurrentScene();
        }

        // A bed waiting for its render starts as soon as the render is ready.
        if (_bedContext[_front] != _context && _context != Context.Silence && !PresentationSettingsDialog.MuteAmbience) UpdateBeds();
        UpdateStandMix((float)delta);

        var step = (float)(delta / FadeSeconds);
        for (var index = 0; index < _beds.Length; index++)
        {
            var player = _beds[index];
            if (!player.Playing && _bedTarget[index] <= 0f) continue;
            var level = _bedLevel[index];
            level = level < _bedTarget[index] ? Math.Min(_bedTarget[index], level + step) : Math.Max(_bedTarget[index], level - step);
            _bedLevel[index] = level;
            player.VolumeDb = level <= 0.0005f ? SilentDb : Mathf.LinearToDb(level);
            if (level <= 0f && _bedTarget[index] <= 0f)
            {
                player.Stop();
                _bedContext[index] = Context.Silence;
            }
        }
    }

    public override void _Input(InputEvent input)
    {
        // Reads input only; never marks it handled. Embedded dialogs receive their own input and play their own cues.
        BaseButton button;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            button = ButtonAt(GetViewport().GuiGetHoveredControl());
        else if (input is InputEventKey or InputEventJoypadButton && input.IsActionPressed("ui_accept"))
            button = GetViewport().GuiGetFocusOwner() as BaseButton;
        else
            return;
        if (button is null || !button.IsVisibleInTree()) return;
        var key = button.Name.ToString();
        if (!button.Disabled && key == "fanzine-print") return; // the press runs only on publication
        bool paper = key.StartsWith("nav-", StringComparison.Ordinal) || key.StartsWith("iceberg-file-", StringComparison.Ordinal)
            || key.EndsWith("-reading-copy", StringComparison.Ordinal) || key.EndsWith("-cover", StringComparison.Ordinal);
        paper |= key.StartsWith("read-", StringComparison.Ordinal) || key.StartsWith("world-open-", StringComparison.Ordinal)
            || key.StartsWith("museum-tab-", StringComparison.Ordinal) || key.EndsWith("-back", StringComparison.Ordinal);
        bool ledger = key is "read-receipts" or "ledger-open-record" or "hq-cash-proof";
        bool cloth = key.StartsWith("design-material-", StringComparison.Ordinal)
            || key.StartsWith("design-layer-", StringComparison.Ordinal) || key == "matchday-replay";
        bool stamp = key.StartsWith("cash-day-", StringComparison.Ordinal)
            || key.StartsWith("week-tab-", StringComparison.Ordinal) || key.StartsWith("career-passport-", StringComparison.Ordinal);
        Play(button.Disabled ? Cue.Unavailable : ledger ? Cue.Till : stamp ? Cue.Stamp : cloth ? Cue.Cloth : paper || key.StartsWith("museum-pull-", StringComparison.Ordinal)
            ? Cue.Page : button.ToggleMode ? Cue.Toggle : Cue.Press);
    }

    private static BaseButton ButtonAt(Control hovered)
    {
        for (var control = hovered; control is not null; control = control.GetParent() as Control)
        {
            if (control is BaseButton button) return button;
            if (control.MouseFilter == Control.MouseFilterEnum.Stop) return null;
        }
        return null;
    }

    private void FollowCurrentScene()
    {
        Context context;
        var intensity = DefaultIntensity;
        switch (GetTree().CurrentScene)
        {
            case MainScene main when main.IsNodeReady():
                try
                {
                    (context, intensity) = main.AmbienceContext();
                    _stand = context == Context.Stadium ? main.StandSound : default;
                }
                catch (Exception exception) when (exception is InvalidOperationException or KeyNotFoundException or ObjectDisposedException)
                {
                    return;
                }
                break;
            case StartScene:
                _stand = default;
                context = Context.Silence;
                break;
            default:
                return;
        }
        var observed = (context, (int)Math.Round(intensity * 20));
        if (observed == _observed) return;
        _observed = observed;
        Enter(context, intensity);
    }

    private void PlayCue(Cue cue)
    {
        // Rapid repeats of the same cue (double clicks, key repeat through dialogs) collapse into one.
        var now = Time.GetTicksMsec();
        if (_cueTimes.TryGetValue(cue, out var last) && now - last < 45) return;
        _cueTimes[cue] = now;
        if (_cuePlayers.TryGetValue(cue, out var player)) player.Play();
    }

    private void UpdateBeds()
    {
        if (_beds[0] is null) return;
        var wanted = _context;
        if (wanted == Context.Silence && !PresentationSettingsDialog.MuteAmbience)
        {
            _bedTarget[0] = _bedTarget[1] = 0f;
            return;
        }
        var audible = !PresentationSettingsDialog.MuteAmbience && IsAudible(ChannelOf(wanted));
        if (!audible)
        {
            // Inaudible beds are stopped outright, so a muted channel costs nothing and reports not playing.
            for (var index = 0; index < _beds.Length; index++) StopBed(index);
            return;
        }

        var target = BedLevel(wanted);
        var other = 1 - _front;
        if (_bedContext[_front] == wanted && _beds[_front].Playing)
        {
            _bedTarget[_front] = target;
            _bedTarget[other] = 0f;
            return;
        }
        if (_bedContext[other] == wanted && _beds[other].Playing)
        {
            _bedTarget[_front] = 0f;
            _front = other;
            _bedTarget[_front] = target;
            return;
        }

        var stream = BedStream(wanted);
        if (stream is null) return; // still rendering; _Process retries
        _bedTarget[_front] = 0f;
        _front = other;
        var player = _beds[_front];
        player.Stop();
        player.Stream = stream;
        player.Bus = BusName(ChannelOf(wanted));
        player.VolumeDb = SilentDb;
        _bedLevel[_front] = 0f;
        _bedTarget[_front] = target;
        _bedContext[_front] = wanted;
        // Each entry starts at a different point of the loop, so returning to a screen does not replay the same seconds.
        var length = (float)stream.GetLength();
        player.Play(length > 0 ? (float)GD.RandRange(0.0, length * 0.9) : 0f);
    }

    private void StopBed(int index)
    {
        _beds[index].Stop();
        _bedLevel[index] = 0f;
        _bedTarget[index] = 0f;
        _beds[index].VolumeDb = SilentDb;
        _bedContext[index] = Context.Silence;
    }

    // Relative mix levels below the bus gain. The beds are normalized to the same loudness, so these set the balance.
    private static float BedLevel(Context context)
    {
        var level = context switch
        {
            Context.Headquarters => 0.20f,
            Context.Stadium => 0.10f + 0.20f * _intensity,
            Context.Travel or Context.Road => 0.24f,
            Context.Workshop => 0.14f,
            Context.Archive => 0.085f,
            Context.Council => 0.135f,
            Context.Publications => 0.12f,
            _ => 0f
        };
        return _ducked ? level * DuckGain : level;
    }

    private static AudioStreamWav BedStream(Context context)
    {
        if (Beds.TryGetValue(context, out var ready)) return ready;
        if (!Renders.TryGetValue(context, out var render))
        {
            var kit = StagedKitDirectory();
            Renders[context] = render = Task.Run(() => RenderBed(context, kit));
        }
        if (!render.IsCompleted) return null;
        Renders.Remove(context);

        Loop loop;
        if (render.IsCompletedSuccessfully) loop = render.Result;
        else
        {
            GD.PushWarning($"Ambience render failed for {context}; using the built-in bed.");
            loop = ProceduralBed(context);
        }
        if (loop.Warning is not null) GD.PushWarning(loop.Warning);
        var stream = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = loop.Rate,
            Stereo = loop.Stereo,
            Data = loop.Pcm,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopBegin = 0,
            LoopEnd = loop.Frames
        };
        stream.SetMeta("source", loop.Source);
        stream.SetMeta("context", context.ToString());
        Beds[context] = stream;
        return stream;
    }

    private static Loop RenderBed(Context context, string kitDirectory)
    {
        string warning = null;
        if (kitDirectory is not null)
        {
            try
            {
                if (ReadStagedLoop(context, kitDirectory, out warning) is { } staged) return staged;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                or InvalidDataException or ArgumentException or OverflowException)
            {
                warning = $"Staged kit audio for {context} was not used: {exception.Message}";
            }
        }
        return ProceduralBed(context) with { Warning = warning };
    }

    // ---- Staged Production Kit (editor runs of Debug builds only) ----

    private static string StagedKitDirectory()
    {
#if DEBUG
        if (!OS.HasFeature("editor")) return null;
        foreach (var argument in OS.GetCmdlineUserArgs())
            if (argument == ProceduralArgument) return null;
        var directory = Path.Combine(TerraceKitArt.LibraryRoot, "1.0");
        return File.Exists(Path.Combine(directory, "selection.json")) ? directory : null;
#else
        return null;
#endif
    }

    private static string KitFile(Context context) => context switch
    {
        Context.Headquarters => "room.wav",
        Context.Stadium => "small_active.wav",
        Context.Travel => "train.wav",
        _ => null
    };

    private static Loop ReadStagedLoop(Context context, string directory, out string warning)
    {
        warning = null;
        var name = KitFile(context);
        if (name is null) return null;
        var path = Path.Combine(directory, name);
        var info = new FileInfo(path);
        if (!info.Exists) return null;
        if (info.Length < 64 || info.Length > MaxKitBytes)
        {
            warning = $"Staged kit audio {name} has an unexpected size and was not used.";
            return null;
        }

        // Only a file listed in the staging receipt with the same digest is played.
        var receipt = File.ReadAllBytes(Path.Combine(directory, "selection.json"));
        if (receipt.Length > 1024 * 1024) throw new InvalidDataException("selection.json is too large.");
        string expected = null;
        using (var document = JsonDocument.Parse(receipt))
        {
            foreach (var record in document.RootElement.EnumerateArray())
                if (record.TryGetProperty("file", out var file) && file.ValueKind == JsonValueKind.String && file.GetString() == name
                    && record.TryGetProperty("sha256", out var digest) && digest.ValueKind == JsonValueKind.String)
                    expected = digest.GetString();
        }
        var bytes = File.ReadAllBytes(path);
        if (expected is null || !string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), expected, StringComparison.OrdinalIgnoreCase))
        {
            warning = $"Staged kit audio {name} does not match its staging receipt and was not used.";
            return null;
        }
        if (!TryReadPcm16(bytes, out var samples, out var channels, out var rate))
        {
            warning = $"Staged kit audio {name} is not 16-bit PCM WAV and was not used.";
            return null;
        }

        var frames = samples.Length / channels;
        var fade = Math.Min(rate / 2, frames / 4);
        if (frames - fade < rate * 2)
        {
            warning = $"Staged kit audio {name} is too short to loop and was not used.";
            return null;
        }
        // The kit loops measured audible wrap steps; an equal-power crossfade of the tail into the head removes them.
        var looped = CrossfadeLoop(samples, channels, frames - fade, fade);
        return Encode(looped, channels, rate, "kit", maxGain: 4.0);
    }

    private static bool TryReadPcm16(byte[] bytes, out float[] samples, out int channels, out int rate)
    {
        samples = null;
        channels = 0;
        rate = 0;
        if (bytes.Length < 12 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
            return false;
        int format = 0, bits = 0, dataOffset = -1, dataLength = 0;
        var position = 12;
        while (position <= bytes.Length - 8)
        {
            var id = Encoding.ASCII.GetString(bytes, position, 4);
            var size = (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(position + 4, 4));
            var body = position + 8;
            var available = bytes.Length - body;
            if (id == "fmt " && size >= 16 && size <= available)
            {
                format = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body + 2, 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(body + 4, 4));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body + 14, 2));
                if (format == 0xFFFE && size >= 26) format = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(body + 24, 2));
            }
            else if (id == "data")
            {
                dataOffset = body;
                dataLength = (int)Math.Min(size, available);
                break;
            }
            if (size > available) return false;
            position = body + (int)size + (int)(size & 1);
        }
        if (format != 1 || bits != 16 || channels is < 1 or > 2 || rate is < 8000 or > 96000 || dataOffset < 0) return false;

        var count = dataLength / 2 / channels * channels;
        if (count == 0) return false;
        samples = new float[count];
        for (var index = 0; index < count; index++)
            samples[index] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(dataOffset + index * 2, 2)) / 32768f;
        return true;
    }

    // ---- Procedural beds ----
    // Each bed is 12 seconds of filtered noise crossfaded into its own head, with swells and events placed on the loop circle
    // so they are seamless by construction. Fixed seeds make every render identical.

    private static Loop ProceduralBed(Context context)
    {
        var frames = MixRate * LoopSeconds;
        var fade = MixRate;
        if (context == Context.Road)
            return Encode(RoadBed(frames, fade), 2, MixRate, "procedural", maxGain: 64.0);
        float[] bed = context switch
        {
            Context.Stadium => StadiumBed(frames, fade),
            Context.Travel => TravelBed(frames, fade),
            Context.Workshop => PaperRoom(frames, fade, press: true),
            Context.Archive => PaperRoom(frames, fade, press: false),
            Context.Council => CouncilBed(frames, fade),
            Context.Publications => PaperRoom(frames, fade, press: true, binding: true),
            _ => RoomBed(frames, fade)
        };
        return Encode(bed, 1, MixRate, "procedural", maxGain: 64.0);
    }

    // Both spaces use the room bus. A distant print roller feeds paper in the
    // workshop. In the archive there is only air and the occasional page turn.
    // These are synthesized from noise, with no imported recordings or vocals.
    private static float[] PaperRoom(int frames, int fade, bool press, bool binding = false)
    {
        var noise = new Noise(press ? 0x6E27_1357u : 0x6E27_A128u);
        var floor = new float[frames + fade];
        float air = 0, motor = 0;
        for (int i = 0; i < floor.Length; i++)
        {
            double t = (double)i / MixRate;
            air += 0.038f * (noise.Next() - air);
            motor += 0.13f * (noise.Next() - motor);
            floor[i] = 0.35f * air;
            if (press && !binding)
                floor[i] += (float)((0.18 + 0.09 * Math.Cos(Math.Tau * 1.5 * t)) * motor
                    + 0.026 * Math.Sin(Math.Tau * 97 * t + 0.4 * Math.Sin(Math.Tau * 3 * t)));
        }
        var result = CrossfadeLoop(floor, 1, frames, fade);
        void Sheet(double at, double duration)
        {
            float previous = 0;
            AddEvent(result, at, duration, (time, _) =>
            {
                var sample = noise.Next();
                double envelope = Math.Sin(Math.PI * time / duration);
                var rub = (sample - previous) * envelope * envelope * (0.024 + 0.011 * Math.Cos(time * 73));
                previous = sample;
                return rub;
            });
        }
        if (binding)
        {
            // A short run of folded sheets and the staple at the spine.
            foreach (var t in new[] { 1.5, 1.87, 2.3, 5.2, 8.6 }) Sheet(t, .37);
            AddEvent(result, 9.1, .14, (time, _) => (.075 * noise.Next() + .21 * Math.Sin(Math.Tau * 316 * time))
                * Math.Min(1, time * 220) * Math.Exp(-time * 48));
        }
        else if (press)
        {
            foreach (var t in new[] { 0.7, 2.03, 3.36, 7.5, 8.83 })
            {
                Sheet(t, 0.5);
                AddEvent(result, t + 0.38, 0.16, (time, _) =>
                    (Math.Sin(Math.Tau * 132 * time) + 0.27 * noise.Next()) * Math.Min(1, time * 250) * Math.Exp(-time * 37) * 0.105);
            }
        }
        else
        {
            Sheet(2.2, 0.56);
            Sheet(8.7, 0.39);
            Sheet(9.2, 0.21);
        }
        return result;
    }

    // A quieter meeting room. A pencil moving across the minutes and the scrape of a chair.
    private static float[] CouncilBed(int frames, int fade)
    {
        var floor = RoomBed(frames, fade);
        var noise = new Noise(0x71CC_1702);
        var pencil = Biquad.BandPass(1900, .8);
        foreach (var t in new[] { 1.8, 2.06, 2.48, 6.7, 7.07, 8.5 })
            AddEvent(floor, t, .24, (time, _) => pencil.Process(noise.Next()) *
                Math.Sin(Math.PI * time / .24) * (.04 + .028 * Math.Cos(93 * time)));
        return floor;
    }

    // Headquarters: still room air, a muffled street beyond the window and the odd chair creak.
    private static float[] RoomBed(int frames, int fade)
    {
        var random = new Noise(0x5EED_0001);
        var air = new float[frames + fade];
        var street = new float[frames + fade];
        float low = 0, brown = 0, streetLow = 0;
        var pink = new Pink();
        for (var index = -MixRate; index < air.Length; index++)
        {
            brown = brown * 0.996f + random.Next() * 0.05f;
            low += 0.11f * (brown - low);
            var murmur = pink.Next(random.Next());
            streetLow += 0.05f * (murmur - streetLow);
            if (index < 0) continue;
            air[index] = low;
            street[index] = streetLow;
        }
        air = CrossfadeLoop(air, 1, frames, fade);
        street = CrossfadeLoop(street, 1, frames, fade);

        var output = new float[frames];
        for (var index = 0; index < frames; index++)
        {
            var phase = index / (double)frames;
            var traffic = 0.55 + 0.30 * Math.Sin(2 * Math.PI * phase) + 0.15 * Math.Sin(2 * Math.PI * 3 * phase + 1.3);
            output[index] = (float)(air[index] * 1.0 + street[index] * 0.9 * traffic);
        }
        AddEvent(output, 4.2, 0.35, (time, _) => Math.Sin(2 * Math.PI * 182 * time + 4 * Math.Sin(2 * Math.PI * 7 * time))
            * Math.Exp(-time * 14) * Math.Min(1, time * 160) * 0.05);
        AddEvent(output, 9.7, 0.30, (time, _) => Math.Sin(2 * Math.PI * 236 * time) * Math.Exp(-time * 18) * Math.Min(1, time * 160) * 0.03);
        return output;
    }

    // Matchday: a distant crowd murmur shaped by three broad vowel bands, slow swells and scattered applause.
    private static float[] StadiumBed(int frames, int fade)
    {
        var random = new Noise(0x5EED_0002);
        var pink = new Pink();
        var bands = new[] { Biquad.BandPass(380, 0.8), Biquad.BandPass(950, 0.9), Biquad.BandPass(2300, 1.1) };
        var weights = new[] { 1.0f, 0.75f, 0.32f };
        var crowd = new float[frames + fade];
        var rumble = new float[frames + fade];
        float brown = 0, low = 0;
        for (var index = -MixRate; index < crowd.Length; index++)
        {
            var source = pink.Next(random.Next());
            var voice = 0f;
            for (var band = 0; band < bands.Length; band++) voice += bands[band].Process(source) * weights[band];
            brown = brown * 0.995f + random.Next() * 0.05f;
            low += 0.03f * (brown - low);
            if (index < 0) continue;
            crowd[index] = voice;
            rumble[index] = low;
        }
        crowd = CrossfadeLoop(crowd, 1, frames, fade);
        rumble = CrossfadeLoop(rumble, 1, frames, fade);

        var output = new float[frames];
        for (var index = 0; index < frames; index++)
        {
            var phase = index / (double)frames;
            var swell = 0.72 + 0.18 * Math.Sin(2 * Math.PI * phase + 0.4) + 0.10 * Math.Sin(2 * Math.PI * 4 * phase + 2.1);
            output[index] = (float)(crowd[index] * swell + rumble[index] * 0.8);
        }

        // Claps are on the separately adjustable percussion layer.
        return output;
    }

    // The rolling underbody is shared between the two seats. Side windows
    // filter independent tyre noise. The single passing vehicle moves across
    // the cabin, without the regular rail-joint pulse of the train loop.
    private static float[] RoadBed(int frames, int fade)
    {
        var random = new Noise(0x5EED_0004);
        var body = Biquad.BandPass(84, 1.4);
        var floor = Biquad.BandPass(168, .95);
        var left = Biquad.BandPass(580, .62);
        var right = Biquad.BandPass(640, .66);
        var air = Biquad.BandPass(960, .86);
        var stereo = new float[(frames + fade) * 2];
        for (int i = -MixRate; i < frames + fade; i++)
        {
            float t = (float)i / MixRate;
            float load = .89f + .11f * MathF.Sin(1.47f*t + .4f*MathF.Sin(.65f*t));
            float input = random.Next();
            float chassis = load*body.Process(input) + .36f*floor.Process(input);
            float near = left.Process(random.Next()), far = right.Process(random.Next());
            float x = (t - 7.65f) * 1.5f;
            float passing = air.Process(random.Next()) * (.24f / (1 + x*x));
            float pan = Math.Clamp(.5f + .35f*x, 0, 1);
            if (i < 0) continue;
            stereo[2*i] = chassis + .14f*near + (1-pan)*passing;
            stereo[2*i+1] = chassis + .14f*far + pan*passing;
        }
        return CrossfadeLoop(stereo, 2, frames, fade);
    }

    // Travel: carriage rumble with the two-beat knock of wheels over rail joints, eight times per loop.
    private static float[] TravelBed(int frames, int fade)
    {
        var random = new Noise(0x5EED_0003);
        var pink = new Pink();
        var cabin = Biquad.BandPass(420, 0.7);
        var rumble = new float[frames + fade];
        var interior = new float[frames + fade];
        float brown = 0, low = 0;
        for (var index = -MixRate; index < rumble.Length; index++)
        {
            brown = brown * 0.996f + random.Next() * 0.06f;
            low += 0.04f * (brown - low);
            var hiss = cabin.Process(pink.Next(random.Next()));
            if (index < 0) continue;
            rumble[index] = low;
            interior[index] = hiss;
        }
        rumble = CrossfadeLoop(rumble, 1, frames, fade);
        interior = CrossfadeLoop(interior, 1, frames, fade);

        var output = new float[frames];
        for (var index = 0; index < frames; index++)
        {
            var phase = index / (double)frames;
            var sway = 1.0 + 0.08 * Math.Sin(2 * Math.PI * 2 * phase) + 0.04 * Math.Sin(2 * Math.PI * 5 * phase + 0.7);
            output[index] = (float)((rumble[index] * 1.2 + interior[index] * 0.35) * sway);
        }

        const double period = LoopSeconds / 8.0;
        for (var joint = 0; joint < 8; joint++)
        {
            var accent = 0.8 + 0.2 * Math.Cos(joint * 2.3);
            foreach (var (offset, weight) in new[] { (0.0, 1.0), (0.17, 0.8) })
            {
                var knock = new Noise((uint)(0x5EED_2000 + joint * 2 + (offset > 0 ? 1 : 0)));
                float smooth = 0;
                AddEvent(output, 0.3 + joint * period + offset, 0.12, (time, _) =>
                {
                    smooth += 0.25f * (knock.Next() - smooth);
                    var thump = Math.Sin(2 * Math.PI * (68 - 120 * time) * time);
                    return (thump * 0.7 + smooth * 0.5) * Math.Exp(-time * 38) * Math.Min(1, time * 400) * 0.12 * accent * weight;
                });
            }
        }
        return output;
    }

    // ---- Interface cues: soft desk and paper sounds, short and quiet ----

    private static AudioStreamWav CueStream(Cue cue)
    {
        if (Cues.TryGetValue(cue, out var ready)) return ready;
        var noise = new Noise(0xC0E0_0000u + (uint)cue);
        double previous = 0, band = 0;
        Func<double, double> voice = cue switch
        {
            // Paper travelling through a roller, then the short strike of the cutter.
            Cue.Print => time =>
            {
                band += .31 * (noise.Next() - band);
                previous += .07 * (band - previous);
                var feed = Math.Sin(Math.PI * Math.Min(1, time / .245));
                var roller = .24 + .12 * Math.Cos(Math.PI * 48 * time);
                var t = Math.Max(0, time - .23);
                var cut = (.25 * band + .10 * Math.Sin(2 * Math.PI * 178 * t))
                    * Math.Min(1, t * 850) * Math.Exp(-t * 58);
                return (band - previous) * feed * roller + cut;
            },
            // A mechanical latch followed by the two short resonances of a till.
            Cue.Till => time =>
            {
                var t = time - .042;
                var latch = noise.Next() * .15 * Math.Exp(-time * 120);
                if (t <= 0) return latch;
                return latch + Math.Min(t * 500, 1) * Math.Exp(-t * 22)
                    * (.065 * Math.Sin(2 * Math.PI * 1310 * t) + .032 * Math.Sin(2 * Math.PI * 1974 * t));
            },
            // A short double brush over cloth. Both strokes taper to silence.
            Cue.Cloth => time =>
            {
                var stroke = time < .09 ? time / .09 : (time - .09) / .16;
                band += .22 * (noise.Next() - band);
                previous += .065 * (band - previous);
                return (band - previous) * Math.Sin(Math.PI * stroke) * (time < .09 ? .26 : .4);
            },
            // Brief rubber stamp impact followed by the spring returning.
            Cue.Stamp => time =>
            {
                double t = time < .09 ? time : time - .09;
                band += .19 * (noise.Next() - band);
                double thump = Math.Sin(2 * Math.PI * (time < .09 ? 143 : 318) * t);
                return (.13 * thump + .24 * band) * Math.Exp(-t * 64) * Math.Min(t * 900, 1)
                    * (time < .09 ? 1 : .35);
            },
            // Pencil tap on card.
            Cue.Press => time =>
            {
                var white = noise.Next();
                var tick = white - previous;
                previous = white;
                return tick * Math.Exp(-time * 420) * 0.22 + Math.Sin(2 * Math.PI * 1320 * time) * Math.Exp(-time * 160) * 0.09;
            },
            // A slightly lower double tap for switches.
            Cue.Toggle => time =>
            {
                var second = time - 0.045;
                var tone = Math.Sin(2 * Math.PI * 980 * time) * Math.Exp(-time * 170)
                    + (second > 0 ? Math.Sin(2 * Math.PI * 1180 * second) * Math.Exp(-second * 170) : 0);
                return tone * 0.08;
            },
            // A dull knock: present, but clearly not an action.
            Cue.Unavailable => time => Math.Sin(2 * Math.PI * 240 * time) * Math.Exp(-time * 60) * Math.Min(1, time * 300) * 0.10,
            // Rubber stamp on a ticket: a low thump with a short pressed-paper body.
            Cue.Confirm => time =>
            {
                var white = noise.Next();
                band += 0.18 * (white - band);
                var thump = Math.Sin(2 * Math.PI * (110 - 140 * time) * time) * Math.Exp(-time * 28);
                return (thump * 0.32 + band * Math.Exp(-time * 55) * 0.55) * Math.Min(1, time * 600);
            },
            // A sheet slid back across the desk.
            Cue.Cancel => time =>
            {
                var white = noise.Next();
                band += 0.22 * (white - band);
                return band * Math.Sin(Math.PI * Math.Min(1, time / 0.11)) * 0.16;
            },
            // Page turn: a brightening rustle.
            _ => time =>
            {
                var white = noise.Next();
                var coefficient = 0.08 + 0.5 * Math.Min(1, time / 0.22);
                band += coefficient * (white - band);
                return band * Math.Sin(Math.PI * Math.Min(1, time / 0.24)) * 0.12;
            }
        };
        var seconds = cue switch { Cue.Print => .36, Cue.Confirm => 0.20, Cue.Cancel => 0.12, Cue.Page or Cue.Cloth or Cue.Stamp or Cue.Till => 0.25, Cue.Toggle => 0.12, _ => 0.08 };
        var frames = (int)(MixRate * seconds);
        var samples = new float[frames];
        for (var index = 0; index < frames; index++)
        {
            var time = index / (double)MixRate;
            var tail = Math.Min(1.0, (frames - index) / (MixRate * 0.006)); // no click at the end
            samples[index] = (float)(voice(time) * tail);
        }
        var stream = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = MixRate, Data = ToPcm16(samples, 1f)
        };
        Cues[cue] = stream;
        return stream;
    }

    // ---- Signal helpers ----

    private static float[] CrossfadeLoop(float[] source, int channels, int loopFrames, int fadeFrames)
    {
        var output = new float[loopFrames * channels];
        Array.Copy(source, output, output.Length);
        for (var frame = 0; frame < fadeFrames; frame++)
        {
            var angle = Math.PI / 2 * (frame + 0.5) / fadeFrames;
            var rise = (float)Math.Sin(angle);
            var fall = (float)Math.Cos(angle);
            for (var channel = 0; channel < channels; channel++)
            {
                var at = frame * channels + channel;
                output[at] = source[at] * rise + source[(loopFrames + frame) * channels + channel] * fall;
            }
        }
        return output;
    }

    // Adds a short event at a time on the loop; anything past the end wraps to the start.
    private static void AddEvent(float[] output, double at, double seconds, Func<double, int, double> voice)
    {
        var start = (int)(at * MixRate);
        var length = (int)(seconds * MixRate);
        for (var index = 0; index < length; index++)
            output[(start + index) % output.Length] += (float)voice(index / (double)MixRate, index);
    }

    private static Loop Encode(float[] samples, int channels, int rate, string source, double maxGain)
    {
        double sum = 0;
        var peak = 0f;
        foreach (var sample in samples)
        {
            sum += sample * (double)sample;
            peak = Math.Max(peak, Math.Abs(sample));
        }
        var rms = Math.Sqrt(sum / Math.Max(1, samples.Length));
        var gain = rms > 1e-6 ? Math.Min(maxGain, TargetRms / rms) : 1.0;
        if (peak * gain > 0.89) gain = 0.89 / peak;
        return new Loop(ToPcm16(samples, (float)gain), rate, channels == 2, samples.Length / channels, source, null);
    }

    private static byte[] ToPcm16(float[] samples, float gain)
    {
        var bytes = new byte[samples.Length * 2];
        for (var index = 0; index < samples.Length; index++)
        {
            var value = (short)Math.Clamp((int)Math.Round(samples[index] * gain * short.MaxValue), short.MinValue + 1, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(index * 2, 2), value);
        }
        return bytes;
    }

    // Deterministic xorshift noise in [-1, 1].
    private sealed class Noise
    {
        private uint _state;

        internal Noise(uint seed) => _state = seed == 0 ? 0x9E3779B9u : seed;

        internal float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state / (float)uint.MaxValue * 2f - 1f;
        }
    }

    // Paul Kellet's economy pink filter.
    private sealed class Pink
    {
        private float _b0, _b1, _b2;

        internal float Next(float white)
        {
            _b0 = 0.99765f * _b0 + white * 0.0990460f;
            _b1 = 0.96300f * _b1 + white * 0.2965164f;
            _b2 = 0.57000f * _b2 + white * 1.0526913f;
            return (_b0 + _b1 + _b2 + white * 0.1848f) * 0.2f;
        }
    }

    private sealed class Biquad
    {
        private readonly float _b0, _b1, _b2, _a1, _a2;
        private float _x1, _x2, _y1, _y2;

        private Biquad(double b0, double b1, double b2, double a0, double a1, double a2)
        {
            _b0 = (float)(b0 / a0);
            _b1 = (float)(b1 / a0);
            _b2 = (float)(b2 / a0);
            _a1 = (float)(a1 / a0);
            _a2 = (float)(a2 / a0);
        }

        // RBJ band-pass with constant 0 dB peak gain.
        internal static Biquad BandPass(double frequency, double q)
        {
            var omega = 2 * Math.PI * frequency / MixRate;
            var alpha = Math.Sin(omega) / (2 * q);
            return new Biquad(alpha, 0, -alpha, 1 + alpha, -2 * Math.Cos(omega), 1 - alpha);
        }

        internal float Process(float input)
        {
            var output = _b0 * input + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            _x2 = _x1;
            _x1 = input;
            _y2 = _y1;
            _y1 = output;
            return output;
        }
    }
}
