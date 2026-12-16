using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private Button _wishToggle;
    private VBoxContainer _wishDrawer;
    private FixtureId? _wantedFixture;

    private void BuildWishDrawer(VBoxContainer register)
    {
        _wishDrawer = new VBoxContainer { Name = "museum-wishes", Visible = false };
        _wishToggle = AddButton(register,BiographyText("Ticket wishlist","Ищем билеты"),() =>
        {
            _wishDrawer.Visible = !_wishDrawer.Visible;
            RefreshWishDrawer();
        });
        _wishToggle.Name = "museum-wish-toggle";
        register.AddChild(_wishDrawer);
    }

    private void RefreshWishDrawer()
    {
        ClearChildren(_wishDrawer);
        var group = _world.SelectedOrganizationId;
        _wishToggle.Visible = group.HasValue && _simulator.IsPlayerControlled(group.Value);
        if (!_wishToggle.Visible) _wishDrawer.Visible = false;
        _wishToggle.Text = BiographyText("Ticket wishlist","Ищем билеты") + (_wishDrawer.Visible ? "   −" : "   +");
        if (!_wishDrawer.Visible || group is not { } owner) return;

        var records = _simulator.MuseumWishesOf(owner);
        var active = records.Count(r => r.Status == WishStatus.Waiting);
        var games = records.OrderByDescending(r => r.Status == WishStatus.Waiting).ThenByDescending(r => r.Asked)
            .Select(w => w.Fixture).Concat(_simulator.MuseumTargetsFor(owner)).ToList();
        if (games.Count == 0)
        {
            OverviewLabel(_wishDrawer,BiographyText($"No new matches within {MuseumWish.LeadDays} days.",
                $"Нет новых матчей на ближайшие {MuseumWish.LeadDays} дня."),16,Sheet);
            return;
        }
        var game = games.FirstOrDefault(g => g.Id == _wantedFixture) ?? games[0];
        _wantedFixture = game.Id;
        var index = records.ToDictionary(w => w.Fixture.Id);
        var picker = new OptionButton { Name = "museum-wish-match", FitToLongestItem = false, ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = BiographyText("Museum targets","Билеты для музея") };
        _wishDrawer.AddChild(picker);
        string State(WishStatus? status) => status switch
        {
            WishStatus.Acquired => BiographyText("Received","Получен"),
            WishStatus.Missed => BiographyText("Missed","Срок истёк"),
            WishStatus.Withdrawn => BiographyText("Withdrawn","Поиск снят"),
            WishStatus.Disbanded => BiographyText("Disbanded","Роспуск"),
            WishStatus.Waiting => BiographyText("Seeking","Ищем"),
            _ => BiographyText("Available","Выбрать")
        };
        foreach (var match in games)
        {
            index.TryGetValue(match.Id,out var goal);
            var position = picker.ItemCount;
            picker.AddItem($"{match.Date:dd.MM.yy}  ·  {State(goal?.Status)}");
            picker.SetItemMetadata(position,match.Id.Value.ToString("N"));
            picker.SetItemTooltip(position,FixtureLabel(match));
        }
        picker.Select(games.IndexOf(game));
        picker.ItemSelected += slot =>
        {
            _wantedFixture = games[(int)slot].Id;
            RefreshWishDrawer();
            _wishDrawer.GetNode<Control>("museum-wish-match").GrabFocus();
        };
        var fixture = RoomLink(_wishDrawer,FixtureLabel(game),() => OpenMatchday(game.Id));
        fixture.Name = "museum-wish-fixture";
        fixture.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        fixture.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        fixture.Alignment = HorizontalAlignment.Left;
        index.TryGetValue(game.Id,out var wish);
        var due = game.Date.AddDays(MuseumWish.CollectionDays);
        string deadline = BiographyText("Gift by ","Дар до ") + MatchDate(due);
        var detail = wish?.Status switch
        {
            WishStatus.Acquired => BiographyText("Received ","Получен ") + MatchDate(wish.Object.Acquired),
            WishStatus.Withdrawn => BiographyText("Request withdrawn.","Заявка отозвана."),
            WishStatus.Disbanded => BiographyText("Group dissolved.","Группа распущена."),
            WishStatus.Missed => BiographyText("No gift by ","Билет не поступил к ") + MatchDate(due),
            _ => deadline + "  ·  " + active + "/" + MuseumWish.Limit + "\n" +
                BiographyText("Private list. Gifts only.","Внутренний список. Только в дар.")
        };
        var note = OverviewLabel(_wishDrawer,detail,17,Sheet);
        note.Name = "museum-wish-state";
        note.SetMeta("state",wish?.Status.ToString() ?? "New");
        note.SetMeta("fixture_id",game.Id.Value.ToString("N"));
        if (wish is null)
        {
            AddButton(_wishDrawer,BiographyText("Add used ticket","Искать использованный билет"),() => RunCultureAction(() =>
            {
                _simulator.SeekMuseumTicket(owner,game.Id);
                return BiographyText("Added to the museum wishlist.","Билет добавлен в список музея.");
            })).Name = "museum-wish-add";
            return;
        }
        if (wish.Object is { } held)
            RoomLink(_wishDrawer,BiographyText("See the ticket","Осмотреть билет"),() => OpenCaseObject(owner,held.Id))
                .Name = "museum-wish-object";
        if (wish.Status == WishStatus.Waiting)
        {
            var end = AddButton(_wishDrawer,BiographyText("End search permanently","Завершить поиск навсегда"),() => RunCultureAction(() =>
            {
                _simulator.WithdrawMuseumWish(owner,wish.Request);
                return BiographyText("Ticket request withdrawn.","Поиск билета прекращён.");
            }));
            end.Name = "museum-wish-withdraw";
        }
        RoomLink(_wishDrawer,BiographyText("Request · ","Заявка · ") + MatchDate(wish.Asked),
            () => OpenArchiveRecord(wish.Request,museumObject:wish.Object?.Id)).Name = "museum-wish-record";
    }
}
