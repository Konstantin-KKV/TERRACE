using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum LetterEdition { FirstCopy, SecondCopy, Reply }

/// <summary>Correspondence with a fictional Berlin reading room. The original programme
/// stays with its host. The copy has no resale value or stadium attendance attached.</summary>
public sealed record ArchiveLetter(LetterEdition Edition, CommunityEventId Source, DateOnly On, EventId? Prior)
{
    public const string Evidence="BerezinaArchiveLetter", Site="novopolotsk-berlin", Room="Spree reading room";
    public static readonly StandCompact Home=StandCompact.Charters.Values.Single(c=>c.Slot==311);
    public static readonly ClubId Club=new(Guid.Parse("10000000-0000-0008-0003-00000000000b"));
    public static readonly CityId Berlin=new(Guid.Parse("72000000-0000-0008-0002-000000000002"));
    public static readonly CharacterId Editor=Home.Founder(3);
    public static readonly CharacterId Curator=new(Guid.Parse("7a180000-0000-0121-0000-000000000001"));
    public static readonly CharacterId Printer=new(Guid.Parse("7a180000-0000-0121-0000-000000000002"));
    public static readonly CharacterId Reader=new(Guid.Parse("7a180000-0000-0121-0000-000000000003"));

    public static Character Resident(CharacterId id)
    {
        var (name,born,skill)=id==Curator ? ("Nina Rudak",new DateOnly(1983,4,19),CharacterSkill.Mentorship)
            : id==Printer ? ("Ihar Savich",new DateOnly(1998,2,7),CharacterSkill.CulturalWork)
            : id==Reader ? ("Marta Klim",new DateOnly(2002,11,9),CharacterSkill.CommunityWork)
            : throw new ArgumentOutOfRangeException(nameof(id));
        return new(id,name,born,Club){Locality="Berlin",Provenance=DataProvenance.Fictional,Skills=[skill]};
    }

    public static CharacterId[] Introduced(LetterEdition edition)=>edition switch
    {
        LetterEdition.FirstCopy=>[Curator],
        LetterEdition.SecondCopy=>[Printer,Reader],
        _=>[]
    };

    // The branch can return a copy only after it has held its own paid evening.
    public static bool Qualifies(CommunityEvent e,DateOnly day,ArchiveLetter? previous,RegionalBranch? link)
    {
        if(e is not {Kind:CommunityEventKind.Culture,Scale:CommunityEventScale.Local,Cost:>0,
            Outcome:{Result:CommunityEventResult.Completed,CollectibleId:not null} held} ||
            held.Date!=e.EventDate || day.DayNumber-held.Date.DayNumber is <0 or >28 ||
            previous!=null && (e.ScheduledOn<previous.On || held.Date.DayNumber-previous.On.DayNumber<7)) return false;
        if(previous==null || previous.Edition==LetterEdition.FirstCopy)
            return e.OrganizationId==Home.Group && e.Locality=="Novopolotsk" && held.Participants.Contains(Editor);
        return previous.Edition==LetterEdition.SecondCopy && link is {SiteId:Site} &&
            e.OrganizationId==link.BranchOrganizationId && e.Locality=="Berlin" &&
            e.ScheduledOn>=link.FoundedOn && !(link.Split?.On<day) &&
            held.Participants.Contains(Curator) && (held.Participants.Contains(Printer) || held.Participants.Contains(Reader));
    }

    public HistoricalEvent Paper(CommunityEvent item)
    {
        var caption=Edition switch
        {
            LetterEdition.FirstCopy=>"Novopolotsk · Nina Rudak has filed a copy of the programme in Berlin.",
            LetterEdition.SecondCopy=>"Berlin · Ihar Savich and Marta Klim have offered to help Nina keep the collection.",
            _=>"Berlin · The readers returned a programme of their own to Novopolotsk."
        };
        var links=new List<Guid>{Home.Group.Value,Editor.Value,Curator.Value,Berlin.Value,
            item.OrganizationId.Value,Source.Value,item.Outcome!.HistoryId.Value,item.Outcome.CollectibleId!.Value.Value};
        if(Prior is { } prior) links.Add(prior.Value);
        if(Edition!=LetterEdition.FirstCopy) links.AddRange([Printer.Value,Reader.Value]);
        var signature=FormattableString.Invariant($"Letter/1/{Edition}/{On:yyyy-MM-dd}/")+string.Join("/",links);
        var key=new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(signature)).AsSpan(0,16)));
        return new(key,On,Evidence,caption,links)
        {
            RestrictedTo=Edition==LetterEdition.Reply ? [Home.Group,item.OrganizationId] : [Home.Group],
            Provenance=DataProvenance.Simulated
        };
    }
}

public sealed partial class WorldState
{
    public List<ArchiveLetter> ArchiveLetters {get;}=[];
    public RegionalBranch? OverseasRoom()=>ArchiveLetters.Count>=2 ?
        RegionalBranches.FirstOrDefault(b=>b.SiteId==ArchiveLetter.Site) : null;
}
