extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    for lane in ["people","work","matches","cash"]:
        if not await click("nav-records",true) or not await click("read-comparison",true):return false
        if not await click("season-review-open",true):return false
        var years:=platform_control("season-review-year") as OptionButton
        if not check(years!=null and years.item_count>=2,"Missing season history"):return false
        var old:=years.get_item_index(2026)
        if not check(old>=0,"Older period lost"):return false
        years.select(old)
        years.item_selected.emit(old)
        for t in 5:await process_frame
        var label:=platform_control("season-review-dates") as Label
        if not check(label!=null and "30.06.2027" in label.text,"Wrong closing date"):return false
        var heading:=platform_control("comparison-current") as Label
        if not check(heading!=null and "2026" in heading.text,"League remained on a different year"):return false
        if lane=="people":
            var league:=platform_control("comparison-seasons") as ItemList
            for i in [0,1]:
                league.select(i)
                league.item_selected.emit(i)
                for t in 4:await process_frame
                if not check(years.get_selected_id()==2027-i,"Changing the competition did not update the book"):return false
            label=platform_control("season-review-dates") as Label
        var sources:=platform_control("season-sources-"+lane) as OptionButton
        var link:=platform_control("season-proof-"+lane) as Button
        if not check(sources!=null and link!=null and sources.item_count>0,"No sources for "+lane):return false
        if sources.item_count>1:
            sources.select(sources.item_count-1)
            sources.item_selected.emit(sources.selected)
            for t in 4:await process_frame
        var id:=str(link.get_meta("source")).replace("-","")
        if lane=="people" and not await capture_folio("01-review.png",label):return false
        if not await click("season-proof-"+lane,true):return false
        for t in 8:await process_frame
        var receipt:=platform_control("cashbook-receipt" if lane=="cash" else "archive-open-document")
        if not check(receipt!=null and str(receipt.get_meta("transaction_id" if lane=="cash" else "history_id",""))==id,
            "Receipt mismatch for "+lane+" "+id):return false
        if lane=="work" and not await capture_folio("02-project.png",receipt):return false
        if lane=="cash" and not await capture_folio("03-ledger.png",receipt):return false
        print("STATEMENT ",lane," ",id)
    var viewed:=await read_pointer_save()
    if not check(viewed.History==before.History and viewed.Transactions==before.Transactions,"Reading changed the record"):return false
    if not await reload_career():return false
    var restored:=await read_pointer_save()
    return check(restored==viewed,"Season review altered save")
