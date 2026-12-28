using Terrace.Core;

namespace Terrace.Persistence.Tests;

internal static class InvitationSaveChecks
{
    // Autonomy outside the selected club can now write a higher format.
    // Require that precise version, then replay an independent pre-letter
    // snapshot to keep testing the original lower version as well.
    internal static void Verify(WorldState original, WorldState restored, int actual, int prior,
        string path, JsonCampaignStore store)
    {
        var letters = original.History.Where(h => ClubInvitations.IsAnswer(h.Type)).ToArray();
        int expected = letters.Any(h => h.Type == ClubInvitations.FollowUp) ? 253 : letters.Length > 0 ? 252 : prior;
        Assert.Equal(expected, actual);
        Assert.Equal(letters.Select(h => h.Id), restored.History.Where(h => ClubInvitations.IsAnswer(h.Type)).Select(h => h.Id));
        Assert.Equal(original.Transactions.Select(t => (t.Id,t.Amount)), restored.Transactions.Select(t => (t.Id,t.Amount)));
        if (letters.Length == 0) return;

        // Only a private test copy is changed. The real campaign and the
        // live object used by the remaining assertions stay at their version.
        var old = store.Load(path);
        Assert.Equal(letters.Length, old.History.RemoveAll(h => ClubInvitations.IsAnswer(h.Type)));
        using var sandbox = new TemporarySlot();
        store.Save(old, sandbox.Path);
        var reopened = store.Load(sandbox.Path, out var times);
        Assert.Equal(prior, times.FormatVersion);
        Assert.Equal(old.History.Select(h => h.Id), reopened.History.Select(h => h.Id));
        Assert.Equal(old.MembershipCandidacies.Select(b => b.Id), reopened.MembershipCandidacies.Select(b => b.Id));
        Assert.Equal(old.Transactions.Select(t => (t.Id,t.Amount)), reopened.Transactions.Select(t => (t.Id,t.Amount)));
    }

    private sealed class TemporarySlot : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("terrace-formats-");
        public string Path => System.IO.Path.Combine(_root.FullName, "prior.json");
        public void Dispose() => _root.Delete(recursive: true);
    }
}
