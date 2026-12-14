using System.Text;
using System;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;
#if IL
using BepInEx.Unity.IL2CPP;
[BepInPlugin("local.fieldview.live","FieldView Live","0.4.0")]
public class Boot : BasePlugin {public override void Load(){AddComponent<FieldViewBridge>();}}
public class FieldViewBridge:MonoBehaviour {
 public FieldViewBridge(IntPtr ptr):base(ptr){}
#else
[BepInPlugin("local.fieldview.live","FieldView Live","0.4.0")]
public class FieldViewBridge:BaseUnityPlugin {
#endif
 static readonly CultureInfo ci=CultureInfo.InvariantCulture;
 static readonly BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 static readonly string dir=Path.Combine(Paths.ConfigPath,"FieldViewLive");
 static readonly string session=Guid.NewGuid().ToString("N");
 float next;
 static Type Find(string name){
 foreach(var m in AppDomain.CurrentDomain.GetAssemblies()){
 if(m.GetName().Name.IndexOf("Assembly-CSharp",StringComparison.Ordinal)<0 && m.GetName().Name.IndexOf("Fungus",StringComparison.Ordinal)<0)continue;
 Type t=m.GetType(name);if(t!=null)return t;}
 return null;
 }
 static object Get(object obj,string key){
 if(obj==null)return null;
 Type t=obj as Type??obj.GetType();object target=obj is Type?null:obj;
 if(t.Name=="ScenarioParameter"&&key!="engine")return t.GetMethod(key,flags).Invoke(target,new object[]{0});var f=t.GetField(key,flags);if(f!=null)return f.GetValue(target);
 var p=t.GetProperty(key,flags);return p==null?null:p.GetValue(target,null);
 }
 static void Set(object obj,string key,object v){
 if(obj is Type){((Type)obj).GetProperty(key,flags).SetValue(null,v,null);return;}var t=obj.GetType();if(t.Name=="ScenarioParameter"){t.GetMethod("Set_"+key,flags).Invoke(obj,new object[]{v});return;}var f=t.GetField(key,flags);if(f!=null){f.SetValue(obj,v);return;}t.GetProperty(key,flags).SetValue(obj,v,null);
 }
 static string Num(object x){if(x is bool)return (bool)x?"1":"0";return Convert.ToString(x,ci);}
 static void Save(string file,string data){var path=Path.Combine(dir,file);File.WriteAllText(path+".tmp",data);if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);}
 static List<string> rows=new List<string>();
 static string[] req;
 static string msg="-";
 static void Row(object obj,string key,string label,string id){
 if(obj==null)return;
 object x=Get(obj,key);if(!(x is bool||x is int||x is float||x is double||x is long))return;
 bool sw=x is bool;string k=(sw?"switch:":"")+label+"."+key;
 if(req!=null&&req.Length==6&&req[0]==session&&req[1]==k&&req[2]==id&&req[3]==Num(x)){
 double v;if(double.TryParse(req[4],NumberStyles.Float,ci,out v)&&(key=="targetFrameRate"?(v==-1||(v>=15&&v<=360)):(v>=0&&v<=9999999))){
 if(sw&&v!=0&&v!=1)return;var y=sw?(object)(v==1):Convert.ChangeType(req[4],x.GetType(),ci);Set(obj,key,y);x=Get(obj,key);msg=req[5]+"="+Num(x);req=null;}}
 rows.Add(k+"\t"+id+"\t"+Num(x));}

 static string Enc(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s??""));}
 static string Dec(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
 static readonly HashSet<string> captured=new HashSet<string>();
 static readonly Dictionary<string,string> translations=new Dictionary<string,string>();
 static readonly HashSet<string> rendered=new HashSet<string>();
 static DateTime tableTime;

 static IEnumerable<object> Instances(Type t){
#if IL
 var all=Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.From(t));
 foreach(var go in all)if(go!=null)yield return Activator.CreateInstance(t,new object[]{go.Pointer});
#else
 foreach(var go in Resources.FindObjectsOfTypeAll(t))if(go!=null)yield return go;
#endif
 }
 static Type Lookup(string name){
 foreach(var m in AppDomain.CurrentDomain.GetAssemblies()){
 var t=m.GetType(name,false);if(t!=null)return t;
 }return null;}
 static readonly Dictionary<int,string[]> originals=new Dictionary<int,string[]>();

 static object font,tmpFont;
 static readonly HashSet<int> configured=new HashSet<int>();
 static void Chinese(object component,int id,string translated){
 if(configured.Contains(id)||!System.Text.RegularExpressions.Regex.IsMatch(translated,@"[\u3400-\u9fff]"))return;
 try{
 var t=Lookup("UnityEngine.Font");
 if(t==null)throw new Exception("Font module unavailable");
 if(font==null){
 var factory=t.GetMethod("CreateDynamicFontFromOSFont",new Type[]{typeof(string),typeof(int)});
 if(factory==null)throw new Exception("System font API unavailable");
 font=factory.Invoke(null,new object[]{"Microsoft YaHei",30});
 }
 var fp=component.GetType().GetProperty("font");
 if(fp==null)return;
 if(fp.PropertyType==t){fp.SetValue(component,font,null);configured.Add(id);return;}
 if(tmpFont==null){
 
 foreach(var factory in fp.PropertyType.GetMethods(BindingFlags.Public|BindingFlags.Static)){
 if(factory.Name!="CreateFontAsset")continue;
 var args=factory.GetParameters();
 if(args.Length!=7||args[0].ParameterType!=typeof(string))continue;
 try{
 var mode=Enum.Parse(args[4].ParameterType,"SDFAA");
 var face=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),"simhei.ttf");
 if(File.Exists(face))tmpFont=factory.Invoke(null,new object[]{face,0,48,5,mode,1024,1024});
 if(tmpFont!=null)break;
 }catch(Exception){}
 }
 if(tmpFont==null){
 var family=fp.PropertyType.GetMethod("CreateFontAsset",new Type[]{typeof(string),typeof(string),typeof(int)});
 if(family!=null)try{tmpFont=family.Invoke(null,new object[]{"SimHei","Regular",48});}catch(Exception){}
 }
 if(tmpFont==null){
 var m=fp.PropertyType.GetMethod("CreateFontAsset",new Type[]{t});
 if(m==null)throw new Exception("TMP font API unavailable");
 tmpFont=m.Invoke(null,new object[]{font});}
 if(tmpFont==null)throw new Exception("Missing CJK font");
 }
 var current=fp.GetValue(component,null);
 var list=Get(current,"fallbackFontAssetTable");
 if(list!=null){
 var has=list.GetType().GetMethod("Contains",new Type[]{fp.PropertyType});
 if(has==null||!(bool)has.Invoke(list,new object[]{tmpFont}))list.GetType().GetMethod("Add",new Type[]{fp.PropertyType}).Invoke(list,new object[]{tmpFont});
 }else fp.SetValue(component,tmpFont,null);
 configured.Add(id);
 }catch(Exception e){Save("font-warning.txt",e.GetBaseException().Message);configured.Add(id);}
 }
 static void Capture(){
 string path=Path.Combine(dir,"table.tsv");var stamp=File.GetLastWriteTimeUtc(path);
 if(stamp!=tableTime){
 translations.Clear();rendered.Clear();
 if(File.Exists(path))foreach(string line in File.ReadAllLines(path)){
 var c=line.Split('\t');if(c.Length!=2)continue;try{
 var a=Dec(c[0]);var b=Dec(c[1]);if(a.Length>0&&b.Length>0){translations[a]=b;rendered.Add(b);}}catch(FormatException){}}
 tableTime=stamp;
 }
 var delta=new List<string>();
 foreach(var tn in new[]{"UnityEngine.UI.Text","TMPro.TextMeshProUGUI","TMPro.TextMeshPro","UnityEngine.TextMesh"}){
 Type t=Lookup(tn);if(t==null)continue;
 try{
 var p=t.GetProperty("text",BindingFlags.Public|BindingFlags.Instance);
 if(p==null||!p.CanRead)continue;
 foreach(var obj in Instances(t))try{
 var c=obj as Component;
 if(c==null||!c.gameObject.activeInHierarchy)continue;
 int id=c.GetInstanceID();var text=p.GetValue(obj,null) as string;
 if(string.IsNullOrEmpty(text)||text.Length>4096)continue;
 string[] old;string tr;
 if(originals.TryGetValue(id,out old)&&text==old[1]){
 if(!translations.TryGetValue(old[0],out tr))tr=old[0];
 if(tr!=text&&p.CanWrite){Chinese(obj,id,tr);p.SetValue(obj,tr,null);old[1]=tr;}
 continue;}
 if(rendered.Contains(text))continue;
 if(captured.Count<20000&&captured.Add(text))delta.Add(Enc(tn)+"\t"+Enc(text));
 if(p.CanWrite&&translations.TryGetValue(text,out tr)&&tr!=text){Chinese(obj,id,tr);p.SetValue(obj,tr,null);originals[id]=new[]{text,tr};}
 }catch(Exception){}
 }catch(Exception e){Save("text-warning.txt",tn+" "+e.Message);}
 }
 if(delta.Count!=0)File.AppendAllLines(Path.Combine(dir,"captured.tsv"),delta.ToArray());
 }
 static void Map(){
 var points=new List<string>();int scanned=0;
 foreach(var o in Instances(typeof(Transform))){
 if(++scanned>24000||points.Count>=10000)break;
 try{
 var tr=(Transform)o;var g=tr.gameObject;
 if(!g.activeInHierarchy||!g.scene.IsValid())continue;
 string name=g.name;string tag=g.tag;
 if(name=="EventSystem"||name=="EventSystem (1)")continue;
#if !IL
 if(tr is RectTransform)continue;
#endif
 if(string.IsNullOrEmpty(name))continue;
 var v=tr.position;
 string role="O";
 if(tag=="Player"||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(player|hero|主人公|プレイヤー|主角)(\s|$|[_\(\d]|Controller|Root)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))role="P";
 else if(System.Text.RegularExpressions.Regex.IsMatch(name+" "+tag,@"event|trigger|pickup|portal|chest|door|interact|npc|warp|quest|savepoint|事件|出口|入口|宝箱|会話|传送",System.Text.RegularExpressions.RegexOptions.IgnoreCase))role="E";
 string scene=g.scene.name;
 points.Add(role+"\t"+tr.GetInstanceID()+"\t"+Num(v.x)+"\t"+Num(v.y)+"\t"+Num(v.z)+"\t"+Enc(name)+"\t"+Enc(scene)+"\t"+Enc(tag));
 }catch(Exception){}
 }
 Save("map.tsv",String.Join("\n",points.ToArray()));
 }
 static void Extras(){
 var lease=Path.Combine(dir,"watch.txt");
 if(!File.Exists(lease)||File.GetLastWriteTimeUtc(lease)<DateTime.UtcNow.AddSeconds(-12))return;
 var mode=File.ReadAllText(lease);
 if(mode.Contains("T"))try{Capture();}catch(Exception e){Save("text-warning.txt",e.Message);}
 if(mode.Contains("M"))try{Map();}catch(Exception e){Save("map-warning.txt",e.Message);}
 }
 static void Switches(object obj,string name,string id){
 if(obj==null)return;var t=obj.GetType();
#if IL
 foreach(var p in t.GetProperties(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly)){
 if(p.PropertyType==typeof(bool)&&p.CanRead&&p.CanWrite&&p.GetIndexParameters().Length==0)try{Row(obj,p.Name,name,id);}catch(Exception){}}
#else
 foreach(var f in t.GetFields(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly)){
 if(f.FieldType==typeof(bool)&&!f.IsInitOnly)try{Row(obj,f.Name,name,id);}catch(Exception){}}
#endif
 }

 public void Update(){
 if(Time.realtimeSinceStartup<next)return;next=Time.realtimeSinceStartup+1f;
 try{Directory.CreateDirectory(dir);Extras();rows.Clear();req=null;
 string file=Path.Combine(dir,"request.txt");
 if(File.Exists(file)){req=File.ReadAllText(file).Trim().Split('\t');File.Delete(file);msg="stale";}
try{var speaker=Lookup("UnityEngine.AudioListener");if(speaker!=null)Row(speaker,"pause","Audio","0");}catch(Exception){}
#if IL
 var t=Find("Kukkorokoro.PlayerDataManager");
 if(t!=null){
 var data=Get(Get(t,"_instance"),"NowPD");var a=Get(data,"AccountData");if(a!=null)Switches(a,"AccountData",Num(Get(a,"Pointer")));
 if(a!=null)foreach(string key in new[]{"NowMoney","NowHP","MaxHP","StatusLike"})Row(a,key,"AccountData",Num(Get(a,"Pointer")));
 }else if((t=Find("DataManager"))!=null&&t.GetProperty("instance",flags)!=null){
 var p=Get(Get(t,"instance"),"nowPlayer");
 if(p!=null)Switches(p,"PlayerData",Num(Get(p,"Pointer")));if(p!=null)foreach(string key in new[]{"gold","currentStamina","reputation"})Row(p,key,"PlayerData",Num(Get(p,"Pointer")));
 }else{
 foreach(string tn in new[]{"Fungus.IntegerVariable","Fungus.FloatVariable","Fungus.BooleanVariable"}){
 var typ=Find(tn);if(typ==null)continue;
 var all=Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.From(typ));
 foreach(var go in all){if(go==null)continue;
 var o=Activator.CreateInstance(typ,new object[]{go.Pointer});
 string name=Num(Get(o,"Key"));if(String.IsNullOrEmpty(name)||name.Contains("\t")||name.Contains("\n"))continue;
 Row(o,"Value",name,go.GetInstanceID().ToString());}
 }}
#else
 Row(typeof(Application),"targetFrameRate","Unity","0");
 foreach(string tn in new[]{"ScenarioParameter","PlayerCombat","PlayerMovement","PlayerMovement_OneEyed"}){
 var typ=Find(tn);if(typ==null)continue;
 foreach(var o in Resources.FindObjectsOfTypeAll(typ)){
 var c=o as Component;if(!c||!c.gameObject.scene.IsValid())continue;
 if(tn=="ScenarioParameter"){if(Get(c,"engine")!=null)foreach(string key in new[]{"money","mp_c","ap_c","kro_likeability"})try{Row(o,key,tn,o.GetInstanceID().ToString());}catch(Exception err){Save("optional.txt",err.Message);}continue;}
 Switches(o,tn,o.GetInstanceID().ToString());foreach(string key in new[]{"playerHP","mashTarget","mashDuration","moveSpeed","jumpForce"})Row(o,key,tn,o.GetInstanceID().ToString());
 }}
#endif
 Save("values.txt",session+"\t"+msg+"\n"+string.Join("\n",rows.ToArray()));
 }catch(Exception ex){try{Save("error.txt",ex.ToString());}catch{}}}
}