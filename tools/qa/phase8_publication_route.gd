extends "phase8_press_route.gd"

func ensure_press() -> bool:
    for frame in 4:await process_frame
    var mast := current_scene.find_child("print-heading",true,false) as Label
    if mast==null or not mast.is_visible_in_tree():
        if not await click("read-reporting",true):return false
        mast = current_scene.find_child("print-heading",true,false) as Label
    return check(mast!=null and mast.text==choose("Zines and match goods","Фанзины и товары к матчу"),"Missing localized print desk")

func choose_quote(key: String, value: int) -> bool:
    var menu := current_scene.find_child(key,true,false) as OptionButton
    if not check(menu!=null and menu.is_visible_in_tree() and menu.get_item_index(value)>=0,"Missing quote control"):return false
    menu.select(menu.get_item_index(value))
    menu.item_selected.emit(menu.selected)
    await process_frame
    return true

func run() -> void:
    var profile := "terrace-independent-print-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var express := OS.get_cmdline_user_args().has("--express")
    var pooled := OS.get_cmdline_user_args().has("--co-op")
    var supplier := 1 if express else 2 if pooled else 0
    var line := 0
    var names := ["",choose("Print shop","Печатня"),choose("Memorabilia","Сувениры"),choose("Photo studio","Фотостудия"),choose("Merch","Лавка")]
    for option in ["--sheet","--stub","--studio","--merch"]:
        if OS.get_cmdline_user_args().has(option):
            line = ["","--sheet","--stub","--studio","--merch"].find(option)
    var station := OS.get_cmdline_user_args().has("--station")
    var large := OS.get_cmdline_user_args().has("--overstock")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start scene unavailable"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")):return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return
    if line==3:
        if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true):return
        var partner := current_scene.find_child("matchday-display-partner-picker",true,false) as OptionButton
        partner.select(0)
        partner.item_selected.emit(0)
        var picker := current_scene.find_child("matchday-layout-picker",true,false) as OptionButton
        for i in picker.item_count:
            if str(picker.get_item_metadata(i))=="card-stripes":
                picker.select(i)
                picker.item_selected.emit(i)
                break
        await process_frame
        if not await click("matchday-choreography-commit",true):return
    if not await click("campaign-career-mode",true):return
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(choose("Aida Karimova","Аида Каримова")):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as Aida Karimova","Начать за: Аида Каримова")):return
    if not await click("read-reporting",true) or not await click("press-next",true):return
    if not await click("trip-HomeTicket",true) or not await click(choose("To next fixture","К матчу")):return
    if not await click("read-reporting",true):return
    if line==3 and not await click("photo-develop",true):return
    if not await write_note(choose("Our row stayed until the lights went out.","Наш ряд остался, пока не погас свет.")):return
    if not await click("press-draft",true) or not await click("press-publish",true):return
    if not await click("press-share-photo" if line==3 else "press-share",true):return
    var now := find_button("print-order",true)
    if not check(now!=null and now.disabled,"Sold an issue before overnight reader mail"):return
    if not await click(choose("+1 day","+1 день")) or not await ensure_press():return
    var options := current_scene.find_child("print-business",true,false) as OptionButton
    if not check(options!=null and options.is_item_disabled(3)==(line!=3),"Private photo rights missing"):return
    if line!=0:
        if not await choose_quote("print-business",line):return
        if not await choose_quote("print-site",1 if station else 0):return
        if not station or line==3 or line==4:
            if not await choose_quote("print-quantity",40):return
            if not check(find_button("print-order",true).disabled,"Overran shop capacity"):return
    if not await choose_quote("print-supplier",supplier):return
    if express:
        if not await choose_quote("print-quantity",40):return
        if not check(find_button("print-order",true).disabled,"Overran express capacity"):return
    if not await choose_quote("print-quantity",40 if large else 8) or not await choose_quote("print-price",4 if large else 3):return
    if not await capture("01-print-quote.png") or not await click("print-order",true):return
    var initial := await read_pointer_save()
    var issue: Array = initial.PersonalCareer.Press.Publication
    if line!=0:
        var batch: Dictionary = issue[0].Trade
        if not check(batch.Plan.Line==line-1 and batch.Plan.Site==(1 if station else 0) and
                batch.Equipment>0 and batch.Materials>0 and (batch.Rent>0)==station and
                batch.Owner==initial.PersonalCareer.CharacterId,"Trade owner, terms or finances changed"):return
    if not check(int(initial.FormatVersion)==(196 if line!=0 else 62 if supplier==0 else 66) and
        (issue[0].get("Contract")==null if supplier==0 else int(issue[0].Contract.Supplier)==supplier),
        "Wrong printer or version"):return
    if not check(issue.size()==1 and int(issue[0].Quantity)==(40 if large else 8) and int(issue[0].Readers)==1 and
            issue[0].Transfer==-issue[0].Expense and issue[0].Till==0 and issue[0].Stock==0,"Wrong upfront ledger"):return
    if not await click("campaign-load-command",true) or not await ensure_press():return
    var receipt := current_scene.find_child("print-supplier-receipt",true,false) as Label
    var title := [choose("Local copy shop","Копицентр у дома"),choose("Express","Срочная печать"),choose("Print co-op","Кооператив")]
    if not check(receipt!=null and receipt.text.begins_with(title[supplier]),"Lost the supplier on reload"):return
    if line!=0 and not check(text_visible(names[line]),"Missing shop on reload"):return
    var delay := int(issue[0].Trade.ExtraDays) if line!=0 else 0
    for i in range(delay+(1 if express else 5 if pooled else 4 if large else 2)):
        if not await click(choose("+1 day","+1 день")):return
    if not await ensure_press() or not await capture("02-delivery.png"):return
    if OS.get_cmdline_user_args().has("--handover"):
        await sign_stall(line)
        return
    if pooled and not large:
        var first := await read_pointer_save()
        var opening: Dictionary = first.PersonalCareer.Press.Publication[-1]
        if not check(opening.Sold==4 and opening.Stock==4 and opening.Revenue==12 and opening.Due=="2026-07-22" and
                find_button("print-draw",true)==null, "Co-op first sale lost stock or made unsettled proceeds available"):return
        if not await click("campaign-load-command",true) or not await ensure_press():return
    if line!=0 and find_button("print-draw",true)==null:
        if not await click("campaign-advance-week",true) or not await ensure_press():return
    if large or pooled:
        if large and not await click("print-discount",true):return
        if not await click("campaign-advance-week",true) or not await ensure_press():return
    if not await click("print-book",true) or not await capture("03-ledger.png"):return
    var settled := await read_pointer_save()
    var ledger: Array = settled.PersonalCareer.Press.Publication
    var sales := 0
    var earnings := 0.0
    for row in ledger:
        sales+=int(row.Sold)
        earnings+=float(row.Revenue)
    if line!=0:
        if not check(ledger.size()>=2 and ledger.size()<=3 and ledger[-1].Stock==0 and ledger[-1].get("Due")==null and
                ledger[-1].Trade==issue[0].Trade and sales+int(ledger[-1].Discarded)==8 and
                earnings==sales*3 and ledger[-1].Till==earnings,"Unreconciled shop"):return
    elif not check(ledger.size()==(4 if large else 3 if pooled else 2) and ledger[-1].Stock==0 and ledger[-1].get("Due")==null and
            sales+int(ledger[-1].Discarded)==int(issue[0].Quantity) and
            (earnings<float(issue[0].Expense) if large else
                (ledger[-1].Action==3 and earnings==sales*3 and ledger[-1].Till==earnings) if pooled else earnings>float(issue[0].Expense)), "Implausible sales or stock"):return
    if not large and not await click("print-draw",true):return
    if not await click("print-close",true) or not await click("print-confirm-close",true):return
    var final := await read_pointer_save()
    var closed: Array = final.PersonalCareer.Press.Publication
    var transfers: Array = final.Transactions.filter(func(t):return t.Category=="Personal: Independent publication")
    if not check(closed[-1].Action==5 and closed[-1].Till==0 and transfers.size()==(2 if earnings>0 else 1) and
            (earnings==0 or transfers[1].Amount==earnings), "Withdrawal duplicated or closure lost funds"):return
    if not await click("campaign-load-command",true) or not await ensure_press():return
    if not check(find_button("print-order",true)==null and find_button("print-draw",true)==null,"Reprinted or paid twice"):return
    if not await click("print-book",true) or not await capture("04-closed.png"):return
    if not await click("print-transfer-Order",true):return
    var debit := current_scene.find_child("career-cash-highlight",true,false)
    if not check(debit!=null and str(debit.get_meta("transaction_id"))==str(transfers[0].Id),"Missing personal capital transfer"):return
    if not await click("read-career-path",true) or not await click("career-path-Life",true):return
    var list := current_scene.find_child("career-path-events",true,false) as ItemList
    var receipts := 0
    for i in list.item_count:
        if not list.get_item_text(i).contains(names[line] if line!=0 else choose("My zine","Мой фанзин")):continue
        receipts+=1
        if list.get_item_text(i).contains(choose("Printer paid","Типография оплачена")):
            list.select(i)
            list.item_selected.emit(i)
    await process_frame
    if not check(receipts==closed.size(),"Incomplete personal business history"):return
    if not await click("career-source-personal-money",true):return
    debit = current_scene.find_child("career-cash-highlight",true,false)
    if not check(debit!=null and str(debit.get_meta("transaction_id"))==str(transfers[0].Id),"Career points to the wrong receipt"):return
    if not await click("career-source-return",true) or not await capture("05-history.png"):return
    if not await click("career-source-reporting",true) or not await ensure_press():return
    if not check(text_visible(choose("Our row stayed","Наш ряд остался")),"The original report could not be found"):return
    print("GODOT INDEPENDENT PRINT PASS ", choose("EN","RU"), " ",root.size, " · line ",line," · station ",station," · supplier ",title[supplier]," · sold ",sales,
        " · recycled ",ledger[-1].Discarded," · expense ",issue[0].Expense," · revenue ",earnings," · transfers ",transfers.size())
    root.close_requested.emit()

func sign_stall(line: int) -> void:
    var snapshot := await read_pointer_save()
    var person: Dictionary = snapshot.PersonalCareer
    var first: Dictionary = person.Press.Publication[-1]
    var reader: Dictionary = person.Press.Reports[0].Post.Reply
    if not check(first.Stock>0 and first.Sold>0 and first.Action==1,"Expected a live business"):return
    if not await click("print-transfer-offer",true) or not await capture("02a-offer.png"):return
    if not await click("print-transfer-sign",true):return
    var signed_save := await read_pointer_save()
    var deed: Dictionary = signed_save.PersonalCareer.Press.Publication[-1]
    if not check(signed_save.FormatVersion==197 and deed.Action==6 and deed.Stock==first.Stock and
            deed.Deed.Letter==reader.Id and deed.Deed.Successor==reader.Reader and deed.Transfer==first.Till and
            deed.Till==0 and deed.Deed.Inventory==first.Stock and deed.Due==first.Due,"Incorrect settlement"):return
    if not await click("campaign-load-command",true) or not await ensure_press():return
    for control in ["print-close","print-draw","print-discount","print-transfer-offer"]:
        if not check(find_button(control,true)==null,"Former owner control survived transfer"):return
    if not await capture("03-signed.png") or not await click("campaign-advance-week",true):return
    if not await ensure_press():return
    var result := await read_pointer_save()
    var sale: Dictionary = result.PersonalCareer.Press.Publication[-1]
    var receipts: Array = result.Transactions.filter(func(t):return t.Category=="Personal: Successor stall sales")
    if not check(sale.Action==3 and sale.Deed==deed.Deed and sale.Transfer==0 and sale.Till==0 and sale.Stock==0 and
            sale.Sold+sale.Discarded==first.Stock and sale.Revenue>0 and receipts.size()==1 and
            receipts[0].Amount==sale.Revenue and str(receipts[0].Destination)==str(reader.Reader.Value),
            "Final stock or ownership mismatch"):return
    if not await click("campaign-load-command",true) or not await ensure_press():return
    if not await click("print-book",true) or not await capture("04-successor.png"):return
    if not check(current_scene.find_child("print-deed",true,false)!=null and find_button("print-draw",true)==null,
            "Missing deed or duplicate withdrawal"):return
    var accounts := current_scene.find_child("print-accounts",true,false)
    var expense := float(person.Press.Publication[0].Expense)
    if not check(accounts!=null and is_equal_approx(float(accounts.get_meta("cost")),expense) and
        is_equal_approx(float(accounts.get_meta("owner_net")),float(first.Revenue)-expense),
        "Successor takings counted as proprietor costs"):return
    print("GODOT STALL HANDOVER PASS ",choose("EN","RU")," ",root.size," line=",line," founder=",deed.Transfer,
        " stock=",first.Stock," successor=",sale.Revenue," recycled=",sale.Discarded)
    root.close_requested.emit()
