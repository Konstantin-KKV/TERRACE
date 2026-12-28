using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateInvitationShields(WorldState w,int version)
    {
        var orders=w.InternationalPrograms.Where(p=>p.Shield!=null).ToArray();
        var count=orders.Length;
        var editions=w.Seasons.Where(s=>s.CompetitionId==InvitationShield.Competition).ToDictionary(s=>s.Id);
        if((count==0 && version==ShieldVersion) || (count>0 && version<ShieldVersion) ||
            editions.Count!=count || w.Transactions.Count(t=>t.Category==InvitationShield.Account)!=count ||
            w.History.Count(h=>h.Type==InvitationShield.Evidence)!=count)
            throw new InvalidDataException("Mismatched invitation shield, entry or payment count.");
        var used=new HashSet<SeasonId>();
        foreach(var p in orders)
        {
            var a=p.Shield!;
            var f=w.Fixtures.Single(g=>g.Id==p.FixtureId);
            if(a.Filed>w.CurrentDate || !used.Add(a.Qualifier) || !editions.Remove(a.Edition,out var season) ||
                InvitationShield.Place(w,p,f,a.Filed) is not {} prior || prior.Id!=a.Qualifier ||
                prior.CompletionHistoryId!=a.Table || a.Payment==Guid.Empty || a.Entry.Value==Guid.Empty ||
                a.Edition.Value==Guid.Empty)
                throw new InvalidDataException("Missing the eligible title or the entry window.");
            var model=a.Season(f,prior);
            var expected=a.Announcement(p,f);
            if(season.CompetitionName!=model.CompetitionName || season.Name!=model.Name ||
                !season.Participants.SequenceEqual(model.Participants) || !season.FixtureIds.SequenceEqual(model.FixtureIds) ||
                season.Provenance!=model.Provenance ||
                w.Transactions.Where(t=>t.Id==a.Payment).ToArray() is not [var charge] || charge!=a.Charge(p) ||
                w.History.Where(h=>h.Id==a.Entry).ToArray() is not [var entry] ||
                entry with {RelatedEntityIds=expected.RelatedEntityIds}!=expected ||
                !entry.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("The invitation differs from the signed match or payment.");
        }
    }
}
