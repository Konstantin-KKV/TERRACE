using System.Text.Json;
using Terrace.Core;

namespace Terrace.Persistence;

public sealed record CampaignSaveSummary(DateOnly Date, int FormatVersion, string? Organization, string? Supporter)
{
    // Optional sidecar data only. Older slots can be shown without loading the complete world.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Modified { get; init; }
    public CampaignFixtureSummary? NextMatch { get; init; }
    public string? Location { get; init; }
}

public sealed record CampaignFixtureSummary(DateOnly Date, string Home, string Away);

public sealed partial class JsonCampaignStore
{
    private sealed record SummarySidecar(long Length, long LastWriteTicks, CampaignSaveSummary Campaign);

    /// <summary>A bounded, optional description of a slot. The campaign JSON is still the authoritative save.</summary>
    public CampaignSaveSummary? ReadSummary(string path)
    {
        try
        {
            var campaign = new FileInfo(path);
            if (!campaign.Exists) return null;
            using var stream = File.OpenRead(path + ".summary");
            if (stream.Length is <= 0 or > 16_384) return null;
            var summary = JsonSerializer.Deserialize<SummarySidecar>(stream, Options);
            return summary?.Length == campaign.Length && summary.LastWriteTicks == campaign.LastWriteTimeUtc.Ticks
                ? summary.Campaign : null;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static CampaignSaveSummary DescribeSlot(WorldState world, int format, bool includeFixture)
    {
        var organization = world.SelectedOrganizationId is { } selected && world.Organizations.TryGetValue(selected, out var group)
            ? group : null;
        var next = !includeFixture || organization is null ? null : world.Fixtures
            .Where(f => f.Result is null && f.Date > world.CurrentDate && world.SupporterVenueOf(organization, f) is not null)
            .MinBy(f => (f.Date, f.Id.Value));
        CampaignFixtureSummary? match = next is not null && world.Clubs.TryGetValue(next.HomeClubId, out var home)
            && world.Clubs.TryGetValue(next.AwayClubId, out var away) ? new(next.Date, home.Name, away.Name) : null;
        var person = world.Career is { } career && world.Characters.TryGetValue(career.CharacterId, out var character)
            ? character : null;
        string? Locality(string? place, ClubId club) => place ?? world.Clubs.GetValueOrDefault(club)?.City;
        var location = world.Career is { IsPersonalMode: true } && person != null
            ? Locality(person.Locality, person.ClubAffinity)
            : organization == null ? null : Locality(organization.Locality, organization.ClubId);
        return new CampaignSaveSummary(world.CurrentDate, format, organization?.Name, person?.Name)
            { NextMatch = match, Location = location, Modified = world.Sandbox != null };
    }

    private static void TryWriteSummary(string path, long length, long lastWriteTicks, CampaignSaveSummary preview)
    {
        var summary = new SummarySidecar(length, lastWriteTicks, preview);
        try
        {
            File.WriteAllBytes(path + ".summary", JsonSerializer.SerializeToUtf8Bytes(summary, Options));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The committed campaign is playable if optional presentation data cannot be written.
        }
    }
}
