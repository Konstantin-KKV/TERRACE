extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var flags := OS.get_cmdline_user_args()
    var issued := flags.has("--issued")
    var spare := flags.has("--spare")
    var expected := 0 if issued else (2 if spare else (3 if flags.has("--unconfirmed") else 1))
    var choice := "shirt-choice-"+("PlayerIssued" if issued else "MatchWorn")
    if not await click("read-shirt-counter",true) or not await click(choice,true):return false
    if not check(platform_control("kit-check") != null and not before.PersonalCareer.has("KitReports"),
        "Unexpected proof before reading club records"):return false
    if not await capture_folio("01-issue.png",node("kit-check")) or not await click("kit-check",true):return false
    var read := await read_pointer_save()
    var paper:Dictionary = read.PersonalCareer.KitReports[0]
    var trace:Dictionary = before.PersonalCareer.ShirtSlips[0]
    if not check(read.FormatVersion == 257 and paper.Trace == trace.Record and paper.Serial == trace.Piece.Serial
        and paper.Status == expected and read.Transactions == before.Transactions and read.PersonalCareer.ShirtSlips == before.PersonalCareer.ShirtSlips
        and platform_control("kit-check") == null and platform_control("shirt-owner") == null,
        "Kit report changed ownership, payment or proof"):return false
    if not check((platform_control("shirt-Purchase") == null) == spare,"Contradicted kit still for sale"):return false
    if not await capture_folio("02-reply.png",node("kit-record")) or not await click("kit-record",true):return false
    if not check(current_record() == paper.Record.Value and node("kit-conclusion") != null,"Missing club reply"):return false
    if not await capture("03-history.png") or not await click("kit-maker",true):return false
    if not check(current_record() == trace.Record.Value,"Another player's sheet opened"):return false
    if not await click("career-source-shirt-counter",true):return false
    if not check((node(choice) as Button).button_pressed and platform_control("kit-record") != null,"Lost the serial"):return false
    if not spare:
        if not await click("shirt-Purchase",true) or not await click("shirt-confirm",true):return false
        if not await capture_folio("04-owned.png",node("shirt-owner")):return false
    var held := await read_pointer_save()
    if not check(held.PersonalCareer.ShirtSlips.size() == (1 if spare else 2) and held.PersonalCareer.KitReports.size() == 1,
        "Unexpected title chain"):return false
    if not await reload_career():return false
    var after := await read_pointer_save()
    if not check(after.PersonalCareer.KitReports == read.PersonalCareer.KitReports and held.Transactions == after.Transactions
        and after.PersonalCareer.ShirtSlips == held.PersonalCareer.ShirtSlips,"Receipt replayed or player changed"):return false
    print("KIT RECORD ",paper.Status," ",paper.Played," ",paper.Player.Number)
    return true
