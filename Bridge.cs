using System;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;

#if IL
using BepInEx.Unity.IL2CPP;
[BepInPlugin("local.fieldview.live","FieldView Live","0.3.0")]
public class Boot : BasePlugin {public override void Load(){AddComponent<FieldViewBridge>();}}
public class FieldViewBridge:MonoBehaviour {
 public FieldViewBridge(IntPtr ptr):base(ptr){}
#else
[BepInPlugin("local.fieldview.live", "FieldView Live", "0.3.0")]
public class FieldViewBridge : BaseUnityPlugin
{
#endif
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;
    static readonly BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static readonly string dir = Path.Combine(Paths.ConfigPath, "FieldViewLive");
    static readonly string session = Guid.NewGuid().ToString("N");
    float next;
    static Type Find(string name)
    {
        foreach (var m in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (m.GetName().Name.IndexOf("Assembly-CSharp", StringComparison.Ordinal) < 0 && m.GetName().Name.IndexOf("Fungus", StringComparison.Ordinal) < 0)
                continue;
            Type t = m.GetType(name);
            if (t != null)
                return t;
        }

        return null;
    }

    static object Get(object obj, string key)
    {
        if (obj == null)
            return null;
        Type t = obj as Type ?? obj.GetType();
        object target = obj is Type ? null : obj;
        if (t.Name == "ScenarioParameter" && key != "engine")
            return t.GetMethod(key, flags).Invoke(target, new object[] { 0 });
        var f = t.GetField(key, flags);
        if (f != null)
            return f.GetValue(target);
        var p = t.GetProperty(key, flags);
        return p == null ? null : p.GetValue(target, null);
    }

    static void Set(object obj, string key, object v)
    {
        if (obj is Type)
        {
            ((Type)obj).GetProperty(key, flags).SetValue(null, v, null);
            return;
        }

        var t = obj.GetType();
        if (t.Name == "ScenarioParameter")
        {
            t.GetMethod("Set_" + key, flags).Invoke(obj, new object[] { v });
            return;
        }

        var f = t.GetField(key, flags);
        if (f != null)
        {
            f.SetValue(obj, v);
            return;
        }

        t.GetProperty(key, flags).SetValue(obj, v, null);
    }

    static string Num(object x)
    {
        return Convert.ToString(x, ci);
    }

    static void Save(string file, string data)
    {
        var path = Path.Combine(dir, file);
        File.WriteAllText(path + ".tmp", data);
        if (File.Exists(path))
            File.Replace(path + ".tmp", path, null);
        else
            File.Move(path + ".tmp", path);
    }

    static List<string> rows = new List<string>();
    static string[] req;
    static string msg = "-";
    static void Row(object obj, string key, string label, string id)
    {
        if (obj == null)
            return;
        object x = Get(obj, key);
        if (!(x is int || x is float || x is double || x is long))
            return;
        string k = label + "." + key;
        if (req != null && req.Length == 6 && req[0] == session && req[1] == k && req[2] == id && req[3] == Num(x))
        {
            double v;
            if (double.TryParse(req[4], NumberStyles.Float, ci, out v) && (key == "targetFrameRate" ? (v == -1 || (v >= 15 && v <= 360)) : (v >= 0 && v <= 9999999)))
            {
                var y = Convert.ChangeType(req[4], x.GetType(), ci);
                Set(obj, key, y);
                x = Get(obj, key);
                msg = req[5] + "=" + Num(x);
                req = null;
            }
        }

        rows.Add(k + "\t" + id + "\t" + Num(x));
    }

    public void Update()
    {
        if (Time.realtimeSinceStartup < next)
            return;
        next = Time.realtimeSinceStartup + 1f;
        try
        {
            Directory.CreateDirectory(dir);
            rows.Clear();
            req = null;
            string file = Path.Combine(dir, "request.txt");
            if (File.Exists(file))
            {
                req = File.ReadAllText(file).Trim().Split('\t');
                File.Delete(file);
                msg = "stale";
            }

#if IL
 var t=Find("Kukkorokoro.PlayerDataManager");
 if(t!=null){
 var a=Get(Get(Get(t,"_instance"),"NowPD"),"AccountData");
 if(a!=null)foreach(string key in new[]{"NowMoney","NowHP","MaxHP","StatusLike"})Row(a,key,"AccountData",Num(Get(a,"Pointer")));
 }else if((t=Find("DataManager"))!=null&&t.GetProperty("instance",flags)!=null){
 var p=Get(Get(t,"instance"),"nowPlayer");
 if(p!=null)foreach(string key in new[]{"gold","currentStamina","reputation"})Row(p,key,"PlayerData",Num(Get(p,"Pointer")));
 }else{
 foreach(string tn in new[]{"Fungus.IntegerVariable","Fungus.FloatVariable"}){
 var typ=Find(tn);if(typ==null)continue;
 var all=Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.From(typ));
 foreach(var go in all){if(go==null)continue;
 var o=Activator.CreateInstance(typ,new object[]{go.Pointer});
 string name=Num(Get(o,"Key"));if(String.IsNullOrEmpty(name)||name.Contains("\t")||name.Contains("\n"))continue;
 Row(o,"Value",name,go.GetInstanceID().ToString());}
 }}
#else
            Row(typeof(Application), "targetFrameRate", "Unity", "0");
            foreach (string tn in new[]
            {
                "ScenarioParameter",
                "PlayerCombat",
                "PlayerMovement",
                "PlayerMovement_OneEyed"
            }

            )
            {
                var typ = Find(tn);
                if (typ == null)
                    continue;
                foreach (var o in Resources.FindObjectsOfTypeAll(typ))
                {
                    var c = o as Component;
                    if (!c || !c.gameObject.scene.IsValid())
                        continue;
                    if (tn == "ScenarioParameter")
                    {
                        if (Get(c, "engine") != null)
                            foreach (string key in new[]
                            {
                                "money",
                                "mp_c",
                                "ap_c",
                                "kro_likeability"
                            }

                            )
                                try
                                {
                                    Row(o, key, tn, o.GetInstanceID().ToString());
                                }
                                catch (Exception err)
                                {
                                    Save("optional.txt", err.Message);
                                }

                        continue;
                    }

                    foreach (string key in new[]
                    {
                        "playerHP",
                        "mashTarget",
                        "mashDuration",
                        "moveSpeed",
                        "jumpForce"
                    }

                    )
                        Row(o, key, tn, o.GetInstanceID().ToString());
                }
            }

#endif
            Save("values.txt", session + "\t" + msg + "\n" + string.Join("\n", rows.ToArray()));
        }
        catch (Exception ex)
        {
            try
            {
                Save("error.txt", ex.ToString());
            }
            catch
            {
            }
        }
    }
}