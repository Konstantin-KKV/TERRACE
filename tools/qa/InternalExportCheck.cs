// Compiled only by the internal test build. No path, scene or input is supplied
// by the caller. The two runs share a random profile exclusively for this check.
using System;
using System.IO;
using Godot;
using FileAccess = Godot.FileAccess;

public partial class StartScene
{
    private bool _exportCheck;
    private bool _resumeCheck;

    private static string _playtestProfile;
    private static string _playtestCase;

    // Private QA examples produced by the persistence tests. Reject changed
    // templates before creating a profile. No path is accepted from a tester.
    private static string ReviewDigest(string name) => name switch
    {
        "p9-01" => "1bf364fc4cc614941bbef079665cde7e736e5fc715942554d2b5dce7b994e7bc",
        "p9-02" => "14eff943c0515a4e5f6d5f95affe07c266a462a85b6d69b310ef7702e2b7d8b9",
        "p9-03" => "cfef7b4476a7fc3aede60a7230b93fc379f07dc2b857a1e1a3317d5461e71365",
        "p9-04" => "ce56e5d31c20e4e223258ea80f47df6df2ff4e3635e47eeaf2d653e033fa0a51",
        "p9-05" => "f24eb08ece3cc9f72b326e564ec4b0e271e8b99e8282e4e52e7e83aff6348d54",
        "p9-06" => "7e4ff5e7d32d2f0f2c738bfd6bb9b2c124a3e3ad246e89583e1abd5a3bd3ac5c",
        "p9-07" => "3c7c2dc0ae68b89b7100cdd52ebfc4ab5e0a504ef901dc731617d907a2f88248",
        "p9-08" => "5eef08f4360bd76a6060a6bd86916c4a3547f0080252c3fdd157010ea66f2a8d",
        "p9-09" => "1d2b0c382fe2fc66cb434a3422ca81afb4d70c75ba99e0da5c15cdf8536c26ae",
        "p9-10" => "786dd4cc56e672c617d3ffc196375bbe2d10a76624412c560a69cc1567c23496",
        "p9-11" => "d3d66dfde4f2bd70a7971b8a26dff2e20ed461e7a78a7d8f0430a428fafa1e4e",
        "p9-12" => "9f7cde515f25a0a18aab5b55375f996342f53a33dfde9e09b5731b47abcf3b57",
        _ => null
    };

    // Internal macOS build only. A case can only be one of the packaged examples.
    // Copy once per process. Returning to the menu must preserve the player's own branch.
    private bool SelectPlaytest()
    {
        try
        {
            var name = OS.GetEnvironment("TERRACE_PLAYTEST_CASE");
            var fresh = name == "p9-00";
            var pin = ReviewDigest(name);
            if (!fresh && pin == null && name is not ("01-trainee" or "02-mature" or "03-creative" or "04-title" or "05-away"
                or "06-veteran" or "07-specialist" or "08-anniversary" or "09-short" or "10-meadow" or "11-archive"))
                throw new InvalidOperationException("Unknown playtest case.");
            if (_playtestProfile != null) return true;
            var executable = Path.GetDirectoryName(OS.GetExecutablePath());
            var source = Path.GetFullPath(Path.Combine(executable, "..", "..", "..", "Scenarios", name + ".json"));
            if (!fresh && (!System.IO.File.Exists(source) || new FileInfo(source).LinkTarget != null ||
                new DirectoryInfo(Path.GetDirectoryName(source)).LinkTarget != null ||
                pin != null && FileAccess.GetSha256(source) != pin))
                throw new InvalidOperationException("Missing internal scenario.");
            var profile = "terrace-review-" + Guid.NewGuid().ToString("N");
            ProjectSettings.SetSetting("application/config/use_custom_user_dir", true);
            ProjectSettings.SetSetting("application/config/custom_user_dir_name", profile);
            ProjectSettings.SetSetting("application/config/custom_user_dir_name.terrace_local_art", profile);
            var file = ProjectSettings.GlobalizePath(MainScene.SavePath);
            var directory = Path.GetDirectoryName(file);
            if (Path.GetFileName(directory) != profile || Directory.Exists(directory))
                throw new InvalidOperationException("Expected a fresh review profile.");
            Directory.CreateDirectory(directory);
            if (!fresh)
            {
                System.IO.File.Copy(source, file, overwrite: false);
                if (FileAccess.GetSha256(file) != (pin ?? FileAccess.GetSha256(source)))
                    throw new InvalidOperationException("Review slot copy mismatch.");
            }
            _playtestProfile = profile;
            _playtestCase = name;
            GD.Print($"INTERNAL PLAYTEST {name} {(fresh ? "empty profile" : "copied to")} {directory}");
            _resumeCheck = !fresh;
            _exportCheck = OS.GetEnvironment("TERRACE_VERIFY_PLAYTEST") == "1";
            return true;
        }
        catch (Exception ex)
        {
            GD.PushError($"Internal scenario unavailable: {ex.Message}");
            GetTree().Quit(1);
            return false;
        }
    }

    private bool SelectIsolatedProfile()
    {
        if (OS.HasFeature("terrace_local_art") && OS.HasEnvironment("TERRACE_PLAYTEST_CASE")) return SelectPlaytest();
        if (!OS.HasFeature("terrace_local_art") || !OS.HasEnvironment("TERRACE_CHECK_PROFILE")) return true;
        var id = OS.GetEnvironment("TERRACE_CHECK_PROFILE");
        var expected = OS.GetEnvironment("TERRACE_CHECK_DIGEST");
        var profile = "terrace-internal-check-" + id;
        if (Guid.TryParseExact(id, "N", out _) && id == id.Trim())
        {
            ProjectSettings.SetSetting("application/config/use_custom_user_dir", true);
            ProjectSettings.SetSetting("application/config/custom_user_dir_name", profile);
            ProjectSettings.SetSetting("application/config/custom_user_dir_name.terrace_local_art", profile);
            var file = ProjectSettings.GlobalizePath(MainScene.SavePath);
            var directory = Path.GetDirectoryName(file);
            GD.Print($"EXPORTED profile matches={Path.GetFileName(directory) == profile} exists={Directory.Exists(directory)}");
            _resumeCheck = expected.Length > 0;
            if (Path.GetFileName(Path.GetDirectoryName(file)) == profile &&
                (_resumeCheck ? FileAccess.FileExists(file) && FileAccess.GetSha256(file) == expected
                              : !FileAccess.FileExists(file) && !Directory.Exists(directory)))
            {
                Directory.CreateDirectory(directory);
                _exportCheck = true;
                return true;
            }
        }
        GD.PushError("Refusing to use an existing, invalid or changed test profile.");
        GetTree().Quit(1);
        return false;
    }

    // Only the exported QA app can reach this path. Exercise routed Godot input
    // inside its window without operating the desktop or changing user settings.
    internal static void ActivateExportButton(SceneTree tree, Button button, bool pointer)
    {
        if (button == null || !button.IsVisibleInTree() || button.Disabled ||
            !tree.Root.GetVisibleRect().Encloses(button.GetGlobalRect()))
            throw new InvalidOperationException("Export control unavailable: " + button?.Name);
        var fired = false;
        void Observe() => fired = true;
        var name = button.Name;
        button.Pressed += Observe;
        try
        {
            if (pointer)
            {
                var point = button.GetGlobalRect().GetCenter();
                using var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point };
                tree.Root.PushInput(motion, true);
                foreach (var down in new[] { true, false })
                {
                    using var click = new InputEventMouseButton { Position = point, GlobalPosition = point,
                        ButtonIndex = MouseButton.Left, Pressed = down, ButtonMask = down ? MouseButtonMask.Left : 0 };
                    tree.Root.PushInput(click, true);
                }
            }
            else
            {
                if (!button.HasFocus()) throw new InvalidOperationException("Unexpected launch focus.");
                foreach (var down in new[] { true, false })
                {
                    using var key = new InputEventKey { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, Pressed = down };
                    tree.Root.PushInput(key, true);
                }
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(button)) button.Pressed -= Observe;
        }
        if (!fired) throw new InvalidOperationException("No routed press for " + name);
        GD.Print($"EXPORTED INPUT {(pointer ? "pointer" : "enter")} {name}");
    }

    private static void InventoryExport(string folder)
    {
        using var root = DirAccess.Open(folder) ?? throw new InvalidOperationException("Missing pack directory");
        root.IncludeHidden = true;
        foreach (var file in root.GetFiles())
        {
            var path = folder + file;
            var digest = FileAccess.GetSha256(path);
            if (digest.Length != 64) throw new InvalidOperationException("Cannot verify " + path);
            GD.Print($"EXPORTED PACK {digest} {path}");
        }
        foreach (var child in root.GetDirectories())
            if (child != "." && child != "..") InventoryExport(folder + child + "/");
    }

    private static async void CheckExport(SceneTree tree, Button command, bool resume)
    {
        try
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!command.IsVisibleInTree() || command.Disabled) throw new InvalidOperationException("Startup action unavailable.");
            var review = _playtestCase?.StartsWith("p9-", StringComparison.Ordinal) == true;
            var routed = (_playtestCase == null || review) && OS.GetEnvironment("TERRACE_QA_WINDOW") == "1";
            if (routed)
            {
                if (!review) InventoryExport("res://");
                for (int frames = 0; frames < 3; frames++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                ActivateExportButton(tree, command, false);
            }
            else command.EmitSignal(BaseButton.SignalName.Pressed);
            await tree.ToSignal(tree, SceneTree.SignalName.SceneChanged);
            var scene = (MainScene)tree.CurrentScene;
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (_playtestCase != null)
            {
                for (int frames = 0; frames < 1200 && !scene.PlaytestLoaded; frames++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                if (!scene.PlaytestLoaded) throw new InvalidOperationException("Scenario did not finish loading.");
                if (review && routed) await scene.CheckPrivateBranch(ReviewDigest(_playtestCase));
                GD.Print($"INTERNAL PLAYTEST PASS {_playtestCase} {scene.PlaytestDate}");
            }
            else
            {
                for (int frames = 0; frames < 600 && !scene.PlaytestLoaded; frames++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                if (!scene.PlaytestLoaded) throw new InvalidOperationException("The private profile did not load.");
                await scene.CheckExportCampaign(resume, routed);
            }
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = tree.Root.GetTexture().GetImage();
            var path = ProjectSettings.GlobalizePath(resume ? "user://reloaded.png" : "user://created.png");
            if (frame.GetWidth() < 1024 || frame.GetHeight() < 576 || frame.SavePng(path) != Error.Ok)
                throw new InvalidOperationException("No visible campaign frame.");
            GD.Print($"EXPORTED FRAME {path}");
            GD.Print(resume ? "EXPORTED RELOAD PASS" : "EXPORTED SAVE PASS");
            tree.Quit();
        }
        catch (Exception ex)
        {
            GD.PushError($"Internal campaign test failed: {ex.Message}");
            tree.Quit(1);
        }
    }
}

public partial class MainScene
{
    internal bool PlaytestLoaded => _saveSlot == 1 && _pendingCampaign == null && _world != null;
    internal string PlaytestDate => _world.CurrentDate.ToString("yyyy-MM-dd");
    internal async System.Threading.Tasks.Task CheckPrivateBranch(string pin)
    {
        if (pin == null ? _manualEdition != null || FileAccess.FileExists(SavePath) :
            _manualEdition == null || FileAccess.GetSha256(SavePath) != pin)
            throw new InvalidOperationException("The selected starting profile was not loaded.");
        var start = _world;
        var source = _manualEdition;
        var tree = GetTree();
        foreach (var name in new[] { "campaign-save-command", "campaign-load-command" })
        {
            for (int frames = 0; frames < 5; frames++)
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            StartScene.ActivateExportButton(tree, FindChild(name, true, false) as Button, true);
            if (ReferenceEquals(_manualEdition, source) || _manualEdition == null)
                throw new InvalidOperationException("Private manual save failed.");
        }
        for (int frames = 0; frames < 1200 && !PlaytestLoaded; frames++)
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        if (!PlaytestLoaded || ReferenceEquals(start, _world) || _world.CurrentDate != start.CurrentDate ||
            _world.SelectedOrganizationId != start.SelectedOrganizationId ||
            _world.Career?.IsPersonalMode != start.Career?.IsPersonalMode ||
            _world.History.Count != start.History.Count || _world.Transactions.Count != start.Transactions.Count)
            throw new InvalidOperationException("Private reload changed campaign identity or records.");
        GD.Print($"PRIVATE REOPEN {(_russian ? "ru" : "en")} personal={_world.Career?.IsPersonalMode == true} sha256={FileAccess.GetSha256(SavePath)}");
    }

    internal async System.Threading.Tasks.Task CheckExportCampaign(bool resume, bool routed)
    {
        var opening = new DateOnly(2026, 7, 1);
        if (_saveSlot != 1 || _pendingCampaign != null || _world.CurrentDate != opening.AddDays(resume ? 1 : 0))
            throw new InvalidOperationException("Unexpected launch date or slot.");
        if (!resume)
        {
            if (Godot.FileAccess.FileExists(SavePath)) throw new InvalidOperationException("Slot already occupied.");
            if (routed)
            {
                var tree = GetTree();
                foreach (var name in new[] { "campaign-advance-day", "campaign-save-command" })
                {
                    for (int frames = 0; frames < 4; frames++)
                        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    StartScene.ActivateExportButton(tree, FindChild(name, true, false) as Button, true);
                }
            }
            else
            {
                AdvanceTime(1);
                SaveCampaign();
            }
        }
        if (routed) GD.Print($"EXPORTED LOCALE {(_russian ? "ru" : "en")} kit={TerraceKitArt.Active}");
        var digest = Godot.FileAccess.GetSha256(SavePath);
        if (_world.CurrentDate != opening.AddDays(1) || digest.Length != 64 ||
            resume && digest != OS.GetEnvironment("TERRACE_CHECK_DIGEST"))
            throw new InvalidOperationException("Day, save or resume changed.");
        GD.Print($"EXPORTED CAMPAIGN {_world.CurrentDate:yyyy-MM-dd} bytes_sha256={digest}");
    }
}
