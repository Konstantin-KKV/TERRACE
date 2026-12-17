using Terrace.Core;

namespace Terrace.Simulation;

// Statements volunteered for a fictional supporters' editorial meeting. These are
// independent positions on two uses of art, never a proxy for nationality or loyalty.
public enum PublicPerspective { Neutral, Opposition, Government, Independent }
public readonly record struct StandStatement(PublicPerspective Voice,int State,int Heritage)
{
    internal MotifPosition Respond(bool repeated,bool sharedWork) => Heritage switch
    {
        2 => MotifPosition.Back,
        1 => repeated ? MotifPosition.Explain : MotifPosition.Back,
        0 => repeated && !sharedWork ? MotifPosition.Remove : MotifPosition.Explain,
        -1 when sharedWork && !repeated => MotifPosition.Explain,
        _ => MotifPosition.Remove
    };
}

public sealed partial class CampaignSimulator
{
    // One cast per founding meeting, in its original roll order. A letter refers to
    // an authored statement, not an ideology-to-symbol conversion table.
    private static readonly IReadOnlyDictionary<CharacterId,StandStatement> EditorialRoll=OpeningStatements();
    private static Dictionary<CharacterId,StandStatement> OpeningStatements()
    {
        var lines=new Dictionary<char,StandStatement>
        {
            ['a']=new(PublicPerspective.Opposition,-2,2),
            ['b']=new(PublicPerspective.Government,2,-2),
            ['c']=new(PublicPerspective.Neutral,0,0),
            ['d']=new(PublicPerspective.Independent,1,1),
            ['e']=new(PublicPerspective.Independent,0,-1),
            ['f']=new(PublicPerspective.Government,2,1),
            ['g']=new(PublicPerspective.Opposition,0,-1),
            ['h']=new(PublicPerspective.Neutral,0,2),
            ['i']=new(PublicPerspective.Independent,-1,0),
            ['j']=new(PublicPerspective.Neutral,1,-1),
            ['k']=new(PublicPerspective.Opposition,0,1),
            ['l']=new(PublicPerspective.Government,0,0)
        };
        var meetings=new Dictionary<int,string>
        {
            [301]="ahci",[302]="jdkl",[303]="ghbf",[304]="hfck",
            [305]="abcd",[306]="adgc",[307]="beha",[308]="ihlf",
            [309]="jcbl",[310]="ckfd",[311]="kegi",[312]="lahd"
        };
        return StandCompact.Charters.Values.SelectMany(c=>meetings[c.Slot].Select((key,i)=>
            (Person:c.Founder(i),Statement:lines[key]))).ToDictionary(p=>p.Person,p=>p.Statement);
    }

    private StandStatement? Declaration(CharacterId voter) =>
        _world.Career?.CharacterId!=voter && EditorialRoll.TryGetValue(voter,out var view) ? view : null;

    // Current members only. A silent member is not a neutral member. Neither private
    // cover choices nor a prior NPC statement are published on the player's behalf.
    public IReadOnlyList<StandStatement> EditorialStatements(OrganizationId group) =>
        _world.Compact(group)==null ? [] : VotingMembers(GetOrganization(group)).Select(Declaration)
            .OfType<StandStatement>().ToArray();

    public static bool RepeatedPrint(StandDesignRevision cut)
    {
        var cells=StandDesignGeometry.Compose(cut.Rows,cut.Columns,cut.Layers);
        return cells.Cast<int>().Where(i=>i>=0 && cut.Layers[i].StencilId==SymbolRegistry.HeritageFlag)
            .Distinct().Skip(1).Any();
    }

    private HashSet<CharacterId> SharedEditors(OrganizationId group,IReadOnlySet<CharacterId> panel)
    {
        // Only a completed local session with another member still on the panel
        // counts. A friendship with a fellow editor can keep the memory alive.
        var authors=new HashSet<CharacterId>();
        foreach(var session in _world.CommunityEvents.Where(e=>e.OrganizationId==group &&
            e.Kind==CommunityEventKind.Culture && e.EventDate<=_world.CurrentDate &&
            e.Outcome?.Result==CommunityEventResult.Completed))
        {
            var crew=session.Outcome!.Participants.Where(panel.Contains).Distinct().ToArray();
            if(crew.Length<2) continue;
            if(_world.CurrentDate.DayNumber-session.EventDate.DayNumber<=90) authors.UnionWith(crew);
            else foreach(var id in crew)
                if(_world.Relationships.Any(t=>t.From==id && t.To!=id && crew.Contains(t.To) &&
                    t.Trust>=GovernancePolicy.RecommendationTrust)) authors.Add(id);
        }
        return authors;
    }
}
