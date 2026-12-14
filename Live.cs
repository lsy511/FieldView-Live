using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Text;
using System.Net;
using System.Net.WebSockets;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Collections.Generic;

class Live : Form
{
    internal static JavaScriptSerializer json = new JavaScriptSerializer
    {
        MaxJsonLength = 12000000
    };
    internal static int port;
    internal static bool headless;
    internal static string Kind(string file)
    {
        string dir = Path.GetDirectoryName(file), data = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + "_Data");
        if (File.Exists(data + @"\Managed\Assembly-CSharp.dll"))
            return "Unity Mono";
        if (File.Exists(data + @"\il2cpp_data\Metadata\global-metadata.dat"))
            return "Unity IL2CPP";
        if (File.Exists(dir + @"\www\js\rpg_core.js") || File.Exists(dir + @"\js\rpg_core.js"))
            return "RPG Maker MV";
        if (File.Exists(dir + @"\js\rmmz_core.js") || File.Exists(dir + @"\www\js\rmmz_core.js"))
            return "RPG Maker MZ";
        if (File.Exists(dir + @"\resources\app.asar"))
            return "Electron";
        using (var s = File.OpenRead(file))
        {
            if (s.Length >= 4)
            {
                s.Position = s.Length - 4;
                var b = new byte[4];
                s.Read(b, 0, 4);
                if (Encoding.ASCII.GetString(b) == "GDPC")
                    return "Godot";
            }
        }

        return "未知";
    }

    internal static Process Launch(string f)
    {
        if (Environment.MachineName.ToUpperInvariant() != "GAMELAB" || !Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName", "")).ToLowerInvariant().Contains("virtualbox"))
            throw new Exception("仅允许在已配置的 GAMELAB 虚拟机中启动。");
        if (Kind(f).StartsWith("Unity") || Kind(f) == "Godot")
        {
            Prepare(f);
            return Process.Start(new ProcessStartInfo(f, headless && Kind(f) == "Godot" ? "--headless" : "") { WorkingDirectory = Path.GetDirectoryName(f), UseShellExecute = false });
        }

        var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        l.Start();
        port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return Process.Start(new ProcessStartInfo(f, "--remote-debugging-address=127.0.0.1 --remote-debugging-port=" + port) { WorkingDirectory = Path.GetDirectoryName(f), UseShellExecute = false });
    }

    internal static object Eval(string expr)
    {
        using (var client = new WebClient())
        {
            client.Proxy = null;
            client.Encoding = Encoding.UTF8;
            var pages = json.Deserialize<Dictionary<string, object>[]>(client.DownloadString("http://127.0.0.1:" + port + "/json/list"));
            var page = pages.First(p => p.ContainsKey("webSocketDebuggerUrl") && (string)p["type"] == "page" && !((string)p["url"]).StartsWith("devtools:"));
            var uri = new Uri((string)page["webSocketDebuggerUrl"]);
            if (uri.Scheme != "ws" || !uri.IsLoopback || uri.Port != port)
                throw new Exception("非本地连接");
            using (var w = new ClientWebSocket())
            using (var c = new CancellationTokenSource(5000))
            {
                w.Options.Proxy = null;
                w.ConnectAsync(uri, c.Token).GetAwaiter().GetResult();
                var msg = json.Serialize(new { id = 1, method = "Runtime.evaluate", @params = new { expression = expr, returnByValue = true } });
                w.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(msg)), WebSocketMessageType.Text, true, c.Token).Wait();
                var data = new byte[65536];
                using (var m = new MemoryStream())
                {
                    WebSocketReceiveResult r;
                    do
                    {
                        r = w.ReceiveAsync(new ArraySegment<byte>(data), c.Token).Result;
                        if (r.Count == 0 || m.Length > 2000000)
                            throw new Exception("返回数据异常");
                        m.Write(data, 0, r.Count);
                    }
                    while (!r.EndOfMessage);
                    dynamic ans = json.DeserializeObject(Encoding.UTF8.GetString(m.ToArray()));
                    if (!ans.ContainsKey("result") || ans["result"].ContainsKey("exceptionDetails"))
                        throw new Exception("请进入游戏再刷新，或检查游戏版本。");
                    return ans["result"]["result"]["value"];
                }
            }
        }
    }

    internal static string Read(string key = null, double value = 0, double old = 0)
    {
        string script = @"(function(k,v,old){
 var fields=[],engine='',changed=false;
 function add(name,key,obj,prop,get,set){
 var num=get?get():obj[prop]; if(typeof num!=='number'||!isFinite(num))return;
 if(k===key){if(num!==old)throw Error('stale');if(set)set(v);else obj[prop]=v;changed=true;num=get?get():obj[prop]}
 fields.push({name:name,key:key,value:num})}
 function list(obj,prefix){if(!obj)return;Object.keys(obj).forEach(function(p){if(Object.getOwnPropertyDescriptor(obj,p).get)return;
 add(({money:'金币',day:'天数',time:'时间',love:'好感度'})[p]||p,prefix+p,obj,p)})}
 if(typeof TYRANO!=='undefined'&&TYRANO.kag&&TYRANO.kag.stat){
 engine='TyranoScript';
 var cfg=TYRANO.kag.config;
 if(cfg)['chSpeed','autoSpeed','defaultBgmVolume','defaultSeVolume'].forEach(function(p){
 var raw=cfg[p];if(raw==null||raw===''||isNaN(Number(raw)))return;
 add(({chSpeed:'文字间隔 (ms)',autoSpeed:'自动播放等待 (ms)',defaultBgmVolume:'默认音乐音量',defaultSeVolume:'默认音效音量'})[p],'config.'+p,cfg,p,function(){return Number(cfg[p])},function(n){
 if(n<0||n>(p==='autoSpeed'?60000:p==='chSpeed'?1000:100)||!Number.isInteger(n))throw Error('range');
 cfg[p]=typeof raw==='string'?String(n):n;});
 });
 list(TYRANO.kag.stat.f,'f.');list(TYRANO.kag.variable.sf,'sf.');
 }else if(typeof f!=='undefined'&&f&&typeof f.money==='number'&&typeof updateUI==='function'){
 engine='Electron · Luri';list(f,'f.');list(f.stats,'stats.');if(changed)updateUI()
 }
 if(k!==null&&!changed)throw Error('missing');return JSON.stringify({engine:engine,fields:fields})
 })(" + json.Serialize(key) + "," + json.Serialize(value) + "," + json.Serialize(old) + ")";
        return (string)Eval(script);
    }

    internal static string Scan(string path, string k)
    {
        var rows = new List<object>();
        Action<string, string, string> add = (name, key, val) =>
        {
            if (rows.Count < 50000)
                rows.Add(new { name, key, value = val });
        };
        if (k == "Unity Mono")
        {
            using (var m = Mono.Cecil.ModuleDefinition.ReadModule(path))
            {
                foreach (var t in m.GetTypes())
                    foreach (var f in t.Fields)
                    {
                        var type = f.FieldType.MetadataType;
                        if (!f.IsLiteral && (int)type >= 4 && (int)type <= 13)
                            add(f.Name, t.FullName, type.ToString());
                    }
            }
        }

        if (k == "Unity IL2CPP")
        {
            byte[] b = File.ReadAllBytes(path);
            Func<int, int> u = o => BitConverter.ToInt32(b, o);
            if (BitConverter.ToUInt32(b, 0) != 0xFAB11BAF || (u(4) != 29 && u(4) != 31))
                throw new Exception("暂不支持此元数据版本。");
            int s = u(24), size = u(28), ofs = u(96), len = u(100);
            if (s < 0 || ofs < 0 || len < 0 || size < 0 || s + (long)size > b.Length || ofs + (long)len > b.Length || len % 12 != 0)
                throw new Exception("元数据结构异常。");
            var seen = new HashSet<string>();
            for (int pos = ofs; pos < ofs + len; pos += 12)
            {
                int index = u(pos);
                if (index < 0 || index >= size)
                    continue;
                int end = Array.IndexOf<byte>(b, 0, s + index, Math.Min(256, size - index));
                if (end < 0)
                    continue;
                var name = Encoding.UTF8.GetString(b, s + index, end - s - index);
                if (seen.Add(name) && System.Text.RegularExpressions.Regex.IsMatch(name, @"money|gold|coin|cash|stamina|health|(^|_)hp|playerhp|mana|level|skillpoint|affection|favor|金币|金钱|好感", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    add(name, "metadata v" + u(4), "字段名");
            }
        }

        if (k == "Godot")
        {
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                var f = r.BaseStream;
                f.Position = f.Length - 12;
                long start = f.Length - 12 - r.ReadInt64();
                f.Position = start;
                if (r.ReadUInt32() != 0x43504447)
                    throw new Exception("找不到 GDPC。");
                int rev = r.ReadInt32();
                if (rev != 3 && rev != 4)
                    throw new Exception("不支持此 PCK 版本。");
                f.Position = start + 32;
                long index = r.ReadInt64();
                f.Position = start + index;
                int count = r.ReadInt32();
                if (count < 0 || count > 1000000)
                    throw new Exception("目录数量异常。");
                for (int i = 0; i < count; i++)
                {
                    int length = r.ReadInt32();
                    if (length < 1 || length > 4096)
                        throw new Exception("目录格式异常。");
                    string file = Encoding.UTF8.GetString(r.ReadBytes(length)).TrimEnd('\0');
                    f.Position += 36;
                    if (file.EndsWith(".gd") || file.EndsWith(".gdc"))
                        add(Path.GetFileName(file), file, "脚本路径");
                }
            }
        }

        return json.Serialize(new { engine = k, fields = rows });
    }

    static void Prepare(string f)
    {
        string home = AppDomain.CurrentDomain.BaseDirectory, root = Path.GetDirectoryName(f);
        if (Kind(f) == "Godot")
        {
            string file = Path.Combine(root, "FieldViewLive.gd"), cfg = Path.Combine(root, "override.cfg"), src = Path.Combine(home, "FieldViewLive.gd");
            string settings = "[autoload]\nFieldViewLive=\"*res://FieldViewLive.gd\"\n";
            if (File.Exists(cfg) || File.Exists(file))
            {
                if (File.Exists(cfg) && File.Exists(file) && File.ReadAllText(cfg) == settings && File.ReadAllText(file) == File.ReadAllText(src))
                    return;
                throw new Exception("已有 override.cfg 或同名脚本。为避免覆盖，请使用干净副本。");
            }

            if (MessageBox.Show("在虚拟机游戏副本中添加 override.cfg 和 FieldViewLive.gd？退出后可删除这两个文件。", "启用 Godot 插件", MessageBoxButtons.OKCancel) != DialogResult.OK)
                throw new Exception("已取消。");
            File.Copy(src, file);
            File.WriteAllText(cfg, settings, new UTF8Encoding(false));
            return;
        }

        string bep = Path.Combine(root, "BepInEx"), dest = Path.Combine(bep, "plugins");
        bool mono = Kind(f) == "Unity Mono";
        string dll = mono ? "FieldViewMono.dll" : "FieldViewIL.dll";
        string check = Path.Combine(bep, "core", mono ? "BepInEx.dll" : "BepInEx.Unity.IL2CPP.dll");
        if (!File.Exists(check))
            Offline(root, mono);
        if (!File.Exists(check))
            throw new Exception("请在游戏副本中安装 " + (mono ? "BepInEx 5 Mono x64" : "BepInEx 6 IL2CPP x64 和对应 Unity 库") + "，见 README。");
        if (!File.Exists(Path.Combine(dest, dll)))
        {
            if (MessageBox.Show("在虚拟机游戏副本的 BepInEx 插件目录添加 " + dll + "？", "启用 Unity 插件", MessageBoxButtons.OKCancel) != DialogResult.OK)
                throw new Exception("已取消。");
            Directory.CreateDirectory(dest);
            File.Copy(Path.Combine(home, dll), Path.Combine(dest, dll));
        }
        else if (!File.ReadAllBytes(Path.Combine(home, dll)).SequenceEqual(File.ReadAllBytes(Path.Combine(dest, dll))))
            throw new Exception("已有不同版本插件，请先备份并移出。");
    }

    static string Verified(string name, string hash)
    {
        string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Offline", name + ".zip");
        if (!File.Exists(file))
            throw new FileNotFoundException("缺少离线依赖 " + name + ".zip，请参阅 README。");
        using (var input = File.OpenRead(file))
        using (var sha = System.Security.Cryptography.SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "") != hash)
                throw new IOException("离线包校验失败，请重新获取。");
        return file;
    }

    static void Offline(string root, bool mono)
    {
        if (Directory.Exists(Path.Combine(root, "BepInEx")) || File.Exists(Path.Combine(root, "winhttp.dll")) || Directory.Exists(Path.Combine(root, "dotnet")))
            throw new IOException("已有框架或同名文件，请使用干净副本。");
        string zip = mono ? Verified("Mono", "6C57A714A892EFB4E9E1FEF63D608A3391F30EC984031C465404E4EE381A0755") : Verified("IL", "5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4");
        string lib = null;
        if (!mono)
        {
            var version = FileVersionInfo.GetVersionInfo(Path.Combine(root, "UnityPlayer.dll"));
            string ver = version.FileMajorPart + "." + version.FileMinorPart + "." + version.FileBuildPart;
            var hashes = new Dictionary<string, string>
            {
                {
                    "6000.0.60",
                    "E91DF17E9F3CB929F0D4F09C0E6C431C799301F35F133B968320FD26F096E774"
                },
                {
                    "6000.0.40",
                    "3FFF402F8F40D23E7CCDCB233E36222C6D035FBA7B22C29B2F0CE0AE0A0A17AD"
                },
                {
                    "2021.3.8",
                    "E939DE3A4961A0F0C13A13B5DA01B72536EE99CABB18943D513F39C5F9C03EE6"
                }
            };
            if (!hashes.ContainsKey(ver))
                throw new IOException("未配置 " + ver + " 离线包，请手动准备框架。");
            lib = Verified(ver, hashes[ver]);
        }

        if (MessageBox.Show("在此虚拟机游戏副本中解压 BepInEx 及离线依赖？\n" + root, "安装框架", MessageBoxButtons.OKCancel) != DialogResult.OK)
            throw new Exception("已取消。");
        using (var archive = System.IO.Compression.ZipFile.OpenRead(zip))
        {
            foreach (var entry in archive.Entries)
                if (File.Exists(Path.Combine(root, entry.FullName)))
                    throw new IOException("发现同名文件，请使用干净副本。");
        }

        System.IO.Compression.ZipFile.ExtractToDirectory(zip, root);
        if (lib != null)
        {
            string dir = Path.Combine(root, @"BepInEx\unity-libs");
            Directory.CreateDirectory(dir);
            File.Copy(lib, Path.Combine(dir, Path.GetFileName(lib)));
        }
    }

    string folder;
    string[] lines;
    bool unity;
    void UnityRead()
    {
        string fn = Path.Combine(folder, "values.txt");
        if (!File.Exists(fn) || File.GetLastWriteTimeUtc(fn) < DateTime.UtcNow.AddSeconds(-8))
            throw new Exception("暂无实时数据。请检查对应的插件，进入游戏后重试。");
        lines = File.ReadAllLines(fn);
        var rows = new List<object>();
        foreach (var line in lines.Skip(1))
        {
            var a = line.Split('\t');
            if (a.Length != 3)
                continue;
            string key = a[0];
            var id = key.Split('.').Last();
            string label;
            var map = new Dictionary<string, string>
            {
                {
                    "max_fps",
                    "帧率上限"
                },
                {
                    "targetFrameRate",
                    "目标帧率"
                },
                {
                    "master_percent",
                    "主音量 %"
                },
                {
                    "money",
                    "金币"
                },
                {
                    "gold",
                    "金币"
                },
                {
                    "NowMoney",
                    "金币"
                },
                {
                    "NowHP",
                    "当前体力"
                },
                {
                    "MaxHP",
                    "最大体力"
                },
                {
                    "StatusLike",
                    "好感度"
                },
                {
                    "currentStamina",
                    "体力"
                },
                {
                    "reputation",
                    "声望"
                },
                {
                    "playerHP",
                    "生命值"
                },
                {
                    "mashTarget",
                    "连击目标"
                },
                {
                    "mashDuration",
                    "连击时限"
                },
                {
                    "jumpForce",
                    "跳跃力度"
                },
                {
                    "moveSpeed",
                    "移动速度"
                }
            };
            if (!map.TryGetValue(id, out label))
                label = key;
            if (key == "NowMoney.Value")
                label = "金币";
            rows.Add(new { name = label, key = key + "  #" + a[1], value = a[2] });
        }

        result = json.Serialize(new { engine = Kind(path), fields = rows });
        live = true;
        DrawRows();
        if (rows.Count == 0)
            Note("插件已连接，当前场景暂无支持的数值。进入存档或关卡后重试。");
    }

    void UnityWrite(string key, double v)
    {
        int i = key.LastIndexOf("  #", StringComparison.Ordinal);
        string k = key.Substring(0, i), id = key.Substring(i + 3);
        string row = lines.Single(x => x.StartsWith(k + "\t" + id + "\t", StringComparison.Ordinal));
        if (k == "Unity.targetFrameRate" || k == "Engine.max_fps")
        {
            if (v != Math.Floor(v) || (v != (k == "Unity.targetFrameRate" ? -1 : 0) && (v < 15 || v > 360)))
                throw new Exception("帧率可选 15 到 360，Unity 默认 -1，Godot 不限 0。");
        }
        else if (v < 0 || v > 9999999)
            throw new Exception("请输入 0 至 9999999。");
        string tag = Guid.NewGuid().ToString("N");
        var f = Path.Combine(folder, "request.txt");
        if (File.Exists(f))
            throw new Exception("上一条请求尚未处理。");
        File.WriteAllText(f + ".tmp", lines[0].Split('\t')[0] + "\t" + row + "\t" + v.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\t" + tag);
        File.Move(f + ".tmp", f);
        for (int pass = 0; pass < 30; pass++)
        {
            Thread.Sleep(100);
            var h = File.ReadLines(Path.Combine(folder, "values.txt")).First();
            if (h.Contains(tag + "="))
            {
                UnityRead();
                Note("插件写入后回读  ·  " + k + " = " + h.Split('=').Last());
                return;
            }
        }

        if (File.Exists(f) && File.ReadAllText(f).EndsWith(tag))
            File.Delete(f);
        UnityRead();
        Note("未确认写入，请核对最新值。");
    }

    ListView grid = new ListView();
    TextBox search = new TextBox(), edit = new TextBox();
    CheckBox noVideo = new CheckBox();
    Label status = new Label(), title = new Label();
    Button launch = new Button(), write = new Button(), refresh = new Button();
    string path = "", result = "";
    Process running;
    static Color ink = Color.FromArgb(26, 45, 65), teal = Color.FromArgb(0, 110, 100);
    void Place(Control c, int x, int y, int w, int h, string t)
    {
        c.SetBounds(x, y, w, h);
        c.Text = t;
        Controls.Add(c);
        if (c is Button)
        {
            c.BackColor = teal;
            c.ForeColor = Color.White;
            ((Button)c).FlatStyle = FlatStyle.Flat;
        }
    }

    void Note(string t)
    {
        status.Text = t;
    }

    void Guard(Action a)
    {
        try
        {
            UseWaitCursor = true;
            a();
        }
        catch (Exception ex)
        {
            Note("操作未完成 · " + ex.GetBaseException().Message);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    bool live;
    void Choose(string f)
    {
        if (!File.Exists(f) || !f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return;
        if (running != null && !running.HasExited)
        {
            Note("请先退出之前的游戏。");
            return;
        }

        string k = Kind(f);
        noVideo.Checked = false;
        noVideo.Visible = k == "Godot";
        path = f;
        title.Text = k + "   /   " + Path.GetFileName(f);
        grid.Items.Clear();
        result = "";
        edit.Clear();
        launch.Enabled = k == "Electron";
        refresh.Enabled = write.Enabled = false;
        unity = k.StartsWith("Unity") || k == "Godot";
        live = launch.Enabled;
        folder = Path.Combine(Path.GetDirectoryName(f), @"BepInEx\config\FieldViewLive");
        if (unity)
            launch.Enabled = true;
        if (k == "Godot")
            folder = Path.Combine(Path.GetDirectoryName(f), "FieldViewLive");
        if (k.StartsWith("Unity") || k == "Godot")
        {
            string data = Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + "_Data");
            result = Scan(k == "Godot" ? f : k == "Unity Mono" ? data + @"\Managed\Assembly-CSharp.dll" : data + @"\il2cpp_data\Metadata\global-metadata.dat", k);
            DrawRows();
            return;
        }

        Note(launch.Enabled ? "在虚拟机中启动，进入游戏后点「读取数值」。" : k.StartsWith("RPG") ? "请使用 MTool。" : k == "Unity Mono" ? "仅识别 · 可使用旧版 FieldView 静态扫描。" : "仅识别 · 当前版本不支持实时修改。");
    }

    void DrawRows()
    {
        grid.BeginUpdate();
        try
        {
            grid.Items.Clear();
            write.Enabled = false;
            edit.Clear();
            if (result == "")
                return;
            dynamic d = json.DeserializeObject(result);
            foreach (dynamic row in d["fields"])
            {
                string k = row["key"], name = row["name"], val = Convert.ToString(row["value"]);
                if ((k + " " + name + " " + val).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                grid.Items.Add(new ListViewItem(new string[] { name, k, val }));
            }

            if (!live)
            {
                Note("只读索引  ·  " + grid.Items.Count + " 项  /  点击启动游戏，进入后再读取实时数值。");
                return;
            }

            Note((d["engine"] == "" ? "未发现支持的变量，请进入游戏后重试" : Convert.ToString(d["engine"]) + "  ·  " + grid.Items.Count + " 项   /   选择一行，输入新值。"));
        }
        finally
        {
            grid.EndUpdate();
        }
    }

    void LoadValues()
    {
        if (running == null || running.HasExited)
        {
            Note("游戏已退出，请重新启动。");
            return;
        }

        if (unity)
        {
            UnityRead();
            return;
        }

        result = Read();
        DrawRows();
    }

    void Apply()
    {
        if (!live || grid.SelectedItems.Count != 1 || running == null || running.HasExited)
            return;
        var cells = grid.SelectedItems[0].SubItems;
        string k = cells[1].Text;
        double v, old = unity ? 0 : double.Parse(cells[2].Text);
        if (!double.TryParse(edit.Text, out v) || double.IsNaN(v) || Math.Abs(v) > 999999999)
        {
            Note("请输入有效的数值，绝对值不超过 999999999。");
            return;
        }

        if (MessageBox.Show("修改 " + k + " ？\n" + cells[2].Text + "  →  " + v + "\n游戏自动存档可能保留这次改动。", "确认写入", MessageBoxButtons.OKCancel) != DialogResult.OK)
            return;
        if (unity)
        {
            UnityWrite(k, v);
            return;
        }

        result = Read(k, v, old);
        DrawRows();
        dynamic d = json.DeserializeObject(result);
        foreach (dynamic r in d["fields"])
            if (r["key"] == k)
                Note("已回读 " + k + "   ·   " + old + "  →  " + r["value"]);
    }

    Live()
    {
        Text = "FieldView Live   /   0.3  实验版";
        ClientSize = new Size(784, 554);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Color.FromArgb(242, 247, 248);
        ForeColor = ink;
        Place(title, 22, 22, 407, 32, "FieldView Live    /    选择或拖入游戏 EXE");
        title.Font = new Font(Font, FontStyle.Bold);
        title.AutoEllipsis = true;
        Place(noVideo, 440, 19, 155, 32, "无画面模式");
        noVideo.Visible = false;
        noVideo.CheckedChanged += (s, e) => headless = noVideo.Checked;
        Button pick = new Button();
        Place(pick, 602, 15, 160, 38, "选择游戏…");
        Place(launch, 22, 70, 140, 37, "启动游戏");
        Place(refresh, 174, 70, 140, 37, "读取数值");
        Place(new Label(), 362, 78, 62, 25, "筛选");
        Place(search, 414, 74, 348, 30, "");
        Place(grid, 22, 124, 740, 302, "");
        grid.View = View.Details;
        grid.FullRowSelect = true;
        grid.MultiSelect = false;
        grid.HideSelection = false;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.Columns.Add("名称", 200);
        grid.Columns.Add("字段", 350);
        grid.Columns.Add("当前值 / 类型", 155);
        Place(new Label(), 24, 453, 80, 28, "新数值");
        Place(edit, 108, 450, 260, 30, "");
        Place(write, 602, 444, 160, 38, "写入并回读");
        Place(status, 22, 497, 740, 52, "仅在 GAMELAB 虚拟机内使用。测试前请建立快照，编辑完成后退出游戏。");
        launch.Enabled = refresh.Enabled = write.Enabled = false;
        AllowDrop = true;
        DragEnter += (s, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
        };
        DragDrop += (s, e) => Guard(() => Choose(((string[])e.Data.GetData(DataFormats.FileDrop))[0]));
        pick.Click += (s, e) => Guard(() =>
        {
            using (var d = new OpenFileDialog
            {
                Filter = "游戏主程序|*.exe"
            }

            )
                if (d.ShowDialog() == DialogResult.OK)
                    Choose(d.FileName);
        });
        launch.Click += (s, e) => Guard(() =>
        {
            if (running != null && !running.HasExited)
            {
                Note("请先关闭上次启动的游戏。");
                return;
            }

            running = Launch(path);
            refresh.Enabled = true;
            Note("等待游戏加载。进入新游戏或读档后，点击「读取数值」。");
        });
        refresh.Click += (s, e) => Guard(LoadValues);
        search.TextChanged += (s, e) => Guard(DrawRows);
        grid.SelectedIndexChanged += (s, e) =>
        {
            write.Enabled = live && grid.SelectedItems.Count == 1;
            if (write.Enabled)
                edit.Text = grid.SelectedItems[0].SubItems[2].Text;
        };
        write.Click += (s, e) => Guard(Apply);
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new Live());
    }
}