using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One row per current member, including those who can speak but do not have a
    // ballot seat. Only the selected question's public statements are consulted.
    private void BuildAssemblyRegister(VBoxContainer table, Organization group, GovernanceView view,
        IReadOnlyDictionary<CharacterId, DeclaredStance> stances, bool open)
    {
        const int pageSize = 6;
        int page = 0;
        var seats = view.BallotSeats.ToHashSet();
        var authority = view.Authority.ToDictionary(a => a.CharacterId);
        var members = group.Members.Where(entry => WorldState.IsCurrentMember(entry.Value))
            .Select(entry =>
            {
                var id = entry.Key;
                var position = stances.GetValueOrDefault(id);
                var role = group.LeaderId == id ? BiographyText("Leader", "Руководитель") : MembershipStatusLabel(entry.Value);
                var field = position?.Position switch
                {
                    PolicyPosition.For => 1,
                    PolicyPosition.Against => 2,
                    PolicyPosition.Uncommitted => 3,
                    _ => 4
                };
                return (Id: id, Name: CharacterName(id), Role: role, Vote: seats.Contains(id),
                    Rank: authority.GetValueOrDefault(id), Position: field, Statement: position);
            }).ToArray();
        var header = Columns(table, 9);
        var search = new LineEdit
        {
            Name = "council-roll-search", PlaceholderText = BiographyText("Name or role", "Имя или роль"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        search.AccessibilityName = search.PlaceholderText;
        header.AddChild(search);
        OptionButton Filter(string key, string[] captions)
        {
            var choice = new OptionButton { Name = "council-roll-" + key, AccessibilityName = captions[0] };
            foreach (var caption in captions) choice.AddItem(caption);
            header.AddChild(choice);
            return choice;
        }
        var vote = Filter("vote", [BiographyText("All members", "Все участники"),
            BiographyText("Voting seat", "С голосом"), BiographyText("No ballot seat", "Без голоса")]);
        string[] positions = [BiographyText("All positions", "Все позиции"), BiographyText("For", "За"),
            BiographyText("Against", "Против"), BiographyText("Undecided", "Не определились"), BiographyText("No declaration", "Нет заявления")];
        var stance = Filter("position", positions);
        stance.Visible = open;
        var sort = Filter("sort", [BiographyText("By authority", "По авторитету"), BiographyText("By name", "По имени"),
            BiographyText("By role", "По роли")]);
        if (open) sort.AddItem(BiographyText("By position", "По позиции"));
        var line = Columns(table, 12);
        var tally = BoldLabel(line, "", 18, Burgundy);
        tally.Name = "council-roll-count";
        tally.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tally.VerticalAlignment = VerticalAlignment.Center;
        var rows = new VBoxContainer { Name = "council-roll-rows", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        table.AddChild(rows);
        rows.AddThemeConstantOverride("separation", 3);
        Button previous = null, next = null;
        previous = RoomLink(line, BiographyText("← Previous", "← Ранее"), () => { page--; Update(); }, arrow: false);
        next = RoomLink(line, BiographyText("Next →", "Далее →"), () => { page++; Update(); }, arrow: false);
        previous.Name = "council-roll-previous";
        next.Name = "council-roll-next";
        void Update()
        {
            ClearChildren(rows);
            string needle = search.Text.Trim();
            var matches = members.Where(person =>
                (vote.Selected == 0 || person.Vote == (vote.Selected == 1)) &&
                (stance.Selected == 0 || person.Position == stance.Selected) &&
                (person.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) || person.Role.Contains(needle, StringComparison.OrdinalIgnoreCase)));
            var ordered = (sort.Selected switch
            {
                1 => matches.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase),
                2 => matches.OrderBy(p => p.Role, StringComparer.CurrentCultureIgnoreCase),
                3 => matches.OrderBy(p => p.Position),
                _ => matches.OrderByDescending(p => p.Rank?.Total)
            }).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Id.Value).ToArray();
            int last = Math.Max(0, (ordered.Length - 1) / pageSize);
            page = Math.Clamp(page, 0, last);
            previous.Disabled = page == 0;
            next.Disabled = page == last;
            if (previous.HasFocus() && previous.Disabled) next.GrabFocus();
            else if (next.HasFocus() && next.Disabled) previous.GrabFocus();
            tally.SetMeta("matches", ordered.Length);
            tally.SetMeta("page", page);
            tally.SetMeta("members", members.Length);
            tally.Text = ordered.Length == 0 ? BiographyText("No matches", "Совпадений нет") :
                BiographyText($"Members {page*pageSize+1}–{Math.Min(ordered.Length,(page+1)*pageSize)} of {ordered.Length}",
                    $"Участники {page*pageSize+1}–{Math.Min(ordered.Length,(page+1)*pageSize)} из {ordered.Length}");
            foreach (var person in ordered.Skip(page * pageSize).Take(pageSize))
            {
                var row = Columns(rows, 10);
                row.SetMeta("seat_member", person.Id.Value.ToString());
                row.SetMeta("may_vote", person.Vote);
                row.Name = "council-row-" + person.Id.Value;
                AddCareerPortrait(row, _world.Characters[person.Id], 44);
                var name = RoomLink(row, person.Name, () => OpenCouncilMember(person.Id), arrow: false);
                name.Name = "council-profile-member-" + person.Id.Value;
                name.ThemeTypeVariation = TerraceDesign.PaperLink;
                name.Alignment = HorizontalAlignment.Left;
                name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                name.SizeFlagsStretchRatio = 1.3f;
                void Field(string text, Color ink, string tooltip = "")
                {
                    var value = OverviewLabel(row, text, 18, ink);
                    value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    value.VerticalAlignment = VerticalAlignment.Center;
                    if (tooltip.Length > 0) { value.MouseFilter = MouseFilterEnum.Pass; value.TooltipText = tooltip; }
                }
                Field(person.Role, Ink);
                Field(person.Vote ? BiographyText("Voting seat", "С голосом") :
                    group.Governance == GovernanceKind.SingleLeader && person.Id == group.LeaderId
                    ? BiographyText("Decides by office", "Решает по должности")
                    : BiographyText("No ballot seat", "Без голоса"), person.Vote ? Ink : MutedInk);
                Field(person.Rank is { } member ? BiographyText($"Authority {member.Total}", $"Авторитет {member.Total}") : "—",
                    Ink, person.Rank is { } rank ? string.Join("\n", rank.Components.Select(c => $"{c.Label} {c.Points:+0;-0} · {c.Basis}")) : "");
                if (open) Field(positions[person.Position], person.Position == 2 ? Burgundy : Ink,
                    person.Statement == null ? "" : MatchDate(person.Statement.DeclaredOn));
                Rule(rows, RuleInk, 1);
            }
        }
        void Reset() { page = 0; Update(); }
        search.TextChanged += _ => Reset();
        foreach (var choice in new[] { vote, stance, sort }) choice.ItemSelected += _ => Reset();
        Update();
    }
}
