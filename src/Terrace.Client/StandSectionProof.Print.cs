using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;

public partial class StandSectionProof
{
    // Transparent leisurewear studies live only in the authorised local art path.
    // These are not member portraits. Cache a single dye job per recently used livery.
    private const string EndDigest = "F5C7DFAA8902DDA93280CB1AB8DFC0B9DBAD0837396A093CEEC3D3150D97C34C";
    private const string ExtraDigest = "E73405CFE9322D3DAF98DC8656B1DEF02297E3EA6C0D93B5C25016E07A9DDFB5";
    private static string StudyPath(string version)
    {
        var file = $"terrace-end-{version}.png";
        var path = Path.Combine(TerraceKitArt.LibraryRoot, "stadium", file);
        return !File.Exists(path) && OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://../../assets/illustrations/" + file) : path;
    }

    private sealed record PreparedStudy(int Height, byte[] Mips, long Milliseconds);
    private static readonly Dictionary<uint, Texture2D> EndLibrary = new();
    private static Task<PreparedStudy> _preparing;
    private static uint _preparingInk;
    private static bool _cleanupRegistered;

    // Only the two CPU images belonging to this work item are touched on the
    // worker. The scene tree, cache and texture upload stay on the main thread.
    // Keep at most one speculative job, even while switching groups rapidly.
    internal static void PrepareWorkshopPrint(Color ink)
    {
        if (!TerraceKitArt.Active || DisplayServer.GetName() == "headless") return;
        var dye = ink.ToRgba32();
        if (EndLibrary.ContainsKey(dye) || (_preparing != null && _preparingInk == dye)) return;
        RegisterPrintCleanup();
        var first = StudyPath("v1");
        var second = StudyPath("v2");
        // The temporary starting world can have different colours from a
        // loaded save. Serialise work and skip superseded colour requests.
        var previous = _preparing;
        System.Threading.Volatile.Write(ref _preparingInk, dye);
        if (OS.GetEnvironment("TERRACE_TRACE_BENCH") == "1") GD.Print($"STUDY queue={dye} ms={Time.GetTicksMsec()}");
        _preparing = Task.Run(async () =>
        {
            if (previous != null && !previous.IsCompleted)
                await Task.WhenAny(previous).ConfigureAwait(false);
            if (System.Threading.Volatile.Read(ref _preparingInk) != dye) return null;
            _ = AirData.Value;
            return PrepareStudy(first, second, ink);
        });
    }

    private static void RegisterPrintCleanup()
    {
        if (_cleanupRegistered || Engine.GetMainLoop() is not SceneTree tree) return;
        tree.Root.TreeExiting += ReleaseStudies;
        _cleanupRegistered = true;
    }

    private static void ReleaseStudies()
    {
        // Finish CPU work before the engine tears down the image decoder.
        FinishPreparation();
        EndLibrary.Clear();
        FallbackLibrary.Clear();
        _contact = null;
        _cleanupRegistered = false;
    }

    private static PreparedStudy FinishPreparation()
    {
        var job = _preparing;
        _preparing = null;
        try { return job?.GetAwaiter().GetResult(); }
        catch (Exception ex)
        {
            GD.PushWarning($"Audience preparation unavailable ({ex.GetType().Name})");
            return null;
        }
    }

    private static Texture2D EndPrint(Color ink)
    {
        if (!TerraceKitArt.Active) return null;
        var dye = ink.ToRgba32();
        if (EndLibrary.TryGetValue(dye, out var cached)) return cached;
        var started = Time.GetTicksUsec();
        if (OS.GetEnvironment("TERRACE_TRACE_BENCH") == "1") GD.Print($"STUDY draw={dye} ms={Time.GetTicksMsec()}");
        var prepared = _preparing != null && _preparingInk == dye
            ? FinishPreparation() : PrepareStudy(StudyPath("v1"), StudyPath("v2"), ink);
        if (prepared == null) return null;
        RegisterPrintCleanup();
        using var print = Image.CreateFromData(1536, prepared.Height, true, Image.Format.Rgba8, prepared.Mips);
        if (EndLibrary.Count >= 4) EndLibrary.Clear();
        var texture = EndLibrary[dye] = ImageTexture.CreateFromImage(print);
        if (OS.HasEnvironment("TERRACE_QA_TRACE_ART"))
        {
            GD.Print("TERRACE QA ART stadium/end-v1");
            if (prepared.Height > 1024) GD.Print("TERRACE QA ART stadium/end-v2");
        }
        if (OS.GetEnvironment("TERRACE_TRACE_BENCH") == "1")
            GD.Print($"STUDY prepare_ms={prepared.Milliseconds} visible_us={Time.GetTicksUsec()-started}");
        return texture;
    }

    private static byte[] DecodeSheet(string path, string digest)
    {
        if (TerraceKitArt.VerifiedBytes(path, digest) is not { } bytes) return null;
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != 1536 || image.GetHeight() != 1024)
            return null;
        image.Convert(Image.Format.Rgba8);
        return image.GetData();
    }

    // A single extra strip of spectator clothing shares the source silhouettes,
    // lighting and mip chain. Keep the four raised-arm and both pole poses
    // untouched. The red knit mask below also protects the original skin tones.
    private const int StreetRow = 2048, StreetHeight = 352;
    private static readonly int[] StreetPoses = { 12, 15, 16, 17, 21, 24, 26, 34 };
    private static readonly Color[] StreetInks =
    {
        new("35404b"), new("dfd1b3"), new("526454"), new("343b42"),
        new("354443"), new("6b5340"), new("434851"), new("2b3c51")
    };

    private static void CopyStreetRow(byte[] rgba)
    {
        const int stride = 1536 * 4;
        for (int slot = 0; slot < StreetPoses.Length; slot++)
        {
            int cell = StreetPoses[slot] - 12;
            int y = cell < 8 ? 0 : cell < 16 ? 349 : 697;
            int lines = cell < 8 ? 349 : cell < 16 ? 348 : 327;
            for (int line = 0; line < lines; line++)
                Buffer.BlockCopy(rgba, (1024 + y + line) * stride + cell % 8 * 192 * 4,
                    rgba, (StreetRow + line) * stride + slot * 192 * 4, 192 * 4);
        }
    }

    private static PreparedStudy PrepareStudy(string first, string second, Color ink)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var rgba = DecodeSheet(first, EndDigest);
        if (rgba == null) return null;
        if (DecodeSheet(second, ExtraDigest) is { } seasonal)
        {
            int start = rgba.Length;
            Array.Resize(ref rgba, start * 2 + StreetHeight * 1536 * 4);
            seasonal.CopyTo(rgba, start);
            // Remove the residual matte on this sheet before generating the
            // mip chain. A single texture permits interleaving both ranks.
            for (int i = start + 3; i < start * 2; i += 4)
                rgba[i] = (byte)(255f * Mathf.SmoothStep(114f, 207f, rgba[i]));
            CopyStreetRow(rgba);
        }
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] < 2) continue;
            float r = rgba[i], g = rgba[i + 1], b = rgba[i + 2];
            if (g > r * .60f || b < g * .9f) continue;
            float mask = Math.Clamp((r - Math.Max(g,b) - 22f) / 42f, 0, 1);
            var dye = i < StreetRow * 1536 * 4 ? ink : StreetInks[i / (192 * 4) % 8];
            // Preserve knit highlights, folds and cream stripes. No skin-tone mapping.
            rgba[i] = (byte)Mathf.Lerp(r, Math.Min(255f,r * dye.R * 1.28f + g * .48f),mask);
            rgba[i+1] = (byte)Mathf.Lerp(g, Math.Min(255f,r * dye.G * 1.28f + g * .48f),mask);
            rgba[i+2] = (byte)Mathf.Lerp(b, Math.Min(255f,r * dye.B * 1.28f + g * .48f),mask);
        }
        using var print = Image.CreateFromData(1536, rgba.Length / (1536 * 4), false, Image.Format.Rgba8, rgba);
        print.FixAlphaEdges();
        if (print.GenerateMipmaps() != Error.Ok) return null;
        return new PreparedStudy(print.GetHeight(), print.GetData(), watch.ElapsedMilliseconds);
    }
}
