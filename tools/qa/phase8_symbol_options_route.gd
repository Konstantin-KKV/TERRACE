extends "phase8_symbols_route.gd"

func push_in(panel: Window, name: String) -> bool:
    var command:=panel.find_child(name,true,false) as Button
    if not check(command!=null and command.is_visible_in_tree() and not command.disabled,"Missing command "+name):return false
    command.grab_focus()
    await process_frame
    await key_in(panel,KEY_SPACE)
    for i in 4:await process_frame
    return true

func switch_symbols(previous: bool, commit: bool, record := false) -> bool:
    if not await click("presentation-open",true):return false
    var dialog:=named_control("presentation-settings") as ConfirmationDialog
    var toggle:=named_control("presentation-neutral-symbols") as CheckButton
    if not check(toggle!=null and toggle.button_pressed==previous,"Preference not restored"):return false
    if not await push_in(dialog,"presentation-neutral-symbols"):return false
    if not check(toggle.button_pressed!=previous and Rect2(Vector2.ZERO,dialog.size).encloses(toggle.get_global_rect()),
        "Settings did not change or control clipped"):return false
    if record and not await capture("01-preference.png"):return false
    if not await push_in(dialog,"presentation-apply" if commit else "presentation-cancel"):return false
    var config:=ConfigFile.new()
    if not check(config.load("user://presentation.cfg")==OK and
        config.get_value("presentation","neutral_symbols",-1)==int(not previous if commit else previous),"Only Apply may change local settings"):return false
    return true

func inspect_record(name: String, sample: bool) -> bool:
    var panel:=named_control("symbol-record") as Window
    if not check(panel!=null and panel.visible,"Missing historical details"):return false
    if not check((named_control("symbol-record-image")!=null)==sample,"Wrong thumbnail preference"):return false
    var view:=Rect2(Vector2.ZERO,panel.size)
    for label in panel.find_children("symbol-record-*","Label",true,false):
        if not check(view.encloses(label.get_global_rect()) and label.get_line_count()==label.get_visible_line_count(),
            "Clipped "+str(label.name)):return false
    if not check(choose("Source reviewed ","Проверка источника ") in named_control("symbol-record-review").text,
        "Missing source date"):return false
    if not check(choose("commercial rights unverified","коммерческие права не подтверждены") in named_control("symbol-record-review").text and
        choose("no match approval","не даёт разрешения") in named_control("symbol-record-decision").text,"Lost approval context"):return false
    if not await capture(name+".png"):return false
    await key_in(root,KEY_ESCAPE)
    for i in 4:await process_frame
    return check(named_control("symbol-record")==null,"Escape did not close the record")

func run() -> void:
    var profile:="terrace-symbol-options-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path) and
        not FileAccess.file_exists("user://presentation.cfg"),"Unsafe profile"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    if not await switch_symbols(false,true,true):return
    (named_control("start-setup") as FoldableContainer).folded=false
    var format:=named_control("start-format") as OptionButton
    format.select(format.get_item_index(4))
    format.item_selected.emit(format.selected)
    (named_control("start-seed") as LineEdit).text="99"
    for i in 4:await process_frame
    if not await click("start-home-end",true):return
    var directory:=named_control("start-directory") as Window
    await type_query(directory,"Puerto Calandra")
    for section in ["directory-official","directory-union"]:
        var box:=named_control(section) as TextureRect
        if not check(not box.visible and box.texture==null and not str(box.get_meta("plate")).is_empty(),
            "Neutral presentation lost the reference or retained imagery"):return
    if not await push_in(directory,"directory-official-info"):return
    if not check(choose("Country identifier","Обозначение страны") in named_control("symbol-record-role").text and
        choose("Country · yes","Страна · да") in named_control("symbol-record-official").text and
        "01.01.2028" in named_control("symbol-record-uses").text,"Local art and official status mixed"):return
    if not await inspect_record("02-country",false):return
    if not await push_in(directory,"directory-union-info"):return
    if not check(choose("Association · yes","Ассоциация · да") in named_control("symbol-record-official").text and
        choose("Workshop library · no","Каталог мастерской · нет") in named_control("symbol-record-uses").text,"Association treated as artwork"):return
    if not await inspect_record("03-association",false) or not await push_in(directory,"directory-choose"):return
    if not await click("start-new",true):return
    for i in 15:await process_frame
    if not await click("nav-culture",true):return
    var title:=named_control("design-name-input") as LineEdit
    title.text=choose("Landing","Пристань")
    title.text_changed.emit(title.text)
    if not await option_key("design-motif",1):return
    var marks:=named_control("design-motif") as OptionButton
    if not check(marks.get_item_icon(1)==null and marks.get_item_metadata(1)=="symbol/quay-01","Workshop icon remained visible"):return
    if not await click("design-motif-add",true) or not await click("design-save",true):return
    var before:=await read_pointer_save()
    if not check(before.StandDesigns[0].Revisions[0].Layers[0].StencilId=="symbol/quay-01","Neutral choice edited the source"):return
    marks=named_control("design-motif") as OptionButton
    if marks.selected!=1 and not await option_key("design-motif",1-marks.selected):return
    if not await click("design-motif-info",true):return
    for i in 4:await process_frame
    var historical:=named_control("symbol-record-role") as Label
    if not check(historical!=null and "31.05.2005" in historical.text and
        choose("This workshop · yes","Эта мастерская · да") in named_control("symbol-record-uses").text and
        "r1" in named_control("symbol-record-sources").get_item_text(0),"Missing historic or usage context"):return
    if not await inspect_record("04-history",false):return
    if not await switch_symbols(true,false) or not check(marks.get_item_icon(1)==null,"Cancel exposed plate"):return
    if not await switch_symbols(true,true) or not check(marks.get_item_icon(1)!=null,"Live restore failed"):return
    if not await click("design-motif-info",true) or not await inspect_record("05-original",true):return
    if not check(before==await read_pointer_save(),"Presentation changed the campaign"):return
    if not await switch_symbols(false,true) or not await click("campaign-career-mode",true):return
    var people:=named_control("career-candidate") as OptionButton
    var name:="Ileana Ortúzar"
    for index in people.item_count:
        if people.get_item_text(index).begins_with(name):
            people.select(index)
            people.item_selected.emit(index)
            await process_frame
            break
    if not await click(choose("Begin as ", "Начать за: ")+name):return
    if not await click("read-personal-profile",true) or not await click("profile-tab-3",true):return
    if not await option_key("symbol-Notebook-0",2) or not await option_key("symbol-Yearbook-1",1):return
    for i in 7:
        var sample:=named_control("symbol-sample-"+str(i)) as TextureRect
        if not check(not sample.visible and sample.texture==null and named_control("symbol-heading-"+str(i)).get_line_count()<=2,
            "Private sample remained visible or caption overflowed"):return
    if not await capture("06-notebook.png"):return
    var personal:=await read_pointer_save()
    if not check(personal.PersonalCareer.SymbolChoices.size()==2 and personal.StandDesigns==before.StandDesigns,"Unexpected change to group design"):return
    if not await click("campaign-load-command",true) or not await click("read-personal-profile",true):return
    var notebook:=named_control("symbol-notebook-cover") as TextureRect
    if not check(not notebook.visible and notebook.texture==null and notebook.get_meta("plate")=="symbol/coast-01","Private preference lost"):return
    if not await click("read-annual",true):return
    var yearbook:=named_control("symbol-yearbook-cover") as TextureRect
    if not check(not yearbook.visible and yearbook.texture==null and yearbook.get_meta("plate")=="symbol/inland-01","Wrong yearbook preference"):return
    if not await click("symbol-yearbook-cover-info",true):return
    if not await inspect_record("07-yearbook",false):return
    if not check(personal==await read_pointer_save(),"Private review changed a mark"):return
    print("GODOT SYMBOL OPTIONS PASS ",choose("EN","RU")," ",root.size," official=1 union=1 historic=1 cancel=1 immutable=1 covers=2 reload=1")
    root.close_requested.emit()
