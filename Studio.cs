using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Web.Script.Serialization;
class UnityReader {
 static UTF8Encoding utf=new UTF8Encoding(false,true);
 static string Str(BinaryReader b,long end,int cap){
 int n=b.ReadInt32();if(n<0||n>cap||b.BaseStream.Position+n>end)throw new InvalidDataException();
 var s=utf.GetString(b.ReadBytes(n));b.BaseStream.Position=(b.BaseStream.Position+3)&~3L;return s;
 }
 static int Count(BinaryReader b,int max){int n=b.ReadInt32();if(n<0||n>max)throw new InvalidDataException();return n;}
 public static void Scan(string path,Action<string,string> emit,List<string> scenes){
 using(var b=new BinaryReader(File.OpenRead(path))){
 var f=b.BaseStream;byte[] h=b.ReadBytes(48);if(h.Length<48||h[11]!=22||h[16]!=0)return;
 Array.Reverse(h,32,8);long data=BitConverter.ToInt64(h,32);if(data<50||data>f.Length)return;
 while(b.ReadByte()!=0)if(f.Position>160)return;b.ReadInt32();bool tree=b.ReadBoolean();
 int[] types=new int[Count(b,50000)];
 for(int i=0;i<types.Length;i++){
 int k=types[i]=b.ReadInt32();f.Position+=19+(k==114?16:0);
 if(tree){long len=Count(b,2000000)*32L+Count(b,64000000);f.Position+=len;int deps=Count(b,50000);f.Position+=4L*deps;}
 }
 int count=Count(b,1500000);f.Position=(f.Position+3)&~3L;
 if(f.Position+24L*count>data)return;
 for(int i=0;i<count;i++){
 long pid=b.ReadInt64(),start=data+b.ReadInt64();uint size=b.ReadUInt32();int ti=b.ReadInt32();
 if(ti<0||ti>=types.Length||start<data||start>f.Length-size)continue;
 int t=types[ti];long saved=f.Position;
 try{
 f.Position=start;long end=start+size;
 if(t==141){int n=Count(b,10000);for(int z=0;z<n;z++)scenes.Add(Str(b,end,8192));}
 if(t==49){
 string name=Str(b,end,4096);if(name.IndexOf("LineBreaking",StringComparison.OrdinalIgnoreCase)>=0)continue;
 string text=Str(b,end,8*1024*1024);if(text.IndexOf('\0')>=0)continue;
 emit(Path.GetFileName(path)+"/"+name+" #"+pid,text);
 }
 if(t==114&&size>32&&size<4194304){
 var a=b.ReadBytes((int)size);
 for(int j=28;j+8<a.Length;j+=4){
 int len=BitConverter.ToInt32(a,j);if(len<4||len>2048||len>a.Length-j-4)continue;
 bool wide=false;for(int q=j+4;q<j+4+len;q++){if(a[q]>=224){wide=true;break;}if(a[q]==0)break;}if(!wide)continue;
 string s;try{s=utf.GetString(a,j+4,len);}catch(DecoderFallbackException){continue;}
 if(Regex.IsMatch(s,@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]")&&!Regex.IsMatch(s,@"[\x00-\x08\x0b\x0c\x0e-\x1f]")&&!s.StartsWith("Assets/")){emit(Path.GetFileName(path)+" #"+pid+" · 候选",s);j+=((len+3)/4)*4;}
 }
 }
 }catch(InvalidDataException){}catch(DecoderFallbackException){}finally{f.Position=saved;}
 }
 }}
}

class ScenePlot:Control {
 public class Mark {public string kind,name,scene,tag,id; public float x,y,z; public PointF screen;}
 public List<Mark> marks=new List<Mark>();
 public Mark selected;
 Dictionary<string,string> roles=new Dictionary<string,string>();
 public void SetRole(string role){
 if(selected==null)return;
 string k=selected.scene+"|"+selected.id+"|"+selected.name;
 roles[k]=role;selected.kind=role;SelectMark(selected);Invalidate();
 }
 public bool xz=false,follow=false;
 public string filter="";
 public event Action<string> Changed;
 float zoom=1;PointF shift,down,initial;bool dragging;
 public ScenePlot(){DoubleBuffered=true;BackColor=Color.FromArgb(17,34,49);Cursor=Cursors.Cross;}
 public void Reset(){zoom=1;shift=PointF.Empty;Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){float old=zoom;zoom=Math.Min(500,Math.Max(0.3f,zoom*(e.Delta>0?1.25f:0.8f)));float f=zoom/old;shift=new PointF((1-f)*(e.X-Width/2)+f*shift.X,(1-f)*(e.Y-Height/2)+f*shift.Y);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){Focus();dragging=true;down=e.Location;initial=shift;}
 protected override void OnMouseMove(MouseEventArgs e){if(dragging){shift=new PointF(initial.X+e.X-down.X,initial.Y+e.Y-down.Y);Invalidate();}}
 protected override void OnMouseUp(MouseEventArgs e){
 dragging=false;if(Math.Abs(e.X-down.X)+Math.Abs(e.Y-down.Y)>5)return;
 var m=marks.Where(a=>Math.Abs(a.screen.X-e.X)<12&&Math.Abs(a.screen.Y-e.Y)<12).OrderBy(a=>a.kind=="O"?1:0).ThenBy(a=>Math.Abs(a.screen.X-e.X)+Math.Abs(a.screen.Y-e.Y)).FirstOrDefault();
 if(m!=null)SelectMark(m);}
 public void SelectMark(Mark m){selected=m;Changed(m.scene+"  /  "+m.name+"  ·  "+m.tag+"     X "+m.x.ToString("0.##")+"    Y "+m.y.ToString("0.##")+"    Z "+m.z.ToString("0.##"));Invalidate();}
 public void ReadMap(string path){
 var fresh=new List<Mark>();
 foreach(var l in File.ReadAllLines(path)){
 var a=l.Split('\t');if(a.Length!=8)continue;try{
 var p=new Mark{kind=a[0],id=a[1],x=Single.Parse(a[2],CultureInfo.InvariantCulture),y=Single.Parse(a[3],CultureInfo.InvariantCulture),z=Single.Parse(a[4],CultureInfo.InvariantCulture),name=Studio.Dec(a[5]),scene=Studio.Dec(a[6]),tag=Studio.Dec(a[7])};
 string role;if(roles.TryGetValue(p.scene+"|"+p.id+"|"+p.name,out role))p.kind=role;
 if(Math.Abs(p.x)<1000000&&Math.Abs(p.y)<1000000&&Math.Abs(p.z)<1000000)fresh.Add(p);
 }catch(FormatException){}}
 marks=fresh;if(selected!=null)selected=marks.FirstOrDefault(m=>m.id==selected.id);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
 using(var pen=new Pen(Color.FromArgb(36,56,72)))for(int i=0;i<Math.Max(Width,Height);i+=35){g.DrawLine(pen,i,0,i,Height);g.DrawLine(pen,0,i,Width,i);}
 Func<Mark,float> vy=m=>xz?m.z:m.y;
 var a=marks.Where(m=>!m.scene.Equals("DontDestroyOnLoad")&&m.kind!="O").ToList();
 if(a.Count<2)a=marks;
 if(a.Count==0){g.DrawString("等待游戏插件输出坐标。进入关卡后再查看。",Font,Brushes.White,22,24);return;}
 float l=a.Min(m=>m.x),r=a.Max(m=>m.x),t=a.Min(vy),b=a.Max(vy);
 float sx=(l+r)/2,sy=(t+b)/2;
 var focus=follow?(selected??marks.FirstOrDefault(m=>m.kind=="P")):null;
 if(focus!=null){sx=focus.x;sy=vy(focus);}
 float scale=zoom*Math.Min((Width-90)/Math.Max(1,r-l),(Height-100)/Math.Max(1,b-t));
 int captions=0;
 foreach(var m in marks.OrderBy(m=>m.kind)){
 float x=Width/2+shift.X+scale*(m.x-sx),y=Height/2+shift.Y-scale*(vy(m)-sy);
 m.screen=new PointF(x,y);if(x<0||y<0||x>Width||y>Height)continue;
 bool player=m.kind=="P",obj=m.kind=="O",hit=filter.Length>0&&m.name.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
 float rad=player?6:obj&&!hit?1.5f:4;
 Brush brush=hit?Brushes.Violet:player?Brushes.Turquoise:obj?Brushes.SlateGray:Brushes.Gold;
 g.FillEllipse(brush,x-rad,y-rad,2*rad,2*rad);
 if(m==selected)g.DrawEllipse(Pens.White,x-9,y-9,18,18);
 if(m==selected||((player||hit)&&captions++<8))g.DrawString(m.name,Font,Brushes.White,x+9,y-14);
 }
 g.DrawString((xz?"XZ":"XY")+"    ×"+zoom.ToString("0.0")+"    "+marks.Count+" 个对象",Font,Brushes.LightGray,10,Height-28);
 }
}


partial class Studio:Form {
 public class Pair {public string source,original,zh;}
 public class Batch {public string id;public string[] texts;}
 static readonly Encoding utf=new UTF8Encoding(false);
 static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=64000000};
 public static string Dec(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
 public static string Enc(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));}
 static string shared=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),"FieldView");
 string root,data,store;
 Dictionary<string,Pair> db=new Dictionary<string,Pair>();
 TabControl tabs=new TabControl();
 TabPage texts=new TabPage("  文本与翻译  "),map=new TabPage("  二维地图  ");
 TextBox query=new TextBox(),lookup=new TextBox();
 Label note=new Label(),pos=new Label(),counts=new Label();
 ListView list=new ListView();
 ListBox locations=new ListBox();
 CheckBox runtime=new CheckBox(),apply=new CheckBox(),only=new CheckBox();
 ScenePlot plot=new ScenePlot();
 Timer timer=new Timer{Interval=1800};
 
 DateTime last,stamp;
  string project;
 bool projectReady;
 public IEnumerable<Pair> CurrentPairs {get{return db.Values;}} void SetProject(string exe){project=ProjectDirectory(exe);Directory.CreateDirectory(project);} public static string ProjectDirectory(string exe){
 string id;
 using(var sha=System.Security.Cryptography.SHA256.Create())id=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(exe).ToUpperInvariant()))).Replace("-","");
 return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FieldView","Games",id);
 }
 string ProjectFile(string name){return Path.Combine(project,name);}
 void LoadProject(){
 var f=ProjectFile("terms.txt");if(File.Exists(f))terms.Text=File.ReadAllText(f);
 var table=ProjectFile("entries.json");if(File.Exists(table))Merge(table);
 RefreshList();projectReady=true;
 terms.TextChanged+=(s,e)=>{try{Write(ProjectFile("terms.txt"),terms.Text);}catch(Exception ex){note.Text=ex.Message;}};
 if(!standalone){
 apply.Checked=File.Exists(ProjectFile("replace.on"));
 Commit();
 }
 }
 void SaveProject(){
 if(!projectReady)return;
 Write(ProjectFile("entries.json"),json.Serialize(db.Values.ToArray()));
 if(!standalone){
 var file=ProjectFile("replace.on");
 if(apply.Checked)Write(file,"1");else if(File.Exists(file))File.Delete(file);
 }
 dirty=false;
 }
 public Studio(string path,bool linked,bool extract){standalone=!linked;canExtract=extract;SetProject(path);Text="FieldView  /  "+Path.GetFileName(path);Font=new Font("Microsoft YaHei UI",9.5f);StartPosition=FormStartPosition.CenterScreen;
 ClientSize=new Size(954,628);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=Color.FromArgb(241,246,250);
 root=Path.GetDirectoryName(path);data=Path.Combine(root,Path.GetFileNameWithoutExtension(path)+"_Data");store=Path.Combine(root,@"BepInEx\config\FieldViewLive");
 if(!standalone)Directory.CreateDirectory(store);
 tabs.SetBounds(12,12,930,554);Controls.Add(tabs);tabs.TabPages.Add(texts);tabs.TabPages.Add(map);
 Add(this,note,22,574,905,50,"点击「提取文本」读取本地资源。勾选采集后再进入游戏，能记录界面实际出现的文本。");
 Btn(texts,"提取文本",12,12,103,Extract);
 Add(texts,runtime,130,13,116,33,"采集界面");Add(texts,apply,246,13,122,33,"替换原文");apply.CheckedChanged+=(s,e)=>Act(Commit);
 Add(texts,query,368,16,220,29,"");query.TextChanged+=(s,e)=>RefreshList();
 Add(texts,only,602,13,101,33,"未翻译");only.CheckedChanged+=(s,e)=>RefreshList();
 Add(texts,counts,700,19,205,27,"0 条");
 Add(texts,list,12,58,896,396,"");list.View=View.Details;list.FullRowSelect=true;list.HideSelection=false;list.Columns.Add("来源",185);list.Columns.Add("原文",345);list.Columns.Add("简体中文",336);list.DoubleClick+=(s,e)=>Act(Edit);
 Btn(texts,"导出原文",12,470,115,Export);Btn(texts,"加载译文",138,470,111,Import);Btn(texts,"编辑所选",255,470,105,Edit);
 Btn(texts,"导出对照表",391,470,146,()=>ExportTable(false));
 Btn(texts,"打开目录",735,470,130,()=>Process.Start("explorer.exe",store));
 Add(map,plot,10,48,652,424,"");Add(map,locations,674,48,237,423,"");
 Btn(map,"XY / XZ",10,6,95,()=>{plot.xz=!plot.xz;plot.Reset();});
 Btn(map,"重置",115,6,80,plot.Reset);
 var follow=new CheckBox();Add(map,follow,210,6,113,33,"跟随选中点");follow.CheckedChanged+=(s,e)=>{plot.follow=follow.Checked;plot.Reset();};
 Add(map,new Label(),330,13,343,27,"青色 玩家候选   ·   黄色 事件候选   ·   灰色 物体");
 Add(map,lookup,674,11,237,30,"");lookup.TextChanged+=(s,e)=>UpdateMarkers();
 var menu=new ContextMenuStrip();menu.Items.Add("标为玩家",null,(s,e)=>{plot.SetRole("P");UpdateMarkers();});menu.Items.Add("标为事件",null,(s,e)=>{plot.SetRole("E");UpdateMarkers();});menu.Items.Add("标为普通物体",null,(s,e)=>{plot.SetRole("O");UpdateMarkers();});plot.ContextMenuStrip=menu;
 plot.Changed+=s=>pos.Text=s;Add(map,pos,12,480,896,37,"滚轮缩放，拖动平移。右上角输入对象名筛选，点击列表定位。");
 locations.Click+=(s,e)=>{if(locations.SelectedItem is Pin){plot.SelectMark(((Pin)locations.SelectedItem).m);follow.Checked=true;}};
 tabs.SelectedIndexChanged+=(s,e)=>{note.Text=tabs.SelectedTab==map?"仅按名称或标签推断玩家与事件。右键点位可标注。本视图是坐标投影，不含地形贴图。":"双击一行编辑。选中少量文本后可交给本机 Codex。";Act(Tick);};
 timer.Tick+=(s,e)=>Act(Tick);timer.Start();
 FormClosed+=(s,e)=>{timer.Stop();timer.Dispose();if(standalone)return;try{File.Delete(Path.Combine(store,"watch.txt"));}catch(IOException){}};
 Build();LoadProject();
 }
 class Pin {public ScenePlot.Mark m;public override string ToString(){return (m.kind=="P"?"玩家?  ":m.kind=="E"?"事件?  ":"物体  ")+m.name;}}
 void Add(Control box,Control child,int x,int y,int w,int h,string label){child.Text=label;child.SetBounds(x,y,w,h);box.Controls.Add(child);}
 void Btn(Control box,string label,int x,int y,int w,Action a){var b=new Button{FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(0,109,99),ForeColor=Color.White};Add(box,b,x,y,w,34,label);b.Click+=(s,e)=>Act(a);}
 void Act(Action a){try{a();}catch(Exception ex){note.Text=ex.GetBaseException().Message;}}
 void UpdateMarkers(){
 locations.BeginUpdate();locations.Items.Clear();plot.filter=lookup.Text;
 foreach(var m in plot.marks.Where(x=>lookup.Text==""?x.kind!="O":x.name.IndexOf(lookup.Text,StringComparison.OrdinalIgnoreCase)>=0).Take(600))locations.Items.Add(new Pin{m=m});
 locations.EndUpdate();plot.Invalidate();
 }
 void Tick(){if(standalone)return;
 string mode=(runtime.Checked||apply.Checked?"T":"")+(page==5?"M":"");
 if(mode!="")File.WriteAllText(Path.Combine(store,"watch.txt"),mode);
 else if(File.Exists(Path.Combine(store,"watch.txt")))File.Delete(Path.Combine(store,"watch.txt"));
 string fn=Path.Combine(store,"map.tsv");
 if(mode.Contains("M")){
 if(File.GetLastWriteTimeUtc(fn)<DateTime.UtcNow.AddSeconds(-10)){plot.marks.Clear();plot.Invalidate();locations.Items.Clear();}
 else if(File.GetLastWriteTimeUtc(fn)!=stamp){plot.ReadMap(fn);stamp=File.GetLastWriteTimeUtc(fn);UpdateMarkers();}
 }
 var p=Path.Combine(store,"captured.tsv");
 if(File.Exists(p)&&last!=File.GetLastWriteTimeUtc(p)){
 last=File.GetLastWriteTimeUtc(p);int n=db.Count;
 foreach(var l in File.ReadLines(p)){var a=l.Split('\t');if(a.Length==2){try{Put(Dec(a[0]),Dec(a[1]));}catch(FormatException){}}}
 if(n!=db.Count){RefreshList();SaveProject();}}
 
 }


 void Put(string src,string value){
 if(string.IsNullOrWhiteSpace(value)||value.Length>65536||db.Count>=50000||db.ContainsKey(value))return;
 db[value]=new Pair{source=src,original=value,zh=""};}
 static string Preview(string x){return x.Substring(0,Math.Min(350,x.Length)).Replace('\r',' ').Replace('\n',' ');}
 void RefreshList(){
 var selected=new HashSet<string>(list.SelectedItems.Cast<ListViewItem>().Select(i=>((Pair)i.Tag).original));
 list.BeginUpdate();list.Items.Clear();int n=0;
 foreach(var x in db.Values){
 if(only.Checked&&x.zh!="")continue;
 if(query.Text!=""&&(x.original+" "+x.zh+" "+x.source).IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
 if(++n>10000)continue;
 var li=new ListViewItem(new[]{x.source,Preview(x.original),Preview(x.zh)}){Tag=x};list.Items.Add(li);li.Selected=selected.Contains(x.original);
 }
 counts.Text="显示 "+list.Items.Count+" / "+db.Count+" 条";list.EndUpdate();}
 void Extract(){
 UseWaitCursor=true;
 try{var scenes=new List<string>();int errors=0;
 foreach(var file in Directory.EnumerateFiles(data).Where(x=>Regex.IsMatch(Path.GetFileName(x),@"^(globalgamemanagers|level[0-9]+|.+\.assets)$"))){
 try{UnityReader.Scan(file,(name,text)=>{Put(name,text);if(text.Length>700||text.Contains("\n"))foreach(var line in text.Split('\n'))if(line.Length>=2&&line.Length<2500)Put(name+" · 行",line.TrimEnd('\r'));},scenes);}
 catch(Exception){errors++;}}
 SaveProject();if(scenes.Count>0)File.WriteAllLines(Path.Combine(project,"scenes.txt"),scenes,utf);
 RefreshList();note.Text="共 "+db.Count+" 条去重文本，"+scenes.Count+" 个场景，跳过异常文件 "+errors+" 个。候选可能含内部标识。压缩资源请使用界面采集。";
 }finally{UseWaitCursor=false;}}
 static string Quote(string s){
 if(Regex.IsMatch(s,@"^\s*[=+@-]"))s="'"+s;
 return "\""+s.Replace("\"","\"\"")+"\"";}
 void Export(){ExportTable(true);} void ExportTable(bool blank){var rows=db.Values.Select(x=>new Pair{source=x.source,original=x.original,zh=blank?"":x.zh}).ToArray();
 using(var d=new SaveFileDialog{Filter="JSON 对照表|*.json|CSV 表格|*.csv",FileName="FieldView-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")}){
 if(d.ShowDialog()!=DialogResult.OK)return;
 if(d.FilterIndex==1)File.WriteAllText(d.FileName,json.Serialize(rows),utf);
 else File.WriteAllLines(d.FileName,new[]{"来源,原文,简体中文"}.Concat(rows.Select(x=>Quote(x.source)+","+Quote(x.original)+","+Quote(x.zh))),Encoding.UTF8);
 if(!blank)dirty=false;note.Text="已导出 "+db.Count+" 条到 "+d.FileName;}}
 static string Tokens(string s){return string.Join("|",Regex.Matches(s,@"</?[A-Za-z][^<>\n]*>|\{[^{}\n]{1,80}\}|%(\d+\$)?[\d.]*[sdif]|\\[A-Za-z]+\[\d+\]|\\n|\n").Cast<Match>().Select(m=>m.Value).ToArray());}
 static bool Good(string a,string b){return b!=null&&b.Length<=65536&&!b.Contains("\0")&&(b.Length==0||Tokens(a)==Tokens(b));}
 void Edit(){
 if(list.SelectedItems.Count!=1)throw new Exception("请选一行。");
 var x=(Pair)list.SelectedItems[0].Tag;
 using(var f=new Form{Text="编辑译文",ClientSize=new Size(640,420),StartPosition=FormStartPosition.CenterParent,Font=Font}){
 Add(f,new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical},12,10,616,155,x.original);
 var z=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical};Add(f,z,12,178,616,175,x.zh);
 var b=new Button{DialogResult=DialogResult.OK};Add(f,b,490,366,136,38,"保存");
 if(f.ShowDialog(this)!=DialogResult.OK)return;
 var s=z.Text.Replace("\r\n","\n");if(x.original.Contains("\r\n"))s=s.Replace("\n","\r\n");
 if(!Good(x.original,s))throw new Exception("请保留原有标签、换行和占位符。");x.zh=s;Commit();RefreshList();}}
  static string Unquote(string x){return x.StartsWith("'")&&Regex.IsMatch(x.Substring(1),@"^\s*[=+@-]")?x.Substring(1):x;}
 static Pair[] Parse(string f){
 if(!f.EndsWith(".csv",StringComparison.OrdinalIgnoreCase))return json.Deserialize<Pair[]>(File.ReadAllText(f));
 var result=new List<Pair>();
 using(var p=new Microsoft.VisualBasic.FileIO.TextFieldParser(f,new UTF8Encoding(false,true),true)){
 p.SetDelimiters(",");p.TrimWhiteSpace=false;p.HasFieldsEnclosedInQuotes=true;
 var h=p.ReadFields();if(h==null)throw new Exception("空表");
 int a=Array.FindIndex(h,x=>x=="原文"||x=="original"),b=Array.FindIndex(h,x=>x=="简体中文"||x=="译文"||x=="zh"),c=Array.FindIndex(h,x=>x=="来源"||x=="source");
 if(a<0||b<0)throw new Exception("CSV 需要「原文」和「译文」列。");
 while(!p.EndOfData){var row=p.ReadFields();if(row.Length!=h.Length)throw new Exception("CSV 列数不一致。");
 result.Add(new Pair{original=Unquote(row[a]),zh=Unquote(row[b]),source=c<0?"CSV":Unquote(row[c])});}
 }return result.ToArray();}
 void Merge(string f,bool fill=false){
 if(new FileInfo(f).Length>62000000)throw new Exception("对照文件过大。");
 int skipped=0;
 var rows=Parse(f);if(rows==null||rows.Length>50000)throw new Exception("仅支持最多 50000 行。");int used=0;foreach(var x in rows){
 if(x==null||string.IsNullOrWhiteSpace(x.original)||x.original.Length>65536||!Good(x.original,x.zh)){skipped++;continue;}
 if(fill&&(!db.ContainsKey(x.original)||!string.IsNullOrWhiteSpace(db[x.original].zh)))continue;Put(x.source??"导入",x.original);if(!db.ContainsKey(x.original)){skipped++;continue;}if(!string.IsNullOrWhiteSpace(x.zh)){db[x.original].zh=x.zh;used++;}
 }
 note.Text="合并译文 "+used+" 条，跳过 "+skipped+" 条无效记录。";}
 void ReadSaved(){var path=Path.Combine(store,"dictionary.json");if(File.Exists(path))Merge(path);}
 void Import(){using(var d=new OpenFileDialog{Filter="对照表 CSV / JSON|*.csv;*.json"}){if(d.ShowDialog()!=DialogResult.OK)return;if(runningBatch)return;Merge(d.FileName);batch=null;RefreshList();Commit();if(!standalone)apply.Checked=true;}}
 void Commit(){SaveProject();if(standalone)return;
 var done=db.Values.Where(x=>!string.IsNullOrWhiteSpace(x.zh)).ToArray();
 Write(Path.Combine(store,"dictionary.json"),json.Serialize(done));
 Write(Path.Combine(store,"table.tsv"),apply.Checked?string.Join("\n",done.Select(x=>Enc(x.original)+"\t"+Enc(x.zh)).ToArray()):"");
 File.WriteAllText(Path.Combine(store,"watch.txt"),"T");}
 public static void Write(string path,string text){File.WriteAllText(path+".tmp",text,utf);if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);}
}