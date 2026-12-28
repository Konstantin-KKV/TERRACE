using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OptionButton StandLighting(Container row, string name, StandConditions conditions)
    {
        var sky = conditions.Sky switch
        {
            StandSky.Rain => BiographyText("rain","дождь"),
            StandSky.Cloud => BiographyText("cloud","облачно"),
            _ => BiographyText("clear","ясно")
        };
        var match = $"{conditions.KickoffHour:00}:00 · {sky}";
        var hint = BiographyText("Simulated kickoff and weather. Select a lighting study or return to the match.",
            "Время начала и погода заданы симуляцией. Можно примерить другой свет и вернуться к матчу.");
        var menu = StudyOptions(row, name, hint, BiographyText("Day","День"), BiographyText("Dusk","Закат"),
            BiographyText("Rain","Дождь"), BiographyText("Overcast","Пасмурно"),
            BiographyText("Night","Ночь"), BiographyText("Floodlights","Прожекторы"), match);
        menu.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        menu.CustomMinimumSize = new Vector2(182,44);
        menu.GetPopup().SetItemTooltip(StandSectionProof.FixtureLight, hint);
        menu.Select(StandSectionProof.FixtureLight);
        return menu;
    }

    private string EditionName(StandProgramme edition) => edition switch
    {
        StandProgramme.Colours => BiographyText("Flags & scarves", "Флаги и шарфы"),
        StandProgramme.Paper => BiographyText("Paper & streamers", "Конфетти и ленты"),
        StandProgramme.Lights => BiographyText("Stand lights", "Огни трибуны"),
        _ => BiographyText("Panorama · colour, smoke & paper", "Панорама · свет, дым и бумага")
    };

    private string ProgrammeStatus(Choreography order)
    {
        if (order?.Cancellation != null) return BiographyText("Withdrawn", "Показ отменён");
        if (order?.Edition is not { } edition) return order?.Outcome != null ? ResultLabel(AllSectors(order))
            : order != null ? BiographyText("Print reserved", "Эскиз оплачен") : "";
        return edition.Result switch
        {
            EditionResult.Absent => BiographyText("No holders · no display", "Нет держателей · показа не было"),
            EditionResult.ClothOnly => BiographyText("Partial · scarves only", "Частично · только шарфы"),
            EditionResult.PermissionWithdrawn => BiographyText("Programme suspended · print only", "Допуск отозван · только эскиз"),
            EditionResult.AsOrdered => BiographyText("Full programme · credited", "Полный показ · зачтён группе"),
            _ => BiographyText("Reserved", "Заказ оплачен")
        };
    }

    private string Occasion(FixturePressure occasion) => occasion switch
    {
        FixturePressure.SharedCity => BiographyText("CITY MEETING", "МАТЧ СОСЕДЕЙ"),
        FixturePressure.Joint => BiographyText("JOINT END", "СОВМЕСТНЫЙ ПОКАЗ"),
        FixturePressure.Boycott => BiographyText("BOYCOTT", "БОЙКОТ"),
        FixturePressure.Anniversary => BiographyText("ANNIVERSARY", "ГОДОВЩИНА"),
        FixturePressure.International => BiographyText("INTERNATIONAL", "МЕЖДУНАРОДНЫЙ МАТЧ"),
        FixturePressure.Return => BiographyText("CLOSE LAST MEETING", "УПОРНАЯ ПРОШЛАЯ ВСТРЕЧА"),
        FixturePressure.Nations => BiographyText("THREE NATIONS CUP","КУБОК ТРЁХ СБОРНЫХ"),
        FixturePressure.NationsFinal => BiographyText("LAST ROUND","ПОСЛЕДНИЙ ТУР"),
        FixturePressure.Shield => BiographyText("INVITATION SHIELD","МЕЖДУНАРОДНЫЙ СУПЕРКУБОК"),
        FixturePressure.CupOpening => BiographyText("CUP · FIRST LEG","КУБОК · ПЕРВЫЙ МАТЧ"),
        FixturePressure.CupReturn => BiographyText("CUP · RETURN LEG","КУБОК · ОТВЕТНЫЙ МАТЧ"),
        FixturePressure.CupChase => BiographyText("CUP · CHASING THE TIE","КУБОК · НУЖНО ОТЫГРАТЬСЯ"),
        FixturePressure.CupDefence => BiographyText("CUP · DEFENDING THE LEAD","КУБОК · ЗАЩИТА ПРЕИМУЩЕСТВА"),
        FixturePressure.CupLevel => BiographyText("CUP · LEVEL","КУБОК · РАВНЫЕ ШАНСЫ"),
        FixturePressure.TopSix => BiographyText("TOP SIX RACE", "БОРЬБА ЗА ШЕСТЁРКУ"),
        FixturePressure.Title => BiographyText("TITLE RACE", "ГОНКА ЗА ТИТУЛ"),
        FixturePressure.Promotion => BiographyText("PROMOTION RACE", "БОРЬБА ЗА ПОВЫШЕНИЕ"),
        FixturePressure.Survival => BiographyText("SURVIVAL RACE", "БОРЬБА ЗА ВЫЖИВАНИЕ"),
        _ => BiographyText("LEAGUE", "ЛИГА")
    };

    private string BeatTitle(MatchdaySequence sequence, StandBeat beat) => beat.Moment switch
    {
        StandMoment.Arrival => BiographyText("Arrival", "Сбор трибуны"),
        StandMoment.Entrance => BiographyText("Teams emerge", "Выход команд"),
        StandMoment.Display => BiographyText("Opening display", "Раскрытие"),
        StandMoment.Play => BiographyText("In play", "Игра"),
        StandMoment.Interval => BiographyText("Interval", "Перерыв"),
        StandMoment.Tension => BiographyText("Closing stretch", "Концовка"),
        StandMoment.OurGoals => BiographyText($"Our goals · {sequence.OurGoals}", $"Наши голы · {sequence.OurGoals}"),
        StandMoment.TheirGoals => BiographyText($"Conceded · {sequence.TheirGoals}", $"Пропущено · {sequence.TheirGoals}"),
        StandMoment.Whistle => BiographyText("Final whistle", "Финальный свисток"),
        _ when sequence.WonShootout == true => BiographyText("Won on penalties", "Победа по пенальти"),
        _ when sequence.WonShootout == false => BiographyText("Lost on penalties", "Поражение по пенальти"),
        _ when sequence.OurGoals > sequence.TheirGoals => BiographyText("Victory", "Победа"),
        _ when sequence.OurGoals < sequence.TheirGoals => BiographyText("Defeat", "Поражение"),
        _ => BiographyText("Draw", "Ничья")
    };

    private void ProgrammeRehearsal(Container row, StandSectionProof stage)
    {
        var list = Enum.GetValues<StandProgramme>();
        var studies = StudyOptions(row, "rehearse-edition",
            BiographyText("Study only · order on the paid match ticket", "Примерка · заказ после оплаты эскиза на матч"),
            new[] { BiographyText("Print only", "Только эскиз") }
                .Concat(list.Select(e => $"{EditionName(e)}  +{Money(StandEdition.Price(e))}")).ToArray());
        studies.ItemSelected += index => stage.PresentAtmosphere(index == 0 ? StandLayers.None :
            MatchdaySequence.LayersFor(list[index - 1]), index == 0 ? 0 : 4, -1);
    }

    private string StandGateText(StandGate? gate)
    {
        if(gate is not { } entry || !entry.HasTicket && entry.Signatures==0 && entry.GroupSection==null) return "";
        var visits=entry.HasTicket || entry.Signatures!=0
            ? BiographyText($"Separate entries {entry.Independent}",$"Прошли отдельно {entry.Independent}") : "";
        if(entry.IndividualSection!=null || entry.GroupSection!=null)
        {
            var sectors=new System.Collections.Generic.List<string>();
            foreach(var end in Enum.GetValues<HomeSection>())
                if(end==entry.IndividualSection || end==entry.GroupSection)
                    sectors.Add($"{HomeEndName(end)} {entry.InSection(end)}");
            if(entry.Unallocated>0)
                sectors.Add(BiographyText($"No block recorded {entry.Unallocated}",$"Без сектора {entry.Unallocated}"));
            visits=BiographyText($"Recorded entries {entry.KnownEntries}",$"Прошли по учёту {entry.KnownEntries}")
                +"   ·   "+string.Join("   ·   ",sectors);
        }
        if(entry.Signatures>0)
            visits+=BiographyText($"   ·   Boycott {entry.Protest} of {entry.Signatures} signatories",
                $"   ·   Бойкот поддержали {entry.Protest} из {entry.Signatures} подписавшихся");
        if(entry.Unused>0) visits+=BiographyText($"   ·   Unused {entry.Unused}",$"   ·   Не использовано {entry.Unused}");
        if(entry.Returned>0) visits+=BiographyText($"   ·   Returned {entry.Returned}",$"   ·   Сдано {entry.Returned}");
        return visits;
    }

    private void BindStandProgramme(VBoxContainer ground, HBoxContainer camera, MarginContainer aperture, StandSectionProof stage,
        Organization group, Fixture game, Choreography order, int people, OptionButton light, MatchdaySequence sequence)
    {
        var sample = sequence;
        var actual = game.Result.HasValue;
        stage.SetMeta("occasion", sequence.Pressure.ToString());
        stage.SetMeta("programme", order?.Edition?.Programme.ToString() ?? "");
        stage.SetMeta("edition_result", order?.Edition?.Result?.ToString() ?? "");
        stage.SetMeta("art_revision", order?.Design?.Revision ?? 0);
        stage.MatchGate(sequence.Gate);
        stage.SetPublicOccupancy(sequence.PublicStudy, false);
        var evidence=StandGateText(sequence.Gate);
        if(evidence.Length!=0)
        {
            OverviewLabel(ground,evidence,17,TerraceDesign.Text).Name="stand-gate-record";
            stage.AccessibilityName+=" · "+evidence;
        }
        void Restore()
        {
            var preview = sample.Beats.FirstOrDefault(b => b.Moment == StandMoment.Display);
            stage.PresentAtmosphere(preview.Layers, preview.Mood, -1, preview.Seconds > 0 ? preview.Strength : 1);
            stage.ApplyLight(light.Selected, sequence.Conditions, StandMoment.Display);
        }
        Restore();
        var open = new Button { Name = "stand-open-review", CustomMinimumSize = new Vector2(0,44),
            Text = actual ? BiographyText("Watch", "Обзор") : BiographyText("Preview", "Примерка"),
            TooltipText = BiographyText("Full screen · supporter view", "Трибуна во весь экран") };
        camera.AddChild(open);
        open.Pressed += () => OpenStandReview(aperture, stage, game, sample, order, people, open, light.Selected, Restore);
        if (order == null) return;
        if (order.Cancellation==null && _world.MotifReviews.Count!=0 && order.OrganizationId==group.Id)
        {
            void ProgrammeLine(StandDesignId id,int revision,EventId receipt)
            {
                var cut=_simulator.GetStandDesign(id).Revisions.Single(r=>r.Number==revision);
                if (_world.LastReview(group.Id,game.Id,cut.HistoryId) is not
                    {Caption:true,Verdict:MotifVerdict.Accepted} approval) return;
                var strip=Columns(ground,8);
                var legend=OverviewLabel(strip,SignedCaption(cut,approval),17,TerraceDesign.Text);
                legend.SizeFlagsHorizontal=SizeFlags.ExpandFill;
                RoomLink(strip,BiographyText("Vote","Решение"),()=>OpenArchiveRecord(approval.Entry().Id))
                    .Name="signed-vote";
                RoomLink(strip,BiographyText("Receipt","Квитанция"),()=>OpenArchiveRecord(receipt))
                    .Name="signed-receipt";
            }
            if (order.Design is { } primary) ProgrammeLine(primary.DesignId,primary.Revision,order.ConfirmationHistoryId);
            if (order.SecondSector is { } side) ProgrammeLine(side.Assignment.DesignId,side.Assignment.Revision,side.Receipt);
        }
        if (order.Edition is { } purchased)
        {
            var line = Columns(ground,8);
            var receipt = BoldLabel(line, EditionName(purchased.Programme) + "   /   " + ProgrammeStatus(order), 17, TerraceDesign.Text);
            receipt.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var expense = RoomLink(line, BiographyText($"Receipt · {Money(purchased.Cost)}", $"Чек · {Money(purchased.Cost)}"),
                () => OpenArchiveRecord(new EventId(purchased.Receipt)));
            expense.Name = "stand-edition-receipt";
            return;
        }
        if (actual || _simulator.ChoreographyCancellationUnavailableReason(group.Id, game.Id) != null) return;
        var options = Enum.GetValues<StandProgramme>();
        var bench = new VBoxContainer { Name = "stand-edition-bench" };
        ground.AddChild(bench);
        ground.MoveChild(bench, aperture.GetIndex()+1);
        var row = Columns(bench,8);
        var menu = StudyOptions(row, "stand-edition-menu", BiographyText("Additional programme", "Дополнительное оформление"),
            new[] { BiographyText("Keep the print only · 0", "Оставить только эскиз · 0") }
                .Concat(options.Select(e => $"{EditionName(e)}  +{Money(StandEdition.Price(e))}")).ToArray());
        var pay = new Button { Name = "stand-edition-order", Disabled = true, Text = BiographyText("Order", "Заказать") };
        row.AddChild(pay);
        var note = OverviewLabel(bench, "", 17, TerraceDesign.Muted);
        note.Name = "stand-edition-quote";
        void Select(long index)
        {
            sample = sequence;
            pay.Disabled = true;
            pay.Text = BiographyText("Order", "Заказать");
            if (index == 0)
            {
                Restore();
                note.Text = BiographyText($"Optional · print paid {Money(order.Cost)} · available {Money(group.Cash)}",
                    $"По желанию · эскиз оплачен {Money(order.Cost)} · в кассе {Money(group.Cash)}");
                return;
            }
            var item = options[index - 1];
            var permission = _simulator.EditionPermission(group.Id, game.Id, item);
            var cost = StandEdition.Price(item);
            pay.Disabled = permission != StandPermission.Approved;
            pay.Text = BiographyText($"Pay {Money(cost)}", $"Оплатить {Money(cost)}");
            if (pay.Disabled) Restore();
            else
            {
                sample = _simulator.StandSequence(group.Id,game.Id,item);
                Restore();
            }
            note.Text = permission switch
            {
                StandPermission.Funds => BiographyText("Insufficient funds", "Недостаточно денег в кассе"),
                StandPermission.Boycott => BiographyText("Group boycott · order suspended", "Бойкот группы · заказ приостановлен"),
                StandPermission.Venue => BiographyText("Ground restriction · choose scarves or lights", "Ограничение стадиона · доступны шарфы и огни"),
                StandPermission.Club => BiographyText("Club permission withheld · choose another edition", "Нет допуска клуба · выберите другой вариант"),
                StandPermission.Competition => BiographyText("Restricted by competition", "Ограничение турнира"),
                StandPermission.Approved => BiographyText($"Approved · total {Money(order.Cost + (order.SecondSector?.Cost ?? 0) + cost)} · left {Money(group.Cash - cost)} · no refund. Short crew → scarves only.",
                    $"Допуск есть · всего {Money(order.Cost + (order.SecondSector?.Cost ?? 0) + cost)} · останется {Money(group.Cash-cost)} · без возврата. При нехватке людей — только шарфы."),
                _ => BiographyText("Order closed", "Заказ закрыт")
            };
        }
        menu.ItemSelected += Select;
        Select(0);
        pay.Pressed += () =>
        {
            if (menu.Selected <= 0 || pay.Disabled) return;
            var choice = options[menu.Selected - 1];
            RunCultureAction(() =>
            {
                var paid = _simulator.OrderStandEdition(group.Id, game.Id, choice);
                return BiographyText($"Stand programme paid · {Money(paid.Cost)}", $"Оформление оплачено · {Money(paid.Cost)}");
            });
        };
    }
}
