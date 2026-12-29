using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _exchangeSection = null!;
    private Label _exchangeCash = null!;
    private Label _exchangeDeskTitle = null!;
    private Button _exchangeRegisterLink = null!;
    private VBoxContainer _exchangeLead = null!;
    private GridContainer _exchangeComparison = null!;
    private Control _exchangeProposals;
    private Control _exchangeRecords;
    private VBoxContainer _letterBulletin;
    private VBoxContainer _nationalBrief = null!;
    private Control _exchangeReceiptSheet = null!;
    private ItemList _programRecord = null!;
    private VBoxContainer _exchangeSources = null!;
    private VBoxContainer _festivalSheet = null!;
    private Label _programDetails = null!;
    private Label _programResponse = null!;
    private Button _programPartner = null!;
    private Button _programFixture = null!;
    private FixtureId? _exchangeFixture;
    private OrganizationId? _exchangeCounterpart;

    /// <summary>One priced proposal on the desk, with the native button that commits it.</summary>
    private sealed record ExchangeOffer(string Title, InternationalProgramOption Preview, decimal Attendance, Button Action, string Reason);

    private void BuildInternationalSection(VBoxContainer section)
    {
        _exchangeSection = section;
        var spread = Columns(section, 9);
        WorldPhotograph(spread, "exchange-platform", "world_station_hall", .85f, 285,
            _world.CircuitOrigin!=null
                ? BiographyText("Letters between stands","Письма между трибунами")
                : BiographyText("International desk", "Международный отдел"), ExchangeUi("heading"));
        var desk = ColumnBody(spread, 1.15f);
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 14);
        desk.AddChild(heading);
        _exchangeDeskTitle=BoldLabel(heading, string.Empty, 19, Ink);
        _exchangeDeskTitle.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        _exchangeCash = OverviewLabel(heading, string.Empty, 20, Ink);
        _exchangeCash.AutowrapMode = TextServer.AutowrapMode.Off;
        _exchangeCash.VerticalAlignment = VerticalAlignment.Center;
        _exchangeRegisterLink = RoomLink(heading, ExchangeUi("open-register"), ShowExchangeReceipts);
        _exchangeRegisterLink.Name = "exchange-open-register";

        // The lead sheet states the one decision the desk is waiting for, with its date and both prices.
        var leadSheet = new PanelContainer { Name = "exchange-next-decision", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var leadStyle = PaperStyle(Sheet, Ink, 24, 18);
        leadStyle.BorderWidthLeft = 6;
        TerracePresentation.UseStyle(leadSheet, "panel", leadStyle);
        desk.AddChild(leadSheet);
        _exchangeLead = new VBoxContainer();
        _exchangeLead.AddThemeConstantOverride("separation", 8);
        leadSheet.AddChild(_exchangeLead);

        _letterBulletin=new VBoxContainer {Name="circuit-correspondence",Visible=false};
        section.AddChild(_letterBulletin);
        _exchangeProposals=EditorialLabel(section, ExchangeUi("proposals"), 27, Ink);
        _exchangeComparison = new GridContainer { Name="port-offers", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _exchangeComparison.AddThemeConstantOverride("h_separation", 20);
        _exchangeComparison.AddThemeConstantOverride("v_separation", 10);
        section.AddChild(_exchangeComparison);

        var nationalSheet = new PanelContainer { Name = "exchange-national", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerracePresentation.UseStyle(nationalSheet, "panel", PaperStyle(new Color("e4e2d6"), RuleInk, 24, 16));
        section.AddChild(nationalSheet);
        _nationalBrief = new VBoxContainer();
        _nationalBrief.AddThemeConstantOverride("separation", 8);
        nationalSheet.AddChild(_nationalBrief);

        var file=new VBoxContainer();
        _exchangeRecords=file;
        section.AddChild(file);
        Rule(file, RuleInk, 1);
        EditorialLabel(file, ExchangeUi("register"), 27, Ink);
        var records = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        records.AddThemeConstantOverride("separation", 20);
        file.AddChild(records);
        _programRecord = NewList(180);
        _programRecord.Name = "exchange-register";
        _programRecord.SizeFlagsStretchRatio = 0.9f;
        _programRecord.ItemSelected += index => ShowExchangeRecord((int)index);
        var left=new VBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsStretchRatio=.9f };
        records.AddChild(left);
        left.AddChild(_programRecord);
        _festivalSheet=new VBoxContainer { Name="exchange-festival" };
        left.AddChild(_festivalSheet);

        var receipt = DocumentSurface(records, "receipt", Sheet, 1.1f, 22, 18);
        _exchangeReceiptSheet = (Control)receipt.GetParent();
        _exchangeReceiptSheet.Name = "exchange-receipt-sheet";
        EditorialLabel(receipt, ExchangeUi("receipt-heading"), 23, Ink);
        _programDetails = OverviewLabel(receipt, string.Empty, 19, Ink);
        _programDetails.Name = "exchange-receipt";
        Rule(receipt, RuleInk, 1);
        EditorialLabel(receipt, ExchangeUi("response-heading"), 23, Ink);
        _programResponse = OverviewLabel(receipt, string.Empty, 19, Ink);
        _programResponse.Name = "exchange-response";
        _programPartner = RoomLink(receipt, string.Empty, () =>
        {
            if (_exchangeCounterpart is { } counterpart) OpenRelationshipsFor(counterpart);
        });
        _programPartner.Name = "exchange-open-partner";
        _programPartner.Visible = false;
        _programFixture = RoomLink(receipt, ExchangeUi("open-matchday"), () => OpenMatchday(_exchangeFixture));
        _programFixture.Name = "exchange-open-matchday";
        _exchangeSources = new VBoxContainer { Name="exchange-sources" };
        receipt.AddChild(_exchangeSources);
    }

    private async void ShowExchangeReceipts()
    {
        if (_programRecord.ItemCount==0) return;
        _programRecord.GrabFocus();
        // Detail height changes when switching organisations and after loading.
        // Wait for the list and the receipt to agree on their final dimensions.
        for (int i=0;i<3;i++)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(_programRecord) || !_programRecord.IsVisibleInTree() || !_programRecord.HasFocus()) return;
            _campaignScroll.ScrollVertical+=Mathf.RoundToInt(_exchangeRecords.GlobalPosition.Y-_campaignScroll.GlobalPosition.Y);
        }
    }

    private void RefreshInternationalSection()
    {
        if (_exchangeSection is null || !_exchangeSection.IsVisibleInTree()) return;
        var owner = GetSelectedOrganization();
        _exchangeCash.Text = ExchangeUi("cash", owner.Cash);
        var programs = _simulator.InternationalProgramsOf(owner.Id)
            .Select(program => (Program: program, Fixture: _world.Fixtures.FirstOrDefault(fixture => fixture.Id == program.FixtureId)))
            .Where(entry => entry.Fixture is not null)
            .OrderByDescending(entry => entry.Fixture.Date)
            .ToList();

        ClearChildren(_exchangeComparison);
        var offers = new List<ExchangeOffer>();
        bool circuit=_world.RegisterFor(owner.ClubId)!=null;
        _exchangeDeskTitle.Text=circuit ? BiographyText("Correspondence","Переписка") : BiographyText("Travel account","Касса выездов");
        _exchangeProposals.Visible=!circuit;
        ((Control)_nationalBrief.GetParent()).Visible=!circuit;
        _exchangeRecords.Visible=!circuit || programs.Count>0;
        ClearChildren(_letterBulletin);
        _letterBulletin.Visible=false;
        var hold=_world.NorthportLease is {Ruling:null or {Renewed:false}};
        var partners = _simulator.InternationalExchangePartners(owner.Id)
            .Where(p=>!hold || p.Id!=HarbourLease.Assembly)
            .Where(p=>!_world.IsSuccessorGroup(p.Id) || _world.NorthportLease?.Review is not {} renewal ||
                renewal.Ruling!=null && (p.Id!=renewal.Terms.Short.End ||
                    !renewal.Ends(renewal.Terms.Short.Club,_world.CurrentDate))).ToList();
        _exchangeComparison.Columns=Math.Clamp(partners.Count,1,2);
        foreach (var partner in partners)
        {
            var sheet = DocumentSurface(_exchangeComparison, "archive_folder", new Color("e4e2d6"), 1f, 22, 16);
            var heading = Columns(sheet, 12);
            var name = EditorialLabel(heading, partner.Name, 29, Ink);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var destination = BoldLabel(heading, $"{AtlasCityLabel(partner.City)} · {PassportCountry(partner.Country)}", 18, Burgundy);
            destination.AutowrapMode = TextServer.AutowrapMode.Off;
            destination.VerticalAlignment = VerticalAlignment.Center;
            Rule(sheet, Ink, 1);
            var split = partners.Count == 1 ? Columns(sheet, 22) : null;
            offers.Add(BuildExchangeAction(split is null ? sheet : ColumnBody(split), owner, InternationalProgramKind.VisitAbroad, partner));
            if (split is null) Rule(sheet, RuleInk, 1);
            else split.AddChild(new VSeparator());
            offers.Add(BuildExchangeAction(split is null ? sheet : ColumnBody(split), owner, InternationalProgramKind.HostExchange, partner));
        }
        if (_exchangeComparison.GetChildCount() == 0 && !hold && !circuit)
            OverviewLabel(_exchangeComparison, ExchangeUi("no-partners"), 19, MutedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _exchangeComparison.Visible=_exchangeComparison.GetChildCount()>0;
        _exchangeProposals.Visible=!circuit && _exchangeComparison.Visible;
        if(!circuit) offers.Add(BuildNationalBrief(owner));
        BuildExchangeLead(owner, programs, offers);

        _programRecord.Clear();
        var selected = 0;
        foreach (var (program, fixture) in programs)
        {
            var organizedHere = program.OrganizerId == owner.Id;
            var status = program.Outcome is { } result
                ? organizedHere ? ExchangeUi("attended", result.Participants.Count)
                    : ExchangeUi("attended-by", OrganizationName(program.OrganizerId), result.Participants.Count)
                : organizedHere ? ExchangeUi("scheduled") : ExchangeUi("register-invited", OrganizationName(program.OrganizerId));
            var withdrawn = _simulator.CancelledMatchdayPlanFor(program.OrganizerId,fixture.Id)?.Cancellation != null;
            var shortStatus = withdrawn ? BiographyText("Trip cancelled","Выезд отменён") :
                program.Outcome is { } finished
                    ? organizedHere ? BiographyText($"Attended {finished.Participants.Count}",$"От нас {finished.Participants.Count}")
                        : BiographyText($"Organiser · {finished.Participants.Count}",$"Организатор · {finished.Participants.Count}")
                    : organizedHere ? ExchangeUi("scheduled") : BiographyText("Invited","Приглашение");
            // Keep the date and state visible even when two long club names need a tooltip.
            var index = _programRecord.AddItem($"{fixture.Date:dd.MM.yyyy}   /   {shortStatus}   /   {FixtureLabel(fixture)}");
            _programRecord.SetItemTooltip(index,$"{MatchDate(fixture.Date)} · {FixtureLabel(fixture)} · {status}");
            _programRecord.SetItemMetadata(index, fixture.Id.Value.ToString());
            if (_exchangeFixture == fixture.Id) selected = index;
        }
        _programRecord.Visible = _exchangeRegisterLink.Visible = _programRecord.ItemCount > 0;
        if (_programRecord.ItemCount > 0) _programRecord.Select(selected);
        ShowExchangeRecord(selected);
    }

    private string ExchangeDestination(string text)
    {
        if (!_russian) return text;
        var parts = text.Split(", ",StringSplitOptions.None);
        if (parts.Length != 2) return text;
        if (parts[0]=="Common Field") return parts[0]+", "+AtlasCityLabel(parts[1]);
        return AtlasCityLabel(parts[0])+", "+PassportCountry(parts[1]);
    }

    private ExchangeOffer BuildExchangeAction(VBoxContainer sheet, Organization owner, InternationalProgramKind kind, InternationalExchangePartner partner)
    {
        var visit = kind == InternationalProgramKind.VisitAbroad;
        var preview = _simulator.PreviewInternationalProgram(owner.Id, kind, partner.Id);
        var attendance = _simulator.LowestExchangeAttendanceQuote(owner.Id, kind);
        PressBand(sheet, ExchangeUi(visit ? "visit" : "host").ToUpper(UiCulture));
        if (preview.UnavailableReason==InterruptedSeason.Unavailable)
        {
            var held=visit ? BiographyText("Harbour Field cannot host visiting supporters.","Harbour Field пока не принимает гостей.")
                : BiographyText("The assembly cannot travel from its temporary base.","Объединение пока не может выехать из Миллхейвена.");
            OverviewLabel(sheet,held,18,Burgundy).Name=visit ? "cup-held-visit" : "cup-held-host";
            return new ExchangeOffer(partner.Name,preview,attendance,null,held);
        }
        if (preview.Hold is {} hold)
        {
            // A proposed fixture date and price would imply that this route is
            // on sale. The effective paper and any published reopening are actionable.
            var reasonText=PassageText(hold.Reason);
            var kindKey=visit ? "coast-visit" : "coast-host";
            var day=MatchDate(hold.Source.Effective);
            var note=OverviewLabel(sheet,reasonText,19,Burgundy);
            note.Name=kindKey+"-hold";
            var source=SeasonLink(sheet,BiographyText("Terms from · ","Условия с · ")+day,
                kindKey+"-decision",()=>OpenArchiveRecord(hold.Source.Record));
            source.SetMeta("source",hold.Source.Record.Value.ToString("N"));
            if(hold.Reopening is {} next)
            {
                var again=SeasonLink(sheet,BiographyText("Recheck offers on · ","Проверить предложения · ")+MatchDate(next.Effective),
                    kindKey+"-reopen",()=>OpenArchiveRecord(next.Record));
                again.SetMeta("source",next.Record.Value.ToString("N"));
            }
            var unavailable=AddButton(sheet,BiographyText("Applications paused","Приём заявок приостановлен"),()=>ArrangeExchange(owner.Id,kind,partner.Id));
            unavailable.Name=kindKey;
            unavailable.SetMeta("partner_id",partner.Id.Value.ToString());
            unavailable.SetMeta("program_kind",kind.ToString());
            SetAvailability(unavailable,reasonText);
            return new ExchangeOffer(partner.Name,preview,attendance,unavailable,reasonText);
        }
        if (_world.IsSuccessorGroup(partner.Id) && preview.UnavailableReason is { } closed &&
            (closed.StartsWith("This organization already arranged",StringComparison.Ordinal) ||
             closed.StartsWith("An earlier",StringComparison.Ordinal)))
        {
            UnavailableLabel(sheet,ExchangeReason(closed,preview.Date.Year));
            return new ExchangeOffer(partner.Name,preview,attendance,null,closed);
        }
        BoldLabel(sheet, KickoffText(preview.Date), 19, Ink);
        OverviewLabel(sheet, ExchangeDestination(preview.Destination), 19, Ink).Name=visit ? "visit-place" : "host-place";
        BuildPriceLedger(sheet, owner, preview.Cost, attendance, visit ? "travel-line" : "home-line");
        if (visit && preview.TravelPermit is {} permit && preview.UnavailableReason == null)
        {
            var deadline = preview.Date.AddDays(-preview.TravelDays);
            var due = MatchDate(deadline);
            var days = preview.TravelDays;
            var timing = OverviewLabel(sheet,BiographyText(
                $"Book travel by {due} · permit needs {days} days.",
                $"Оформите поездку до {due} включительно · на разрешение нужно {days} дн."),18,Burgundy);
            timing.Name = "coast-travel-deadline";
            timing.SetMeta("days",days);
            timing.SetMeta("deadline",deadline.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
            var proof = SeasonLink(sheet,BiographyText("Entry terms from ","Условия въезда с ")+MatchDate(permit.Effective),
                "coast-permit-source",()=>OpenArchiveRecord(permit.Record));
            proof.SetMeta("source",permit.Record.Value.ToString("N"));
        }
        else if (visit)
            OverviewLabel(sheet, PilotPyramid.IsEnrolled(_world)
                ? ExchangeUi("book-by", preview.TravelDays, MatchDate(preview.Date.AddDays(-preview.TravelDays)))
                : ExchangeUi("travel-notice", preview.TravelDays), 18, MutedInk);
        OverviewLabel(sheet, ExchangeUi("attendance-trust", preview.ExpectedTrustGain, preview.ExpectedPartnerTrustGain), 19, MutedInk);
        var action = AddButton(sheet, ExchangeUi(visit ? "visit-action" : "host-action", AtlasCityLabel(partner.City)), () => ArrangeExchange(owner.Id, kind, partner.Id));
        action.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        action.SetMeta("partner_id", partner.Id.Value.ToString());
        action.SetMeta("program_kind", kind.ToString());
        if (_world.IsSuccessorGroup(partner.Id))
            action.Text = visit ? BiographyText($"Visit {partner.Name}",$"В гости к {partner.Name}")
                : BiographyText($"Host {partner.Name}",$"Принять {partner.Name}");
        if (_world.CoastAgreements.Count != 0) action.Name = visit ? "coast-visit" : "coast-host";
        var reason = ExchangeReason(preview.UnavailableReason, preview.Date.Year);
        SetAvailability(action, reason);
        if (reason is not null) UnavailableLabel(sheet, reason);
        return new ExchangeOffer(ExchangeUi(visit ? "ledger-visit" : "ledger-host", partner.Name), preview, attendance, action, reason);
    }

    private ExchangeOffer BuildNationalBrief(Organization owner)
    {
        ClearChildren(_nationalBrief);
        var national = _simulator.PreviewInternationalProgram(owner.Id, InternationalProgramKind.NationalMatch);
        var attendance = _simulator.LowestExchangeAttendanceQuote(owner.Id, InternationalProgramKind.NationalMatch);
        EditorialLabel(_nationalBrief, ExchangeUi("national-heading"), 23, Ink);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 22);
        _nationalBrief.AddChild(row);
        var terms = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        terms.AddThemeConstantOverride("separation", 8);
        row.AddChild(terms);
        BoldLabel(terms, ExchangeUi("national-what") + " · " + KickoffText(national.Date), 19, Ink);
        OverviewLabel(terms, ExchangeDestination(national.Destination), 19, Ink);
        BuildPriceLedger(terms, owner, national.Cost, attendance, "national-line");
        var action = AddButton(row, ExchangeUi("national-action"), () => ArrangeExchange(owner.Id, national.Kind, null));
        action.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        action.SetMeta("program_kind", national.Kind.ToString());
        var reason = ExchangeReason(national.UnavailableReason);
        SetAvailability(action, reason);
        if (reason is not null) UnavailableLabel(_nationalBrief, reason);

        // A national friendly already on the world calendar stays reachable for the group's own matchday plan.
        if (_world.InternationalPrograms.FirstOrDefault(program => program.Kind == InternationalProgramKind.NationalMatch && program.Outcome is null)
                is { } scheduled
            && _world.Fixtures.FirstOrDefault(fixture => fixture.Id == scheduled.FixtureId) is { } nationalFixture
            && nationalFixture.Date >= _world.CurrentDate
            && _simulator.MatchdayVenueFor(owner.Id, nationalFixture.Id) is not null)
        {
            var fixtureId = nationalFixture.Id;
            RoomLink(_nationalBrief, ExchangeUi("national-plan", MatchDate(nationalFixture.Date)), () => OpenMatchday(fixtureId))
                .Name = "exchange-national-matchday";
        }
        return new ExchangeOffer(ExchangeUi("national-what"), national, attendance, action, reason);
    }

    /// <summary>Arrangement fee and the group's own booking are separate payments; the ledger keeps them on separate lines.</summary>
    private void BuildPriceLedger(VBoxContainer parent, Organization owner, decimal arrangement, decimal attendance, string attendanceKey)
    {
        var ledger = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ledger.AddThemeConstantOverride("h_separation", 16);
        ledger.AddThemeConstantOverride("v_separation", 4);
        parent.AddChild(ledger);
        PriceRow(ledger, ExchangeUi("fee-line"), Money(arrangement), false);
        PriceRow(ledger, ExchangeUi(attendanceKey), ExchangeUi("from", Money(attendance)), false);
        var total = arrangement + attendance;
        PriceRow(ledger, ExchangeUi("total-line"), Money(total), true);
        var balance = owner.Cash - total;
        OverviewLabel(parent, ExchangeUi(balance >= 0 ? "remaining" : "short", Math.Abs(balance)), 18, balance >= 0 ? MutedInk : Burgundy);
    }

    private void PriceRow(GridContainer ledger, string caption, string amount, bool total)
    {
        var label = total ? BoldLabel(ledger, caption, 19, Ink) : OverviewLabel(ledger, caption, 19, Ink);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var value = total ? BoldLabel(ledger, amount, 19, Ink) : OverviewLabel(ledger, amount, 19, Ink);
        value.AddThemeFontOverride("font", _figureFont);
        value.AutowrapMode = TextServer.AutowrapMode.Off;
        value.HorizontalAlignment = HorizontalAlignment.Right;
    }

    private void UnavailableLabel(Container parent, string reason) =>
        OverviewLabel(parent, ExchangeUi("unavailable", reason), 18, Burgundy);

    private string KickoffText(DateOnly date)
    {
        var days = date.DayNumber - _world.CurrentDate.DayNumber;
        return days > 0 ? ExchangeUi("kickoff", MatchDate(date), days) : ExchangeUi("kickoff-today", MatchDate(date));
    }

    private string LeaseLine(string type,HarbourLease lease)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var date=LongDate(lease.Hearing());
        return type switch
        {
            HarbourLease.Opened=>T($"Northport Athletic · Harbour Field rent {HarbourLease.Rent}. Visit reserve {HarbourLease.Reserve}. Hearing on {date}.",
                $"Northport Athletic · Аренда Harbour Field стоит {HarbourLease.Rent}. Из взноса за обмен отложено {HarbourLease.Reserve}. Решение {date}."),
            HarbourLease.Assessed=>T($"Northport · {lease.Assessment.Attended} visitors. City contribution {HarbourLease.MatchFunding(lease.Assessment.Attended)}. Shortfall {lease.Gap()}.",
                $"Нортпорт · Гостей от группы {lease.Assessment.Attended}. Город выделил {HarbourLease.MatchFunding(lease.Assessment.Attended)}. Не хватает {lease.Gap()}."),
            HarbourLease.Paid=>T($"The visiting group paid {lease.Gap()} directly towards the ground lease.",
                $"Группа гостей внесла {lease.Gap()} на аренду поля."),
            HarbourLease.Extended=>T("Northport Athletic renewed the lease. The club retains its registration.",
                "Northport Athletic продлил аренду. Регистрация клуба сохранена."),
            _=>T("Northport Athletic dissolved after losing its ground. The stand assembly and earlier records remain.",
                "Northport Athletic распущен после потери поля. Объединение болельщиков и прежние записи сохранились.")
        };
    }

    private void ShowLeaseAccount(Organization owner)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.NorthportLease is not { } lease)
        {
            if (_simulator.NorthportReview(owner.Id) is not { } offer) return;
            Rule(_exchangeLead,RuleInk,1);
            OverviewLabel(_exchangeLead,T(
                $"Optional scenario · The city's grant depends on turnout. Without {HarbourLease.Rent} for the ground the host club will dissolve. New games with them wait for the hearing.",
                $"Дополнительный сценарий · Выплата города зависит от явки. Если не собрать {HarbourLease.Rent} за поле, клуб хозяев распустят. Новые встречи с ним отложат до решения."),17,Ink).Name="field-intro";
            RoomLink(_exchangeLead,T("Play the Harbour Field lease appeal","Начать сбор за Harbour Field"),()=>RunCultureAction(()=>
                LeaseLine(HarbourLease.Opened,_simulator.FollowNorthport(offer)))).Name="field-enroll";
            return;
        }
        if(lease.Review!=null || _simulator.PortRenewal(owner.Id)!=null)
        {
            PortLicences(owner,lease);
            var records=Columns(_exchangeLead,12);
            var original=RoomLink(records,"Harbour Field · "+MatchDate(lease.Hearing()),
                ()=>OpenArchiveRecord(lease.Ruling.Id));
            original.Name="field-source";
            original.TooltipText=LeaseLine(HarbourLease.Closed,lease);
            foreach(var registration in _world.PortRegistrations)
            {
                var bid=HarbourBid.Bids().Single(b=>b.Club==registration.Club);
                var link=RoomLink(records,bid.End,()=>OpenArchiveRecord(registration.Record));
                link.Name=bid.Claim==HarbourClaim.Dockers ? "charter-dockers" : "charter-printers";
                link.SetMeta("source",registration.Record.Value.ToString("N"));
                link.TooltipText=CharterReport(registration);
            }
            return;
        }
        Rule(_exchangeLead,RuleInk,2);
        var headline=BoldLabel(_exchangeLead,"HARBOUR FIELD    /    "+MatchDate(lease.Hearing()),19,Burgundy);
        headline.Name="field-account";
        var type=lease.Ruling is { } result ? (result.Renewed ? HarbourLease.Extended : HarbourLease.Closed)
            : lease.Grant!=null ? HarbourLease.Paid : lease.Assessment!=null ? HarbourLease.Assessed : HarbourLease.Opened;
        var source=lease.Ruling?.Id ?? lease.Grant?.Record ?? lease.Assessment?.Id ?? lease.Opening;
        headline.SetMeta("source",source.Value.ToString("N"));
        OverviewLabel(_exchangeLead,LeaseLine(type,lease),18,Ink).Name="field-balance";
        if (lease.Assessment!=null && lease.Ruling==null)
            OverviewLabel(_exchangeLead,T($"Ground rent {HarbourLease.Rent}   /   Visit reserve {HarbourLease.Reserve}   /   Due by {LongDate(lease.Hearing().AddDays(-1))}",
                $"Аренда {HarbourLease.Rent}   /   Из взноса {HarbourLease.Reserve}   /   Срок до {LongDate(lease.Hearing().AddDays(-1))}"),16,MutedInk);
        if (lease.Assessment==null)
            OverviewLabel(_exchangeLead,T($"The city adds {HarbourLease.PerVisitor} per visiting supporter, up to 60. A booking alone earns nothing.",
                $"Город добавит по {HarbourLease.PerVisitor} за каждого приехавшего гостя, до 60. Одной брони мало."),16,MutedInk);
        else if (lease.Ruling==null && lease.Grant==null && lease.Gap()>0m && owner.Id==lease.Visitor)
        {
            OverviewLabel(_exchangeLead,T("The club will dissolve if the balance stays unpaid. No ownership changes hands.",
                "Если не собрать остаток, клуб распустят. Взнос не даёт доли в клубе."),16,Burgundy);
            var grant=AddButton(_exchangeLead,T($"Pay from group funds · {lease.Gap()}",$"Из кассы группы · {lease.Gap()}"),()=>RunCultureAction(()=>
                LeaseLine(HarbourLease.Paid,_simulator.CoverNorthport(lease))));
            grant.Name="field-grant";
            SetAvailability(grant,_simulator.CanFundLease(lease) ? null : T("Insufficient funds or authority.","Недостаточно средств или нет полномочий."));
        }
        RoomLink(_exchangeLead,T("Open the lease record","Открыть запись об аренде"),
            ()=>OpenArchiveRecord(source)).Name="field-source";
        if (lease.Ruling is {Renewed:false}) ShowHarbourBids(owner,lease);
    }

    private string CharterLine(HarbourBid bid) => bid.Claim==HarbourClaim.Dockers
        ? BiographyText("Dockers want to keep the port's open meetings. Every member has a vote.",
            "Портовики сохраняют традицию открытых собраний. Право голоса есть у каждого.")
        : BiographyText("Printers want to teach the next generation to publish match programmes. A council runs the end.",
            "Печатники учат новое поколение выпускать программки. Трибуной руководит совет.");

    private string CharterReport(PortRegistration charter)
    {
        var bid=HarbourBid.Bids().Single(b=>b.Claim==charter.Claim);
        return BiographyText($"{bid.End} registered {bid.ClubName} for friendlies in Norhaven at {bid.Field}. {OrganizationName(charter.Sponsor)} paid {bid.Fee}. Northport Athletic's records and property remain separate.",
            $"{bid.End} зарегистрировали {bid.ClubName} для товарищеских матчей в Норхейвене. Поле — {bid.Field}. Взнос {bid.Fee} оплатила группа {OrganizationName(charter.Sponsor)}. История и имущество Northport Athletic остались у прежних владельцев.")
            +" "+CharterLine(bid);
    }

    private string LicenceText(PortReview file,string topic)
    {
        var t=file.Terms;
        string T(string en,string ru)=>BiographyText(en,ru);
        var shortName=_world.Clubs[t.Short.Club].Name;
        var active=_world.Clubs[t.Host.Club].Name;
        return topic switch
        {
            PortReview.Open=>T($"The association reviews {shortName} on {MatchDate(t.Due())}. Shortfall {t.Gap()}.",
                $"Федерация рассмотрит заявку {shortName} {MatchDate(t.Due())}. Не хватает {t.Gap()}."),
            PortReview.Paid=>T($"{OrganizationName(t.Sponsor)} paid {t.Gap()} towards {shortName}'s licence. No ownership rights.",
                $"{OrganizationName(t.Sponsor)} внесли {t.Gap()} за лицензию {shortName}. Долю в клубе взнос не даёт."),
            PortReview.Retained=>T($"{shortName} restructured its finances. Both clubs retain their own registrations.",
                $"{shortName} прошёл реструктуризацию. Оба клуба сохранили свои лицензии."),
            PortReview.Combined=>T($"{shortName} merged into {active}. Only {active} keeps a place in the exchange.",
                $"{shortName} вошёл в состав {active}. Право на новые обмены осталось у {active}."),
            _=>T($"{shortName} is insolvent. Its registration ended without a successor. {active} can still play.",
                $"{shortName} обанкротился. Регистрация закрыта без преемника. {active} продолжает играть.")
        };
    }

    private void PortLicences(Organization owner,HarbourLease lease)
    {
        var review=lease.Review;
        var terms=review?.Terms??_simulator.PortRenewal(owner.Id);
        if(terms==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        string Line(PortAccount account)=>_world.Clubs[account.Club].Name+"  ·  "+
            T($"attended {account.Attended}   /   grant {account.Recognized} of {PortTerms.Licence}",
                $"пришли {account.Attended}   /   зачтено {account.Recognized} из {PortTerms.Licence}");
        Rule(_exchangeLead,RuleInk,1);
        BoldLabel(_exchangeLead,T("PORT LICENCES","ЛИЦЕНЗИИ ПОРТА"),19,Burgundy).Name="port-accounts";
        if(review?.Ruling==null) OverviewLabel(_exchangeLead,T("The city credits 20 per visitor in the port, 10 on the return leg.",
            "Город засчитывает по 20 за гостя в порту и по 10 на ответном матче."),16,MutedInk);
        if(review?.Ruling==null) foreach (var account in new[]{terms.Short,terms.Host})
        {
            if(!_world.History.Any(h=>h.Id==account.Receipt && _simulator.IsHistoryVisibleTo(h,owner.Id)))
            {
                OverviewLabel(_exchangeLead,Line(account),17,Ink);
                continue;
            }
            var link=RoomLink(_exchangeLead,Line(account),()=>OpenArchiveRecord(account.Receipt));
            link.Name=account==terms.Short?"port-short":"port-host";
            link.SetMeta("source",account.Receipt.Value.ToString("N"));
        }
        var risk=_world.Clubs[terms.Short.Club].Name;
        var able=_world.Clubs[terms.Host.Club].Name;
        if(review?.Ruling==null && review?.Aid==null)
        {
            var warning=terms.Shared
                ? T($"Shared attendance permits a merger into {able} if the shortfall remains.",
                    $"Есть участник обоих обменов. Без взноса клуб войдёт в состав {able}.")
                : T("No shared attendee. Without funding the club will go bankrupt and lose its place.",
                    "Общих участников нет. Без взноса клуб обанкротится и лишится лицензии.");
            OverviewLabel(_exchangeLead,T($"{risk} needs {terms.Gap()}. ",$"Для {risk} не хватает {terms.Gap()}. ")+warning,
                17,Burgundy).Name="port-terms";
        }
        if(review==null)
        {
            OverviewLabel(_exchangeLead,T("Filing pauses new agreements with both clubs for seven days. The group may cover the gap during that time.",
                "После подачи на семь дней остановят новые договоры с обоими клубами. За это время группа может внести разницу."),17,Ink);
            AddButton(_exchangeLead,T("File both reports · free","Подать оба отчёта · бесплатно"),
                ()=>RunCultureAction(()=>LicenceText(_simulator.FilePortReview(terms),PortReview.Open))).Name="port-file";
            return;
        }
        var item=review.Evidence().Last();
        var result=OverviewLabel(_exchangeLead,LicenceText(review,item.Type),18,Ink);
        result.Name="port-verdict";
        result.SetMeta("state",item.Type);
        if(review.Ruling==null && review.Aid==null && owner.Id==terms.Sponsor && _simulator.IsPlayerControlled(owner.Id))
        {
            var action=AddButton(_exchangeLead,T($"Pay {terms.Gap()} from group funds · no shares",
                $"Из кассы группы {terms.Gap()} · без доли в клубе"),
                ()=>RunCultureAction(()=>LicenceText(_simulator.SupportPort(review),PortReview.Paid)));
            action.Name="port-support";
            SetAvailability(action,_simulator.CanSupportPort(review) ? null :
                T("Check the group's balance and date.","Проверьте кассу и срок."));
        }
        RoomLink(_exchangeLead,MatchDate(item.Date)+"   /   "+T("Open record","Открыть запись"),
            ()=>OpenArchiveRecord(item.Id)).Name="port-register";
    }

    private void ShowHarbourBids(Organization owner,HarbourLease lease)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var canFile=owner.Id==lease.Visitor && _simulator.IsPlayerControlled(owner.Id);
        if (!canFile && _world.PortRegistrations.Count==0) return;
        Rule(_exchangeLead,RuleInk,1);
        BoldLabel(_exchangeLead,T("WHO CARRIES THE TRADITION?","КТО ПРОДОЛЖИТ ТРАДИЦИЮ?"),18,Burgundy).Name="port-claims";
        OverviewLabel(_exchangeLead,T("Each new club can play friendlies. The fee goes to the association. No shares, members or trophies transfer.",
            "Новые клубы могут играть товарищеские матчи. Взнос получает федерация. Доли, участники и трофеи не переходят."),17,Ink);
        foreach (var bid in HarbourBid.Bids())
        {
            var charter=_world.PortRegistrations.FirstOrDefault(c=>c.Claim==bid.Claim);
            if (charter==null && !canFile) continue;
            var key=bid.Claim==HarbourClaim.Dockers ? "dockers" : "printers";
            BoldLabel(_exchangeLead,$"{bid.ClubName}    /    {bid.Field}",18,Ink);
            OverviewLabel(_exchangeLead,CharterLine(bid),17,MutedInk);
            if (charter!=null)
            {
                var source=RoomLink(_exchangeLead,$"{bid.End}   /   {MatchDate(charter.Filed)}   /   "+T("Registration","Регистрация"),
                    ()=>OpenArchiveRecord(charter.Record));
                source.Name="charter-"+key;
                source.SetMeta("source",charter.Record.Value.ToString("N"));
            }
            else
            {
                var pay=AddButton(_exchangeLead,T($"Pay {bid.End}'s fee · {bid.Fee}",$"Оплатить регистрацию {bid.End} · {bid.Fee}"),
                    ()=>RunCultureAction(()=>CharterReport(_simulator.SponsorHarbour(owner.Id,bid))));
                pay.Name="sponsor-"+key;
                SetAvailability(pay,_simulator.CanSponsorHarbour(owner.Id,bid) ? null :
                    T("Check available funds and registration.","Проверьте кассу и регистрацию."));
            }
        }
    }

    private void BuildExchangeLead(Organization owner, IReadOnlyList<(InternationalProgram Program, Fixture Fixture)> programs,
        IReadOnlyList<ExchangeOffer> offers)
    {
        ClearChildren(_exchangeLead);
        OverviewLabel(_exchangeLead, ExchangeUi("lead-kicker"), 17, Burgundy);
        ExchangeLicenceDates(_exchangeLead,owner.Id,true);
        ShowPassageQuote(owner);
        ShowTwinEditions(owner);
        if(_world.RegisterFor(owner.ClubId)!=null)
        {
            ShowCircuitBulletin(owner);
            return;
        }
        ShowLeaseAccount(owner);

        // The national friendly is on everyone's calendar, so another organizer's fixture can also await this group's booking.
        var calendar = programs.ToList();
        if (_world.InternationalPrograms.FirstOrDefault(program => program.Kind == InternationalProgramKind.NationalMatch
                && program.OrganizerId != owner.Id) is { } national
            && _world.Fixtures.FirstOrDefault(fixture => fixture.Id == national.FixtureId) is { } nationalFixture)
            calendar.Add((national, nationalFixture));

        string closedNote = null;
        foreach (var (program, fixture) in calendar.Where(entry => entry.Program.Outcome is null && entry.Fixture.Date >= _world.CurrentDate)
                     .OrderBy(entry => entry.Fixture.Date))
        {
            if (_simulator.CancelledMatchdayPlanFor(owner.Id, fixture.Id)?.Cancellation is { } withdrawn)
            {
                closedNote ??= CancelledTravelText(withdrawn);
                continue;
            }
            if (_simulator.MatchdayPlanFor(owner.Id, fixture.Id) is not null) continue;
            var options = _simulator.PreviewMatchdayOptions(owner.Id, fixture.Id);
            if (options.Count == 0) continue;
            var open = options.Where(option => option.UnavailableReason is null).ToList();
            if (open.Count == 0)
            {
                closedNote ??= ExchangeUi("lead-closed", FixtureLabel(fixture), MatchDate(fixture.Date),
                    MatchdayBookingReason(options[0].UnavailableReason, fixture, options[0]));
                continue;
            }
            LeadBooking(owner, program, fixture, open.MinBy(option => option.Option.Cost));
            return;
        }

        // During a hearing the filing or grant is the pending decision. A
        // paid fixture still takes precedence above. The national match has
        // its own terms below, without another summary inside the hearing.
        if(_world.NorthportLease?.Review is {Ruling:null} || _simulator.PortRenewal(owner.Id)!=null) return;
        var available = offers.Where(offer => offer.Reason is null)
            .OrderBy(offer => offer.Preview.Date).ThenBy(offer => offer.Preview.Kind).ToList();
        if (available.Count > 0)
        {
            var first = available[0];
            EditorialLabel(_exchangeLead, available.Count > 1 ? ExchangeUi("lead-choose", available.Count) : ExchangeUi("lead-one"), 28, Ink);
            BoldLabel(_exchangeLead, KickoffText(first.Preview.Date), 20, Ink);
            OverviewLabel(_exchangeLead, ExchangeUi("lead-earliest", first.Title, ExchangeDestination(first.Preview.Destination)), 19, Ink);
            OverviewLabel(_exchangeLead, ExchangeUi("lead-price", Money(first.Preview.Cost), Money(first.Attendance),
                Money(first.Preview.Cost + first.Attendance)), 19, Ink);
            var target = first.Action;
            RoomLink(_exchangeLead, ExchangeUi("lead-review"), () =>
            {
                if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree()) return;
                _campaignScroll.EnsureControlVisible(target);
                target.GrabFocus();
            }).Name = "exchange-lead-proposal";
        }
        else
        {
            EditorialLabel(_exchangeLead, ExchangeUi("lead-none"), 28, Ink);
            foreach (var reason in offers.Select(offer => offer.Reason).Where(reason => reason is not null).Distinct())
                OverviewLabel(_exchangeLead, ExchangeUi("unavailable", reason), 19, Burgundy);
            if (calendar.Where(entry => entry.Program.Outcome is null && entry.Fixture.Date >= _world.CurrentDate)
                    .OrderBy(entry => entry.Fixture.Date).Select(entry => entry.Fixture).FirstOrDefault() is { } next)
            {
                BoldLabel(_exchangeLead, ExchangeUi("lead-next-fixture", MatchDate(next.Date), FixtureLabel(next)), 19, Ink);
                if (_simulator.MatchdayVenueFor(owner.Id, next.Id) is not null)
                {
                    var nextId = next.Id;
                    RoomLink(_exchangeLead, ExchangeUi("open-matchday"), () => OpenMatchday(nextId)).Name = "exchange-lead-matchday";
                }
            }
        }
        if (closedNote is not null) OverviewLabel(_exchangeLead, closedNote, 18, MutedInk);
    }

    private void LeadBooking(Organization owner, InternationalProgram program, Fixture fixture, MatchdayPlanPreview cheapest)
    {
        EditorialLabel(_exchangeLead, ExchangeUi("lead-book-title", FixtureLabel(fixture)), 28, Ink);
        var (ground, city) = _world.VenueOf(fixture);
        BoldLabel(_exchangeLead, $"{KickoffText(fixture.Date)} · {ground} · {city}", 20, Ink);
        OverviewLabel(_exchangeLead, program.OrganizerId == owner.Id
            ? ExchangeUi("lead-fee-paid", Money(program.Cost), MatchDate(program.AgreedOn))
            : ExchangeUi("arranged-by", OrganizationName(program.OrganizerId)), 19, Ink);
        var deadline = fixture.Date.AddDays(-Math.Max(1, cheapest.BookingDays));
        OverviewLabel(_exchangeLead, ExchangeUi("lead-book-cheapest", OptionLabel(cheapest.Option.Id), Money(cheapest.Option.Cost),
            MatchDate(deadline)), 19, Ink);
        var fixtureId = fixture.Id;
        RoomLink(_exchangeLead, ExchangeUi("lead-open-booking"), () => OpenMatchday(fixtureId)).Name = "exchange-lead-matchday";
    }

    private void ArrangeExchange(OrganizationId owner, InternationalProgramKind kind, OrganizationId? partner)
    {
        RunCultureAction(() =>
        {
            var program = _simulator.ArrangeInternationalProgram(owner, kind, partner);
            _exchangeFixture = program.FixtureId;
            return ExchangeUi("added");
        });
    }

    private string FestivalTitle(FestivalKind kind) => kind switch
    {
        FestivalKind.PrintDuel => BiographyText("Two-colour print duel","Конкурс двухцветных оттисков"),
        FestivalKind.TargetCup => BiographyText("Target cup","Кубок точности"),
        _ => BiographyText("Stand stories","Истории трибун")
    };

    private string FestivalCut(ArtMotif cut) => cut switch
    {
        ArtMotif.Block => BiographyText("Block","Плашка"),
        ArtMotif.Band => BiographyText("Stripe","Полоса"),
        ArtMotif.Wedge => BiographyText("Wedge","Клин"),
        _ => BiographyText("Checks","Шашки")
    };

    private static GridContainer FestivalGrid(Container parent,bool organizer)
    {
        var grid=new GridContainer { Name=organizer ? "festival-plate-a" : "festival-plate-b",
            SizeFlagsVertical=SizeFlags.ShrinkCenter };
        grid.AddThemeConstantOverride("v_separation",0);
        grid.AddThemeConstantOverride("h_separation",0);
        parent.AddChild(grid);
        return grid;
    }

    private void FestivalProof(GridContainer grid,ArtMotif cut,bool organizer,int size)
    {
        var pattern=FestivalPress.Plate(cut,organizer);
        grid.AccessibilityName=FestivalCut(cut);
        DrawCultureGrid(grid,pattern,cellSize:size);
        grid.SetMeta("pattern",pattern.ToArray());
    }

    private OptionButton FestivalSelector(Container sheet,InternationalProgram programme,bool organizer)
    {
        int target=FestivalPress.Target(programme);
        BoldLabel(sheet,BiographyText($"Ink brief · {target} of 50 squares",$"Задание · закрасить {target} из 50 клеток"),17,Burgundy);
        var row=Columns(sheet,10);
        var grid=FestivalGrid(row,organizer);
        var notes=ColumnBody(row);
        var selector=new OptionButton { Name="festival-cut",SizeFlagsHorizontal=SizeFlags.ExpandFill };
        StyleHeadlineSelector(selector);
        foreach (var motif in Enum.GetValues<ArtMotif>()) selector.AddItem(FestivalCut(motif));
        notes.AddChild(selector);
        var marks=OverviewLabel(notes,"",16,Ink);
        void Change(int index)
        {
            var motif=(ArtMotif)index;
            FestivalProof(grid,motif,organizer,11);
            int coverage=FestivalPress.Coverage(motif);
            int basic=FestivalPress.Score(programme,motif,0,false);
            int master=FestivalPress.Score(programme,motif,2,false);
            string points=basic==master ? basic.ToString() : $"{basic}–{master}";
            marks.Text=BiographyText($"Ink {coverage} · {points}/80",$"Краска {coverage} · {points}/80");
        }
        selector.ItemSelected+=index=>Change((int)index);
        selector.Select((int)FestivalPress.HouseCut(programme));
        Change(selector.Selected);
        OverviewLabel(sheet,BiographyText(
            "One adult printer per stand. Two past display or culture days help with checks and wedges. Different cuts earn 20 extra points each.",
            "По одному взрослому от трибуны. Опыт двух перформансов или встреч за год помогает с шашками и клином. За разные рисунки обе стороны получают ещё 20 баллов."),16,Ink);
        return selector;
    }

    private void FestivalEntryPrint(Container parent,InternationalProgram programme,bool organizer,int size)
    {
        var press=programme.Festival!;
        var result=press.Result!;
        var cut=organizer ? press.Cut!.Value : press.GuestCut(programme);
        var mark=organizer ? result.Home : result.Away;
        var row=Columns(parent,12);
        var grid=FestivalGrid(row,organizer);
        FestivalProof(grid,cut,organizer,size);
        var notes=ColumnBody(row);
        var author=organizer ? programme.OrganizerId : programme.PartnerId!.Value;
        BoldLabel(notes,OrganizationName(author),16,Burgundy);
        OverviewLabel(notes,FestivalCut(cut)+$" · {mark}/100"+BiographyText(" · ink "," · краска ")+
            $"{FestivalPress.Coverage(cut)}/{FestivalPress.Target(programme)}",16,Ink);
    }

    private void FestivalLineage(Container page,EventId record,EventId? shown)
    {
        if (!FestivalEdition.Register(_world).TryGetValue(record,out var edition) || edition.Previous==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var stage=edition.Stage switch
        {
            FestivalRun.Repeat=>T("Return in the same cycle","Повторная встреча"),
            FestivalRun.Resumed=>T("Back after a break","Возвращение после перерыва"),
            FestivalRun.Interrupted=>T("Run interrupted","Серия прервалась"),
            FestivalRun.Renewed=>T("Another season","Новый сезон"),
            _=>T("First edition","Первая встреча")
        };
        var line=BoldLabel(page,stage+T($" · {edition.Held} held · {edition.Seasons} consecutive seasons",
            $" · встреч состоялось {edition.Held} · сезонов подряд {edition.Seasons}"),16,Burgundy);
        line.Name="festival-lineage";
        line.SetMeta("stage",edition.Stage.ToString());
        line.SetMeta("seasons",edition.Seasons);
        line.SetMeta("held",edition.Held);
        line.SetMeta("moved",edition.Moved);
        var host=edition.Moved ? T("New host · ","Новый хозяин · ") : T("Host · ","Принимает · ");
        string change=edition.AudienceChange==0 ? "" : T($" · participants {edition.AudienceChange:+0;-0}",
            $" · участников {edition.AudienceChange:+0;-0}");
        OverviewLabel(page,host+OrganizationName(edition.Host)+change,16,Ink);
        void Link(EventId id,string text,string name)
        {
            var link=RoomLink(page,text,()=>OpenArchiveRecord(id));
            link.Name=name;
            link.SetMeta("source",id.Value.ToString());
        }
        if (edition.Previous!=shown)
            Link(edition.Previous.Value,T("Previous edition","Предыдущая встреча"),"festival-previous");
        if (edition.LastPlayed is { } held && held!=edition.Previous && held!=shown)
            Link(held,T("Last completed meeting","Последняя состоявшаяся встреча"),"festival-last-played");
    }

    private void RecollectionRoster(FixtureId fixture,decimal? fee=null)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_simulator.ReturningDelegates(fixture) is not { } list) return;
        Rule(_exchangeSources,Burgundy,1);
        var note=list.Count==0 ? T("No returning speaker in our projected party.",
            "В нашей заявке пока нет участников прошлой встречи.")
            : T("Our former speakers on the travel forecast · ","В нашей заявке из прошлых рассказчиков · ")+
                string.Join(", ",list.Select(id=>CharacterName(id)));
        var names=OverviewLabel(_exchangeSources,note,17,Ink);
        names.Name="reunion-party";
        names.SetMeta("size",list.Count);
        if (fee is not { } due) return;
        var cash=GetSelectedOrganization().Cash;
        var remaining=cash-due;
        var terms=T("Treasury · ","В кассе · ")+Money(cash)+(remaining>=0
            ? T("   /   After room hire · ","   /   После аренды · ")+Money(remaining)
            : T("   /   Short by · ","   /   Не хватает · ")+Money(-remaining));
        var balance=OverviewLabel(_exchangeSources,terms,17,remaining<0 ? Burgundy : Ink);
        balance.Name="reunion-cost";
        balance.SetMeta("affordable",remaining>=0);
    }

    private void RecollectionOffer(InternationalProgram programme,InternationalProgram earlier)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var source=earlier.Festival!.Result!.Record;
        var day=MatchDate(earlier.Outcome!.On);
        var fee=SupporterFestival.Price(FestivalKind.StoryTable,false);
        RecollectionRoster(programme.FixtureId,fee);
        RoomLink(_festivalSheet,T("Last meeting   /   ","Прошлая встреча   /   ")+day,
            ()=>OpenArchiveRecord(source)).Name="reunion-source";
        var caption=T("Joint account","Совместный рассказ");
        var book=RoomLink(_festivalSheet,caption+"   /   "+T("Pay ","Оплатить ")+Money(fee),()=>RunCultureAction(()=>
        {
            _simulator.InviteRecollection(programme.FixtureId,source);
            _exchangeFixture=programme.FixtureId;
            return caption+"   /   −"+Money(fee);
        }));
        book.Name="reunion-book";
        SetAvailability(book,_world.Organizations[programme.OrganizerId].Cash<fee
            ? T("Group funds are short.","Не хватает денег группы.") : null);
        OverviewLabel(_festivalSheet,RecollectionTerms(),16,Ink);
    }

    private string RecollectionTerms()=>BiographyText(
        "Two speakers per side instead of three. Both sides add a story if the invitation is accepted and a speaker from each returns.",
        "По два места вместо трёх. Каждая группа добавит по истории, если вторая сторона согласится и от обеих выступят участники прошлой встречи.");

    private void RecollectionReceipt(SupporterFestival meeting,EventId source)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var first=_world.InternationalPrograms.Single(p=>p.Festival?.Result?.Record==source);
        var date=MatchDate(first.Outcome!.On);
        var link=RoomLink(_festivalSheet,T("Joint account   /   ","Совместный рассказ   /   ")+date,
            ()=>OpenArchiveRecord(source));
        link.Name="reunion-source";
        link.SetMeta("source",source.Value.ToString());
        string line=meeting.Result is not { } result
            ? meeting.Reply is {Accepted:false} ? T("The shared story was declined.","От общего рассказа отказались.") : RecollectionTerms()
            : result.Sources.Contains(source)
                ? T("Both groups told their side of the earlier meeting.","Обе группы рассказали о прошлой встрече.")
                : T("No joint account was recorded.","Совместный рассказ не записали.");
        OverviewLabel(_festivalSheet,line,16,Ink).Name="reunion-status";
    }

    private void ExchangeFestival(InternationalProgram programme, Fixture fixture, OrganizationId selected)
    {
        if (programme.PartnerId is not { } partner) return;
        var owner=programme.OrganizerId;
        var sponsor=selected==owner;
        var sheet=_festivalSheet;
        string T(string en,string ru)=>BiographyText(en,ru);
        string Title(FestivalKind kind) => FestivalTitle(kind);
        var forward=_simulator.MatchdayPlanFor(owner,fixture.Id);
        var other=_simulator.MatchdayPlanFor(partner,fixture.Id);
        bool canAct=_simulator.IsPlayerControlled(selected) && programme.Outcome==null;
        if (programme.Festival is not { } meeting)
        {
            if (!canAct || !sponsor || forward==null || fixture.Date.DayNumber-_world.CurrentDate.DayNumber<2) return;
            var prior=SupporterFestival.Prior(_world,programme,_world.CurrentDate);
            Rule(sheet,Burgundy,1);
            BoldLabel(sheet,T("After the match","После матча"),19,Burgundy);
            OverviewLabel(sheet,T("Invite the other stand. The venue is prepaid even if the trip falls through. Each group needs its own match booking.",
                "Пригласите другую трибуну. Аренда без возврата даже при срыве поездки. Каждая группа отдельно бронирует матч."),16,Ink);
            OverviewLabel(sheet,T("Past journeys add stories. A shared away day earns the pair a bonus hit.",
                "Прошлые выезды добавляют истории. Совместный выезд даёт паре бонусное попадание."),16,Ink);
            if (prior!=null)
                RoomLink(sheet,T("Previous meeting · save 6","Прошлая встреча · скидка 6"),()=>OpenArchiveRecord(prior.Value)).Name="festival-return";
            if (prior==null && SupporterFestival.LastBeforeBreak(_world,programme,_world.CurrentDate) is { } past)
                RecollectionOffer(programme,past);
            foreach (var kind in Enum.GetValues<FestivalKind>())
            {
                var fee=SupporterFestival.Price(kind,prior!=null);
                var choice=kind==FestivalKind.PrintDuel ? FestivalSelector(sheet,programme,true) : null;
                var terms=kind==FestivalKind.PrintDuel ? T("The organizer brings the ink.","Краску привозит организатор.") :
                    kind==FestivalKind.StoryTable ? T("1–3 per side · bring passport stories","По 1–3 человека · истории поездок") :
                    T("2 per side · three shots each","По двое · три удара на игрока");
                var book=RoomLink(sheet,Title(kind)+"   /   "+T("Pay ","Оплатить ")+Money(fee),()=>RunCultureAction(()=>
                {
                    _simulator.InviteFestival(fixture.Id,kind,choice==null ? null : (ArtMotif)choice.Selected);
                    _exchangeFixture=fixture.Id;
                    return Title(kind)+"   /   −"+Money(fee);
                }));
                book.Name="festival-book-"+kind;
                SetAvailability(book,_world.Organizations[owner].Cash<fee ? T("Group funds are short.","Не хватает денег группы.") : null);
                OverviewLabel(sheet,terms,16,Ink);
            }
            return;
        }

        Rule(sheet,Burgundy,1);
        BoldLabel(sheet,Title(meeting.Kind)+"   /   "+MatchDate(fixture.Date),19,Burgundy);
        if (meeting.Recollection is { } source)
        {
            RecollectionReceipt(meeting,source);
            if (meeting.Result==null) RecollectionRoster(programme.FixtureId);
        }
        if (meeting.Result is { } result)
        {
            var outcome=result.State switch
            {
                FestivalState.Withdrawn=>T("Travel cancelled","Поездка отменена"),
                FestivalState.Declined=>T("Invitation declined","Приглашение отклонено"),
                FestivalState.ShortTeam=>T("Two players needed on each side","Не набралось по два игрока"),
                FestivalState.Empty=>T("A delegation was absent","Одна из групп не приехала"),
                _ when meeting.Kind==FestivalKind.PrintDuel=>T("Jury scores","Оценки жюри"),
                _ when meeting.Kind==FestivalKind.StoryTable=>T("Stories shared","Обмен историями"),
                _=>T("Shots on target","Попадания в цель")
            };
            var held=result.State==FestivalState.Held;
            if (held) outcome+=meeting.Kind!=FestivalKind.StoryTable
                ? $"   /   {result.Home} – {result.Away}" : $"   /   {result.Home+result.Away}";
            if (held && meeting.Kind!=FestivalKind.StoryTable && result.Home==result.Away)
                outcome+=T(" · draw"," · ничья");
            var status=OverviewLabel(sheet,outcome,18,Ink);
            status.Name="festival-result";
            status.SetMeta("state",result.State.ToString());
            if (held && meeting.Kind==FestivalKind.PrintDuel)
            {
                FestivalEntryPrint(sheet,programme,true,11);
                FestivalEntryPrint(sheet,programme,false,11);
                if (result.Home!=result.Away)
                    BoldLabel(sheet,T("Winner · ","Победа · ")+OrganizationName(result.Home>result.Away ? owner : partner),17,Burgundy);
            }
            var attendees=sponsor ? result.Hosts : result.Guests;
            if (attendees.Length>0)
                OverviewLabel(sheet,(held && meeting.Kind==FestivalKind.StoryTable ? T("Speakers · ","Рассказчики · ")
                    : T("Our side · ","От нас · "))+string.Join(", ",attendees.Select(id=>CharacterName(id))),16,Ink);
            if (held)
            {
                OverviewLabel(sheet,T("A return visit within 550 days costs 6 less.","Следующая встреча в течение 550 дней обойдётся на 6 дешевле."),16,Ink);
                var trips=result.Sources.Count(id=>id!=meeting.Recollection);
                if (meeting.Kind==FestivalKind.StoryTable && trips>0)
                    OverviewLabel(sheet,T($"Past trips remembered · {trips}",$"Вспомнили поездки · {trips}"),16,Ink);
            }
            if (held && result.Sources.Length!=0 && meeting.Kind==FestivalKind.TargetCup)
                OverviewLabel(sheet,T("Shared away trips earned an extra hit.","Совместный выезд принёс дополнительное попадание."),16,Ink);
            RoomLink(sheet,T("Festival record","Запись о встрече"),()=>OpenArchiveRecord(result.Record)).Name="festival-record";
            FestivalLineage(sheet,result.Record,meeting.Recollection);
            return;
        }
        var state=meeting.Reply is { } reply
            ? reply.Accepted ? T("Accepted","Участие подтверждено") : T("Declined","Отказ")
            : T("Open invitation · attending groups join unless they decline",
                "Открытое приглашение · приехавшие группы участвуют, если не отказались");
        if (forward==null || _simulator.CancelledMatchdayPlanFor(partner,fixture.Id)!=null)
            state=T("Travel cancelled · venue already paid","Поездка отменена · место уже оплачено");
        else if (other==null && meeting.Reply==null)
            state+=T("\nThe invited group has no match booking.","\nПриглашённая группа не оформила бронь.");
        OverviewLabel(sheet,state,17,Ink).Name="festival-invite";
        if (meeting.Cut is { } print)
        {
            OverviewLabel(sheet,T("Organizer’s cut · ","Оттиск организатора · ")+FestivalCut(print),16,Ink);
            if (meeting.Reply is not { Accepted:false })
                OverviewLabel(sheet,(meeting.Reply==null ? T("Default guest cut · ","По умолчанию у второй стороны · ") :
                    T("Guest cut · ","Оттиск второй стороны · "))+FestivalCut(meeting.GuestCut(programme)),16,Ink);
        }
        if (!canAct || sponsor || meeting.Reply!=null || forward==null) return;
        var replyCut=other!=null && meeting.Kind==FestivalKind.PrintDuel ? FestivalSelector(sheet,programme,false) : null;
        foreach (bool yes in new[]{true,false})
        {
            if (yes && other==null) continue;
            var caption=!yes ? T("Decline invitation","Отказаться от встречи")
                : meeting.Recollection!=null ? T("Agree to tell our side","Согласиться на общий рассказ")
                : T("Accept invitation","Подтвердить участие");
            RoomLink(sheet,caption,()=>RunCultureAction(()=>
            {
                _simulator.AnswerFestival(fixture.Id,yes,yes && replyCut!=null ? (ArtMotif)replyCut.Selected : null);
                _exchangeFixture=fixture.Id;
                return caption;
            })).Name=yes ? "festival-accept" : "festival-decline";
        }
    }

    private void ShowExchangeRecord(int index)
    {
        _exchangeFixture = null;
        _exchangeCounterpart = null;
        ClearChildren(_exchangeSources);
        ClearChildren(_festivalSheet);
        _programFixture.Hide();
        _programPartner.Hide();
        _programDetails.Text = ExchangeUi("empty");
        _programResponse.Text = ExchangeUi("response-empty");
        if (index >= _programRecord.ItemCount || !Guid.TryParse(_programRecord.GetItemMetadata(index).AsString(), out var id)) return;
        _exchangeFixture = new FixtureId(id);
        var group = GetSelectedOrganization().Id;
        var program = _simulator.InternationalProgramsOf(group).FirstOrDefault(item => item.FixtureId == _exchangeFixture);
        var fixture = _world.Fixtures.FirstOrDefault(item => item.Id == _exchangeFixture);
        if (program is null || fixture is null) return;
        var (ground, city) = _world.VenueOf(fixture);
        var organizedHere = program.OrganizerId == group;
        var venue = _world.CountryOf(fixture) is { } country ? $"{ground} · {city} · {country.Name}" : $"{ground} · {city}";
        var lines = new List<string> { venue, ExchangeUi("receipt-kickoff", MatchDate(fixture.Date)) };

        // Only the organizer paid the arrangement fee; the invited group's receipt names the organizer instead.
        if (_simulator.ExchangeStatement(group,fixture.Id) is not { } statement) return;
        var paid=statement.Net;
        if (organizedHere)
            lines.Add(ExchangeUi("receipt-fee", Money(statement.Agreement), MatchDate(program.AgreedOn)));
        else lines.Add(ExchangeUi("arranged-by", OrganizationName(program.OrganizerId)));
        if(organizedHere && _world.Nations is {} series && series.Opening==fixture.Id)
            lines.Add(NationsName()+" · "+Money(statement.Entry)+"   /   "+MatchDate(series.Filed));
        if(organizedHere && program.Shield is {} title)
            lines.Add(ShieldTitle()+" · "+Money(statement.Entry)+"   /   "+MatchDate(title.Filed));

        var withdrawn = _simulator.CancelledMatchdayPlanFor(group, fixture.Id);
        var booking = withdrawn ?? _simulator.MatchdayPlanFor(group, fixture.Id);
        if (booking is not null)
        {
            lines.Add(ExchangeUi("receipt-travel", OptionLabel(booking.OptionId), Money(statement.Plan), MatchDate(booking.ConfirmedOn)));
        }
        else lines.Add(ExchangeUi(program.Outcome is null ? "receipt-travel-open" : "receipt-travel-none"));
        if (withdrawn?.Cancellation is { } cancelled)
        {
            lines.Add(CancelledTravelText(cancelled));
        }
        if (organizedHere && program.Festival is { } meeting)
        {
            lines.Add(BiographyText("Room hire · ","Аренда площадки · ")+Money(statement.Room)+"   /   "+MatchDate(meeting.Booked));
        }
        if (paid > 0) lines.Add(ExchangeUi(withdrawn is null ? "receipt-total" : "receipt-net", Money(paid)));

        if (organizedHere && program.Outcome is { } result) lines.Add(ExchangeUi("attended", result.Participants.Count));
        else if (!organizedHere && booking?.Outcome is { } own) lines.Add(ExchangeUi("attended", own.Attendance));
        else if (!organizedHere && program.Outcome is not null) lines.Add(ExchangeUi("attended", 0));
        else if (withdrawn is null) lines.Add(ExchangeUi(booking is null ? "needs-attendance" : "awaiting-result"));
        _programDetails.Text = string.Join("\n", lines);
        // The guest may inspect the public exchange. Neither the host's cash
        // book nor their private roster is exposed to the other organisation.
        if (booking?.Outcome is { Attendees.Count: >0 } roster)
        {
            var people=OverviewLabel(_exchangeSources,BiographyText("Our delegation · ","От нас · ") +
                string.Join(", ",roster.Attendees.Take(6).Select(id=>CharacterName(id))) +
                (roster.Attendees.Count>6 ? $"  +{roster.Attendees.Count-6}" : ""),17,Ink);
            people.Name="exchange-delegates";
            people.SetMeta("size",roster.Attendees.Count);
        }
        void Evidence(string title,string key,EventId record)
        {
            var link=RoomLink(_exchangeSources,title,()=>OpenArchiveRecord(record));
            link.Name="exchange-proof-"+key;
            link.SetMeta("record",record.Value.ToString("N"));
        }
        if (organizedHere) Evidence(BiographyText("Original agreement","Договор об обмене")+
            "   /   "+MatchDate(program.AgreedOn),"terms",program.AgreementHistoryId);
        if (program.Outcome is { } completed)
            Evidence(BiographyText("Exchange report","Отчёт об обмене")+"   /   "+MatchDate(completed.On),"outcome",completed.HistoryId);
        if (withdrawn?.Cancellation is { } stop)
            Evidence(BiographyText("Travel withdrawal","Отказ от поездки")+"   /   "+MatchDate(stop.CancelledOn),"refund",stop.HistoryId);

        ExchangeFestival(program,fixture,group);
        _programResponse.Text = ExchangeResponse(program, fixture, group, organizedHere);
        _exchangeCounterpart = organizedHere ? program.PartnerId : program.OrganizerId;
        if (_exchangeCounterpart is { } counterpart)
        {
            _programPartner.Text = Ui("matchday-partner-link", OrganizationName(counterpart)) + "  →";
            _programPartner.Show();
        }
        _programFixture.Visible = _simulator.MatchdayVenueFor(group, fixture.Id) is not null;
    }

    /// <summary>
    /// What the other group has on record for this fixture, limited to records this group is allowed to see: the public agreement
    /// and result of the exchange, or the partner's own matchday result when its history entry is visible to this group.
    /// </summary>
    private string ExchangeResponse(InternationalProgram program, Fixture fixture, OrganizationId group, bool organizedHere)
    {
        if (organizedHere && program.PartnerId is null) return ExchangeUi("response-national");
        var other = organizedHere ? program.PartnerId.Value : program.OrganizerId;
        var name = OrganizationName(other);
        var lines = new List<string>
        {
            organizedHere ? ExchangeUi("response-agreed", name, MatchDate(program.AgreedOn))
                : ExchangeUi("response-arranged", name, MatchDate(program.AgreedOn))
        };

        var notice = _world.History.FirstOrDefault(item => item.Type == CampaignSimulator.ExchangeTravelWithdrawalHistoryType
            && item.RelatedEntityIds.Contains(program.Id.Value) && item.RelatedEntityIds.Contains(other.Value)
            && _simulator.IsHistoryVisibleTo(item, group));
        if (notice is not null)
        {
            lines.Add(ExchangeUi("response-withdrew", name, MatchDate(notice.Date)));
            if (program.Outcome is null) return string.Join("\n", lines);
        }

        int? attended = null;
        var recordedOn = fixture.Date;
        if (!organizedHere && program.Outcome is { } result && ExchangeRecordVisible(result.HistoryId, group))
        {
            (attended, recordedOn) = (result.Participants.Count, result.On);
            if (notice is null && attended == 0 && _simulator.CancelledMatchdayPlanFor(other, fixture.Id)?.Cancellation is { } earlier
                && _world.History.Any(item => item.Id == result.HistoryId && item.RelatedEntityIds.Contains(earlier.HistoryId.Value)))
                lines.Add(ExchangeUi("response-withdrew", name, MatchDate(earlier.CancelledOn)));
        }
        else if (organizedHere && _simulator.MatchdayPlanFor(other, fixture.Id)?.Outcome is { } theirs && ExchangeRecordVisible(theirs.HistoryId, group))
            (attended, recordedOn) = (theirs.Attendance, theirs.ResolvedOn);
        else if (notice is not null && fixture.Result is not null)
            attended = 0;

        if (attended is { } count)
            lines.Add(count > 0 ? ExchangeUi("response-attended", name, count, MatchDate(recordedOn))
                : ExchangeUi("response-absent", name, MatchDate(recordedOn)));
        else if (organizedHere && program.Festival?.Result is { State:FestivalState.Held } shared)
            lines.Add(BiographyText($"At the shared session · {name} · {shared.Guests.Length}",
                $"На совместной встрече · {name} · {shared.Guests.Length}"));
        else
            lines.Add(program.Outcome is null && fixture.Date >= _world.CurrentDate
                ? ExchangeUi("response-pending", name, MatchDate(fixture.Date))
                : ExchangeUi("response-none", name));
        return string.Join("\n", lines);
    }

    private bool ExchangeRecordVisible(EventId historyId, OrganizationId observer) =>
        _world.History.FirstOrDefault(item => item.Id == historyId) is { } history && _simulator.IsHistoryVisibleTo(history, observer);

    private string ExchangeReason(string message, int year = 0) => message switch
    {
        CampaignSimulator.LeasePending=>BiographyText(message,"Новые матчи с Northport Athletic отложены до решения по аренде."),
        CampaignSimulator.PortPaused=>BiographyText(message,"Оба клуба ждут решения по лицензии."),
        CampaignSimulator.PortEnded=>BiographyText(message,"Регистрация завершена. Архив болельщиков сохранён."),
        CampaignSimulator.LeaseLost=>BiographyText(message,"Northport Athletic распущен. Обмены сохранены в архиве."),
        CoastAgreement.Notice or CoastAgreement.Closed or CoastAgreement.Frozen or InterruptedSeason.Unavailable => PassageText(message),
        "The exchange needs at least two active supporters." => ExchangeUi("need-roster"),
        "The pilot exchange invitation is for domestic associations." => ExchangeUi("domestic-only"),
        "This organization already arranged this program." => ExchangeUi("already-arranged"),
        "An earlier visit abroad is still pending. It must be played before another is arranged." => ExchangeUi("visit-pending"),
        "An earlier hosted exchange is still pending. It must be played before another is arranged." => ExchangeUi("host-pending"),
        _ when message == $"This organization already arranged a visit abroad for {year}." => ExchangeUi("visit-year", year),
        _ when message == $"This organization already arranged a hosted exchange for {year}." => ExchangeUi("host-year", year),
        "The domestic federation has suspended international club licensing. National fixtures remain available." => ExchangeUi("license-suspended"),
        "The partner club's federation has suspended international club licensing." => ExchangeUi("partner-license-suspended"),
        "The national friendly is already on the world calendar. You can make a matchday plan for it." => ExchangeUi("national-arranged"),
        _ => message
    };

    private string ExchangeUi(string key, params object[] args) => LocalText(ExchangeText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> ExchangeText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["heading"] = ("Supporter exchanges", "Обмены болельщиков"),
            ["withdrawal-record"] = ("Exchange travel withdrawn", "Отмена выезда на обмен"),
            ["open-dossier"] = ("Open supporter exchanges", "Открыть обмены болельщиков"),
            ["open-register"] = ("View receipts", "К квитанциям"),
            ["cash"] = ("Ordinary cash · {0:0.##}", "В кассе группы · {0:0.##}"),

            ["lead-kicker"] = ("NEXT DECISION", "СЛЕДУЮЩЕЕ РЕШЕНИЕ"),
            ["lead-book-title"] = ("Book your group for {0}", "Оформить участие группы: {0}"),
            ["lead-fee-paid"] = ("Arrangement fee already paid · {0} units on {1}", "Организация уже оплачена · {0} ед., {1}"),
            ["lead-book-cheapest"] = ("Group booking not made yet · cheapest open option {0}, {1} units · book by {2}",
                "Бронь группы ещё не оформлена · самый доступный вариант «{0}», {1} ед. · бронь до {2} включительно"),
            ["lead-open-booking"] = ("Choose the group booking in Matchday", "Выбрать бронь группы на экране дня матча"),
            ["lead-choose"] = ("Choose one of {0} exchange proposals", "Выберите одно из предложений обмена: {0}"),
            ["lead-one"] = ("One exchange proposal is open", "Открыто одно предложение обмена"),
            ["lead-earliest"] = ("Earliest proposal · {0} · {1}", "Ближайшее предложение · {0} · {1}"),
            ["lead-price"] = ("Arrangement {0} units now · group booking from {1} later in Matchday · {2} in all",
                "Организация {0} ед. сейчас · бронь группы от {1} ед. позже, на экране дня матча · всего {2}"),
            ["lead-review"] = ("Review this proposal", "К этому предложению"),
            ["lead-none"] = ("No exchange can be arranged now", "Сейчас обмен организовать нельзя"),
            ["lead-next-fixture"] = ("Next arranged kickoff · {0} · {1}", "Ближайший согласованный матч · {0} · {1}"),
            ["lead-closed"] = ("Group booking for {0} on {1} is closed · {2}", "Бронь группы на матч {0} ({1}) закрыта · {2}"),

            ["proposals"] = ("Exchange proposals", "Предложения обмена"),
            ["no-partners"] = ("No exchange partners are available to this group.", "Для этой группы нет доступных партнёров по обмену."),
            ["visit"] = ("Visit abroad", "Выезд к партнёрам"),
            ["host"] = ("Host the delegation", "Приём делегации"),
            ["kickoff"] = ("Kickoff {0} · in {1} days", "Матч {0} · через {1} дн."),
            ["kickoff-today"] = ("Kickoff {0} · today", "Матч {0} · сегодня"),
            ["fee-line"] = ("Arrangement fee · paid now", "Организация матча · оплата сейчас"),
            ["travel-line"] = ("Group travel · booked later in Matchday", "Поездка группы · бронь позже, на экране дня матча"),
            ["home-line"] = ("Home preparation · booked later in Matchday", "Подготовка дома · бронь позже, на экране дня матча"),
            ["national-line"] = ("Group attendance · booked later in Matchday", "Участие группы · бронь позже, на экране дня матча"),
            ["total-line"] = ("Together, if the group attends", "Вместе, при участии группы"),
            ["from"] = ("from {0}", "от {0}"),
            ["remaining"] = ("After both payments · {0:0.##} left", "После обеих оплат останется {0:0.##}"),
            ["short"] = ("After both payments · {0:0.##} short", "После обеих оплат не хватит {0:0.##}"),
            ["book-by"] = ("Group travel booking closes {1} · {0} days before kickoff.", "Групповая бронь закрывается {1} — за {0} дн. до матча."),
            ["travel-notice"] = ("Travel notice · {0} days", "На подготовку поездки · {0} дн."),
            ["ticket-deadline"] = ("Book by {0}.", "Бронь до {0} включительно."),
            ["attendance-trust"] = ("If your group attends · our trust +{0} · their trust +{1}.",
                "При участии группы · наше доверие +{0} · их доверие +{1}."),
            ["visit-action"] = ("Arrange a visit to {0}", "Организовать выезд · {0}"),
            ["host-action"] = ("Invite supporters from {0}", "Пригласить болельщиков · {0}"),
            ["unavailable"] = ("Not available · {0}", "Недоступно · {0}"),

            ["national-heading"] = ("National fixtures", "Матчи сборных"),
            ["national-what"] = ("National friendly", "Матч сборных"),
            ["national-action"] = ("Arrange national friendly", "Организовать матч сборных"),
            ["national-plan"] = ("Plan for the national friendly on {0}", "План на матч сборных {0}"),

            ["register"] = ("Receipts and responses", "Квитанции и ответы"),
            ["register-invited"] = ("Invited by {0}", "Приглашение группы «{0}»"),
            ["scheduled"] = ("Scheduled", "Согласован"),
            ["attended"] = ("Supporters attended · {0}", "Присутствовало болельщиков · {0}"),
            ["attended-by"] = ("Attendance from {0} · {1}", "Участников от группы «{0}» · {1}"),
            ["added"] = ("Fixture added. Arrange group attendance in Matchday.", "Матч добавлен. Бронь группы доступна на экране дня матча."),
            ["empty"] = ("Arranged exchanges will appear here.", "Здесь будут согласованные выезды и приёмы."),
            ["receipt-heading"] = ("Our receipt", "Наша квитанция"),
            ["receipt-kickoff"] = ("Kickoff {0}", "Матч {0}"),
            ["receipt-fee"] = ("Arrangement fee · {0} units · paid {1}", "Организация матча · {0} ед. · оплачено {1}"),
            ["receipt-travel"] = ("Group booking · {0} · {1} units · paid {2}", "Бронь группы · {0} · {1} ед. · оплачено {2}"),
            ["receipt-travel-open"] = ("Group booking · not made yet", "Бронь группы · ещё не оформлена"),
            ["receipt-travel-none"] = ("Group booking · none made", "Бронь группы · не оформлялась"),
            ["receipt-total"] = ("Total paid · {0} units", "Всего оплачено · {0} ед."),
            ["needs-attendance"] = ("Group attendance is booked separately in Matchday.", "Участие группы оформляется отдельно на экране дня матча."),
            ["awaiting-result"] = ("Attendance is recorded after kickoff.", "Явка будет записана после матча."),
            ["arranged-by"] = ("Arranged by {0}.", "Матч организовала группа «{0}»."),
            ["response-heading"] = ("Their recorded response", "Записанный ответ партнёров"),
            ["response-empty"] = ("The partner group's response will appear here.", "Здесь появится ответ группы-партнёра."),
            ["response-national"] = ("A national friendly has no partner group.", "У матча сборных нет группы-партнёра."),
            ["response-agreed"] = ("Fixture agreed with {0} on {1}.", "Матч согласован с группой «{0}» {1}."),
            ["response-arranged"] = ("{0} arranged the fixture on {1}.", "Группа «{0}» организовала матч {1}."),
            ["response-attended"] = ("{0} recorded {1} supporters at the match · {2}.", "Явка группы «{0}» · {1} чел. · {2}."),
            ["receipt-net"] = ("Paid after refund · {0}", "Оплачено с учётом возврата · {0}"),
            ["response-withdrew"] = ("{0} withdrew its group travel on {1}.", "Группа «{0}» отменила выезд {1}."),
            ["response-absent"] = ("{0} sent no supporters · {1}.", "Группа «{0}» не прислала болельщиков · {1}."),
            ["response-pending"] = ("{0}'s attendance will be recorded after kickoff on {1}.", "Явка группы «{0}» будет записана после матча {1}."),
            ["response-none"] = ("No attendance by {0} is on your record.", "Явка группы «{0}» в ваших записях не отмечена."),
            ["ledger-visit"] = ("Visit to {0}", "Выезд к группе «{0}»"),
            ["ledger-host"] = ("Hosting {0}", "Приём группы «{0}»"),
            ["open-matchday"] = ("Open matchday planning", "Открыть план матча"),

            ["need-roster"] = ("The exchange needs at least two active supporters.", "Для обмена нужно минимум двое активных болельщиков."),
            ["domestic-only"] = ("The national friendly is organized by domestic associations.", "Матч сборных организуют группы внутренней лиги."),
            ["already-arranged"] = ("This organization already arranged this program.", "Группа уже согласовала эту программу."),
            ["visit-pending"] = ("A visit is already on the calendar.", "Один выезд уже стоит в календаре."),
            ["host-pending"] = ("A delegation is already due to visit.", "Один приём уже стоит в календаре."),
            ["visit-year"] = ("The visit for {0} is already booked.", "Выезд на {0} год уже согласован."),
            ["host-year"] = ("The home exchange for {0} is already booked.", "Приём на {0} год уже согласован."),
            ["license-suspended"] = ("The federation has suspended the club’s license for international matches.", "Федерация приостановила лицензию клуба на международные матчи."),
            ["partner-license-suspended"] = ("The partner club’s international license is suspended.", "Международная лицензия клуба партнёра приостановлена."),
            ["national-arranged"] = ("The national friendly is already on the calendar.", "Матч сборных уже есть в календаре.")
        };
}
