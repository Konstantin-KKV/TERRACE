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

    private bool SelectIsolatedProfile()
    {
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

    private static async void CheckExport(SceneTree tree, Button command, bool resume)
    {
        try
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!command.IsVisibleInTree() || command.Disabled) throw new InvalidOperationException("Startup action unavailable.");
            command.EmitSignal(BaseButton.SignalName.Pressed);
            await tree.ToSignal(tree, SceneTree.SignalName.SceneChanged);
            var scene = (MainScene)tree.CurrentScene;
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            scene.CheckExportCampaign(resume);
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
    internal void CheckExportCampaign(bool resume)
    {
        var opening = new DateOnly(2026, 7, 1);
        if (_saveSlot != 1 || _pendingCampaign != null || _world.CurrentDate != opening.AddDays(resume ? 1 : 0))
            throw new InvalidOperationException("Unexpected launch date or slot.");
        if (!resume)
        {
            if (Godot.FileAccess.FileExists(SavePath)) throw new InvalidOperationException("Slot already occupied.");
            AdvanceTime(1);
            SaveCampaign();
        }
        var digest = Godot.FileAccess.GetSha256(SavePath);
        if (_world.CurrentDate != opening.AddDays(1) || digest.Length != 64 ||
            resume && digest != OS.GetEnvironment("TERRACE_CHECK_DIGEST"))
            throw new InvalidOperationException("Day, save or resume changed.");
        GD.Print($"EXPORTED CAMPAIGN {_world.CurrentDate:yyyy-MM-dd} bytes_sha256={digest}");
    }
}
