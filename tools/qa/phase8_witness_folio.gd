extends "phase73_balance_route.gd"

func folio_tie(state:Dictionary,source:String,target:String)->Dictionary:
    return state.Relationships.filter(func(r):return r.From==source and r.To==target)[0]

func contribution(before:Dictionary)->bool:
    var edit:=not OS.get_cmdline_user_args().has("--hand-off")
    if not await click("read-day",true) or not await capture_folio("01-offer.png",node("folio-offer")):return false
    if not await click("folio-edit" if edit else "folio-delegate",true):return false
    if not check(node("folio-history")!=null and node("folio-offer")==null,"Folio stayed open"):return false
    if not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("read-day",true):return false
    var fresh:=read_slot()
    var c:Dictionary=fresh.PersonalCareer
    if not check(fresh.FormatVersion==203 and c.Folios.size()==1 and c.WitnessPages==before.PersonalCareer.WitnessPages
        and c.Commitments.size()==before.PersonalCareer.Commitments.size()+1 and c.Commitments[-1].Hours==(3 if edit else 2)
        and c.Folios[0].Editor.Value==(c.CharacterId.Value if edit else c.WitnessPages[-1].Reader.Value)
        and fresh.Transactions==before.Transactions and c.Keepsakes==before.PersonalCareer.Keepsakes,
        "Editing role, hours or originals changed"):return false
    var me:String=c.CharacterId.Value
    var peer:String=c.Folios[0].Reader.Value
    var owner:=folio_tie(fresh,me,peer)
    var guest:=folio_tie(fresh,peer,me)
    if not check(owner.Trust-folio_tie(before,me,peer).Trust==(10 if edit else 13)
        and guest.Trust-folio_tie(before,peer,me).Trust==(15 if edit else 12)
        and owner.Affinity-folio_tie(before,me,peer).Affinity==8
        and guest.Affinity-folio_tie(before,peer,me).Affinity==6,"Credit went to the wrong contributor"):return false
    if not await click("folio-history",true):return false
    if not check(node("folio-first")!=null and node("folio-second")!=null,"Missing original pages"):return false
    if not await capture_folio("02-proof.png",node("folio-byline")):return false
    if not await click("folio-first" if edit else "folio-second",true):return false
    if not check(node("page-source")!=null,"Private source link lost"):return false
    if not await capture_folio("03-page.png",node("page-source")):return false
    if not await click("campaign-advance-day",true) or not await click("read-day",true):return false
    if not check(node("folio-offer")==null,"Reused a signed page"):return false
    print("GODOT EDITION PASS ",c.Folios[0].Day," edit=",edit," hours=",c.Commitments[-1].Hours)
    return true
