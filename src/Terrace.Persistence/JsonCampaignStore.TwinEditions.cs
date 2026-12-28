using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadLetterVotes(CampaignSnapshot snapshot, WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==LetterVote.Evidence).ToArray();
        if (snapshot.LetterVotes is not {Count:>0} votes)
        {
            if (papers.Length!=0 || snapshot.LetterVotes!=null || snapshot.FormatVersion==LetterVoteVersion)
                throw new InvalidDataException("A correspondence decision is missing.");
            return;
        }
        if (snapshot.FormatVersion<LetterVoteVersion || votes.Count!=papers.Length)
            throw new InvalidDataException("The correspondence register has lost its decisions.");
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(x=>x.Id,x=>x.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        int n=0;
        var agreements=world.TwinEditions.ToDictionary(e=>e.Agreement);
        foreach (var h in world.History)
        {
            if (agreements.TryGetValue(h.Id,out var booking) &&
                world.SeriesClosedBy(booking.Home.Group,booking.Guest.Group)!=null)
                throw new InvalidDataException("A new reading needs restored editorial consent.");
            if (h.Type!=LetterVote.Evidence) continue;
            var vote=votes[n++];
            int at=At(h.Id);
            if (vote?.Agenda is not {} a || !world.Organizations.ContainsKey(a.Owner) ||
                !world.Organizations.ContainsKey(a.Partner) || at<0 || vote.On!=h.Date || vote.On>world.CurrentDate ||
                !Enum.IsDefined(vote.Rule) || vote.Seats<1 || vote.Seats>world.Characters.Count ||
                vote.Busy<0 || vote.Busy>vote.Seats || vote.Contacts<0 || vote.Contacts>vote.Seats ||
                vote.Concerns<0 || vote.Concerns>vote.Seats ||
                (a.Question==LetterQuestion.PublicAppeal ? vote.For>vote.Concerns : vote.Concerns!=0) ||
                vote.For<0 || vote.For>vote.Seats || vote.Rule==GovernanceKind.SingleLeader && vote.Seats!=1 ||
                LetterAgenda.At(world,a.Owner,a.Partner,vote.On,id=>At(id)>=0 && At(id)<at)!=a)
                throw new InvalidDataException("The correspondence decision has lost its deadline, project or electorate.");
            var proof=vote.Paper();
            if (h.Id!=proof.Id || h.Description!=proof.Description || h.RestrictedTo==null ||
                !h.RestrictedTo.ToHashSet().SetEquals(proof.RestrictedTo!) ||
                !h.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("The correspondence minutes disagree with their receipt.");
            world.LetterVotes.Add(vote);
        }
    }

    private static void ValidatePrintConcerns(WorldState world,int version)
    {
        bool any=false;
        foreach(var issue in world.TwinEditions)
        foreach(var desk in new[]{issue.Home,issue.Guest})
        {
            if(desk.Concern is not { } note) continue;
            any=true;
            var press=desk.Group==issue.Home.Group ? issue.Guest.Group : issue.Home.Group;
            if(version<PrintConcernVersion || note.Readers<0 || note.Readers>desk.SeparateOnly ||
                note.Readers==0 && note.Neutrality==null || PrintConcern.Report(world,press,issue.Booked)!=note.Display ||
                note.Neutrality!=null && issue.Credit==PressCredit.Shared)
                throw new InvalidDataException("A desk needs a recent public appeal and compatible credit.");
            var decisions=world.PolicyDisputes.Where(q=>q.OrganizationId==desk.Group && TerraceMandate.IsPolicy(q) &&
                q.Status==PolicyDisputeStatus.Settled).ToDictionary(q=>q.SettledHistoryId!.Value);
            EventId? ban=null;
            foreach(var record in world.History)
            {
                if(record.Id==issue.Agreement) break;
                if(decisions.TryGetValue(record.Id,out var vote))
                    ban=vote.SettledPosition==PolicyPosition.For ? record.Id : null;
            }
            if(ban!=note.Neutrality)
                throw new InvalidDataException("The neutrality rule does not match the date of the two readings.");
        }
        if(!any && version==PrintConcernVersion) throw new InvalidDataException("Missing print response.");
    }

    private static void LoadTwinEditions(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type is TwinEdition.Opened or TwinEdition.Done or GateCollection.Record).ToArray();
        if(snapshot.TwinEditions is not {Count:>0} series)
        {
            if(papers.Length>0 || snapshot.FormatVersion is TwinEditionVersion or EditionNetworkVersion or AwayBylineVersion or GateCollectionVersion or CoastReplyVersion or ColumnLetterVersion or EditorsReturnVersion)
                throw new InvalidDataException("A paired reading is missing.");
            return;
        }
        if(snapshot.FormatVersion<TwinEditionVersion) throw new InvalidDataException("Unexpected paired readings.");
        var index=IndexFor(world);
        if(snapshot.FormatVersion==EditorsReturnVersion && !series.Any(i=>i?.Return!=null))
            throw new InvalidDataException("A short-notice invitation is missing.");
        if(snapshot.FormatVersion==ColumnLetterVersion && !series.Any(i=>i?.Column!=null))
            throw new InvalidDataException("A city reading has no byline.");
        if(snapshot.FormatVersion==CoastReplyVersion && !series.Any(i=>i?.Reply!=null))
            throw new InvalidDataException("A coastal reply is missing.");
        if(snapshot.FormatVersion==EditionNetworkVersion && !series.Any(i=>i?.Origins!=null))
            throw new InvalidDataException("The circuit's letters have no sources.");
        if(snapshot.FormatVersion==AwayBylineVersion &&
            !series.Any(i=>i?.Home?.Reservation!=null || i?.Guest?.Reservation!=null))
            throw new InvalidDataException("A linked away byline is missing.");
        var sent=new HashSet<(OrganizationId,int)>();
        var attended=world.MatchdayPlans.Where(p=>p.Outcome!=null).ToLookup(p=>p.Outcome!.HistoryId);
        bool Proof(EventId source,EditionDesk desk,DateOnly booked) =>
            sent.Add((desk.Group,booked.Year)) && attended[source].Count()==1 &&
            attended[source].Single() is {Outcome:{ } day} plan && plan.OrganizationId==desk.Group &&
            TwinEdition.Recent(day.ResolvedOn,booked) && day.Attendees.Contains(desk.Editor) &&
            index.History[source].Any(h=>h.Type=="MatchdayOutcome" && h.Date==day.ResolvedOn && h.RelatedEntityIds.Contains(plan.FixtureId.Value));
        var used=new HashSet<CommunityEventId>();
        var checkedIds=new HashSet<EventId>();
        var calendar=world.CommunityEvents.ToDictionary(e=>e.Id);
        void Check(HistoricalEvent proof)
        {
            if(proof.Id.Value==Guid.Empty || !checkedIds.Add(proof.Id) || index.History[proof.Id].Count()!=1 ||
                index.History[proof.Id].Single() is not {RestrictedTo:{ } readers} actual ||
                actual.Date!=proof.Date || actual.Description!=proof.Description || actual.Type!=proof.Type ||
                actual.Provenance!=proof.Provenance || !readers.SequenceEqual(proof.RestrictedTo!) ||
                !actual.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Inconsistent two-desk record or visibility.");
        }
        CommunityEvent Meeting(EditionDesk desk,TwinEdition issue)
        {
            if(!world.Organizations.ContainsKey(desk.Group) || !used.Add(desk.Meeting) ||
                !calendar.TryGetValue(desk.Meeting,out var item) || item.OrganizationId!=desk.Group ||
                item.Kind!=CommunityEventKind.Culture || item.Scale!=CommunityEventScale.Local ||
                item.FundId!=null || item.ScheduledOn!=issue.Booked || item.EventDate!=issue.On ||
                item.Cost!=FleetbogenPress.MeetingPrice(FleetbogenPress.Terms(world,desk.Group,item.Kind,item.Scale,
                    issue.Booked,issue.On)) ||
                item.RequiredParticipants!=2 || !world.Characters.TryGetValue(desk.Editor,out var editor) ||
                editor.Age(issue.On)<18 || desk.Consulted<2 || desk.Consulted>world.Characters.Count ||
                desk.SeparateOnly<0 || desk.SeparateOnly>desk.Consulted ||
                desk.SeparateOnly==desk.Consulted && desk.Concern is not {Readers:>0} ||
                issue.Credit==PressCredit.Shared && desk.SeparateOnly*2>=desk.Consulted ||
                index.Transactions[item.TransactionId].Count()!=1 ||
                !index.Transactions[item.TransactionId].Any(t=>t.Category=="Community event" && t.Destination==item.Name &&
                    t.Amount==-item.Cost && t.Source==desk.Group.Value.ToString() && t.Date==issue.Booked) ||
                !index.History[item.SchedulingHistoryId].Any(h=>h.Date==issue.Booked &&
                    h.RelatedEntityIds.Contains(item.Id.Value) && h.RelatedEntityIds.Contains(item.TransactionId)) ||
                item.Outcome is { } result && !index.History[result.HistoryId].Any(h=>h.Date==issue.On &&
                    h.Type=="CommunityEventResolved" && h.RelatedEntityIds.Contains(item.Id.Value)))
                throw new InvalidDataException("A local reading needs its own editor, vote, meeting and payment.");
            if(desk.Reservation is { } concern &&
                (snapshot.FormatVersion<AwayBylineVersion || world.LinkedCircuit==null ||
                 AwayByline.LastReturn(world,desk.Group,issue.Booked) is not { } last ||
                 last.HistoryId!=concern.Matchday || concern.Readers<1 || concern.Readers>last.LeftBehind.Count ||
                 concern.Readers>desk.SeparateOnly || attended[concern.Matchday].Count()!=1 ||
                 !index.History[concern.Matchday].Any(h=>h.Type=="MatchdayOutcome" && h.Date==last.ResolvedOn &&
                     h.RelatedEntityIds.Contains(attended[concern.Matchday].Single().FixtureId.Value))))
                throw new InvalidDataException("The away readers need their own recent trip and a compatible tally.");
            return item;
        }
        bool localPair=false;
        foreach(var issue in series)
        {
            if(issue?.Home==null || issue.Guest==null || issue.Home.Editor==issue.Guest.Editor ||
                issue.Booked>world.CurrentDate || !Enum.IsDefined(issue.Credit) ||
                world.TwinEditions.LastOrDefault()?.Booked>issue.Booked)
                throw new InvalidDataException("Invalid pair of desks.");
            var home=Meeting(issue.Home,issue);
            var guest=Meeting(issue.Guest,issue);
            var previous=world.EditionsOf(issue.Home.Group,issue.Guest.Group).ToArray();
            var link=PressLink.From(previous,issue.Booked);
            if(issue.Return is {} call && (snapshot.FormatVersion<EditorsReturnVersion ||
                issue.Reply!=null || issue.Column!=null || issue.Origins!=null ||
                issue.Credit==PressCredit.Shared && call.Accord!=EditorialAccord.Matching ||
                EditorsReturn.From(world,previous,issue.Home,issue.Guest,issue.Booked,issue.On,issue.Agreement)!=call))
                throw new InvalidDataException("Check both earlier deliveries, editors, dates and adopted editorial rules.");
            if(issue.Reply is {} reply && (snapshot.FormatVersion<CoastReplyVersion ||
                issue.Origins!=null || previous.LastOrDefault() is not {} prior ||
                issue.Home.Editor!=prior.Home.Editor || issue.Guest.Editor!=prior.Guest.Editor ||
                link.Reopen is not {} reopen || issue.On>=reopen ||
                CoastReply.Source(world,issue.Home.Group,issue.Guest.Group,issue.Booked,prior)!=reply))
                throw new InvalidDataException("An early reply requires a prior exchange and a missed crossing under the original notice.");
            var pairType=GateCollection.Contact(world,issue.Home.Group,issue.Guest.Group);
            if(pairType!=null)
            {
                if(snapshot.FormatVersion<GateCollectionVersion || issue.Origins!=null ||
                    issue.Credit==PressCredit.Shared && !GateCollection.Joint(pairType,link))
                    throw new InvalidDataException("This local appeal needs two eligible signatories.");
                localPair=true;
            }
            if(issue.Column is { } column && (snapshot.FormatVersion<ColumnLetterVersion ||
                pairType!=null || issue.Reply!=null || issue.Origins!=null ||
                ColumnLetter.Source(world,issue.Home.Group,issue.Guest.Group,issue.Booked)!=column ||
                !column.Author(world,issue.Home.Group,issue.Home.Editor) ||
                !column.Author(world,issue.Guest.Group,issue.Guest.Editor) ||
                issue.Credit==PressCredit.Shared && !column.Returning(world,issue.Home,issue.Guest)))
                throw new InvalidDataException("Check the signed city account, returning authors and earlier reading.");
            if(world.CountryOf(world.Organizations[issue.Home.Group].ClubId) is not { } a ||
                world.CountryOf(world.Organizations[issue.Guest.Group].ClubId) is not { } b || (a.Id==b.Id)!=(pairType!=null || issue.Column!=null) ||
                issue.Previous!=previous.LastOrDefault()?.Receipt || link.Pending || issue.Reply==null && issue.Return==null && link.Reopen>issue.Booked ||
                issue.On.DayNumber-issue.Booked.DayNumber<link.Lead ||
                issue.On.DayNumber-issue.Booked.DayNumber>30)
                throw new InvalidDataException("The readings do not follow the two desks' calendar.");
            if(issue.Origins is { } pair && (world.LinkedCircuit==null || snapshot.FormatVersion<EditionNetworkVersion ||
                world.RegisterFor(world.Organizations[issue.Home.Group].ClubId)==null ||
                world.RegisterFor(world.Organizations[issue.Guest.Group].ClubId)==null ||
                issue.Booked is not {Month:7,Day:1} || !Proof(pair.Home,issue.Home,issue.Booked) ||
                !Proof(pair.Guest,issue.Guest,issue.Booked)))
                throw new InvalidDataException("An autonomous letter needs two recent eyewitness accounts.");
            Check(issue.Paper(home,guest,false));
            if(issue.On<=world.CurrentDate)
            {
                if(issue.Receipt==null || issue.Result!=TwinEdition.Assess(home,guest,issue.Home,issue.Guest))
                    throw new InvalidDataException("The editors did not deliver this edition.");
                Check(issue.Paper(home,guest,true));
            }
            else if(issue.Result!=ReadingResult.Pending || issue.Receipt!=null)
                throw new InvalidDataException("A future edition cannot have a receipt.");
            world.TwinEditions.Add(issue);
        }
        if(snapshot.FormatVersion==GateCollectionVersion && !localPair)
            throw new InvalidDataException("Missing local readings.");
        if(localPair)
            foreach(var drive in world.CommunityEvents)
                if(GateCollection.At(world,drive) is { } collection)
                {
                    if(drive.Outcome!.Impact<drive.Outcome.Participants.Count*4+collection.Parcels)
                        throw new InvalidDataException("The collection total omits the credited parcels.");
                    Check(collection.Paper(drive));
                }
        if(checkedIds.Count!=papers.Length) throw new InvalidDataException("Unattached paired reading.");
    }
}
