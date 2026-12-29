using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private sealed record ArchivePlace(OrganizationId Owner, int Year, string Query, EventId? Record,
        int Page, int Row, double IndexScroll, int BookScroll, TimelineFilter Lens, bool Bookmarks);
    private sealed record ReceiptPaper(string Kind, string Title, string Facts)
    {
        /// <summary>The structured paper drawn under the cashbook receipt (MainScene.PaymentPapers.cs); null keeps the plain facts.</summary>
        public PaymentPaperSheet Form { get; init; }
    }
    private sealed record ArchiveSource(OrganizationId Owner, EventId Record, Guid? MuseumObject, Guid? Payment, double ListScroll, int BookScroll);
    private ArchivePlace _archiveReturnPlace;
    private ArchiveSource _archiveSource;
    private ArchivePlace _paymentBookmark;
    private ArchivePlace _workspaceArchivePlace;
    private Button _paymentReturn;
    private Guid? _selectedReceiptTransaction;
    private Button _archiveSourceReturn;
    private Label _receiptTitle, _receiptFacts, _archiveReceiptTitle, _archiveReceiptFacts;
    private Button _archiveIndexReturn;
    private Control _cashMovementsBinding;
    private HBoxContainer _archiveDesk;

    private Control _archiveSourceCover;
    private Label _archiveSlipDate;
    private VBoxContainer _archivePaymentLinks;

    private VBoxContainer BuildArchiveSourceTray(HBoxContainer desk, VBoxContainer reader)
    {
        var sources = DocumentSurface(reader, "archive_folder", new Color("dcd2b9"), .93f, 13, 10);
        var cover = _archiveSourceCover = sources.GetParent<Control>();
        var document = reader.GetParent<Control>();
        cover.Name = "archive-cross-references";
        var tabs = Columns(sources);
        var heading = BoldLabel(tabs, _russian ? "СВЯЗАННЫЕ МАТЕРИАЛЫ" : "RELATED PAPERS", 16, Burgundy);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _archiveSlipDate = BoldLabel(tabs, "", 16, Ink);
        _archiveSlipDate.AutowrapMode = TextServer.AutowrapMode.Off;
        Rule(sources, RuleInk, 1);
        _archivePaymentLinks = new VBoxContainer { Name = "archive-payment-links" };
        sources.AddChild(_archivePaymentLinks);
        void Arrange()
        {
            if (!IsInstanceValid(desk) || !desk.IsInsideTree() || !IsInstanceValid(cover)) return;
            var wide = GetWindow().Size.X >= 1550 * GetWindow().ContentScaleFactor;
            var parent = wide ? (Container)desk : reader;
            if (cover.GetParent() != parent) cover.Reparent(parent, false);
            document.SizeFlagsStretchRatio = wide ? 2.05f : 1.6f;
        }
        desk.Resized += Arrange;
        Callable.From(Arrange).CallDeferred();
        return sources;
    }

    // A programme is identified by its acquisition, never by title or list
    // position. Only follow a receipt that belongs to the current observer.
    private SupporterCollectible ArchiveObject(VisibleHistoryEntry entry, OrganizationId owner)
    {
        if (entry.Type == "CommunityCollectibleAcquired")
            return _world.Collectibles.FirstOrDefault(c => c.OwnerId == owner && c.HistoryId == entry.Id);
        if (entry.Type is not (ArchiveCustody.Found or ArchiveCustody.Paid or ArchiveCustody.Taught or ArchiveCustody.Lost))
            return null;
        var record = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(owner) == true);
        if (record == null) return null;
        if (record.Type != ArchiveCustody.Found)
        {
            var offer = _world.TriggeredEvents.FirstOrDefault(e => e.OrganizationId == owner &&
                e.DefinitionId == ArchiveCustody.Key && e.Id.Value == record.RelatedEntityIds.FirstOrDefault());
            if (offer == null || offer.TriggeringHistoryId.Value != record.RelatedEntityIds.ElementAtOrDefault(2)) return null;
            record = _world.History.FirstOrDefault(h => h.Id == offer.TriggeringHistoryId && h.Type == ArchiveCustody.Found &&
                h.RestrictedTo?.Contains(owner) == true);
        }
        if (record == null || record.RelatedEntityIds.FirstOrDefault() != owner.Value) return null;
        var original = record.RelatedEntityIds.ElementAtOrDefault(1);
        return _world.Collectibles.FirstOrDefault(c => c.Id.Value == original && c.OwnerId == owner);
    }

    private async void InspectArchiveOriginal(SupporterCollectible original)
    {
        if (GetSelectedOrganization().Id != original.OwnerId) return;
        OpenMuseumCollectible(original.Id);
        // Wait for the shelf and the detail columns to settle. Never pull the
        // reader back if they have already picked another item or left the room.
        for (var frame = 0; frame < 3; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInsideTree() || _museumSelection != original.Id.Value || !_museumTitle.IsVisibleInTree()) return;
        }
        FocusIntakeTarget(_museumTitle);
        _campaignScroll.ScrollVertical += Mathf.RoundToInt(_museumTitle.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y) - 40;
    }

    private void ListArchivePaymentSources(VisibleHistoryEntry entry)
    {
        ClearChildren(_archivePaymentLinks);
        if (entry is null) { _archiveSourceCover.Hide(); return; }
        if (PrintedLetter(entry) is { } letter) OfficialSources(letter);
        void Cite(EventId record,string key,string text)
        {
            if(_archiveEntries.Any(h=>h.Id==record))
                SeasonLink(_archivePaymentLinks,text,key,()=>OpenArchiveRecord(record));
        }
        PortSources(entry,Cite);
        if (entry.Type == MotifReview.Evidence &&
            _world.MotifReviews.Find(v => v.Reprint != null && v.Entry().Id == entry.Id) is { Reprint: { } work } vote &&
            vote.Owner == GetSelectedOrganization().Id)
        {
            void Performance(EventId id, string key, string label)
            {
                if (_world.Choreographies.Find(c => c.OrganizationId == vote.Owner &&
                        c.Outcome?.HistoryId == id)?.Outcome is { } display)
                    Cite(id, key, MatchDate(display.ResolvedOn) + " · " + label);
            }
            Performance(work.Earlier, "archive-plate-earlier", BiographyText("Earlier display", "Первый показ"));
            Performance(work.Explained, "archive-plate-programme", BiographyText("Programme and crew", "Программка и участники"));
        }
        if (entry.Type=="ChoreographyProposalAccepted" &&
            _world.ChoreographyProposals.Find(p=>p.HistoryId==entry.Id)?.Reference is {} example)
            Cite(example,"flags-reference",BiographyText("Earlier performance","Предыдущий показ"));
        if(entry.Type is HomeAppeal.FiledKind or HomeAppeal.LetterKind &&
           _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds.ElementAtOrDefault(1) is {} matchKey &&
           _world.PriceOrder(new FixtureId(matchKey)) is { AdmissionVote.Partnership:{} proof } priorOrder &&
           priorOrder.OrganizationId==GetSelectedOrganization().Id)
        {
            Cite(proof.PriorReply,"price-earlier",BiographyText("Previous season’s reply","Ответ за прошлый сезон"));
            Cite(proof.FirstDrive,"price-first",BiographyText("First food drive","Первая раздача"));
            Cite(proof.Renewal,"price-second",BiographyText("Return of the volunteers","Повторная раздача"));
            if(proof.Transfer is {} transferId)
                Cite(transferId,"price-owner",BiographyText("Change of owner","Смена владельца"));
        }
        if (entry.Type is MillhavenDesk.Evidence or MillhavenDesk.Reply && _world.ReadingDesk is {} issueDesk)
        {
            var night=_world.CommunityEvents.Single(e=>e.Id==issueDesk.Evening);
            Cite(issueDesk.Report,"mill-match",BiographyText("Ferrybank match","Матч на Ferrybank Park"));
            if (entry.Type==MillhavenDesk.Reply)
            {
                Cite(issueDesk.Nomination,"mill-nomination",BiographyText("Application","Заявка"));
                Cite(issueDesk.Paper(night).Id,"mill-printed",BiographyText("Printed issue","Выпуск"));
            }
            else Cite(night.Outcome.HistoryId,"mill-proof",BiographyText("Story evening","Вечер историй"));
        }
        if (entry.Type is CupSlot.Switch or CupSlot.Ticket && _world.Interruption?.Saturday is {} offer)
        {
            Cite(offer.Opening,"cup-print",BiographyText("Original timetable","Первый календарь"));
            if (entry.Type==CupSlot.Ticket)
            {
                Cite(offer.Announcement().Id,"cup-new-date",BiographyText("New date","Новая дата"));
                Cite(offer.Confirmation,"cup-rail-order",BiographyText("Original rail order","Бронь на поезд"));
            }
            else Cite(offer.FirstResult,"cup-first-proof",BiographyText("First leg","Первый матч"));
        }
        if (entry.Type==PortDistrict.Evidence && _world.Harbour is { } charter &&
            _world.PortDistricts.FirstOrDefault(d=>d.Effective==entry.Date) is {} district)
        {
            Cite(district.Predecessor,"port-previous",BiographyText("Previous ruling","Предыдущее решение"));
            if (district.Display is {} display)
                Cite(display,"port-carried",BiographyText("Qualifying display","Зачтённый показ"));
            Cite(charter.Paper(_world,charter.Filed).Id,"port-original",BiographyText("First filing","Первая заявка"));
        }
        if (entry.Type is "InternationalProgramAgreed" or "InternationalProgramResolved" &&
            _world.InternationalPrograms.FirstOrDefault(p=>p.AgreementHistoryId==entry.Id || p.Outcome?.HistoryId==entry.Id) is {} trip)
        {
            if(entry.Id==trip.AgreementHistoryId)
            {
                if(trip.Outcome is {} outcome)
                    Cite(outcome.HistoryId,"exchange-proof-result",ArchiveKind("InternationalProgramResolved")+" · "+MatchDate(outcome.On));
            }
            else
            {
                Cite(trip.AgreementHistoryId,"exchange-proof-invitation",ArchiveKind("InternationalProgramAgreed")+" · "+MatchDate(trip.AgreedOn));
                if(trip.Kind!=InternationalProgramKind.NationalMatch &&
                    _world.ClubTransitions.FirstOrDefault(t=>t.ClubId==_world.Organizations[trip.OrganizerId].ClubId &&
                        t.TransferOn<=entry.Date && t.Federation?.DecisionOn>=trip.AgreedOn)?.Federation is {ClearanceId:{} ruling} decision)
                    Cite(ruling,"exchange-proof-licence",ArchiveKind("FederationClearanceGranted")+" · "+MatchDate(decision.DecisionOn));
                if(_world.MatchdayPlans.FirstOrDefault(p=>p.OrganizationId==GetSelectedOrganization().Id &&
                    p.FixtureId==trip.FixtureId) is {} booking)
                    Cite(booking.ConfirmationHistoryId,"exchange-proof-ticket",OptionLabel(booking.OptionId)+" · "+MatchDate(booking.ConfirmedOn));
            }
        }
        if (entry.Type is "FederationReviewSubmitted" or "FederationClearanceGranted" &&
            _world.ClubTransitions.FirstOrDefault(t=>t.Federation?.SubmissionId==entry.Id || t.Federation?.ClearanceId==entry.Id)
                is {Federation:{} review,TransferId:{} transfer})
        {
            if(review.SubmissionId!=entry.Id)
                Cite(review.SubmissionId,"licence-proof-filing",ArchiveKind("FederationReviewSubmitted")+" · "+MatchDate(review.SubmittedOn));
            else if(review.ClearanceId is {} approval)
                Cite(approval,"licence-proof-ruling",ArchiveKind("FederationClearanceGranted")+" · "+MatchDate(review.DecisionOn));
            Cite(transfer,"licence-proof-transfer",ArchiveKind("ClubOwnershipChanged"));
        }
        _archiveSlipDate.Text = FormatDate(entry.Date);
        var owner = GetSelectedOrganization().Id;
        if (ArchiveObject(entry, owner) is { } original)
        {
            var label = entry.Type == "CommunityCollectibleAcquired"
                ? BiographyText("Open museum item", "Открыть в музее")
                : BiographyText("Original programme", "Оригинал программки");
            var link = RoomLink(_archivePaymentLinks, $"{label} · {original.AcquiredOn:dd.MM.yyyy}",
                () => InspectArchiveOriginal(original));
            link.Name = "archive-open-original";
            link.SetMeta("object_id", original.Id.Value.ToString());
        }
        IEnumerable<Guid> payments = entry.Type switch
        {
            AssociationUnion.Accepted when _world.Unions.Find(u=>u.Paper().Id==entry.Id) is {Debit:{} debit,Credit:{} credit} union
                => new[]{owner==union.Terms.From ? debit : credit},
            HomeAppeal.FiledKind or HomeAppeal.LetterKind or TicketMeeting.Kind when
                _world.History.Find(h=>h.Id==entry.Id)?.RelatedEntityIds.ElementAtOrDefault(1) is { } homeKey &&
                _world.PriceOrder(new FixtureId(homeKey)) is { } orderForHome && orderForHome.OrganizationId==owner
                => new[]{orderForHome.TransactionId},
            ClubMaterials.Settled when StandRecord(owner,entry.Id) is { ClubPayment: { } compensation } covered
                => new[] { compensation.Transfer, covered.TransactionId },
            GuestPetition.FiledType or GuestPetition.DecisionType when
                _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds.ElementAtOrDefault(1) is { } key &&
                _world.GuestSectors.TryGetValue(new FixtureId(key),out var guest) && guest.Petition is { } request &&
                request.Owner==owner && request.Payment is { } fee => new[] {fee,request.Order},
            SectionPrint.OrderedType or SectionPrint.SettledType when SectionHistory(owner,entry.Id) is { } section
                => new[] {section.Payment().Id},
            GoodsRun.Paid or GoodsRun.Final or GoodsRun.Deferred or GoodsRun.Delivered or GoodsRun.Cancelled or GoodsRun.Sold or GoodsConsignment.Placed or GoodsConsignment.Closed or GoodsConsignment.Cut
                when GoodsHistory(owner,entry.Id) is { } order => GoodsDebits(order),
            SecondSectorPrint.Ordered or SecondSectorPrint.Played or StandEdition.Ordered or "ChoreographyConfirmed"
                or "ChoreographyOutcome" or "ChoreographyCancelled" when StandRecord(owner, entry.Id) is { SecondSector: { } side } pair
                    => pair.Edition is { } programme ? new[] { side.Payment, pair.TransactionId, programme.Payment }
                        : new[] { side.Payment, pair.TransactionId },
            StandEdition.Ordered or "ChoreographyConfirmed" or "ChoreographyOutcome" or "ChoreographyCancelled"
                when StandRecord(owner, entry.Id) is { Edition: { } edition } ordered
                    => new[] { edition.Payment, ordered.TransactionId },
            HeadquartersCatalog.RoomRentedHistoryType or HeadquartersCatalog.RentPaidHistoryType
                or HeadquartersCatalog.ReturnedHistoryType or HeadquartersCatalog.FitOutStartedHistoryType
                => _world.HeadquartersCharges.Where(move => move.OrganizationId == owner && move.HistoryId == entry.Id).Select(move => move.TransactionId),
            FanzineCatalog.HistoryType when ArchivedFanzine(entry) is { } issue => new[] { issue.TransactionId },
            MatchdayPlanCancellation.HistoryType when _world.MatchdayPlans.FirstOrDefault(move => move.OrganizationId == owner && move.Cancellation?.HistoryId == entry.Id) is { } cancelled
                => cancelled.Cancellation.RefundTransactionId is { } refund ? new[] { refund, cancelled.TransactionId } : new[] { cancelled.TransactionId },
            "FederationReviewSubmitted" when _world.ClubTransitions.FirstOrDefault(t=>t.Federation?.SubmissionId==entry.Id)?.Federation is {} receipt
                => new[]{receipt.TransactionId},
            "InternationalProgramAgreed" when _world.InternationalPrograms.FirstOrDefault(x=>x.OrganizerId==owner && x.AgreementHistoryId==entry.Id) is {} agreed
                => new[]{agreed.TransactionId},
            "MatchdayPlanConfirmed" when _world.MatchdayPlans.FirstOrDefault(move => move.OrganizationId == owner && move.ConfirmationHistoryId == entry.Id) is { } booking
                => new[] { booking.TransactionId },
            _ => Array.Empty<Guid>()
        };
        foreach (var id in payments.Distinct())
        {
            var row = _ledgerEntries.FindIndex(item => item.Id == id);
            if (row < 0 || PaymentPaper(owner, id) is not { } paper) continue;
            var transaction = _ledgerEntries[row];
            var link = RoomLink(_archivePaymentLinks, $"{paper.Title}  ·  {Money(Math.Abs(transaction.Amount))}", () => { _paymentBookmark = CaptureArchivePlace(); FocusPayment(id); });
            link.Name = $"archive-payment-{id:N}";
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.Alignment = HorizontalAlignment.Left;
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.SetMeta("transaction_id", id.ToString("N"));
        }
        _archiveSourceCover.Visible = _archivePaymentLinks.GetChildCount() != 0 || _archiveMatchday.Visible
            || _archiveFanzine.Visible || _archiveNews.Visible || _archiveIndexReturn.Visible || _archiveSourceReturn.Visible;
    }

    private void FocusPayment(Guid id)
    {
        var row = _ledgerEntries.FindIndex(item => item.Id == id);
        if (row < 0) return;
        // The budget page borrows the monthly strip but leaves the posting list
        // and its receipt on the hidden spread. Bring both into view first.
        if (_reading == _accounts && _readingKey == "audit") ReadPaper(_accounts, "receipts");
        else if (_readingKey == "archive") CloseReading();
        // An archive link or refund may lead outside the active search or page.
        var position = _ledgerMatches.IndexOf(row);
        if (position < 0)
        {
            ResetPostingFilters();
            FilterPostings(id);
        }
        else ShowPostingPage(position / PostingsPerPage, position % PostingsPerPage);
        _transactionList.GrabFocus();
        _campaignScroll.EnsureControlVisible(_transactionList);
    }

    private void FocusArchiveIndex()
    {
        if (_readingKey is "receipts" or "newspaper" or "audit") CloseReading();
        var target = _archiveMatches.Count > 0 ? (Control)_historyList : _archiveSearch;
        target.GrabFocus();
        _campaignScroll.ScrollVertical += Mathf.RoundToInt(_archiveDesk.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
    }

    private void KeepArchivePlaceAcrossWorkspaces(Control records)
    {
        var viewport = GetViewport();
        var lastFocusWasArchive = false;
        void RememberFocus(Control control)
        {
            if (IsInstanceValid(control) && records.IsAncestorOf(control))
                lastFocusWasArchive = _archiveDesk.IsAncestorOf(control);
        }
        viewport.GuiFocusChanged += RememberFocus;
        records.TreeExiting += () => viewport.GuiFocusChanged -= RememberFocus;
        records.VisibilityChanged += () =>
        {
            if (!IsInsideTree() || _world?.SelectedOrganizationId is null || !IsInstanceValid(_archiveDesk)) return;
            if (!records.Visible)
            {
                var clip = _campaignScroll.GetGlobalRect();
                var desk = _archiveDesk.GetGlobalRect();
                var reading = lastFocusWasArchive && _campaignScroll.ScrollVertical > 0 && desk.Intersects(clip);
                _workspaceArchivePlace = reading ? CaptureArchivePlace() : null;
                return;
            }
            if (_workspaceArchivePlace is not { } place || place.Owner != GetSelectedOrganization().Id) return;
            _workspaceArchivePlace = null;
            // Direct links set focus to their own destination. Only the workspace tab resumes the index.
            Callable.From(() =>
            {
                if (IsInstanceValid(records) && IsInsideTree() && records.IsVisibleInTree() && GetViewport().GuiGetFocusOwner()?.Name == "nav-records")
                    RestoreArchivePlace(place);
            }).CallDeferred();
        };
    }

    private ArchivePlace CaptureArchivePlace()
    {
        var row = _historyList.GetSelectedItems().FirstOrDefault();
        return new ArchivePlace(GetSelectedOrganization().Id, _archivePreferredYear, _archiveSearch.Text,
            _archiveShownId, _archivePage, row, _historyList.GetVScrollBar().Value, _campaignScroll.ScrollVertical,_chronicleFocus,_pinnedOnly);
    }

    private void RestoreArchivePlace() => RestoreArchivePlace(_archiveReturnPlace);

    private void RestoreArchivePlace(ArchivePlace place)
    {
        if (_readingKey is "receipts" or "newspaper" or "audit") CloseReading();
        if (place is null || place.Owner != GetSelectedOrganization().Id) return;
        _archiveReturnPlace = _paymentBookmark = null;
        _archiveSource = null;
        _paymentReturn.Hide();
        _pinnedOnly = place.Bookmarks;
        _archivePreferredYear = place.Year;
        _archiveYear.Select(Math.Max(0, _archiveYear.GetItemIndex(place.Year)));
        RestoreChronicle(place.Lens);
        _archiveEntryId = place.Record;
        _archiveSearch.Text = place.Query;
        ApplyArchiveFilter();
        if (_archiveMatches.Count > 0 && _archiveShownId != place.Record)
        {
            _archivePage = Math.Clamp(place.Page, 0, (_archiveMatches.Count - 1) / ArchivePageSize);
            DisplayArchivePage(Math.Clamp(place.Row, 0, Math.Min(ArchivePageSize, _archiveMatches.Count - _archivePage * ArchivePageSize) - 1));
        }
        var target = _archiveMatches.Count > 0 ? (Control)_historyList : _archiveSearch;
        target.GrabFocus();
        RestoreBookScroll(_historyList, place.IndexScroll, place.BookScroll, target);
    }

    private async void RestoreBookScroll(ItemList index, double scroll, int bookScroll, Control target)
    {
        // A newly visible workspace lays out its receipt and then its enclosing book.
        // On the first frame the old workspace's scroll maximum can still be active.
        var tree = GetTree();
        for (var layout = 0; layout < 3; layout++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(target) || !target.IsVisibleInTree() || !target.HasFocus()) return;
            index.GetVScrollBar().Value = scroll;
            _campaignScroll.ScrollVertical = bookScroll;
            if (_campaignScroll.ScrollVertical == bookScroll) return;
        }
    }

    private void ReturnToArchiveSource()
    {
        if (_archiveSource is not { } source || source.Owner != GetSelectedOrganization().Id) return;
        if (source.MuseumObject is { } item && MuseumEntries(source.Owner).Any(entry => entry.Id == item))
        {
            _museumOwner = source.Owner;
            ClearMuseumSearch();
            _museumShelf = MuseumShelf.All;
            _accessionYear = 0;
            _museumSelection = item;
            ShowWorkspace(Workspace.Museum);
            FocusIntakeTarget(_museumTitle);
        }
        else if (source.Payment is { } transaction)
        {
            FocusPayment(transaction);
            RestoreBookScroll(_transactionList, source.ListScroll, source.BookScroll, _transactionList);
        }
    }

    private string FiledPlace(string text) => MeetingPlaceText(text);

    private AssociationUnion UnionPayment(OrganizationId owner, Guid transaction) =>
        _world.Unions.Find(u => (u.Terms.From == owner && u.Debit == transaction) ||
                                (u.Terms.Host == owner && u.Credit == transaction));

    private ReceiptPaper PaymentPaper(OrganizationId owner, Guid transaction)
    {
        if (_world.CommunityEvents.Find(e=>e.OrganizationId==owner && e.Team?.Recording?.Payment==transaction) is {} night &&
            _simulator.InterviewFor(owner,night.Id) is {} docket)
        {
            var ballot=docket.Terms;
            return new ReceiptPaper("interviews",LedgerCategoryText(RecordingMotion.Order),
                CharacterName(ballot.Chair)+" · "+MatchDate(night.EventDate)+"\n"+RecordingStatement(ballot)+"\n"+
                RecordingReceipt(night,docket.Delivery!=null));
        }
        if (UnionPayment(owner, transaction) is { } union)
            return new ReceiptPaper("entry", LedgerCategoryText(AssociationUnion.Category),
                MatchDate(union.Terms.Day) + " · " + ArchiveKind(AssociationUnion.Accepted) + "\n" + UnionReport(union));
        if (_world.ClubTransitions.FirstOrDefault(t=>t.Federation?.TransactionId==transaction) is {Federation:{} review} policy &&
            _ledgerEntries.Any(t=>t.Id==transaction && t.Source==owner.Value.ToString()))
        {
            var filingFee=review.Gate?.Due() ?? ClubTransition.ClearanceFee;
            var split=review.Gate is {} gate
                ? BiographyText("   /   Gate share · ","   /   Из билетов · ")+Money(gate.Amount()) : string.Empty;
            return new ReceiptPaper("entry",ArchiveKind("FederationReviewSubmitted"),
                _world.Clubs[policy.ClubId].Name+BiographyText("   /   Group · ","   /   От группы · ")+Money(filingFee)+split+"\n"+
                BiographyText("Decision due · ","Рассмотрение · ")+MatchDate(review.DecisionOn));
        }
        if (_world.InternationalPrograms.FirstOrDefault(p=>p.OrganizerId==owner && p.TransactionId==transaction) is {} trip &&
            _world.Fixtures.FirstOrDefault(f=>f.Id==trip.FixtureId) is {} fixtureDay)
        {
            var permit=trip.PartnerId is {} other && _world.IsHarbourPartner(other)
                ? _world.CoastOn(trip.AgreedOn,trip.AgreedOn)?.Fee(trip.Kind) ?? 0m : 0m;
            var fee=permit>0 ? BiographyText("   /   Includes entry fee · ","   /   В том числе сбор · ")+Money(permit) : string.Empty;
            return new ReceiptPaper("ticket",ArchiveKind("InternationalProgramAgreed"),
                FixtureLabel(fixtureDay)+" · "+MatchDate(fixtureDay.Date)+"\n"+
                BiographyText("Invitation only · ","Только приглашение · ")+Money(trip.Cost)+fee);
        }
        if (_world.InternationalPrograms.FirstOrDefault(p=>p.OrganizerId==owner && p.Festival?.Debit==transaction) is { } exchange &&
            exchange.Festival is { } meeting && _world.Fixtures.FirstOrDefault(f=>f.Id==exchange.FixtureId) is { } game)
        {
            var venue=_world.VenueOf(game);
            return new ReceiptPaper("ticket",FestivalTitle(meeting.Kind),
                MatchDate(game.Date)+" · "+venue.Item1+" · "+venue.Item2+"\n"+
                BiographyText("Room hire · non-refundable","Аренда площадки · без возврата")+" · "+Money(meeting.Fee));
        }
        if(_ledgerEntries.Any(t=>t.Id==transaction && t.Category==GuestPetition.Category) &&
           _world.GuestSectors.Values.FirstOrDefault(s=>s.Petition is { } q && q.Owner==owner && q.Payment==transaction) is { } pool &&
           pool.Petition is { } letter)
            return new ReceiptPaper("ticket",LedgerCategoryText(GuestPetition.Category),
                GuestVoteLine(letter)+(letter.Answer is { } reply ? "\n"+GuestLetter(reply) : ""));
        if(_world.Imprints.FirstOrDefault(i=>i.Owner==owner && i.Payment==transaction) is { } boundYear)
            return new ReceiptPaper("print",BiographyText("Group yearbook","Ежегодник группы")+"   /   "+boundYear.Day.Year,
                EditionLine(boundYear));
        if (_world.SectionPrints.Count!=0 && SectionPayment(owner,_ledgerEntries.FirstOrDefault(t=>t.Id==transaction)) is { } section)
            return SectionReceipt(section);
        if (GoodsPayment(owner,transaction) is { } goods)
            return GoodsReceipt(goods,GoodsReceiptId(goods,transaction));
        if (_world.MatchdayPlans.FirstOrDefault(plan => plan.OrganizationId == owner && plan.TransactionId == transaction) is { } plan
            && _world.Fixtures.FirstOrDefault(item => item.Id == plan.FixtureId) is { } fixture)
        {
            var rail = RailTicketSheet(owner, plan, fixture);
            var title = rail is null ? (_russian ? "Билет на матч" : "Match ticket")
                : (_russian ? "Групповой железнодорожный билет" : "Group rail ticket");
            return new ReceiptPaper("ticket", title,
                $"{FixtureLabel(fixture)}\n{MatchDate(fixture.Date)} · {OptionLabel(plan.OptionId)}")
            {
                Form = rail
            };
        }
        if (StandPayment(owner, transaction) is { ClubPayment: { } subsidy } covered)
        {
            if (transaction == subsidy.Transfer)
                return new ReceiptPaper("stand-print",LedgerCategoryText(ClubMaterials.Category),
                    BiographyText("Council decision of ", "Решение совета от ") +
                    MatchDate(_world.PolicyDisputes.First(q => q.Id == subsidy.Agreement).SettledOn!.Value));
            if (transaction == covered.TransactionId && covered.Edition == null && covered.SecondSector == null)
                return new ReceiptPaper("stand-print",PaidPrintSubject(covered),
                    MatchDate(covered.ConfirmedOn)+"   ·   −"+Money(covered.Cost)+"\n"+
                    BiographyText("Club reimbursement","Возмещение от клуба")+"   /   "+MatchDate(subsidy.PaidOn));
        }
        if (StandPayment(owner, transaction) is { SecondSector: not null } paired)
            return SectorPayment(paired, transaction);
        if (StandPayment(owner, transaction) is { Edition: { } paid } order &&
            _world.Fixtures.FirstOrDefault(item => item.Id == order.FixtureId) is { } match)
        {
            var programme = transaction == paid.Payment;
            var subject = PaidPrintSubject(order);
            var name = EditionName(paid.Programme);
            var print = Money(order.Cost);
            var extra = Money(paid.Cost);
            var combined = Money(order.Cost + paid.Cost);
            var date = MatchDate(match.Date);
            var status = ProgrammeStatus(order);
            var title = programme ? BiographyText("Programme receipt", "Чек за оформление")
                : BiographyText("Print receipt", "Чек за эскиз");
            var facts = $"{FixtureLabel(match)} · {date}\n{subject} · {status}\n" +
                BiographyText($"Print {print} + programme {extra} = {combined} in total",
                    $"Эскиз {print} + оформление {extra} = {combined} за весь показ");
            return new ReceiptPaper(programme ? "stand-programme" : "stand-print", title, facts)
            {
                Form = new PaymentPaperSheet(PaymentPaperForm.Display, transaction,
                    BiographyText("Display account", "Счёт за показ"), PaperNumber(transaction))
                {
                    OriginalTransaction = order.TransactionId,
                    Subject = programme ? subject : name,
                    Mark = status,
                    Terms = BiographyText("Two separate debits · no refund", "Два отдельных списания · без возврата"),
                    Lines = new PaymentPaperLine[]
                    {
                        new(BiographyText("Print", "Эскиз") + " · " + MatchDate(order.ConfirmedOn), print, "payment-stand-print"),
                        new(BiographyText("Programme", "Оформление") + " · " + MatchDate(paid.OrderedOn), extra, "payment-stand-programme"),
                        new(BiographyText("Total for this display", "Всего за показ"), combined, "payment-stand-combined")
                    }
                }
            };
        }
        if (CreditNotePaper(owner, transaction) is { } credit) return credit;
        if (_world.HeadquartersCharges.FirstOrDefault(charge => charge.OrganizationId == owner && charge.TransactionId == transaction) is { } charge)
        {
            var title = charge.Kind switch
            {
                HeadquartersChargeKind.Deposit => _russian ? "Залог за помещение" : "Room deposit",
                HeadquartersChargeKind.DepositRefund => _russian ? "Возврат залога" : "Deposit returned",
                HeadquartersChargeKind.FitOut => _russian ? "Акт работ" : "Fit-out receipt",
                _ => _russian ? "Квитанция об аренде" : "Rent receipt"
            };
            var tenancy = _world.HeadquartersDecisions.FirstOrDefault(item => item.Id == charge.TenancyId && item.OrganizationId == owner);
            var period = charge.Kind == HeadquartersChargeKind.WeeklyRent
                ? $"{MatchDate(charge.DueOn)} — {MatchDate(charge.DueOn.AddDays(HeadquartersCatalog.RentPeriodDays - 1))}"
                : MatchDate(charge.PaidOn);
            var where = string.IsNullOrWhiteSpace(tenancy?.Place) ? OrganizationName(owner) : FiledPlace(tenancy.Place);
            return new ReceiptPaper("premises", title, $"{where}\n{period}")
            {
                Form = new PaymentPaperSheet(PaymentPaperForm.Tenancy, transaction,
                    _russian ? "Ведомость по помещению" : "Premises account", PaperNumber(transaction))
                {
                    Subject = where,
                    Lines = new PaymentPaperLine[]
                    {
                        new(_russian ? "Договор" : "Agreement", PaperNumber(charge.TenancyId.Value), "payment-premises-agreement"),
                        new(charge.Kind == HeadquartersChargeKind.WeeklyRent
                            ? (_russian ? "Период" : "Rental period") : (_russian ? "Дата проводки" : "Entry date"),
                            period, "payment-premises-period"),
                        new(_russian ? "Держатель" : "Account holder", OrganizationName(owner), "payment-premises-holder")
                    }
                }
            };
        }
        if (_world.FanzineIssues.FirstOrDefault(issue => issue.OrganizationId == owner && issue.TransactionId == transaction) is { } edition)
        {
            var editor = edition.EditorId is { } author ? CharacterName(author) : OrganizationName(owner);
            return new ReceiptPaper("print", _russian ? "Заказ в типографию" : "Printer’s invoice",
                $"{edition.Title}\n{editor} · {edition.Copies} {(_russian ? "экз." : "copies")}")
            {
                Form = new PaymentPaperSheet(PaymentPaperForm.PrintOrder, transaction,
                    _russian ? "Наряд на печать" : "Print docket", PaperNumber(transaction))
                {
                    Subject = edition.Title, Places = edition.Copies,
                    Lines = new PaymentPaperLine[]
                    {
                        new(_russian ? "Редакция" : "Editorial credit", editor, "payment-print-editor"),
                        new(_russian ? "Дата выпуска" : "Issue date", MatchDate(edition.PublishedOn), "payment-print-date")
                    }
                }
            };
        }
        return null;
    }

    private static void SetReceiptStock(Control surface, string kind)
    {
        if (surface.HasMeta("paper_stock") && surface.GetMeta("paper_stock").AsString() == kind) return;
        StyleBox stock;
        if (kind == "credit")
        {
            // A credit note is not a ticket, rent slip or print order: plain laid paper, ruled down the binding edge.
            stock = TerraceKitArt.Material("material_paper", 20, 15);
            if (stock is null)
            {
                var laid = PaperStyle(new Color("e7e9dd"), Burgundy, 20, 15);
                laid.BorderWidthLeft = 5;
                stock = laid;
            }
        }
        else
        {
            var key = kind switch { "ticket" => "ticket", "print" => "document", _ => "receipt" };
            var warm = kind == "ticket" ? new Color("dfd0ad") : kind == "print" ? new Color("eee5d3") : Sheet;
            stock = TerraceKitArt.Skin(key, 12);
            stock ??= PaperStyle(warm, RuleInk, 20, 15);
        }
        stock.ContentMarginLeft = stock.ContentMarginRight = 20;
        stock.ContentMarginTop = stock.ContentMarginBottom = 15;
        TerracePresentation.UseStyle(surface, "panel", stock);
        surface.SetMeta("paper_stock", kind);
    }

    private void ShowArchivePaper(VisibleHistoryEntry entry)
    {
        var owner = GetSelectedOrganization().Id;
        if (_archiveReturnPlace?.Owner != owner) _archiveReturnPlace = null;
        _archiveIndexReturn.Visible = _archiveReturnPlace is not null;
        _archiveSourceReturn.Visible = _archiveSource is { } source && source.Owner == owner && source.Record == entry?.Id;
        if (_archiveSourceReturn.Visible)
            _archiveSourceReturn.Text = _archiveSource.MuseumObject is not null ? (_russian ? "Вернуться к экспонату" : "Return to the object")
                : (_russian ? "Вернуться к проводке" : "Return to the payment");
        if (entry is null) return;
        var paper = entry.Type switch
        {
            SectionPrint.OrderedType or SectionPrint.SettledType when SectionHistory(owner,entry.Id) is { } section
                => SectionReceipt(section),
            GoodsRun.Paid or GoodsRun.Final or GoodsRun.Deferred or GoodsRun.Delivered or GoodsRun.Cancelled or GoodsRun.Sold or GoodsConsignment.Placed or GoodsConsignment.Closed or GoodsConsignment.Cut
                when GoodsHistory(owner,entry.Id) is { } run => GoodsReceipt(run,entry.Id),
            SecondSectorPrint.Ordered when StandRecord(owner, entry.Id)?.SecondSector is { } charge
                => PaymentPaper(owner, charge.Payment),
            SecondSectorPrint.Played when StandRecord(owner, entry.Id)?.SecondSector is { } side
                => SectorReport(side),
            StandEdition.Ordered when StandRecord(owner, entry.Id)?.Edition is { } edition
                => PaymentPaper(owner, edition.Payment),
            ClubMaterials.Settled when StandRecord(owner,entry.Id)?.ClubPayment is { } subsidy => PaymentPaper(owner,subsidy.Transfer),
            "PolicySettled" => FiledBallotMinutes(owner, entry),
            "ChoreographyConfirmed" or "ChoreographyOutcome" => FiledDesignedDisplay(owner, entry),
            "MatchdayPlanConfirmed" when _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == owner && p.ConfirmationHistoryId == entry.Id) is { } plan
                => PaymentPaper(owner, plan.TransactionId),
            MatchdayPlanCancellation.HistoryType when _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == owner && p.Cancellation?.HistoryId == entry.Id)?.Cancellation?.RefundTransactionId is { } credit
                => PaymentPaper(owner, credit),
            FanzineCatalog.HistoryType when ArchivedFanzine(entry) is { } issue => PaymentPaper(owner, issue.TransactionId),
            HeadquartersCatalog.RentPaidHistoryType when _world.HeadquartersCharges.FirstOrDefault(c => c.OrganizationId == owner && c.HistoryId == entry.Id) is { } rent
                => PaymentPaper(owner, rent.TransactionId),
            HeadquartersCatalog.RoomRentedHistoryType when _world.HeadquartersDecisions.FirstOrDefault(d => d.OrganizationId == owner && d.HistoryId == entry.Id) is { } lease
                => new ReceiptPaper("lease", ArchiveKind(entry.Type),
                    (string.IsNullOrWhiteSpace(lease.Place) ? OrganizationName(owner) : FiledPlace(lease.Place)) + "\n"
                    + (_russian ? $"Залог {Money(lease.Deposit)} · неделя {Money(lease.WeeklyRent)}" : $"Deposit {Money(lease.Deposit)} · weekly rent {Money(lease.WeeklyRent)}")),
            _ => null
        };
        _archiveFile.SetMeta("paper_kind", paper?.Kind ?? "record");
        _archiveReceiptTitle.Text = paper?.Title ?? ArchiveKind(entry.Type);
        _archiveReceiptFacts.Text = paper?.Facts ?? string.Empty;
        _archiveReceiptFacts.Visible = paper is not null;
        _archiveKind.Text = OrganizationName(owner);
    }
}
