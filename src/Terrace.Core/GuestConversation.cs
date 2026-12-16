using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>Evidence for a private two-hour conversation. Both stamps have already been checked on load.</summary>
public sealed record GuestConversation(PassportStamp Mine, PassportStamp Theirs, EventId? Source = null)
{
    public const string Evidence = "PrivateGuestConversation";
    public const int Days = 14;
    public const int Hours = 2;
    public Guid[] References()
    {
        Guid[] ids = [Mine.CharacterId.Value, Theirs.OrganizationId!.Value.Value, Theirs.CharacterId.Value,
            Mine.FixtureId.Value, Mine.HistoryId.Value, Theirs.HistoryId.Value];
        return Source.HasValue ? [.. ids, Source.Value.Value] : ids;
    }

    public EventId Receipt(DateOnly date)
    {
        var ids = string.Join("/", References().Select(x => x.ToString("N")));
        var key = FormattableString.Invariant($"terrace/guest-talk/1/{date.DayNumber}/{ids}");
        return new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)));
    }
}
