using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCareerStanding(WorldState world)
    {
        var notes = world.History.Where(h => h.Type is RoomLease.Evidence or CareerAimEntry.Evidence).ToList();
        if (world.Career is { } c)
        {
            // Validate references and dates before applying the first changed Monday bill.
            bool Proof(string type,int option,DateOnly date,EventId id,string text)
            {
                if (id != c.PersonalNoteId(type,option,date) || date < c.StartedOn || date > world.CurrentDate
                    || IndexFor(world).History[id] is not [var record] || record.Date != date || record.Type != type
                    || record.Description != text || record.RestrictedTo is not { Count: 0 }
                    || !record.RelatedEntityIds.SequenceEqual([c.CharacterId.Value])) return false;
                return notes.Remove(record);
            }

            var prior = CareerAim.None;
            DateOnly? last = null;
            foreach (var aim in c.Aims ?? [])
            {
                if (aim == null || !Enum.IsDefined(aim.Aim) || prior == aim.Aim || last >= aim.On
                    || !Proof(CareerAimEntry.Evidence,(int)aim.Aim,aim.On,aim.Record,aim.Aim.ToString()))
                    throw new InvalidDataException("A personal ambition needs its original dated private record.");
                prior = aim.Aim;
                last = aim.On;
            }

            DateOnly? available = null;
            foreach (var lease in c.Leases ?? [])
            {
                if (lease == null || !Enum.IsDefined(lease.Kind) || c.FirstHouseholdBill is not { } first || first > lease.Signed
                    || DateOnly.MaxValue.DayNumber - lease.Signed.DayNumber < 7 * (RoomLease.Weeks + 1) || lease.First < available
                    || !Proof(RoomLease.Evidence,(int)lease.Kind,lease.Signed,lease.Record,lease.Kind.ToString()))
                    throw new InvalidDataException("An accommodation term is invalid or overlaps an earlier lease.");
                available = lease.End;
            }

            if (c.StandingVersion is not (null or 1) || c.StandingVersion == 1 && c.Reputation != c.Recognition(world).Total)
                throw new InvalidDataException("Recognition does not match the supporter's actual work.");
        }
        if (notes.Count != 0) throw new InvalidDataException("Orphaned private career notes.");
    }
}
