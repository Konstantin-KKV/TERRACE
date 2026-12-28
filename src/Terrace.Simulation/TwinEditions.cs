using Terrace.Core;

namespace Terrace.Simulation;

public sealed record EditionPitch(EditionDesk Home, EditionDesk Guest, DateOnly Booked, DateOnly On,
    string HomeName, string GuestName, decimal HomeCost, decimal GuestCost, PressLink Link, EventId? Previous,
    bool SharedAllowed, bool CanPay)
{
    public CoastReply? Reply {get;init;}
    public ColumnLetter? Column {get;init;}
    public EditorsReturn? Return {get;init;}
}

public sealed partial class CampaignSimulator
{
    // A letter can come from an existing foreign club, or from the printed
    // Northport directory. The latter is materialized only after the two desks agree.
    public IReadOnlyList<OrganizationId> EditionPartners(OrganizationId owner)
    {
        if(!IsPlayerControlled(owner) || _world.CountryOf(GetOrganization(owner).ClubId) is not { } here)
            return [];
        bool regional=_world.RegisterFor(GetOrganization(owner).ClubId)!=null;
        var candidates=_world.Organizations.Values.Where(o=>o.Id!=owner && !_world.IsDissolved(o.Id) &&
            (_world.RegisterFor(o.ClubId)!=null)==regional &&
            _world.CountryOf(o.ClubId) is { } there &&
            (there.Id!=here.Id || GateCollection.Contact(_world,owner,o.Id)!=null ||
             ColumnLetter.Source(_world,owner,o.Id,_world.CurrentDate)!=null ||
             _world.StandDebates.Count>0 && _world.TwinEditions.Exists(i=>i.Column!=null && i.Connects(owner,o.Id)))).Select(o=>o.Id).ToList();
        if(_world.CoastAgreements.Count!=0 && here.Id==PilotWorldGeography.DomesticCountry &&
            !_world.Organizations.ContainsKey(HarbourLease.Assembly) && !_world.Clubs.ContainsKey(HarbourLease.Northport))
            candidates.Add(HarbourLease.Assembly);
        return candidates.OrderByDescending(other=>_world.EditionsOf(owner,other).LastOrDefault()?.On)
            .ThenBy(id=>id.Value).ToList();
    }

    private EditionDesk? ChooseDesk(Organization group,OrganizationId other,PressLink link,DateOnly on,
        out string name,ColumnLetter? column=null)
    {
        var (roster,_)=CommunityVenueRoster(group,CommunityEventKind.Culture,on,CommunityEventScale.Local,
            _world.CurrentDate,out _);
        var members=roster.Where(id=>group.Members.ContainsKey(id)).ToArray();
        name=string.Empty;
        if(members.Length<2) return null;
        var restricted=new HashSet<CharacterId>();
        var report=PrintConcern.Report(_world,other,_world.CurrentDate);
        var objections=new HashSet<CharacterId>();
        bool KnowsReader(CharacterId id)=>_world.Relationships.Any(r=>r.From==id && r.Trust>0 &&
            _world.Organizations.TryGetValue(other,out var peer) &&
            peer.Members.TryGetValue(r.To,out var status) && WorldState.IsCurrentMember(status));
        var last=_world.LinkedCircuit==null ? null : AwayByline.LastReturn(_world,group.Id,_world.CurrentDate);
        int away=0;
        foreach(var id in members)
        {
            // A volunteer may refuse to share the masthead but still host a local reading.
            // No private opinion, name of dissenter or vote is surfaced by this calculation.
            if(id==_world.Career?.CharacterId) continue;
            // A personal correspondent can still vouch for a joint account. A
            // declaration of independence remains a separate reason to decline it.
            if(last!=null && last.LeftBehind.Contains(id) && !KnowsReader(id))
            {
                restricted.Add(id);
                away++;
            }
            // Public objections affect the credit line. A reader who knows
            // the other desk can vouch for it, even after a controversial issue.
            if(report!=null && OpenConcern(1,id) && !KnowsReader(id)) objections.Add(id);
            var concern=_world.CharacterBeliefs.FirstOrDefault(b=>b.CharacterId==id &&
                b.Dimension==BeliefDimension.SupporterIndependence)?.Value ?? 0;
            if(concern>=55 && (concern>=70 || link.Rhythm!=PressRhythm.InTouch))
                restricted.Add(id);
        }
        var editor=members.Where(id=>id!=_world.Career?.CharacterId && !restricted.Contains(id) &&
                (column==null || column.Author(_world,group.Id,id)) &&
                GetCharacter(id).Age(on)>=18 && !(GetCharacter(id).SteppedBackOn<=on))
            .OrderBy(id=>objections.Contains(id))
            .ThenByDescending(KnowsReader)
            .ThenByDescending(id=>GetCharacter(id).Skills.Contains(CharacterSkill.CulturalWork))
            .ThenBy(id=>id.Value).FirstOrDefault();
        if(editor==default) return null;
        name=GetCharacter(editor).Name;
        var rule=_world.Decision(group.Id) is {SettledPosition:PolicyPosition.For} vote ? vote.SettledHistoryId : null;
        restricted.UnionWith(objections);
        return new(group.Id,editor,default,members.Length,restricted.Count)
        {
            Reservation=away>0 ? new(last!.HistoryId,away) : null,
            Concern=report is { } print && (objections.Count>0 || rule!=null)
                ? new(print,objections.Count,rule) : null
        };
    }

    private CommunityEventPreview EditionPreview(Organization group,DateOnly date) =>
        CommunityPreviewFor(group,CommunityEventCatalog.Find(CommunityEventKind.Culture),CommunityEventScale.Local,
            date,[new(null,"Ordinary cash",null)]);

    public EditionPitch? EditionOffer(OrganizationId owner,OrganizationId partner) =>
        EditionPartners(owner).Contains(partner) ? ReadingPitch(owner,partner) : null;

    // The vote governs only future letters. The named contacts and the two
    // local events have their own receipts and cannot be undone by this vote.
    public LetterVote? PreviewLetterVote(OrganizationId owner,OrganizationId peer)
    {
        if (!IsPlayerControlled(owner) || _world.IsDissolved(owner) || _world.IsDissolved(peer) ||
            OpenLeadershipDecision(owner)!=null || !_world.Organizations.ContainsKey(peer) ||
            LetterAgenda.At(_world,owner,peer,_world.CurrentDate,_=>true) is not {} agenda) return null;
        var group=GetOrganization(owner);
        if (group.LeaderId is not {} chair || !IsEligibleLeader(group,chair)) return null;
        var voters=group.Governance==GovernanceKind.SingleLeader ? [chair] :
            Electorate(Politics(group)).Select(s=>s.Id).ToArray();
        if (voters.Length==0) return null;
        var last=_world.TwinEditions.Last(e=>e.Receipt==agenda.Last);
        var other=last.Home.Group==peer ? last.Home.Editor : last.Guest.Editor;
        var meeting=agenda.Question==LetterQuestion.Resume?
            _world.CommunityEvents.Single(e=>e.Outcome?.HistoryId==agenda.Source).Outcome:null;
        var today=_world.CurrentDate;
        var jobs=_world.CommunityEvents.Where(e=>e.Team!=null && Math.Abs(e.EventDate.DayNumber-today.DayNumber)<7)
            .SelectMany(e=>e.Team!.Jobs.Where(j=>e.Outcome==null || e.Outcome.Participants.Contains(j.Worker))
                .Select(j=>(Day:e.EventDate,Job:j))).ToLookup(j=>j.Job.Worker);
        var misses=PressLink.From(_world.EditionsOf(owner,peer),today).Missed;
        int contacts=0,occupied=0,concerns=0;
        bool Supports(CharacterId voter)
        {
            var tie=TieOf(voter,other);
            var friend=tie is {Known:true,Trust:>0};
            var busy=EventTeam.Load(jobs[voter],today,_world.ProgrammeHours(voter))>=4;
            if (friend) contacts++;
            if (busy) occupied++;
            if (meeting!=null)
                return !busy && (friend || meeting.Participants.Contains(voter) && tie is not {Known:true,Trust:<0});
            if (agenda.Question==LetterQuestion.PublicAppeal)
            {
                if (!OpenConcern(1,voter)) return false;
                concerns++;
                return !friend || busy;
            }
            if (busy || tie is {Known:true,Trust:<0}) return true;
            return !friend || misses>=2 && tie is not {Known:true,Trust:>=GovernancePolicy.RecommendationTrust};
        }
        int yes=voters.Count(Supports);
        return new(agenda,today,group.Governance,voters.Length,yes,contacts,occupied,concerns);
    }

    public LetterVote DecideLetters(LetterVote offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (PreviewLetterVote(offer.Agenda.Owner,offer.Agenda.Partner)!=offer)
            throw new InvalidOperationException("The readings or their electorate changed.");
        _world.LetterVotes.Add(offer);
        _world.History.Add(offer.Paper());
        return offer;
    }

    // The voluntary call between editors never takes over a regular exchange,
    // a response to a missed crossing or the autonomous July calendar.
    public EditionPitch? CorrespondentOffer(OrganizationId owner,OrganizationId partner)
    {
        if (!EditionPartners(owner).Contains(partner)) return null;
        return ReadingPitch(owner,partner) ?? ReadingPitch(owner,partner,true);
    }

    private EditionPitch? ReadingPitch(OrganizationId owner,OrganizationId partner,bool personalCall=false)
    {
        var group=GetOrganization(owner);
        var day=_world.CurrentDate;
        var history=_world.EditionsOf(owner,partner).ToArray();
        var link=PressLink.From(history,day);
        if(link.Pending || _world.SeriesClosedBy(owner,partner)!=null ||
            _world.RelationshipFacts.Any(f=>f.Kind==RelationshipFactKind.Grievance && f.IsOpen &&
            (f.From==owner && f.To==partner || f.From==partner && f.To==owner))) return null;
        var latest=history.LastOrDefault();
        CoastReply? reply=null;
        if(personalCall)
        {
            if (!link.Friends || link.Reopen is not {} next || next<=day ||
                latest is not {Result:ReadingResult.Exchanged} || day.DayNumber-latest.On.DayNumber<14) return null;
        }
        else if(link.Reopen>day)
        {
            reply=CoastReply.Source(_world,owner,partner,day,latest);
            if(reply==null || latest==null) return null;
            bool WillReply(CharacterId from, CharacterId to)=>_world.Relationships.Any(r=>
                r.From==from && r.To==to && r.IsKnown && r.Trust>0);
            if(!WillReply(latest.Home.Editor,latest.Guest.Editor) ||
                !WillReply(latest.Guest.Editor,latest.Home.Editor)) return null;
        }
        var other=this;
        if(!_world.Organizations.ContainsKey(partner))
        {
            if(partner!=HarbourLease.Assembly) return null;
            var catalogue=new WorldState(day,_world.RandomSeed);
            PilotWorldGeography.Populate(catalogue);
            PilotWorldGeography.InviteNorthport(catalogue);
            if(catalogue.Characters.Keys.Any(_world.Characters.ContainsKey)) return null;
            other=new CampaignSimulator(catalogue);
        }
        var peer=other.GetOrganization(partner);
        ColumnLetter? column=null;
        if (_world.CountryOf(group.ClubId) is { } country && other._world.CountryOf(peer.ClubId)?.Id==country.Id &&
            GateCollection.Contact(_world,owner,partner)==null)
        {
            column=ColumnLetter.Source(_world,owner,partner,day);
            if (column==null) return null;
        }
        var trust=_world.OrganizationRelationships.FirstOrDefault(r=>r.From==partner && r.To==owner)?.Trust ?? 0;
        if(trust < -20) return null;
        for(int d=link.Lead;d<=CommunityEventCatalog.MaximumPlanningDays && day.DayNumber<=DateOnly.MaxValue.DayNumber-d;d++)
        {
            var date=day.AddDays(d);
            if(CommunityCalendarReason(group,CommunityEventKind.Culture,date,link.Lead)!=null ||
                other.CommunityCalendarReason(peer,CommunityEventKind.Culture,date,link.Lead)!=null) continue;
            var a=ChooseDesk(group,partner,link,date,out var author,column);
            var b=other.ChooseDesk(peer,owner,link,date,out var correspondent,column);
            if(a==null || b==null) continue;
            if(reply!=null && date>=link.Reopen) return null;
            if(reply!=null && (a.Editor!=latest!.Home.Editor || b.Editor!=latest.Guest.Editor)) continue;
            EditorsReturn? call=null;
            if(personalCall)
            {
                if(date>=link.Reopen) return null;
                call=EditorsReturn.From(_world,history,a,b,day,date);
                if(call==null || TieOf(a.Editor,b.Editor) is not {Known:true,Trust:>0} ||
                    TieOf(b.Editor,a.Editor) is not {Known:true,Trust:>0}) continue;
            }
            var local=EditionPreview(group,date);
            var abroad=other.EditionPreview(peer,date);
            if(peer.Cash-abroad.Cost<other.ExchangeReserveThrough(peer,date)) return null;
            bool friends=column==null || column.Returning(_world,a,b) &&
                TieOf(a.Editor,b.Editor) is {Known:true,Trust:>0} && TieOf(b.Editor,a.Editor) is {Known:true,Trust:>0};
            bool shared=(call==null || call.Accord==EditorialAccord.Matching) && friends && trust>=0 && a.Concern?.Neutrality==null && b.Concern?.Neutrality==null &&
                a.SeparateOnly*2<a.Consulted && b.SeparateOnly*2<b.Consulted &&
                GateCollection.Joint(GateCollection.Contact(_world,owner,partner),link);
            return new(a,b,day,date,author,correspondent,local.Cost,abroad.Cost,link,
                latest?.Receipt,shared,group.Cash>=local.Cost){Reply=reply,Column=column,Return=call};
        }
        return null;
    }

    public TwinEdition PublishTogether(EditionPitch offer,PressCredit credit)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if(!Enum.IsDefined(credit) || !offer.CanPay || credit==PressCredit.Shared && !offer.SharedAllowed ||
            offer!=CorrespondentOffer(offer.Home.Group,offer.Guest.Group))
            throw new InvalidOperationException("Recheck both editors, budgets and available dates.");
        return CommitReadings(offer,credit,null);
    }

    private TwinEdition CommitReadings(EditionPitch offer,PressCredit credit,LetterOrigins? sources)
    {
        if(!_world.Organizations.ContainsKey(offer.Guest.Group)) PilotWorldGeography.InviteNorthport(_world);
        CommunityEvent Book(OrganizationId id)
        {
            var group=GetOrganization(id);
            var preview=EditionPreview(group,offer.On);
            return WriteCommunityEvent(group,CommunityEventScale.Local,preview,preview.Funding.Single(),null);
        }
        var local=Book(offer.Home.Group);
        var remote=Book(offer.Guest.Group);
        var edition=new TwinEdition(offer.Home with {Meeting=local.Id},offer.Guest with {Meeting=remote.Id},
            offer.Booked,offer.On,credit,new EventId(_world.NextDeterministicGuid()),offer.Previous){Origins=sources,Reply=offer.Reply,Column=offer.Column,Return=offer.Return};
        _world.History.Add(edition.Paper(local,remote,false));
        _world.TwinEditions.Add(edition);
        return edition;
    }

    private void DeliverEditions(DateOnly day)
    {
        int start=_world.TwinEditions.Count;
        while(start>0 && day.DayNumber-_world.TwinEditions[start-1].Booked.DayNumber<=CommunityEventCatalog.MaximumPlanningDays)
            start--;
        for(int i=start;i<_world.TwinEditions.Count;i++)
        {
            var edition=_world.TwinEditions[i];
            if(edition.On!=day || edition.Receipt!=null) continue;
            var home=_world.CommunityEvents.Single(e=>e.Id==edition.Home.Meeting);
            var guest=_world.CommunityEvents.Single(e=>e.Id==edition.Guest.Meeting);
            var result=TwinEdition.Assess(home,guest,edition.Home,edition.Guest);
            var receipt=new EventId(_world.NextDeterministicGuid());
            var printed=edition with {Result=result,Receipt=receipt};
            _world.TwinEditions[i]=printed;
            _world.History.Add(printed.Paper(home,guest,true));
            var a=GetOrganization(edition.Home.Group);
            var b=GetOrganization(edition.Guest.Group);
            if(result==ReadingResult.Exchanged)
            {
                int trust=edition.Credit==PressCredit.Shared ? 4 : 2;
                ShiftOrganizationRelationship(a,b,trust,2,3,receipt);
                ShiftOrganizationRelationship(b,a,trust,2,3,receipt);
                ShiftPersonalTie(edition.Home.Editor,edition.Guest.Editor,4,3,true);
                ShiftPersonalTie(edition.Guest.Editor,edition.Home.Editor,4,3,true);
            }
            else
            {
                int loss=edition.Credit==PressCredit.Shared ? -6 : -3;
                if(result!=ReadingResult.HomeMissed) ShiftOrganizationRelationship(a,b,0,0,loss,receipt);
                if(result!=ReadingResult.GuestMissed) ShiftOrganizationRelationship(b,a,0,0,loss,receipt);
            }
        }
    }
}
