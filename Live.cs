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
partial class Live : Form {
 internal static JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=12000000};
 internal static int port;
 internal static bool headless;
 internal static string Kind(string file){
 string dir=Path.GetDirectoryName(file),data=Path.Combine(dir,Path.GetFileNameWithoutExtension(file)+"_Data");
 if(File.Exists(data+@"\Managed\Assembly-CSharp.dll")) return "Unity Mono";
 if(File.Exists(data+@"\il2cpp_data\Metadata\global-metadata.dat"))return "Unity IL2CPP";
 if(File.Exists(dir+@"\www\js\rpg_core.js")||File.Exists(dir+@"\js\rpg_core.js"))return "RPG Maker MV";
 if(File.Exists(dir+@"\js\rmmz_core.js")||File.Exists(dir+@"\www\js\rmmz_core.js"))return "RPG Maker MZ";
 if(File.Exists(dir+@"\resources\app.asar"))return "Electron";
 using(var s=File.OpenRead(file)){if(s.Length>=4){s.Position=s.Length-4;var b=new byte[4];s.Read(b,0,4);if(Encoding.ASCII.GetString(b)=="GDPC")return "Godot";}}
 return "未知";
 }
 internal static Process Launch(string f){

 if(Kind(f).StartsWith("Unity")||Kind(f)=="Godot"){Prepare(f);return Process.Start(new ProcessStartInfo(f,headless&&Kind(f)=="Godot"?"--headless":""){WorkingDirectory=Path.GetDirectoryName(f),UseShellExecute=false});}var l=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);l.Start();port=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();
 return Process.Start(new ProcessStartInfo(f,"--remote-debugging-address=127.0.0.1 --remote-debugging-port="+port){WorkingDirectory=Path.GetDirectoryName(f),UseShellExecute=false});
 }
 internal static object Eval(string expr){
 using(var client=new WebClient()){client.Proxy=null;client.Encoding=Encoding.UTF8;
 var pages=json.Deserialize<Dictionary<string,object>[]>(client.DownloadString("http://127.0.0.1:"+port+"/json/list"));
 var page=pages.First(p=>p.ContainsKey("webSocketDebuggerUrl") && (string)p["type"]=="page" && !((string)p["url"]).StartsWith("devtools:"));
 var uri=new Uri((string)page["webSocketDebuggerUrl"]);
 if(uri.Scheme!="ws"||!uri.IsLoopback||uri.Port!=port)throw new Exception("非本地连接");
 using(var w=new ClientWebSocket())using(var c=new CancellationTokenSource(5000)){
 w.Options.Proxy=null;w.ConnectAsync(uri,c.Token).GetAwaiter().GetResult();
 var msg=json.Serialize(new {id=1,method="Runtime.evaluate",@params=new{expression=expr,returnByValue=true}});
 w.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(msg)),WebSocketMessageType.Text,true,c.Token).Wait();
 var data=new byte[65536];
 using(var m=new MemoryStream()){WebSocketReceiveResult r;do{r=w.ReceiveAsync(new ArraySegment<byte>(data),c.Token).Result;
 if(r.Count==0||m.Length>2000000)throw new Exception("返回数据异常");m.Write(data,0,r.Count);}while(!r.EndOfMessage);
 dynamic ans=json.DeserializeObject(Encoding.UTF8.GetString(m.ToArray()));
 if(!ans.ContainsKey("result")||ans["result"].ContainsKey("exceptionDetails"))throw new Exception("请进入游戏再刷新，或检查游戏版本。");
 return ans["result"]["result"]["value"];}}}}
 internal static string Read(string key=null,double value=0,double old=0){
 string script=@"(function(k,v,old){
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
 })("+json.Serialize(key)+","+json.Serialize(value)+","+json.Serialize(old)+")";
 return (string)Eval(script);
 }

 internal static string Scan(string path,string k){
 var rows=new List<object>();
 Action<string,string,string> add=(name,key,val)=>{if(rows.Count<50000)rows.Add(new{name,key,value=val});};
 if(k=="Unity Mono"){
 using(var m=Mono.Cecil.ModuleDefinition.ReadModule(path)){
 foreach(var t in m.GetTypes())foreach(var f in t.Fields){
 var type=f.FieldType.MetadataType;
 if(!f.IsLiteral&&type==Mono.Cecil.MetadataType.Boolean)add(f.Name,"switch:"+t.FullName,"Boolean");else if(!f.IsLiteral&&(int)type>=4&&(int)type<=13)add(f.Name,t.FullName,type.ToString());
 }}}
 if(k=="Unity IL2CPP"){
 byte[] b=File.ReadAllBytes(path);Func<int,int> u=o=>BitConverter.ToInt32(b,o);
 if(BitConverter.ToUInt32(b,0)!=0xFAB11BAF||(u(4)!=29&&u(4)!=31))throw new Exception("暂不支持此元数据版本。");
 int s=u(24),size=u(28),ofs=u(96),len=u(100);
 if(s<0||ofs<0||len<0||size<0||s+(long)size>b.Length||ofs+(long)len>b.Length||len%12!=0)throw new Exception("元数据结构异常。");
 var seen=new HashSet<string>();
 for(int pos=ofs;pos<ofs+len;pos+=12){int index=u(pos);if(index<0||index>=size)continue;
 int end=Array.IndexOf<byte>(b,0,s+index,Math.Min(256,size-index));if(end<0)continue;
 var name=Encoding.UTF8.GetString(b,s+index,end-s-index);
 if(seen.Add(name)&&System.Text.RegularExpressions.Regex.IsMatch(name,@"money|gold|coin|cash|stamina|health|(^|_)hp|playerhp|mana|level|skillpoint|affection|favor|金币|金钱|好感",System.Text.RegularExpressions.RegexOptions.IgnoreCase))add(name,"metadata v"+u(4),"字段名");
 }}
 if(k=="Godot"){
 using(var r=new BinaryReader(File.OpenRead(path))){
 var f=r.BaseStream;f.Position=f.Length-12;long start=f.Length-12-r.ReadInt64();f.Position=start;
 if(r.ReadUInt32()!=0x43504447)throw new Exception("找不到 GDPC。");
 int rev=r.ReadInt32();if(rev!=3&&rev!=4)throw new Exception("不支持此 PCK 版本。");
 f.Position=start+32;long index=r.ReadInt64();f.Position=start+index;
 int count=r.ReadInt32();if(count<0||count>1000000)throw new Exception("目录数量异常。");
 for(int i=0;i<count;i++){int length=r.ReadInt32();if(length<1||length>4096)throw new Exception("目录格式异常。");
 string file=Encoding.UTF8.GetString(r.ReadBytes(length)).TrimEnd('\0');f.Position+=36;
 if(file.EndsWith(".gd")||file.EndsWith(".gdc"))add(Path.GetFileName(file),file,"脚本路径");
 }}}
 return json.Serialize(new {engine=k,fields=rows});
 }

 static void Prepare(string f){
 string home=AppDomain.CurrentDomain.BaseDirectory,root=Path.GetDirectoryName(f);
 if(Kind(f)=="Godot"){
 string file=Path.Combine(root,"FieldViewLive.gd"),cfg=Path.Combine(root,"override.cfg"),src=Path.Combine(home,"FieldViewLive.gd");
 string settings="[autoload]\nFieldViewLive=\"*res://FieldViewLive.gd\"\n";
 if(File.Exists(cfg)||File.Exists(file)){
 if(File.Exists(cfg)&&File.Exists(file)&&File.ReadAllText(cfg)==settings&&File.ReadAllText(file)==File.ReadAllText(src))return;
 throw new Exception("已有 override.cfg 或同名脚本。为避免覆盖，请使用干净副本。");}
 if(MessageBox.Show("在游戏副本中添加 override.cfg 和 FieldViewLive.gd？退出后可删除这两个文件。","启用 Godot 插件",MessageBoxButtons.OKCancel)!=DialogResult.OK)throw new Exception("已取消。");
 File.Copy(src,file);File.WriteAllText(cfg,settings,new UTF8Encoding(false));return;
 }
 string bep=Path.Combine(root,"BepInEx"),dest=Path.Combine(bep,"plugins");
 bool mono=Kind(f)=="Unity Mono";
 string dll=mono?"FieldViewMono.dll":"FieldViewIL.dll";
 string check=Path.Combine(bep,"core",mono?"BepInEx.dll":"BepInEx.Unity.IL2CPP.dll");
 if(!File.Exists(check))Offline(root,mono);
 if(!File.Exists(check))throw new Exception("请在游戏副本中安装 "+(mono?"BepInEx 5 Mono x64":"BepInEx 6 IL2CPP x64 和对应 Unity 库")+"，见 README。");
 if(!File.Exists(Path.Combine(dest,dll))){
 if(MessageBox.Show("在游戏副本的 BepInEx 插件目录添加 "+dll+"？","启用 Unity 插件",MessageBoxButtons.OKCancel)!=DialogResult.OK)throw new Exception("已取消。");
 Directory.CreateDirectory(dest);File.Copy(Path.Combine(home,dll),Path.Combine(dest,dll));}
 else if(!File.ReadAllBytes(Path.Combine(home,dll)).SequenceEqual(File.ReadAllBytes(Path.Combine(dest,dll))))throw new Exception("已有不同版本插件，请先备份并移出。");
 }


 static string Verified(string name,string hash){
 string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Offline",name+".zip");
 if(!File.Exists(file))throw new FileNotFoundException("缺少离线依赖 "+name+".zip，请参阅 README。");
 using(var input=File.OpenRead(file))using(var sha=System.Security.Cryptography.SHA256.Create())
 if(BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=hash)throw new IOException("离线包校验失败，请重新获取。");
 return file;
 }
 static void Offline(string root,bool mono) {
 if(Directory.Exists(Path.Combine(root,"BepInEx"))||File.Exists(Path.Combine(root,"winhttp.dll"))||Directory.Exists(Path.Combine(root,"dotnet")))throw new IOException("已有框架或同名文件，请使用干净副本。");
 string zip=mono?Verified("Mono","6C57A714A892EFB4E9E1FEF63D608A3391F30EC984031C465404E4EE381A0755"):Verified("IL","5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4");
 string lib=null;
 if(!mono){
 var version=FileVersionInfo.GetVersionInfo(Path.Combine(root,"UnityPlayer.dll"));
 string ver=version.FileMajorPart+"."+version.FileMinorPart+"."+version.FileBuildPart;
 var hashes=new Dictionary<string,string>{
 {"6000.0.60","E91DF17E9F3CB929F0D4F09C0E6C431C799301F35F133B968320FD26F096E774"},
 {"6000.0.40","3FFF402F8F40D23E7CCDCB233E36222C6D035FBA7B22C29B2F0CE0AE0A0A17AD"},
 {"2021.3.8","E939DE3A4961A0F0C13A13B5DA01B72536EE99CABB18943D513F39C5F9C03EE6"}};
 if(!hashes.ContainsKey(ver))throw new IOException("未配置 "+ver+" 离线包，请手动准备框架。");
 lib=Verified(ver,hashes[ver]);}
 if(MessageBox.Show("在此游戏副本中解压 BepInEx 及离线依赖？\n"+root,"安装框架",MessageBoxButtons.OKCancel)!=DialogResult.OK)throw new Exception("已取消。");
 using(var archive=System.IO.Compression.ZipFile.OpenRead(zip)){
 foreach(var entry in archive.Entries)if(File.Exists(Path.Combine(root,entry.FullName)))throw new IOException("发现同名文件，请使用干净副本。");
 }
 System.IO.Compression.ZipFile.ExtractToDirectory(zip,root);
 if(lib!=null){string dir=Path.Combine(root,@"BepInEx\unity-libs");Directory.CreateDirectory(dir);File.Copy(lib,Path.Combine(dir,Path.GetFileName(lib)));}
 }


 Studio studio;Button studioBtn=new Button();ComboBox scope=new ComboBox();Button toggle=new Button();string folder;
 string[] lines;
 bool unity;
 static readonly Dictionary<string,string> Labels=new Dictionary<string,string>{{"NowMoney.Value","金钱"},{"Love.Value","好感度"},{"LoveLV.Value","好感等级"},{"workLV.Value","工作等级"},{"Exp.Value","经验值"},{"GetMoney.Value","获得金钱量"},{"day.Value","天数"},{"turn.Value","回合"},{"SleepCount.Value","睡眠次数"},{"LovePotion.Value","好感药水"},{"WorkSkillBook1.Value","工作技能书1"},{"WorkSkillBook2.Value","工作技能书2"},{"HighScore.Value","最高分"},{"LoveMult.Value","好感倍率"},{"AccountData.NowMoney","金钱"},{"AccountData.NowHP","当前体力"},{"AccountData.MaxHP","体力上限"},{"AccountData.StatusLike","好感度"},{"AccountData.StatusBrave","勇气"},{"AccountData.NekomimiPoint","猫耳点数"},{"AccountData.StatusLikeExp","好感经验"},{"AccountData.StatusBraveExp","勇气经验"},{"AccountData.NowDay","天数"},{"AccountData.NowTime","时间段"},{"AccountData.NumOfFever","发热次数"},{"AccountData.StatusH","H属性"},{"AccountData.StatusHExp","H属性经验"},{"PlayerData.gold","金钱"},{"PlayerData.currentStamina","当前体力"},{"PlayerData.maxStamina","体力上限"},{"PlayerData.skillPoint","技能点"},{"PlayerData.levelExp","等级经验"},{"PlayerData.masseurLevel","技师等级"},{"PlayerData.shopLevel","店铺等级"},{"PlayerData.reputation","声望"},{"PlayerData.reputationMultiplier","声望倍率"},{"PlayerData.towelAmount","毛巾数量"},{"PlayerData.laundryBasketAmount","洗衣篮数量"},{"PlayerData.washingMachineAmount","洗衣机数量"},{"PlayerData.todayEarned","今日收入"},{"PlayerData.todaySpent","今日支出"},{"PlayerData.customerCount","顾客数"},{"PlayerData.rentStrikes","欠租次数"},{"PlayerData.unpaidRentPenalty","欠租惩罚"},{"ScenarioParameter.money","金钱"},{"ScenarioParameter.mp_c","当前MP"},{"ScenarioParameter.mp_m","MP上限"},{"ScenarioParameter.ap_c","当前AP"},{"ScenarioParameter.ap_m","AP上限"},{"ScenarioParameter.exp_c","经验值"},{"ScenarioParameter.dice_exp","骰子经验"},{"ScenarioParameter.dice_exp_bonus","骰子经验加成"},{"ScenarioParameter.kro_likeability","好感度"},{"ScenarioParameter.kro_likeability_level","好感等级"},{"ScenarioParameter.kro_likeability_m","好感上限"},{"ScenarioParameter.day","天数"},{"ScenarioParameter.chapter","章节"},{"ScenarioParameter.chapter_day","章节天数"},{"ScenarioParameter.time","时段"},{"PlayerCombat.playerHP","战斗生命"},{"PlayerHealth.currentHealth","当前生命"},{"PlayerHealth.maxHealth","生命上限"},{"EnemyCombat.enemyHP","敌方生命"},{"PlayerMovement.moveSpeed","移动速度"},{"PlayerMovement.jumpForce","跳跃力度"},{"PlayerMovement.downFastFallSpeed","快速下落速度"},{"PlayerMovement.hitInputLockDefault","受击硬直"},{"PlayerCombat.mashTarget","连按目标"},{"PlayerCombat.mashDuration","连按时限"},{"PlayerCombat.mashCount","当前连按次数"},{"PlayerCombat.mashTimer","连按计时"},{"PlayerCombat.damageKnockbackForce","受击水平击退"},{"PlayerCombat.damageKnockbackUp","受击垂直击退"},{"PlayerCombat.damageInputLock","受伤操作锁定"},{"Character.health","生命值"},{"Character.max_health","生命上限"},{"Character.block","护盾"},{"Character.mana","法力"},{"Character._max_mana","基础法力上限"},{"Character._draw_amount","基础抽牌量"},{"Character._max_hand","基础手牌上限"},{"Character._max_pool","基础卡池上限"},{"Character.lust","欲望值"},{"Character.max_lust","欲望上限"},{"Character.initial_health","初始生命"},{"User.money","金钱"},{"User.hp","生命值"},{"User.favor","好感度"},{"User.san","理智值"},{"User.fallen","堕落值"},{"Schedule.current_day","当前天数"},{"Schedule._free_time_action_points","自由行动点"},{"User.next_hplay_reward_bonus","下次奖励加成"},{"User.hplay_reward_bonus","长期奖励加成"},{"User.slot_uses","当日抽奖次数"},{"User.slot_uses_day","抽奖记录日"}};
 void UnityRead(){
 string fn=Path.Combine(folder,"values.txt");
 if(!File.Exists(fn)||File.GetLastWriteTimeUtc(fn)<DateTime.UtcNow.AddSeconds(-8))
 throw new Exception("暂无实时数据。请检查对应的插件，进入游戏后重试。");
 lines=File.ReadAllLines(fn);
 var rows=new List<object>();var once=new HashSet<string>();
 foreach(var line in lines.Skip(1)){var a=line.Split('\t');if(a.Length!=3)continue;string key=a[0];if(key.StartsWith("ScenarioParameter.")&&!once.Add(key))continue;var id=key.Split('.').Last();
 string label;var map=new Dictionary<string,string>{{"pause","暂停音频"},{"max_fps","帧率上限"},{"targetFrameRate","目标帧率"},{"master_percent","主音量 %"},{"money","金币"},{"gold","金币"},{"NowMoney","金币"},{"NowHP","当前体力"},{"MaxHP","最大体力"},{"StatusLike","好感度"},{"currentStamina","体力"},{"reputation","声望"},{"playerHP","生命值"},{"mashTarget","连击目标"},{"mashDuration","连击时限"},{"jumpForce","跳跃力度"},{"moveSpeed","移动速度"}};
 if(!map.TryGetValue(id,out label))label=key;if(Labels.ContainsKey(key))label=Labels[key];
 rows.Add(new{name=label,key=key+"  #"+a[1],value=a[2]});}
 result=json.Serialize(new {engine=Kind(path),fields=rows});live=true;DrawRows();
 if(rows.Count==0)Note("插件已连接，当前场景暂无支持的数值。进入存档或关卡后重试。");
 }
 void UnityWrite(string key,double v){
 int i=key.LastIndexOf("  #",StringComparison.Ordinal);
 string k=key.Substring(0,i),id=key.Substring(i+3);
 string row=lines.Single(x=>x.StartsWith(k+"\t"+id+"\t",StringComparison.Ordinal));
 if(k.StartsWith("switch:")&&v!=0&&v!=1)throw new Exception("开关只接受 0 或 1。");if(k=="Unity.targetFrameRate"||k=="Engine.max_fps"){if(v!=Math.Floor(v)||(v!=(k=="Unity.targetFrameRate"?-1:0)&&(v<15||v>360)))throw new Exception("帧率可选 15 到 360，Unity 默认 -1，Godot 不限 0。");}else if(v<0||v>9999999)throw new Exception("请输入 0 至 9999999。");
 string tag=Guid.NewGuid().ToString("N");
 var f=Path.Combine(folder,"request.txt");
 if(File.Exists(f))throw new Exception("上一条请求尚未处理。");
 File.WriteAllText(f+".tmp",lines[0].Split('\t')[0]+"\t"+row+"\t"+v.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\t"+tag);
 File.Move(f+".tmp",f);
 for(int pass=0;pass<30;pass++){
 Thread.Sleep(100);var h=File.ReadLines(Path.Combine(folder,"values.txt")).First();
 if(h.Contains(tag+"=")){UnityRead();Note("插件写入后回读  ·  "+k+" = "+h.Split('=').Last());return;}
 }
 if(File.Exists(f)&&File.ReadAllText(f).EndsWith(tag))File.Delete(f);UnityRead();Note("未确认写入，请核对最新值。");
 }

 ListView grid=new ListView();
 TextBox search=new TextBox(),edit=new TextBox();
 CheckBox noVideo=new CheckBox();
 Label status=new Label(),title=new Label();
 Button launch=new Button(),write=new Button(),refresh=new Button();
 string path="",result="";
 Process running;
 static Color ink=Color.FromArgb(26,45,65),teal=Color.FromArgb(0,110,100);
 void Place(Control c,int x,int y,int w,int h,string t){
 c.SetBounds(x,y,w,h);c.Text=t;Controls.Add(c);if(c is Button){c.BackColor=teal;c.ForeColor=Color.White;((Button)c).FlatStyle=FlatStyle.Flat;}
 }
 void Note(string t){status.Text=t;}
 void Guard(Action a){try{UseWaitCursor=true;a();}catch(Exception ex){Note("操作未完成 · "+ex.GetBaseException().Message);}finally{UseWaitCursor=false;}}
 bool live;
 void Choose(string f){
 if(!File.Exists(f)||!f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return;
 if(running!=null&&!running.HasExited){Note("请先退出之前的游戏。");return;} if(studio!=null&&!studio.IsDisposed){if(!studio.CanLeave())return;studio.Close();studio=null;}string k=Kind(f);studioBtn.Visible=k.StartsWith("Unity");scope.SelectedIndex=0;noVideo.Checked=false;noVideo.Visible=k=="Godot";path=f;context.Text=Path.GetFileName(f);title.Text=k+"   /   "+Path.GetFileName(f);grid.Items.Clear();result="";edit.Clear();
 launch.Enabled=k=="Electron";refresh.Enabled=write.Enabled=false;
 unity=k.StartsWith("Unity")||k=="Godot";live=false;
 folder=Path.Combine(Path.GetDirectoryName(f),@"BepInEx\config\FieldViewLive");
 if(unity)launch.Enabled=true; Loaded(k);if(k=="Godot")folder=Path.Combine(Path.GetDirectoryName(f),"FieldViewLive");
 if(k.StartsWith("Unity")||k=="Godot"){
 string data=Path.Combine(Path.GetDirectoryName(f),Path.GetFileNameWithoutExtension(f)+"_Data");
 result=Scan(k=="Godot"?f:k=="Unity Mono"?data+@"\Managed\Assembly-CSharp.dll":data+@"\il2cpp_data\Metadata\global-metadata.dat",k);DrawRows();return;}
 Note(launch.Enabled?"启动游戏，进入游戏后点「读取数值」。":k.StartsWith("RPG")?"请使用 MTool。":k=="Unity Mono"?"仅识别 · 可使用旧版 FieldView 静态扫描。":"仅识别 · 当前版本不支持实时修改。");
 }
  class CommonField{
 public string title,hint;
 public System.Text.RegularExpressions.Regex pattern;
 public CommonField(string t,string p,string h){
 title=t;hint=h;pattern=new System.Text.RegularExpressions.Regex(@"(?:^|[^a-z])(?:"+p+@")(?:$|[^a-z])",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 }}
 static readonly CommonField[] common={
 new CommonField("金币 / 金钱",@"gold|money|cash|coins?|currency|wallet|funds|credits|所持金|お金|金币|金钱|金幣|金銭|货币","可能是余额。先消费一次并重新读取，核对变化。"),
 new CommonField("胜利",@"wins?|won|victor(?:y|ies)|winflag|wincount|勝利|胜利|勝数|胜场","计数与胜负判定不同，改动可能跳过战斗结算或奖励。"),
 new CommonField("日期 / 天数",@"day[s]?|date|daycount|weekday|month|year|日付|日数|天数|日期|曜日","可能是天数或日期编码。先过一天核对，跳日可能错过事件。"),
 new CommonField("时间",@"time|hours?|minutes?|clock|時刻|時間|时间|小时","可能是游戏时钟、倒计时或累计时长，注意单位。"),
 new CommonField("生命",@"hp|maxhp|health|life|hitpoints|体力値|生命|血量","区分当前生命与上限，当前值通常不超过上限。"),
 new CommonField("魔力",@"mp|maxmp|mana|魔力|法力","可能是法力或技能资源，使用技能后核对。"),
 new CommonField("体力",@"stamina|energy|体力|精力|行動力|行动力","核对行动消耗，留意每日上限。"),
 new CommonField("等级",@"level|lvl|lv|等级|等級|レベル","可能是人物等级或关卡编号。先确认所属对象。"),
 new CommonField("经验",@"exp|xp|experience|経験値|经验","区分累计经验与升级所需经验。"),
 new CommonField("好感",@"affection|favor|love|bond|好感|親密|亲密","核对角色，跨越阈值可能跳过剧情。"),
 new CommonField("道具数量",@"quantity|itemcount|stack|所持数|数量","核对道具和堆叠上限。"),
 new CommonField("进度",@"chapter|stage|progress|clear|cleared|章节|進度|进度|通关","可能影响剧情或关卡解锁，先备份。")
 };
 static int Rank(string s){
 s=System.Text.RegularExpressions.Regex.Replace(s,@"([a-z0-9])([A-Z])","$1 $2");
 for(int i=0;i<common.Length;i++)if(common[i].pattern.IsMatch(s))return i;
 return common.Length;
 }
  static readonly string[] jp={"所持金|お金|ゴールド|コイン|資金|所持ゴールド|所持コイン|金貨","勝利|勝利数|勝数|勝利回数|勝ち数","日付|日数|経過日数|曜日|日目","時間|時刻|ゲーム時間","HP|体力値|生命力|ライフ","MP|魔力|マナ","体力|スタミナ|行動力|気力","レベル|Lv","経験値|獲得経験値","好感度|親密度|愛情度","所持数|個数|数量","進行度|進捗|クリア|ステージ"};
 Dictionary<string,string> labels=new Dictionary<string,string>(),bindings=new Dictionary<string,string>();
 string bindingFile="";
 void ReadLabels(){
 labels.Clear();bindings.Clear();bindingFile="";
 if(path=="")return;
 try{
 string dir=Studio.ProjectDirectory(path);
 bindingFile=Path.Combine(dir,"field-labels.json");
 if(File.Exists(bindingFile))bindings=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(bindingFile));
 var table=Path.Combine(dir,"entries.json");
 IEnumerable<Studio.Pair> pairs=studio!=null&&!studio.IsDisposed?studio.CurrentPairs:File.Exists(table)?json.Deserialize<Studio.Pair[]>(File.ReadAllText(table)):new Studio.Pair[0];
 foreach(var pair in pairs)if(!string.IsNullOrEmpty(pair.original)&&pair.original.Length<=80)labels[pair.original]=pair.zh;
 }catch(Exception e){bindingFile="";grid.AccessibleDescription=e.Message;}
 }
 string LabelFor(string name,string key,int r,string fallback){
 string orig;bool guess=false;
 if(!bindings.TryGetValue(key+"\n"+name,out orig)){
 if(labels.ContainsKey(name)||System.Text.RegularExpressions.Regex.IsMatch(name,@"[ぁ-ヿ一-鿿]"))orig=name;
 else if(r<jp.Length){
 var choices=jp[r].Split('|');var found=choices.Where(x=>labels.ContainsKey(x)).ToArray();
 orig=found.Length==1?found[0]:choices[0];guess=true;
 }else return "—";
 }
 string zh;labels.TryGetValue(orig,out zh);
 return (guess?"≈ ":"")+(string.IsNullOrWhiteSpace(zh)?orig:zh+"（"+orig+"）");
 }
 void BindLabel(){
 if(grid.SelectedItems.Count!=1||bindingFile=="")return;
 var item=grid.SelectedItems[0];string key=item.SubItems[1].Text+"\n"+(string)item.SubItems[0].Tag;
 using(var f=new Form{Text="指定游戏中的原文 · 仅此游戏",ClientSize=new Size(454,145),StartPosition=FormStartPosition.CenterParent,Font=Font}){
 var msg=new Label{Text="输入界面原文，或从翻译表中选取。留空恢复自动匹配。",AutoSize=true,Left=15,Top=14};
 var cb=new ComboBox{Left=16,Top=48,Width=420,AutoCompleteMode=AutoCompleteMode.SuggestAppend,AutoCompleteSource=AutoCompleteSource.ListItems};
 cb.Items.AddRange(labels.Keys.Where(x=>x.Length<=32).Take(3000).ToArray());if(bindings.ContainsKey(key))cb.Text=bindings[key];
 var ok=new Button{Left=321,Top=96,Width=115,Height=34,Text="保存",DialogResult=DialogResult.OK};
 f.Controls.AddRange(new Control[]{msg,cb,ok});f.AcceptButton=ok;if(f.ShowDialog(this)!=DialogResult.OK)return;
 if(cb.Text.Trim()=="")bindings.Remove(key);else bindings[key]=cb.Text.Trim();
 Directory.CreateDirectory(Path.GetDirectoryName(bindingFile));Studio.Write(bindingFile,json.Serialize(bindings));DrawRows();
 }}
 void DrawRows(){
 grid.BeginUpdate();try{grid.Items.Clear();write.Enabled=false;toggle.Enabled=false;edit.Clear();
 if(result=="")return;
 ReadLabels();var rows=new List<ListViewItem>[common.Length+1];
 for(int i=0;i<rows.Length;i++)rows[i]=new List<ListViewItem>();
 dynamic d=json.DeserializeObject(result);foreach(dynamic row in d["fields"]){
 string k=row["key"],name=row["name"],val=Convert.ToString(row["value"]);
 bool sw=k.StartsWith("switch:");
 if(scope.SelectedIndex==1&&sw||scope.SelectedIndex==2&&!sw)continue;
 int r=Rank(name);if(r==common.Length)for(int z=0;z<jp.Length;z++)if(("|"+jp[z]+"|").Contains("|"+name+"|")){r=z;break;}
 if(r==common.Length&&live)r=Rank(k);
 string tag=r==common.Length?"":common[r].title;
 if(tag=="胜利")tag=sw?"胜利开关":"胜利 / 次数";
 string jpText=LabelFor(name,k,r,tag);if((jpText+" "+tag+" "+k+" "+name+" "+val).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
 string label=(live&&sw?(val=="1"?"开 · ":"关 · "):"")+name;
 var item=new ListViewItem(new string[]{label,k,val});
 item.SubItems.Add(tag==""?"—":tag);
 item.SubItems[0].Tag=name;item.SubItems.Add(jpText);item.ToolTipText=jpText+"  /  "+name+"  /  "+k;
 if(tag!=""){item.ForeColor=Color.FromArgb(0,102,90);item.BackColor=Color.FromArgb(235,249,246);item.Tag="推测为"+tag+" · "+common[r].hint;item.ToolTipText+="\n"+item.Tag;}
 rows[r].Add(item);
 }
 foreach(var group in rows)grid.Items.AddRange(group.ToArray());
 Note((live?"实时列表":"只读索引")+" · "+grid.Items.Count+" 项   ≈ 为推测，右键指定日文原文。"+(live?" 修改前请备份。":" 启动游戏后读取实时值。"));
 }finally{grid.EndUpdate();}}
void LoadValues(){if(running==null||running.HasExited){Note("游戏已退出，请重新启动。");return;}if(unity){UnityRead();return;}result=Read();live=true;DrawRows();}
 void Apply(){
 if(!live||grid.SelectedItems.Count!=1||running==null||running.HasExited)return;
 var cells=grid.SelectedItems[0].SubItems;string k=cells[1].Text;
 double v,old=unity?0:double.Parse(cells[2].Text);
 if(!double.TryParse(edit.Text,out v)||double.IsNaN(v)||Math.Abs(v)>999999999){Note("请输入有效的数值，绝对值不超过 999999999。");return;}
 if(MessageBox.Show("修改 "+k+" ？\n"+cells[2].Text+"  →  "+v+"\n游戏自动存档可能保留这次改动。","确认写入",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
 if(unity){UnityWrite(k,v);return;}result=Read(k,v,old);DrawRows();
 dynamic d=json.DeserializeObject(result);foreach(dynamic r in d["fields"])if(r["key"]==k)Note("已回读 "+k+"   ·   "+old+"  →  "+r["value"]);
 }
 Live(){
 Text="FieldView Live   /   0.7 测试版";ClientSize=new Size(784,554);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
 Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(242,247,248);ForeColor=ink;
 Place(title,22,22,407,32,"FieldView Live    /    选择或拖入游戏 EXE");title.Font=new Font(Font,FontStyle.Bold);title.AutoEllipsis=true;
  Place(studioBtn,428,15,158,38,"翻译");studioBtn.Visible=false;
 studioBtn.Click+=(s,e)=>Guard(()=>{Route(2);});
 Place(scope,330,74,118,30,"");scope.DropDownStyle=ComboBoxStyle.DropDownList;scope.Items.AddRange(new object[]{"全部","变量","开关"});scope.SelectedIndex=0;scope.SelectedIndexChanged+=(s,e)=>Guard(DrawRows);
 Place(noVideo,440,19,155,32,"无画面模式");noVideo.Visible=false;noVideo.CheckedChanged+=(s,e)=>headless=noVideo.Checked;Button pick=new Button();Place(pick,602,15,160,38,"选择游戏…");
 Place(launch,22,70,140,37,"启动游戏");Place(refresh,174,70,140,37,"读取数值");
 Place(new Label(),460,78,58,25,"筛选");Place(search,510,74,252,30,"");
 Place(grid,22,124,740,302,"");grid.View=View.Details;grid.FullRowSelect=true;grid.MultiSelect=false;grid.HideSelection=false;grid.BorderStyle=BorderStyle.FixedSingle;
 grid.ShowItemToolTips=true;grid.Columns.Add("原名称",135);grid.Columns.Add("字段路径",148);grid.Columns.Add("值 / 类型",105);grid.Columns.Add("常用推测",115).DisplayIndex=0;grid.Columns.Add("译文 / 原文 · 右键指定",208).DisplayIndex=1;grid.ContextMenuStrip=new ContextMenuStrip();grid.ContextMenuStrip.Items.Add("指定日文原文…",null,(s,e)=>Guard(BindLabel));
 Place(new Label(),24,453,80,28,"新数值");Place(edit,108,450,260,30,"");Place(write,602,444,160,38,"写入并回读");
 Place(toggle,392,444,180,38,"切换开关  0 / 1");toggle.Enabled=false;
 toggle.Click+=(s,e)=>Guard(()=>{edit.Text=grid.SelectedItems[0].SubItems[2].Text=="1"?"0":"1";Apply();});
 Place(status,22,497,740,52,"仅用于可信的离线单机游戏。操作前请备份存档和游戏目录。");
 launch.Enabled=refresh.Enabled=write.Enabled=false;AllowDrop=true;
 DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
 DragDrop+=(s,e)=>PickGame(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);
 pick.Click+=(s,e)=>Guard(()=>{using(var d=new OpenFileDialog{Filter="游戏主程序|*.exe"})if(d.ShowDialog()==DialogResult.OK)PickGame(d.FileName);});
 launch.Click+=(s,e)=>Guard(()=>{if(running!=null&&!running.HasExited){Note("请先关闭上次启动的游戏。");return;}if(Kind(path).StartsWith("Unity")&&(studio==null||studio.IsDisposed)){Route(2);if(studio==null)return;Route(0);}live=false;DrawRows();running=Launch(path);refresh.Enabled=true;Note("等待游戏加载。进入新游戏或读档后，点击「读取数值」。");});
 refresh.Click+=(s,e)=>Guard(LoadValues);search.TextChanged+=(s,e)=>Guard(DrawRows);
 grid.SelectedIndexChanged+=(s,e)=>{write.Enabled=live&&grid.SelectedItems.Count==1;toggle.Enabled=write.Enabled&&grid.SelectedItems[0].SubItems[1].Text.StartsWith("switch:");if(grid.SelectedItems.Count==1)Note(grid.SelectedItems[0].Tag as string??"未分类 · "+grid.SelectedItems[0].SubItems[1].Text);if(write.Enabled)edit.Text=grid.SelectedItems[0].SubItems[2].Text;};
 write.Click+=(s,e)=>Guard(Apply);Shell();
 }
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.Run(new Live());}
}