namespace Terrace.Core;

public enum FamilyRoots { Northport, Millhaven, Both }

// A younger reader may make an account part of her own family history.
// The witness is a teacher. No kinship, citizenship or affiliation is inferred.
public sealed record FamilyReading(FamilyRoots Roots,ClubId Follow,EventId Lesson,EventId Article,EventId Visit)
{
    public SelfDescription Apply(SelfDescription previous) => previous with
    {
        Cultures=Roots switch
        {
            FamilyRoots.Northport=>["Northport"],
            FamilyRoots.Millhaven=>["Millhaven"],
            FamilyRoots.Both=>["Northport","Millhaven"],
            _=>throw new ArgumentOutOfRangeException(nameof(Roots))
        },
        Belonging=Roots==FamilyRoots.Both ? LocalIdentity.Several : LocalIdentity.City,
        ShareCultures=false, SharePlace=false
    };

    public static FamilyReading? Preview(WorldState world,PersonalCareer career,SelfDescription previous,
        DateOnly day,FamilyRoots roots,ClubId follow,EventId visit)
    {
        if (career.CharacterId!=MillhavenArchive.Applicant || world.ArchiveRequest is not {} request ||
            previous.Cultures.Length!=0 || previous.Belonging!=LocalIdentity.Unspecified || previous.SharePlace ||
            !Enum.IsDefined(roots) || follow!=HarbourLease.Northport && follow!=InterruptedSeason.TownClub.Id ||
            world.Interruption is not {Reissued:not null} pause ||
            world.Characters[career.CharacterId].BirthDate<=pause.On) return null;
        var lesson=world.History.FirstOrDefault(e=>e.Type==ArchiveCustody.Taught && e.Date<=day &&
            e.RelatedEntityIds.ToArray() is [_,var branch,_,var teacher,var reader] &&
            branch==request.Branch.Value && teacher==PrintResidency.Guest.Value && reader==career.CharacterId.Value);
        if (lesson==null) return null;
        var match=follow==HarbourLease.Northport ? InterruptedSeason.First : InterruptedSeason.Second;
        var report=world.History.FirstOrDefault(e=>e.Type=="FixtureResult" && e.RelatedEntityIds.FirstOrDefault()==match.Value &&
            e.Date<world.Characters[career.CharacterId].BirthDate && e.RestrictedTo==null);
        return report==null ? null : new(roots,follow,lesson.Id,report.Id,visit);
    }
}
