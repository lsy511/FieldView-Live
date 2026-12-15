extends Node
var folder = OS.get_executable_path().get_base_dir() + "/FieldViewLive/"
var session = str(Time.get_ticks_usec())
var ack = "-"
var elapsed = 0.0
func _ready():
    process_mode = Node.PROCESS_MODE_ALWAYS
    DirAccess.make_dir_recursive_absolute(folder)
    publish()
func _process(delta):
    elapsed += delta
    if elapsed > 0.35:
        elapsed = 0.0
        publish()
var targets = {}
func collect(obj, prefix, keys, dest):
    if not is_instance_valid(obj):
        return
    for key in keys:
        var x = obj.get(key)
        if typeof(x) != TYPE_INT and typeof(x) != TYPE_FLOAT:
            continue
        var name = prefix + "." + key
        dest[name] = x
        targets[name] = [obj, key]
func settings():
    targets.clear()
    var dest = {"Engine.max_fps": Engine.max_fps, "Audio.master_percent": int(round(db_to_linear(AudioServer.get_bus_volume_db(0)) * 100))}
    for node in get_tree().root.get_children():
        var script = node.get_script()
        if script == null:
            continue
        var filename = script.resource_path.get_file().get_basename()
        if filename == "user_manager":
            collect(node, "User", ["money","hp","favor","san","fallen","next_hplay_reward_bonus","hplay_reward_bonus","slot_uses","slot_uses_day"], dest)
        if filename == "schedule_manager":
            collect(node, "Schedule", ["current_day","_free_time_action_points"], dest)
        if filename == "main_run":
            var stats = node.get("character")
            if typeof(stats) == TYPE_OBJECT:
                collect(stats, "Character", ["health","max_health","block","mana","_max_mana","_draw_amount","_max_hand","_max_pool","lust","max_lust","initial_health"], dest)
    return dest
func publish():
    var f = folder + "request.txt"
    if FileAccess.file_exists(f):
        var pkt = FileAccess.get_file_as_string(f).strip_edges().split("\t")
        DirAccess.remove_absolute(f)
        var old = settings()
        if pkt.size() == 6 and pkt[0] == session and targets.has(pkt[1]) and pkt[4].is_valid_float():
            var target = targets[pkt[1]]
            var value = float(pkt[4])
            if is_finite(value) and value >= 0 and value <= 9999999 and str(old[pkt[1]]) == pkt[3] and pkt[2] == str(target[0].get_instance_id()):
                if typeof(old[pkt[1]]) == TYPE_FLOAT:
                    target[0].set(target[1], value)
                elif value == floor(value):
                    target[0].set(target[1], int(value))
                ack = pkt[5] + "=" + str(target[0].get(target[1]))
        if pkt.size() == 6 and pkt[0] == session and old.has(pkt[1]) and str(old[pkt[1]]) == pkt[3] and pkt[4].is_valid_int():
            var v = int(pkt[4])
            if pkt[1] == "Engine.max_fps" and (v == 0 or (v >= 15 and v <= 360)):
                Engine.max_fps = v
                ack = pkt[5] + "=" + str(Engine.max_fps)
            if pkt[1] == "Audio.master_percent" and v >= 0 and v <= 100:
                AudioServer.set_bus_volume_db(0, linear_to_db(v / 100.0))
                ack = pkt[5] + "=" + str(settings()[pkt[1]])
    var path = folder + "values.txt"
    var out = FileAccess.open(path + ".tmp", FileAccess.WRITE)
    if out == null:
        return
    out.store_line(session + "\t" + ack)
    var values = settings()
    for key in values:
        var ident = str(targets[key][0].get_instance_id()) if targets.has(key) else "0"
        out.store_line(key + "\t" + ident + "\t" + str(values[key]))
    out.close()
    DirAccess.rename_absolute(path + ".tmp", path)