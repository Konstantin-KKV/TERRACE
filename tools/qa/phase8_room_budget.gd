extends "phase8_platform_route.gd"

func level(number:int)->bool:
    var tier:=platform_control("hq-infrastructure-level") as Label
    var plate:=platform_control("hq-room-photograph") as TextureRect
    var key:String=["","01-basement","02-established","03-center"][number]
    var expected:=Image.load_from_file(OS.get_environment("TERRACE_DEV_LIBRARY").path_join("phase5/05_ENVIRONMENT_ASSETS/"+key+".png"))
    return check(tier!=null and tier.text=="0%d / 04"%number and expected!=null and plate!=null and
        plate.texture!=null and plate.texture.get_image().get_data()==expected.get_data(),"Unexpected headquarters art or level "+str(number))

func capacity(before:Dictionary)->bool:
    var kind:String=OS.get_cmdline_user_args()[-1]
    var exact:=kind=="exact"
    var keep:=kind=="hold"
    var cents:float=0.01 if kind=="cent" else (0.0 if exact else 15.0)
    if not level(2):return false
    var warning:=platform_control("hq-fit-rent-warning")
    var offer:=platform_control("hq-fit-rent")
    if not check(offer!=null and abs(float(offer.get_meta("after_rent"))+cents)<0.001 and
        (warning==null if exact else warning!=null and abs(float(warning.get_meta("short_by"))-cents)<0.001),
        "Opening week omitted or double charged"):return false
    if not await capture_folio("01-offer.png",offer):return false
    if not keep:
        if not await click("hq-fit-out-room",true) or not level(2):return false
        var live:=platform_control("hq-fit-rent")
        if not check(live!=null and abs(float(live.get_meta("after_rent"))+cents)<0.001 and
            platform_control("hq-stage-fit-out")!=null,"Missing work or paid twice"):return false
        if not await capture_folio("02-started.png",live):return false
    var start:=await read_pointer_save()
    if not check(start.Transactions.size()==before.Transactions.size()+int(not keep) and
        (keep or start.HeadquartersCharges[-1].Amount==90),"Incorrect work charge"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    if not check(end.HeadquartersCharges.size()==(4 if exact else 3) and
        end.HeadquartersDecisions.size()==(1 if exact or keep else 2) and
        (not exact or end.HeadquartersCharges[-1].Amount==15),"Wrong settlement"):return false
    if not await reload_career() or not level(3 if exact else (2 if keep else 1)):return false
    if not await capture_folio("03-room.png",platform_control("hq-room-environment")):return false
    if exact:
        for i in [3,1,0]:
            var label:String={0:"Deposit",1:"WeeklyRent",3:"FitOut"}[i]
            var payment:Dictionary=end.HeadquartersCharges.filter(func(c):return c.Kind==i)[-1]
            if not await click("hq-paid-"+label,true):return false
            var paper:=platform_control("cashbook-receipt")
            if not check(paper!=null and paper.get_meta("receipt_kind","")=="premises" and
                paper.get_meta("transaction_id","")==str(payment.TransactionId).replace("-",""),"Wrong lease proof "+label):return false
            if not await capture_folio("04-"+label+".png",paper) or not await click("nav-overview",true):return false
    print("GODOT ROOM BUDGET PASS ",choose("EN","RU")," ",kind," charges=",end.HeadquartersCharges.size())
    return true
