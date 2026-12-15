using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Diagnostics;

class FieldSetup:Form {
 static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\FieldView-Live-111");
 static string Desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 const string Reg=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FieldView-Live-111";
 static string[] names={"Mono","IL","2021.3.8","6000.0.40","6000.0.60"};
 static string[] hashes={
 "6C57A714A892EFB4E9E1FEF63D608A3391F30EC984031C465404E4EE381A0755",
 "5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4",
 "E939DE3A4961A0F0C13A13B5DA01B72536EE99CABB18943D513F39C5F9C03EE6",
 "3FFF402F8F40D23E7CCDCB233E36222C6D035FBA7B22C29B2F0CE0AE0A0A17AD",
 "E91DF17E9F3CB929F0D4F09C0E6C431C799301F35F133B968320FD26F096E774"};
 static string Url(int i){
 if(i==0)return "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip";
 if(i==1)return "https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip";
 return "https://unity.bepinex.dev/libraries/"+names[i]+".zip";
 }

 static string Game="FieldView Live 0.11.1.lnk";
 static string Self=Application.ExecutablePath;
 static bool Quiet;
 static bool Offline=Assembly.GetExecutingAssembly().GetManifestResourceInfo("full")!=null;
 static string Hash(string file){using(var f=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 static void Download(int i,string target,Action<string> status){
 var uri=new Uri(Url(i));
 for(int attempt=0;attempt<2;attempt++){
 try{
 // .NET Framework applications compiled with an older target can default to TLS 1.0.
 ServicePointManager.SecurityProtocol=(SecurityProtocolType)(attempt==0?3072:0);
 using(var wc=new WebClient()){wc.DownloadFile(uri,target);}
 return;
 }catch(WebException ex){
 if(attempt==0&&(ex.Status==WebExceptionStatus.SecureChannelFailure||ex.Status==WebExceptionStatus.ConnectionClosed||ex.Status==WebExceptionStatus.ConnectFailure)){
 status("正在用系统网络设置重试 "+names[i]+".zip");continue;}
 throw new IOException(names[i]+".zip · "+uri.Host+" ("+ex.Status+")\n可取消勾选先安装主程序，或使用完整离线包。",ex);
 }
 }
 }
 static void CopyFiles(string dir,Action<string> status,bool deps){
 using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(Offline?"full":"core"))
 using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
 foreach(var entry in zip.Entries){
 string key=entry.FullName.Replace('/','\\');if(key.EndsWith("\\"))continue;
 string path=Path.GetFullPath(Path.Combine(dir,key));
 if(!path.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("无效路径");
 Directory.CreateDirectory(Path.GetDirectoryName(path));entry.ExtractToFile(path);
 }}
 if(!deps){Directory.CreateDirectory(Path.Combine(dir,@"Guest\Offline"));return;}
 string sub=Path.Combine(dir,@"Guest\Offline");Directory.CreateDirectory(sub);
 for(int i=0;i<names.Length;i++){
 string name=names[i]+".zip",target=Path.Combine(sub,name);
 status("正在准备 "+(i+1)+" / 5    "+name);
 if(!File.Exists(target)){
 string local=Path.Combine(Path.GetDirectoryName(Self),"Offline",name);
 if(File.Exists(local))File.Copy(local,target);
 else{
 status("正在从上游下载 "+name+"   ·   "+(i+1)+" / 5");
 Download(i,target,status);
 }}
 if(Hash(target)!=hashes[i])throw new IOException("依赖校验失败："+name);
 }}
 static string AppFile(string rel){return Path.Combine(Home,rel);}
 static string UninstallLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"卸载 FieldView Live 0.11.1.lnk");
 static void Links(){
 dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
 dynamic link=shell.CreateShortcut(Path.Combine(Desk,Game));
 link.TargetPath=AppFile(@"Guest\FieldViewLive.exe");link.WorkingDirectory=AppFile("Guest");link.Save();
 dynamic un=shell.CreateShortcut(UninstallLink);
 un.TargetPath=AppFile("Uninstall.exe");un.Arguments="/remove";un.WorkingDirectory=Path.GetTempPath();un.Save();
 }static void Install(Action<string> status,bool deps){
 if(!Environment.Is64BitOperatingSystem)throw new Exception("需要 Windows x64。");
 if(Directory.Exists(Home))throw new Exception("安装目录已存在。请先在 Windows 设置中卸载旧版 0.11.1，或备份并移走旧目录。");
 if(File.Exists(UninstallLink)||(File.Exists(Path.Combine(Desk,Game))))throw new IOException("桌面或开始菜单已有同名快捷方式，请先重命名。");
 string stage=Home+"-"+Guid.NewGuid().ToString("N");
 Directory.CreateDirectory(stage);
 try{
 CopyFiles(stage,status,deps);
 File.Copy(Self,Path.Combine(stage,"Uninstall.exe"));
 var manifest=new List<string>();
 foreach(string f in Directory.GetFiles(stage,"*",SearchOption.AllDirectories))manifest.Add(f.Substring(stage.Length+1));
 File.WriteAllLines(Path.Combine(stage,"files.txt"),manifest.ToArray());
 Directory.Move(stage,Home);
 using(var k=Registry.CurrentUser.CreateSubKey(Reg)){
 k.SetValue("DisplayName","FieldView Live 0.11.1 测试版");
 k.SetValue("DisplayVersion","0.11.1");k.SetValue("InstallLocation",Home);
 k.SetValue("DisplayIcon",AppFile(@"Guest\FieldViewLive.exe"));
 k.SetValue("UninstallString","\""+AppFile("Uninstall.exe")+"\" /remove");
 }
 Links();
 }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }

 static void Remove(){
 if(!Directory.Exists(Home))return;
 
 var files=new List<string>();
 using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(Offline?"full":"core"))
 using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
 foreach(var e in zip.Entries)if(!e.FullName.EndsWith("\\"))files.Add(e.FullName.Replace('/','\\'));
 foreach(string name in names)files.Add(@"Guest\Offline\"+name+".zip");
 files.Add("files.txt");
 foreach(string d in new[]{Home,AppFile("Guest"),AppFile("Host"),AppFile(@"Guest\Offline")})
 if(Directory.Exists(d)&&(File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)throw new IOException("目录已重定向，停止卸载。");
 foreach(string rel in files)File.Delete(AppFile(rel));
 if(File.Exists(UninstallLink)){
 dynamic menuShell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
 if(menuShell.CreateShortcut(UninstallLink).TargetPath==AppFile("Uninstall.exe"))File.Delete(UninstallLink);}if(File.Exists(Path.Combine(Desk,Game))){
 dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
 dynamic link=shell.CreateShortcut(Path.Combine(Desk,Game));
 if(link.TargetPath==AppFile(@"Guest\FieldViewLive.exe"))File.Delete(Path.Combine(Desk,Game));}
 string maintenance=AppFile("Uninstall.exe");
 if(File.Exists(maintenance)){
 if(String.Equals(maintenance,Self,StringComparison.OrdinalIgnoreCase))
 File.Move(maintenance,Path.Combine(Path.GetTempPath(),"FV-"+Guid.NewGuid().ToString("N")+".tmp"));
 else File.Delete(maintenance);}
 Registry.CurrentUser.DeleteSubKeyTree(Reg,false);
 foreach(string d in new[]{AppFile(@"Guest\Offline"),AppFile("Guest"),AppFile("Host"),Home})
 if(Directory.Exists(d)&&Directory.GetFileSystemEntries(d).Length==0)Directory.Delete(d);
 }
 Button install=new Button();Label status=new Label();CheckBox opt=new CheckBox();bool busy=false;
 FieldSetup(){
 Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="FieldView Live 0.11.1   /   安装";ClientSize=new Size(590,378);BackColor=Color.White;
 Font=new Font("Microsoft YaHei UI",10);FormBorderStyle=FormBorderStyle.FixedDialog;
 MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
 Color teal=Color.FromArgb(0,103,93);
 Label title=new Label{Text="   FieldView Live    /    0.11.1   测试版",BackColor=Color.FromArgb(20,57,62),ForeColor=Color.White,Font=new Font(Font.FontFamily,17,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
 title.SetBounds(0,0,590,78);Controls.Add(title);
 Label intro=new Label{Text="桌面打开 FieldView Live，选择可信的单机游戏。启动前请备份存档。"+"\n\n安装到当前用户目录\n"+Home};
 intro.SetBounds(25,98,545,106);Controls.Add(intro);
 opt.Text=Offline?"已内置五份 Unity 依赖，安装无需联网":"从 GitHub、BepInEx 和 Unity 库站点 下载五份 Unity 依赖（约 40 MB）";
 opt.Checked=true;opt.Enabled=!Offline;opt.SetBounds(25,206,540,31);Controls.Add(opt);
 status.Text=Offline?"完成后自动关闭。桌面只创建主程序，卸载入口在开始菜单。":"下载失败可取消勾选，稍后再补充 Guest\\Offline。";
 status.SetBounds(26,249,535,53);Controls.Add(status);
 install.Text="立即安装";install.ForeColor=Color.White;install.BackColor=teal;install.FlatStyle=FlatStyle.Flat;
 install.SetBounds(385,311,174,43);Controls.Add(install);
 install.Click+=StartInstall;FormClosing+=(s,e)=>e.Cancel=busy;
 }
 async void StartInstall(object sender,EventArgs e){
 busy=true;install.Enabled=false;opt.Enabled=false;bool deps=opt.Checked;
 try{
 status.Text="正在解压程序…";
 await System.Threading.Tasks.Task.Run(()=>Install(m=>BeginInvoke(new Action(()=>status.Text=m)),deps));
 busy=false;Close();}catch(Exception ex){status.Text="安装失败："+ex.Message;opt.Enabled=!Offline;}
 finally{busy=false;if(!IsDisposed)install.Enabled=true;}
 }
 [STAThread] static int Main(string[] args){
 Application.EnableVisualStyles();Quiet=Array.IndexOf(args,"/quiet")>=0;
 try{
 if(Array.IndexOf(args,"/remove")>=0||String.Equals(Self,AppFile("Uninstall.exe"),StringComparison.OrdinalIgnoreCase)){Environment.CurrentDirectory=Path.GetTempPath();
 if(Quiet||MessageBox.Show("卸载 FieldView 0.11.1 及随附依赖？请先退出程序。","FieldView",MessageBoxButtons.YesNo)==DialogResult.Yes){Remove();if(!Quiet)MessageBox.Show("已卸载。个人翻译和词典已保留。","FieldView");}
 }else if(Quiet)Install(s=>{},Array.IndexOf(args,"/core")<0||Offline);
 else Application.Run(new FieldSetup());
 return 0;
 }catch(Exception e){if(!Quiet)MessageBox.Show(e.Message);else Console.Error.WriteLine(e.Message);return 1;}
 }
}