using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private FoldableContainer _organizationRegister;
    private VBoxContainer _registerSheet;
    private int _registerPage;
    private CharacterId? _registerMember;
    private OrganizationId? _registerOwner;
    private bool _registerOpen;

    private void BuildOrganizationRegister(VBoxContainer room)
    {
        _organizationRegister = new FoldableContainer
        {
            Name = "group-register", Title = BiographyText("Group register", "Книга группы"), Folded = !_registerOpen
        };
        StyleRegisterCover(_organizationRegister);
        room.AddChild(_organizationRegister);
        var leaf = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _organizationRegister.AddChild(leaf);
        var tabs = new HFlowContainer();
        leaf.AddChild(tabs);
        var labels = new[] { BiographyText("Identity", "Устав"), BiographyText("Membership", "Состав"), BiographyText("Inventory", "Опись") };
        var actions = new List<Button>();
        for (var index = 0; index < labels.Length; index++)
        {
            var page = index;
            var tab = AddButton(tabs, labels[page], () =>
            {
                _registerPage = page;
                for (var position = 0; position < actions.Count; position++) actions[position].SetPressedNoSignal(position == page);
                RefreshOrganizationRegister();
            });
            tab.Name = $"group-register-page-{index}";
            tab.ToggleMode = true;
            tab.SetPressedNoSignal(page == _registerPage);
            actions.Add(tab);
        }
        _registerSheet = DocumentSurface(leaf, "material_paper", new Color("e9e2d2"), 1f, 20, 15);
        _registerSheet.Name = "group-register-sheet";
        _organizationRegister.FoldingChanged += folded =>
        {
            _registerOpen = !folded;
            if (!folded) RefreshOrganizationRegister(opening: true);
        };
    }

    private void RefreshOrganizationRegister(bool opening = false)
    {
        if (_organizationRegister is null || _world.SelectedOrganizationId is null) return;
        var group = GetSelectedOrganization();
        if (!opening && _organizationRegister.Folded && _registerSheet.GetChildCount() > 0 && _registerOwner == group.Id) return;
        if (group.Id != _registerOwner)
        {
            _registerOwner = group.Id;
            _registerMember = null;
        }
        ClearChildren(_registerSheet);
        switch (_registerPage)
        {
            case 1: RegisterMembership(group); break;
            case 2: RegisterInventory(group); break;
            default:
                var club = _world.Clubs[group.ClubId];
                BoldLabel(_registerSheet, GovernanceLabel(group.Governance), 17, Burgundy);
                EditorialLabel(_registerSheet, group.Name, 36, Ink);
                Rule(_registerSheet, Ink, 2);
                FieldLine(_registerSheet, BiographyText("Football club", "Футбольный клуб"), club.Name);
                FieldLine(_registerSheet, BiographyText("Home", "Место"), AtlasCityLabel(group.Locality ?? club.City));
                if (!string.IsNullOrEmpty(group.Seat)) FieldLine(_registerSheet, BiographyText("Meeting place", "Место встреч"), MeetingPlaceText(group.Seat));
                if (group.LeaderId is { } leader) FieldLine(_registerSheet, BiographyText("Holds office", "Руководитель"), CharacterName(leader));
                foreach (var principle in group.Principles)
                {
                    var text = _russian ? principle switch
                    {
                        "Mutual support" => "Взаимопомощь", "Member accountability" => "Ответственность перед участниками",
                        "Independent organization" => "Самостоятельность группы", "Shared responsibility" => "Общая ответственность",
                        "Local participation" => "Участие в местных делах", "Reciprocal hospitality" => "Взаимное гостеприимство",
                        _ => principle
                    } : principle;
                    OverviewLabel(_registerSheet, text, 18, Ink);
                }
                break;
        }
    }

    private void RegisterMembership(Organization group)
    {
        var current = group.Members.Where(member => WorldState.IsCurrentMember(member.Value))
            .OrderBy(member => _world.Characters[member.Key].Name, StringComparer.Ordinal).ToList();
        var retired = group.Members.Count - current.Count;
        EditorialLabel(_registerSheet, BiographyText("Membership register", "Книга состава"), 30, Ink);
        OverviewLabel(_registerSheet, BiographyText($"{current.Count} current · {retired} other registrations",
            $"В составе: {current.Count} · прочих записей: {retired}"), 17, MutedInk);
        if (current.Count == 0) return;
        var selected = Math.Max(0, current.FindIndex(member => member.Key == _registerMember));
        var member = _world.Characters[current[selected].Key];
        _registerMember = member.Id;
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 20);
        _registerSheet.AddChild(spread);
        var list = NewList(175);
        list.Name = "group-register-members";
        list.CustomMinimumSize = new Vector2(220, 175);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        spread.AddChild(list);
        list.FixedIconSize = new Vector2I(40, 42);
        foreach (var entry in current) list.AddItem(_world.Characters[entry.Key].Name, DesignKitPreview.IdentityIcon(entry.Key));
        list.Select(selected);
        var dossier = new VBoxContainer { Name = "group-register-profile", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2 };
        spread.AddChild(dossier);
        void ShowMember(int row)
        {
            var chosen = current[row];
            var person = _world.Characters[chosen.Key];
            _registerMember = person.Id;
            ClearChildren(dossier);
            var head = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            dossier.AddChild(head);
            AddCareerPortrait(head, person, 122);
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            head.AddChild(text);
            BoldLabel(text, MembershipStatusLabel(chosen.Value), 17, Burgundy);
            EditorialLabel(text, person.Name, 29, Ink);
            OverviewLabel(text, LongDate(person.BirthDate), 17, MutedInk);
            FieldLine(dossier, CareerUi("supports"), _world.Clubs[person.ClubAffinity].Name);
            FieldLine(dossier, CareerUi("lives-in"), AtlasCityLabel(person.Locality ?? _world.Clubs[person.ClubAffinity].City));
            if (group.LeaderId == person.Id) BoldLabel(dossier, BiographyText("Holds office", "Занимает должность"), 17, Burgundy);
        }
        list.ItemSelected += row => ShowMember((int)row);
        ShowMember(selected);
    }

    private void RegisterInventory(Organization group)
    {
        EditorialLabel(_registerSheet, BiographyText("Inventory", "Опись имущества"), 32, Ink);
        var rows = new List<(DateOnly Day, string Kind, string Name, Action Open)>();
        rows.AddRange(_simulator.BannersOf(group.Id).Select(banner => (banner.CreatedOn, BiographyText("Banner", "Баннер"), banner.Name, (Action)(() =>
        {
            ShowWorkspace(Workspace.Museum);
            _museumSelection = banner.Id.Value;
            _museumShelf = MuseumShelf.All;
            RefreshMuseum();
        }))));
        rows.AddRange(_simulator.CollectiblesOf(group.Id).Select(item => (item.AcquiredOn, BiographyText("Souvenir", "Памятный предмет"), item.Name,
            (Action)(() => OpenMuseumCollectible(item.Id)))));
        rows.AddRange(_simulator.FanzineIssuesOf(group.Id).Select(issue => (issue.PublishedOn, BiographyText("Printed issue", "Печатный номер"), issue.Title,
            (Action)(() => OpenPrintedFanzine(issue.Id)))));
        if (rows.Count == 0)
            OverviewLabel(_registerSheet, BiographyText("The group has no recorded banners, keepsakes or printed issues.",
                "В описи группы пока нет баннеров, памятных предметов и отпечатанных номеров."), 19, MutedInk);
        foreach (var (day, kind, name, open) in rows.OrderByDescending(row => row.Day).ThenBy(row => row.Name, StringComparer.Ordinal))
        {
            var line = new HBoxContainer();
            _registerSheet.AddChild(line);
            OverviewLabel(line, OverviewDate(day) + " · " + kind, 17, MutedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            RoomLink(line, name, open);
            Rule(_registerSheet, RuleInk, 1);
        }
    }
}
