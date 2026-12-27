namespace Terrace.Core;

/// <summary>A one-off two-colour print made at the venue. The same workshop cells
/// drive the ink budget, preview and archive. No resale rights are created.</summary>
public static class FestivalPress
{
    public const int Width=10, Height=5;

    public static bool Valid(bool required,ArtMotif? cut) =>
        required ? cut is { } shape && Enum.IsDefined(shape) : cut==null;

    public static IReadOnlyList<string> Plate(ArtMotif cut,bool organizer)
    {
        var paper=new DesignElement(DesignElementKind.Shape,0,0,Height,Width,DesignColour.White,DesignMaterial.Paper)
            { Shape=DesignShape.Rectangle };
        var mark=paper with { Colour=organizer ? DesignColour.Red : DesignColour.Blue };
        mark=cut switch
        {
            ArtMotif.Block => mark with { Column=1,Width=8 },
            ArtMotif.Band => mark with { Row=2,Height=2 },
            ArtMotif.Checks => mark with { TransparencyPercent=50 },
            ArtMotif.Wedge => mark with { Shape=DesignShape.Triangle },
            _ => throw new ArgumentOutOfRangeException(nameof(cut))
        };
        return StandDesignGeometry.Pattern(Height,Width,[paper,mark]);
    }

    // Only the visiting organizer carries an ink ration across the border.
    public static int Target(InternationalProgram programme) =>
        programme.Kind==InternationalProgramKind.VisitAbroad ? 24 : 34;

    public static int Coverage(ArtMotif cut) => Plate(cut,true).Sum(row=>row.Count(c=>c=='R'));

    public static int Score(InternationalProgram p,ArtMotif cut,int practice,bool distinct)
    {
        int fit=Math.Max(0,55-2*Math.Abs(Coverage(cut)-Target(p)));
        int craft=cut switch
        {
            ArtMotif.Checks=>13+6*Math.Clamp(practice,0,2),
            ArtMotif.Wedge=>15+5*Math.Clamp(practice,0,2),
            _=>25
        };
        return fit+craft+(distinct ? 20 : 0);
    }

    // A guest without an explicit reply brings the simplest cut closest to
    // the brief. The choice is fixed before scoring, never read from the rival.
    public static ArtMotif HouseCut(InternationalProgram p) =>
        p.Kind==InternationalProgramKind.VisitAbroad ? ArtMotif.Band : ArtMotif.Block;

    public static (CharacterId[] People,EventId[] Practice) Select(
        WorldState world,OrganizationId group,DateOnly day,IEnumerable<CharacterId> eligible,CharacterId? prepared=null)
    {
        var dates=new List<(DateOnly Day,EventId Source,IReadOnlyList<CharacterId> People)>();
        bool Recent(DateOnly date)=>day.DayNumber-date.DayNumber is >0 and <=365;
        foreach (var entry in world.CommunityEvents)
            if (entry.OrganizationId==group && entry.Kind==CommunityEventKind.Culture &&
                entry.Outcome is { Result:CommunityEventResult.Completed } done && Recent(done.Date))
                dates.Add((done.Date,done.HistoryId,done.Participants));
        foreach (var project in world.Choreographies)
            if ((project.OrganizationId==group || project.Partner?.OrganizationId==group) &&
                project.Outcome is { Result:ChoreographyResult.Complete } shown && Recent(shown.ResolvedOn))
                dates.Add((shown.ResolvedOn,shown.HistoryId,
                    project.OrganizationId==group ? shown.OrganizerParticipants : shown.PartnerParticipants));
        // A later volunteer lesson can build on a previous public print.
        // Only that earlier public contest is cited, never the private letter.
        if (world.Career is { PrintLetters:{ } mail } career)
            foreach (var reply in mail.Where(r=>Recent(r.On)))
            {
                var student=reply.Student(career.CharacterId);
                if (world.InternationalPrograms.Any(p=>p.FixtureId==reply.Fixture &&
                    p.Festival?.Result is { } result && (p.OrganizerId==group && result.Hosts.Contains(student) ||
                    p.PartnerId==group && result.Guests.Contains(student))))
                    dates.Add((reply.On,reply.Contest,[student]));
            }
        var days=dates.OrderByDescending(date=>date.Day).ThenBy(date=>date.Source.Value).ToArray();
        // One person can compete. A large roster cannot pool practice or turn a
        // paid but unstaffed meeting into an experienced printer.
        // Among equally practiced printers, give the next outing to someone
        // with fewer completed turns. Count only older meetings for replay.
        var prior=world.InternationalPrograms.Where(p=>p.Outcome?.On<day &&
                p.Festival is { Kind:FestivalKind.PrintDuel, Result.State:FestivalState.Held } &&
                (p.OrganizerId==group || p.PartnerId==group))
            .SelectMany(p=>p.OrganizerId==group ? p.Festival!.Result!.Hosts : p.Festival!.Result!.Guests)
            .ToLookup(id=>id);
        var author=eligible.Select(id=>(Id:id,Proof:days.Where(d=>d.People.Contains(id))
            .DistinctBy(d=>d.Day).Take(2).Select(d=>d.Source).ToArray()))
            .OrderByDescending(entry=>entry.Id==prepared).ThenByDescending(entry=>entry.Proof.Length)
            .ThenBy(entry=>prior[entry.Id].Count()).ThenByDescending(entry=>entry.Id.Value).Take(1).ToArray();
        return author.Length==0 ? ([],[]) : ([author[0].Id],author[0].Proof);
    }
}
