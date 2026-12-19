// UX2 Check | local Windows diagnostic | .NET Framework 4.7.2+
// No setup or elevation. No audio streams. Save is the only report write.
// See the included instructions for the build command and limits.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("UX2 Check")]
[assembly: AssemblyDescription("Local USB and audio configuration report for a Line 6 UX2")]
[assembly: AssemblyProduct("UX2 Check")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: ComVisible(false)]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace UX2Check {
static class Util {
    internal static string Clean(string s, int n = 92) {
        s = Regex.Replace(s ?? "", @"[\x00-\x1f\x7f\u202a-\u202e\u2066-\u2069]+", " ").Trim();
        s = Regex.Replace(s, @"\s+", " ");
        return s.Length == 0 ? "unknown" : s.Substring(0, Math.Min(s.Length,n));
    }
    internal static bool UX(string s) {
        return Regex.IsMatch(s ?? "", @"(?i)(?<![a-z0-9])UX[\s-]?2(?![0-9])|(?:Line\s?6|TonePort|Pod\s?Studio)\s*UX2(?!\d)");
    }
    internal static bool Line6(string s) {
        return Regex.IsMatch(s ?? "", @"(?i)\b(?:line\s?6|toneport|pod\s?studio)\b") || UX(s);
    }
    internal static string Model(string id) {
        var m = Regex.Match(id ?? "", @"(?i)^USB\\VID_0E41&PID_(4142|4151)(?:&|\\|$)");
        if (!m.Success) return null;
        return m.Groups[1].Value == "4142" ? "TonePort UX2" : "POD Studio UX2";
    }
    // Keep only shared product codes. Never print the instance-specific suffix.
    internal static string Product(string id) {
        var m = Regex.Match(id ?? "", @"(?i)^(?:USB\\(VID_[A-F0-9]{4}&PID_[A-F0-9]{4}(?:&MI_[0-9A-F]{2})?)|PCI\\(VEN_[A-F0-9]{4}&DEV_[A-F0-9]{4}))");
        return m.Success ? (m.Groups[1].Value+m.Groups[2].Value).ToUpperInvariant() : "";
    }
    internal static string Code(uint code) {
        switch(code) {
            case 0: return "0 (no PnP problem reported)";
            case 10: return "10 (cannot start)";
            case 22: return "22 (disabled)";
            case 28: return "28 (driver missing)";
            case 31: return "31 (driver could not load)";
            case 39: return "39 (driver could not load)";
            case 43: return "43 (device reported a problem)";
            case 52: return "52 (signature verification failed)";
            default: return code.ToString();
        }
    }
    internal static string Status(Exception ex) {
        return "Unavailable ("+ex.GetType().Name+", 0x"+ex.HResult.ToString("X8")+")";
    }
}

sealed class Result {
    internal DateTime When = DateTime.Now;
    internal string Machine = "unknown";
    internal readonly List<string> PC = new List<string>(), Path = new List<string>(),
        Audio = new List<string>(), Other = new List<string>(), Logs = new List<string>();
    internal bool UsbRead, AudioRead, HasUX, OtherLine, PortError, ActiveOut, ActiveIn;
    internal string Kind;
    internal string Finding() {
        if(!UsbRead) return "The USB check was incomplete. See the details below.";
        if(!HasUX) return OtherLine ? "A Line 6 device was found, but the model is unconfirmed." :
            "Windows did not identify a connected UX2 during this check.";
        if(PortError) return "Windows reported a problem on the UX2 USB path.";
        if(!AudioRead) return "UX2 found. The Windows audio check was incomplete.";
        if(!ActiveOut) return "UX2 found. No active UX2 playback output was identified.";
        if(!ActiveIn) return "UX2 playback identified. No active UX2 input was identified.";
        return "UX2 found with active Windows playback and input.";
    }
    internal static void Add(StringBuilder b, string title, IEnumerable<string> rows) {
        b.AppendLine().AppendLine(title).AppendLine(new string('-', title.Length));
        foreach (string s in rows) b.AppendLine(s);
    }
    internal string Report(string connection, string symptom) {
        var b = new StringBuilder();
        b.AppendLine("UX2 CHECK   /   Windows   /   v1.0");
        b.AppendLine(When.ToString("yyyy-MM-dd HH:mm:ss")+"  (local time)");
        b.AppendLine("Reported connection   "+connection);
        b.AppendLine("Earlier symptom       "+symptom);
        b.AppendLine().AppendLine(Finding());
        if (Kind!=null) b.AppendLine("USB model             "+Kind);
        b.AppendLine("This snapshot cannot verify audio quality or establish the cause of noise.");
        Add(b,"Computer",PC);
        Add(b,"Connected hardware and USB route",Path);
        Add(b,"Windows audio",Audio);
        Add(b,"Line 6 software and ASIO registration",Other);
        Add(b,"Recent matching Windows events",Logs);
        b.AppendLine().AppendLine("No playback, recording or latency test was performed.");
        b.AppendLine("No driver, device, power or security settings were changed.");
        b.AppendLine("End of report.");
        return b.ToString();
    }
}

// Same property key layout in cfgmgr32 and the Core Audio property store.
[StructLayout(LayoutKind.Sequential, Pack=4)]
struct Key {
    internal Guid guid;
    internal uint pid;
    internal Key(string g, uint i) { guid = new Guid(g); pid=i; }
}

static class Devices {
    const string Cfg = "cfgmgr32.dll";
    const string DeviceKey="a45c254e-df1c-4efd-8020-67d146a850e0";
    const string DriverKey="a8b865dd-2e3d-4094-ad97-e593a70c75d6";
    [DllImport(Cfg,CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_ID_List_SizeW(out uint size,string filter,uint flags);
    [DllImport(Cfg,CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_ID_ListW(string filter,[Out] byte[] ids,uint chars,uint flags);
    [DllImport(Cfg,CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport(Cfg,ExactSpelling=true)]
    static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport(Cfg,CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_IDW(uint node, StringBuilder s,uint count,uint flags);
    [DllImport(Cfg,ExactSpelling=true)]
    static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);
    [DllImport(Cfg,ExactSpelling=true)]
    static extern uint CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,[Out] byte[] buffer,ref uint size,uint flags);

    static string[] USB() {
        const uint flags=0x101; // CM_GETIDLIST_FILTER_PRESENT | ENUMERATOR
        for(int attempt=0;attempt<3;attempt++) {
            uint chars;
            if (CM_Get_Device_ID_List_SizeW(out chars,"USB",flags)!=0 || chars>4000000) break;
            chars+=64;
            byte[] data=new byte[chars*2];
            if(CM_Get_Device_ID_ListW("USB",data,chars,flags)==0)
                return Encoding.Unicode.GetString(data).Split(new char[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
        }
        return null;
    }
    static string Value(uint node,string g,uint pid) {
        var k=new Key(g,pid);
        uint size=4096, type;
        byte[] data = new byte[size];
        if(CM_Get_DevNode_PropertyW(node,ref k,out type,data,ref size,0)!=0) return "";
        if(type==18 && size>=2 && size<=data.Length) return Encoding.Unicode.GetString(data,0,(int)size).TrimEnd('\0');
        if(type==16 && size==8) {
            long t=BitConverter.ToInt64(data,0);
            if(t>0 && t<2650467743999999999L) return DateTime.FromFileTimeUtc(t).ToString("yyyy-MM-dd");
        }
        return "";
    }
    static string Id(uint node) {
        var b=new StringBuilder(512);
        return CM_Get_Device_IDW(node,b,512,0)==0 ? b.ToString() : "";
    }
    static string Description(uint n) {
        string s=Value(n,DeviceKey,2);
        if (s.Length==0) s=Value(n,DeviceKey,14);
        return Util.Clean(s);
    }
    // Device instance strings are used only while following parents in memory.
    static void Route(Result r,uint leaf,Dictionary<uint,int> seen) {
        uint n=leaf;
        for (int step=0;step<12;step++) {
            int pos;
            if(seen.TryGetValue(n,out pos)) {
                r.Path.Add("    Continues through node "+pos+" above."); break;
            }
            string id=Id(n);
            string desc=Description(n);
            string product=Util.Product(id);
            string location=Value(n,DeviceKey,15);
            var port=Regex.Match(location,@"(?i)Port_#\d{1,6}(?:\.Hub_#\d{1,6})?");
            uint status,problem;
            bool ok=CM_Get_DevNode_Status(out status,out problem,n,0)==0;
            if (ok && problem!=0) r.PortError=true;
            pos=seen.Count+1;
            seen[n]=pos;
            r.Path.Add("["+pos+"] "+desc+(product=="" ? "" : "   "+product));
            r.Path.Add("    "+Util.Clean(Value(n,DeviceKey,9))+" / "+Util.Clean(Value(n,DeviceKey,6),40)+
                (port.Success ? " / "+port.Value : "")+" / PnP code "+(ok ? Util.Code(problem) : "unknown"));
            string inf=Value(n,DriverKey,5);
            r.Path.Add("    Driver   "+Util.Clean(Value(n,DriverKey,9))+"   "+
                       Util.Clean(Value(n,DriverKey,3))+"   "+Util.Clean(Value(n,DriverKey,2))+"   "+
                       (Regex.IsMatch(inf,@"(?i)^[\w.-]+\.inf$") ? inf : "INF unknown"));
            if(id.StartsWith(@"PCI\",StringComparison.OrdinalIgnoreCase)) break;
            uint p;
            if(CM_Get_Parent(out p,n,0)!=0) break;
            n=p;
        }
    }
    internal static void Read(Result r) {
        string[] ids=USB();
        if(ids==null) {r.Path.Add("USB inventory unavailable. Retry after the connection settles.");return;}
        var seen=new Dictionary<uint,int>();
        var extra=new HashSet<string>();
        bool missing=false;
        foreach(string id in ids.OrderByDescending(s=>s.Length)) {
            bool line=id.StartsWith(@"USB\VID_0E41&",StringComparison.OrdinalIgnoreCase);
            uint n;
            if(CM_Locate_DevNodeW(out n,id,0)!=0) { if(line) missing=true; continue; }
            string model=Util.Model(id);
            if (model==null && Util.UX(Description(n))) model="UX2 (by device description)";
            if(model==null) {
                if(line) {
                    r.OtherLine=true; extra.Add("Other Line 6 USB product   "+Util.Product(id));
                } else {
                    uint st,pr;
                    if(CM_Get_DevNode_Status(out st,out pr,n,0)==0 && pr!=0)
                        extra.Add("Other USB problem, association unknown   "+Util.Product(id)+"   PnP code "+Util.Code(pr));
                }
                continue;
            }
            r.HasUX=true;
            r.Kind=model;
            if(seen.ContainsKey(n)) continue;
            if(seen.Count==0) {
                r.Path.Add("Follow the route from the UX2 toward the host controller.");
                r.Path.Add("Each driver row lists provider, version, date and INF file.");
            }
            else r.Path.Add("");
            Route(r,n,seen);
        }
        if(!r.HasUX) r.Path.Add("No connected UX2 identified by USB product code or description.");
        if(missing) r.Path.Add("A Line 6 device changed during the scan. Run the check again.");
        foreach(string e in extra.Take(5)) r.Path.Add(e);
        r.UsbRead=!missing;
    }
}

// Windows Core Audio metadata only. No audio client is activated.
// These definitions retain the Windows vtable order. Unused slots are placeholders.
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices {
    [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out IEndpointList list);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IEndpoint device);
}
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEndpointList {
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int Item(uint index,out IEndpoint device);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEndpoint {
    [PreserveSig] int UnusedActivate(ref Guid iid,uint ctx,IntPtr p,out IntPtr obj);
    [PreserveSig] int OpenPropertyStore(uint access,out IStore store);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetState(out uint state);
}
[ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IStore {
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int GetAt(uint i,out Key key);
    [PreserveSig] int GetValue(ref Key key,out Variant value);
}
[StructLayout(LayoutKind.Sequential)]
struct Variant { internal ushort type, r1,r2,r3; internal IntPtr value, data; }

static class AudioInfo {
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant p);
    static string Get(IStore store,string group,uint key) {
        Key k=new Key(group,key);
        Variant v;
        if(store.GetValue(ref k,out v)<0) return "";
        try {
            if(v.type==31 && v.value!=IntPtr.Zero) return Marshal.PtrToStringUni(v.value) ?? "";
            if(v.type==19) return (v.value.ToInt64() & uint.MaxValue).ToString();
            if(v.type==65 && v.data!=IntPtr.Zero) {  // VT_BLOB
                int len=unchecked((int)v.value.ToInt64());
                if(len<16 || len>65536) return "";
                byte[] bytes=new byte[len];
                Marshal.Copy(v.data,bytes,0,len);
                return Format(bytes);
            }
            return "";
        } finally { PropVariantClear(ref v); }
    }
    internal static string Format(byte[] b) {
        if(b==null || b.Length<16) return "";
        int tag=BitConverter.ToUInt16(b,0), ch=BitConverter.ToUInt16(b,2);
        uint hz=BitConverter.ToUInt32(b,4);
        int bits=BitConverter.ToUInt16(b,14),valid=bits;
        if(tag==65534 && b.Length>=40 && BitConverter.ToUInt16(b,16)>=22) {
            valid=BitConverter.ToUInt16(b,18);
            tag=BitConverter.ToUInt16(b,24);
        }
        if(hz==0 || hz>5000000 || ch==0 || ch>256 || bits==0 || bits>256) return "";
        if(valid==0 || valid>bits) valid=bits;
        return hz+" Hz / "+valid+"-bit"+(valid!=bits ? " in "+bits+"-bit" : "")+
             (tag==3 ? " float" : tag==1 ? " PCM" : "")+" / "+ch+" ch";
    }
    static string DefaultId(IDevices devices,int flow,int role) {
        IEndpoint d;
        if(devices.GetDefaultAudioEndpoint(flow,role,out d)<0 || d==null) return "";
        try { string id; return d.GetId(out id)>=0 ? id : ""; }
        finally { Marshal.ReleaseComObject(d); }
    }
    internal static void Read(Result r) {
        IDevices devs=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(
                new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"),true));
        int missed=0;
        try {
            for(int flow=0;flow<2;flow++) {
                string title=flow==0 ? "Playback" : "Input";
                string console=DefaultId(devs,flow,0), music=DefaultId(devs,flow,1);
                IEndpointList list;
                // Active, disabled and unplugged. Do not include historical endpoints.
                if(devs.EnumAudioEndpoints(flow,1|2|8,out list)<0 || list==null) {
                    r.Audio.Add(title+" inventory unavailable."); missed++; continue;
                }
                try {
                    uint count;
                    if(list.GetCount(out count)<0) {missed++;continue;}
                    int found=0;
                    for(uint i=0;i<count;i++) {
                        IEndpoint d;
                        if(list.Item(i,out d)<0 || d==null) {missed++;continue;}
                        try {
                            IStore s;
                            if(d.OpenPropertyStore(0,out s)<0 || s==null) {missed++;continue;}
                            try {
                                string name=Get(s,"a45c254e-df1c-4efd-8020-67d146a850e0",14);
                                string adapter=Get(s,"026e516e-b814-414b-83cd-856d6fef4822",2);
                                if(!Util.Line6(name+" "+adapter)) continue;
                                bool ux=Util.UX(name+" "+adapter);
                                uint state;
                                if(d.GetState(out state)<0) state=0;
                                string id;
                                if(d.GetId(out id)<0) id="";
                                string status=state==1 ? "active" : state==2 ? "disabled" :
                                    state==8 ? "unplugged" : "state unknown";
                                if(ux && state==1) { if(flow==0) r.ActiveOut=true; else r.ActiveIn=true; }
                                string format=Get(s,"f19f064d-082c-4e27-bc73-6882a1bb8e4c",0);
                                string fx=Get(s,"1da5d803-d492-4edd-8c23-e0c0ffee7f0e",5);
                                found++;
                                r.Audio.Add(title+" "+found+"   "+(ux ? "UX2" : "Line 6 (model unknown)")+" / "+status);
                                r.Audio.Add("    Default for Windows   "+IsDefault(id,console)+
                                    "     Multimedia   "+IsDefault(id,music));
                                r.Audio.Add("    Shared mode   "+Util.Clean(format));
                                r.Audio.Add("    System effects flag   "+(fx=="1" ? "disabled" : fx=="0" ? "enabled" : "not exposed"));
                            } finally { Marshal.ReleaseComObject(s); }
                        } catch(Exception) { missed++; }
                        finally {Marshal.ReleaseComObject(d);}
                    }
                    if(found==0) r.Audio.Add(title+"   No matching Line 6 endpoint identified.");
                } finally { Marshal.ReleaseComObject(list); }
            }
        } finally {Marshal.ReleaseComObject(devs);}
        if(missed>0) r.Audio.Add("Some audio properties were unavailable. This section may be incomplete.");
        r.Audio.Add("Shared mode reflects Windows settings. ASIO and ToneDirect can differ.");
        r.AudioRead=missed==0;
    }
    static string IsDefault(string id,string other) {
        if(string.IsNullOrEmpty(id)||string.IsNullOrEmpty(other)) return "unknown";
        return String.Equals(id,other,StringComparison.OrdinalIgnoreCase) ? "yes" : "no";
    }
}

static class Computer {
    [StructLayout(LayoutKind.Sequential)]
    struct Power {internal byte ac,battery,percentage,reserved; internal uint secs,total;}
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power info);
    static string ReadString(string sub,string v) {
        try {
            using (var k=Registry.LocalMachine.OpenSubKey(sub,false))
                if(k!=null) return Util.Clean(Convert.ToString(k.GetValue(v,"",RegistryValueOptions.DoNotExpandEnvironmentNames)));
        } catch(Exception) {}
        return "unknown";
    }
    internal static void Read(Result r) {
        const string bios=@"HARDWARE\DESCRIPTION\System\BIOS";
        const string os=@"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        r.Machine=ReadString(bios,"SystemManufacturer")+" "+ReadString(bios,"SystemProductName");
        r.PC.Add("Model       "+r.Machine);
        r.PC.Add("Processor   "+ReadString(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString"));
        r.PC.Add("BIOS        "+ReadString(bios,"BIOSVersion"));
        int build;
        string nb=ReadString(os,"CurrentBuildNumber");
        string win=Int32.TryParse(nb,out build) && build>=22000 ? "Windows 11" : ReadString(os,"ProductName");
        r.PC.Add("System      "+win+" "+ReadString(os,"DisplayVersion")+"   build "+nb+"."+ReadString(os,"UBR")+
            (Environment.Is64BitOperatingSystem ? "   64-bit" : "   32-bit"));
        Power p;
        r.PC.Add("Power       "+(!GetSystemPowerStatus(out p) ? "unknown" : p.ac==1 ? "plugged in" : p.ac==0 ? "battery" : "unknown"));
    }
    internal static void Software(Result r) {
        var packages=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        RegistryView[] views=Environment.Is64BitOperatingSystem ? new[]{RegistryView.Registry64,RegistryView.Registry32} :
            new[]{RegistryView.Registry32};
        bool complete=true;
        foreach(var v in views) {
            try {
                using(var root=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,v)) {
                    using(var k=root.OpenSubKey(@"SOFTWARE\ASIO",false)) {
                        string[] names=k==null ? new string[0] : k.GetSubKeyNames().Where(Util.Line6).ToArray();
                        r.Other.Add((v==RegistryView.Registry64 ? "64" : "32")+"-bit Line 6 ASIO   "+
                            (names.Any(Util.UX) ? "UX2 registration present" : names.Length>0 ? "Line 6 registration present" : "not found"));
                    }
                    using(var k=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",false)) {
                        if(k==null) continue;
                        foreach(string id in k.GetSubKeyNames()) {
                            try {
                                using(var item=k.OpenSubKey(id,false)) {
                                    if(item==null) continue;
                                    string s=Convert.ToString(item.GetValue("DisplayName","",RegistryValueOptions.DoNotExpandEnvironmentNames));
                                    if(!Regex.IsMatch(s,@"(?i)^(?:Line\s?6 (?:Drivers?|Audio|Central|License Manager|POD Farm|GearBox|Monkey)|POD Farm|GearBox)\b")) continue;
                                    packages.Add(Util.Clean(s)+"   "+Util.Clean(Convert.ToString(item.GetValue("DisplayVersion","")),32));
                                }
                            } catch(Exception) {complete=false;}
                        }
                    }
                }
            } catch(Exception) {complete=false;}
        }
        if(packages.Count==0) r.Other.Add("No matching system-wide software entries found in the readable keys.");
        else r.Other.AddRange(packages);
        if(!complete) r.Other.Add("Some registration details were unavailable.");
        r.Other.Add("Registration alone does not confirm that an ASIO driver works.");
    }
}

static class History {
    internal static bool IsUxEvent(string xml) {
        return Regex.IsMatch(xml ?? "",@"(?i)VID_0E41(?:&amp;|&)PID_(?:4142|4151)(?![a-f\d])|\b(?:line\s?6|pod\s?studio|toneport)\s*UX2\b|\bL6(?:POD|TP)?UX2(?:64|32)?\.sys\b");
    }
    static string Check(string channel,string name) {
        string query="*[System[(Level=1 or Level=2 or Level=3) and TimeCreated[timediff(@SystemTime) <= 604800000]]]";
        int checkedCount=0, matches=0;
        var rows=new List<string>();
        try {
            var q = new EventLogQuery(channel,PathType.LogName,query) {ReverseDirection=true};
            using(var reader=new EventLogReader(q)) {
                while(checkedCount<250) {
                    using(var rec=reader.ReadEvent(TimeSpan.FromSeconds(1))) {
                        if(rec==null) break;
                        checkedCount++;
                        if(!IsUxEvent(rec.ToXml())) continue;
                        matches++;
                        if(matches>4) continue;
                        string src=rec.ProviderName ?? "";
                        if(!Regex.IsMatch(src,@"(?i)^(Microsoft-Windows-[A-Za-z0-9_.-]+|Kernel-PnP|UserPnp|USBHUB3?|USBXHCI|Service Control Manager|L6[A-Za-z0-9_.-]+)$")) src="other provider";
                        rows.Add("    "+(rec.TimeCreated.HasValue ? rec.TimeCreated.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "time unknown")+
                            "   "+src+"   event "+rec.Id);
                    }
                }
            }
            return name+"   "+matches+" matches in "+checkedCount+" entries checked"+
                (rows.Count==0 ? "" : Environment.NewLine+String.Join(Environment.NewLine,rows));
        } catch(Exception ex) {return name+"   "+Util.Status(ex);}
    }
    internal static void Read(Result r) {
        r.Logs.Add("Last 7 days, up to 250 recent critical, error or warning entries per log.");
        r.Logs.Add("Matched by UX2 model, USB product or driver name. Up to 4 shown per log.");
        r.Logs.Add(Check("System","System"));
        r.Logs.Add(Check("Microsoft-Windows-Kernel-PnP/Configuration","Kernel PnP"));
        r.Logs.Add(Check("Microsoft-Windows-CodeIntegrity/Operational","Code Integrity"));
        r.Logs.Add("Missing matches do not rule out an audio problem.");
    }
}

static class Scan {
    // An unavailable driver or log cannot prevent saving other sections.
    internal static async Task<Result> Run() {
        Result r = new Result();
        DateTime started = DateTime.Now;
        var pc=Collect(Computer.Read);
        var usb=Collect(Devices.Read);
        var audio=Collect(AudioInfo.Read);
        var soft=Collect(Computer.Software);
        var logs=Collect(History.Read);
        var all=Task.WhenAll(pc,usb,audio,soft,logs);
        await Task.WhenAny(all,Task.Delay(20000));
        r.When=started;
        if(Copy(pc,r.PC,x=>x.PC)) r.Machine=pc.Result.Machine;
        if(Copy(usb,r.Path,x=>x.Path)) {
            var u=usb.Result;
            r.Kind=u.Kind; r.HasUX=u.HasUX; r.UsbRead=u.UsbRead;
            r.PortError=u.PortError; r.OtherLine=u.OtherLine;
        }
        if(Copy(audio,r.Audio,x=>x.Audio)) {
            r.ActiveOut=audio.Result.ActiveOut; r.ActiveIn=audio.Result.ActiveIn; r.AudioRead=audio.Result.AudioRead;
        }
        Copy(soft,r.Other,x=>x.Other);
        Copy(logs,r.Logs,x=>x.Logs);
        return r;
    }
    static Task<Result> Collect(Action<Result> read) {
        return Task.Run(()=>{var section=new Result(); read(section); return section;});
    }
    static bool Copy(Task<Result> job,List<string> target,Func<Result,List<string>> pick) {
        if(job.Status==TaskStatus.RanToCompletion) {
            target.AddRange(pick(job.Result)); return true;
        }
        target.Add(job.IsFaulted ? Util.Status(job.Exception.GetBaseException()) : "Unavailable (20 second timeout)");
        return false;
    }
}

sealed class Window : Form {
    readonly Color ink=Color.FromArgb(24,44,54), teal=Color.FromArgb(0,98,94);
    readonly ComboBox route=new ComboBox(), symptom=new ComboBox();
    readonly Label note=new Label();
    readonly TextBox preview=new TextBox();
    readonly Button again=new Button(), save=new Button();
    readonly string[] routeTags={"unspecified","dock","adapter","cable","other"};
    Result result;
    float ratio;
    int Px(int x) { return (int)Math.Round(ratio*x); }
    void Place(Control c,int x,int y,int w,int h) {
        c.SetBounds(Px(x),Px(y),Px(w),Px(h)); Controls.Add(c);
    }
    Label Caption(string txt,int size,Color color,bool bold,int x,int y,int w,int h) {
        var l=new Label {Text=txt, ForeColor=color,Font=new Font("Segoe UI",size, bold ? FontStyle.Bold : FontStyle.Regular),
            TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
        Place(l,x,y,w,h); return l;
    }
    void MenuBox(ComboBox c,string[] items,string desc,int x,int w) {
        c.AccessibleName=desc; c.DropDownStyle=ComboBoxStyle.DropDownList;
        c.Items.AddRange(items); c.SelectedIndex=0;
        Place(c,x,128,w,30); c.SelectedIndexChanged+=(s,e)=>RefreshText();
    }
    void ActionButton(Button b,string name,int start,int width,bool primary) {
        b.Text=name; b.UseVisualStyleBackColor=false;
        b.BackColor=primary ? teal : Color.White;
        b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderColor=teal;
        b.Font=new Font("Segoe UI",10,FontStyle.Bold); b.ForeColor=primary ? Color.White : teal;
        b.Cursor=Cursors.Hand; b.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        Place(b,start,510,width,38);
    }
    internal Window() {
        Text="UX2 Check"; StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        Font=new Font("Segoe UI",10);
        using(var g=CreateGraphics()) ratio=g.DpiX/96f;
        BackColor=Color.FromArgb(245,248,248); ForeColor=ink;
        ClientSize=new Size(Px(714),Px(566));
        var frameHeight=Height-ClientSize.Height;
        Caption("UX2 Check",21,ink,true,20,10,320,45);
        Caption("LOCAL   /   READ ONLY",9,teal,true,534,15,174,33);
        Caption("Keep headphones unplugged. This check never plays or records audio.",11,ink,false,22,54,680,31);
        Caption("USB connection",10,ink,true,22,97,308,26);
        Caption("What you heard earlier",10,ink,true,353,97,333,26);
        MenuBox(route,new[]{"Not sure","Dock or USB hub","USB adapter, no dock","Direct cable, no adapter","Other connection"},"USB connection",24,308);
        MenuBox(symptom,new[]{"Not sure / no test","Loud noise, timing unclear","Noise even when idle","Noise only during playback","Noise only in guitar software","Clear sound","Silence"},"Earlier symptom",355,335);
        note.ForeColor=teal; note.Font=new Font("Segoe UI",10,FontStyle.Bold);
        note.TextAlign=ContentAlignment.MiddleLeft; Place(note,21,165,672,34);
        note.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        preview.Multiline=true; preview.ReadOnly=true; preview.ScrollBars=ScrollBars.Vertical;
        preview.WordWrap=true; preview.BackColor=Color.White; preview.ForeColor=ink;
        preview.Font=new Font("Consolas",10); preview.BorderStyle=BorderStyle.FixedSingle;
        preview.AccessibleName="Report preview"; preview.MaxLength=0;
        Place(preview,24,203,666,289);
        preview.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom;
        var help=Caption("Review the text before sharing. Nothing is sent.",9,ink,false,22,510,360,38);
        help.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
        ActionButton(again,"Check again",393,126,false);
        ActionButton(save,"Save report...",531,159,true);
        MinimumSize=new Size(Width,Px(380)+frameHeight);
        Height=Math.Min(Height,Screen.FromControl(this).WorkingArea.Height-Px(14));
        save.Enabled=again.Enabled=false;
        again.Click+=async (s,e)=>await Start();
        save.Click+=(s,e)=>SaveReport();
        Shown+=async (s,e)=>await Start();
    }
    async Task Start() {
        result=null; save.Enabled=again.Enabled=false;
        note.Text="Reading this computer. This can take up to 20 seconds.";
        preview.Text="You can select the connection and earlier symptom above.\r\nNo need to reproduce the noise.";
        try {
            var snapshot=await Scan.Run();
            if(IsDisposed || Disposing) return;
            result=snapshot; save.Enabled=true; RefreshText();
        } catch(Exception ex) {
            if(!IsDisposed) {note.Text="Could not finish the check.";preview.Text=Util.Status(ex);}
        } finally {if(!IsDisposed) again.Enabled=true;}
    }
    void RefreshText() {
        if(result==null) return;
        note.Text=result.Finding();
        preview.Text=result.Report(route.Text,symptom.Text);
        preview.SelectionStart=0; preview.SelectionLength=0; preview.ScrollToCaret();
    }
    void SaveReport() {
        if(result==null) return;
        string machine=Regex.IsMatch(result.Machine,@"(?i)\bXPS\s*15\s*9500\b") ? "XPS9500" : "PC";
        using(var dlg=new SaveFileDialog()) {
            dlg.Title="Save UX2 report"; dlg.Filter="Text report (*.txt)|*.txt";
            dlg.DefaultExt="txt"; dlg.AddExtension=true; dlg.RestoreDirectory=true;
            dlg.OverwritePrompt=true;
            dlg.FileName="UX2-"+machine+"-"+routeTags[route.SelectedIndex]+"-"+result.When.ToString("yyyyMMdd-HHmmss")+".txt";
            if(dlg.ShowDialog(this)!=DialogResult.OK) return;
            try {
                if(!dlg.FileName.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)) {
                    note.Text="Please use a file name ending in .txt.";return;
                }
                File.WriteAllText(dlg.FileName,preview.Text,new UTF8Encoding(true));
                note.Text="Saved "+Path.GetFileName(dlg.FileName);
            } catch(Exception) { note.Text="Could not save. Choose a different folder or file name."; }
        }
    }
}

static class Program {
    [STAThread] static void Main() {
        if(Environment.OSVersion.Platform!=PlatformID.Win32NT) return;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Window());
    }
}
}

