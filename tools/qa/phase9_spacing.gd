extends "phase9_lab.gd"

# Census what Godot actually resolved on the live campaign, including rows
# below the scroll fold. Do not rely on the number of constants in source.
var samples:={}

func shot(name:String)->void:
    await super.shot(name)
    if failure:return
    var rows:=[]
    for node in tabs.get_current_tab_control().find_children("*","BoxContainer",true,false):
        var box:=node as BoxContainer
        if not box.is_visible_in_tree() or box.get_child_count()<2:continue
        rows.append([box.get_class(),str(box.theme_type_variation),
            box.get_theme_constant("separation"),box.has_theme_constant_override("separation")])
    expect(not rows.is_empty(),"Missing boxes "+name)
    samples[name]=rows
    var target:=FileAccess.open(destination.path_join("spacing.json"),FileAccess.WRITE)
    target.store_string(JSON.stringify(samples))
    target.close()
