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
func settings():
    return {"Engine.max_fps": Engine.max_fps, "Audio.master_percent": int(round(db_to_linear(AudioServer.get_bus_volume_db(0)) * 100))}
func publish():
    var f = folder + "request.txt"
    if FileAccess.file_exists(f):
        var pkt = FileAccess.get_file_as_string(f).strip_edges().split("\t")
        DirAccess.remove_absolute(f)
        var old = settings()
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
        out.store_line(key + "\t0\t" + str(values[key]))
    out.close()
    DirAccess.rename_absolute(path + ".tmp", path)
