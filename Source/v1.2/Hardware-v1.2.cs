using System;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Reflection;
[assembly:AssemblyTitle("PowerSwitch")]
[assembly:AssemblyProduct("PowerSwitch")]
[assembly:AssemblyDescription("电源计划切换器")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyFileVersion("1.2.0.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace PowerSwitch {
class Plans {
    internal static readonly Guid Eco=new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"), Fast=new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61");
    const string P="powrprof.dll";
    [DllImport(P)]static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr guid);
    [DllImport(P)]static extern uint PowerSetActiveScheme(IntPtr root,ref Guid guid);
    [DllImport(P)]static extern uint PowerReadFriendlyName(IntPtr root,ref Guid guid, IntPtr g,IntPtr s,byte[] buffer,ref uint size);
    [DllImport(P)]static extern uint PowerReadACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid key,out uint value);
    [DllImport(P)]static extern uint PowerWriteACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid key,uint value);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr ptr);
    static void Check(uint err){if(err!=0)throw new Exception(new Win32Exception((int)err).Message+" ("+err+")");}
    public virtual Guid Active(){
        IntPtr p;Check(PowerGetActiveScheme(IntPtr.Zero,out p));
        try{return (Guid)Marshal.PtrToStructure(p,typeof(Guid));}finally{LocalFree(p);}
    }
    public virtual string Name(Guid id){
        uint size=0;IntPtr z=IntPtr.Zero;
        uint e=PowerReadFriendlyName(z,ref id,z,z,null,ref size);
        if((e!=0&&e!=234)||size<2||size>65536)return null;
        var buf=new byte[size];if(PowerReadFriendlyName(z,ref id,z,z,buf,ref size)!=0)return null;
        return Encoding.Unicode.GetString(buf).TrimEnd('\0');
    }
    internal virtual void Activate(Guid id){Check(PowerSetActiveScheme(IntPtr.Zero,ref id));}
    public void Switch(Guid id){
        if((id!=Eco&&id!=Fast)||Name(id)==null)throw new Exception("目标计划不可用，请刷新。");
        if(Active()!=id)Activate(id);
        if(Active()!=id)throw new Exception("未能确认切换，请检查其他电源管理软件。");
    }
    const string cpu="54533251-82be-4824-96c1-47b60b740d00";
    static readonly Guid[] groups=new[]{"7516b95f-f776-4464-8c53-06167f40cc99","238c9fa8-0aad-41ed-83f4-97be242c8f20","0012ee47-9041-4b5d-9b77-535fba8b1442","501a4d13-42af-4429-9fd1-a8218c268e20",cpu,cpu,cpu,cpu,cpu,cpu,cpu}.Select(s=>new Guid(s)).ToArray();
    static readonly Guid[] keys=new[]{
    "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e","29f6c1db-86da-48c5-9fdb-f2b67b1f44da","6738e2c4-e8a5-4a42-b16a-e040e769756e","ee12f906-d277-404b-b6da-e5fa1a576df5",
    "893dee8e-2bef-41e0-89c6-b55d0929964c","bc5038f7-23e0-4960-96da-33abaf5935ec","893dee8e-2bef-41e0-89c6-b55d0929964d","bc5038f7-23e0-4960-96da-33abaf5935ed",
    "36687f9e-e3a5-4dbf-b1dc-15eb381c6863","36687f9e-e3a5-4dbf-b1dc-15eb381c6864","be337238-0d82-4146-a960-4f3749d470c7"}.Select(s=>new Guid(s)).ToArray();
    public virtual uint? Read(Guid id,int i){uint v;return PowerReadACValueIndex(IntPtr.Zero,ref id,ref groups[i],ref keys[i],out v)==0?(uint?)v:null;}
    internal virtual void Write(Guid id,int i,uint v){Check(PowerWriteACValueIndex(IntPtr.Zero,ref id,ref groups[i],ref keys[i],v));}
    public uint?[] Snapshot(Guid id)=>Enumerable.Range(0,keys.Length).Select(i=>Read(id,i)).ToArray();
    public static readonly string[] Fields={"关闭显示器","计算机睡眠","关闭硬盘","PCIe 链路节能","类别 0 最小值","类别 0 最大值","类别 1 最小值","类别 1 最大值","能效偏好 0","能效偏好 1","处理器睿频"};
    public void Save(Guid id,Guid active,uint?[] original,uint?[] next){
        if((id!=Eco&&id!=Fast)||Name(id)==null)throw new Exception("找不到此计划。");
        if(Active()!=active||!Snapshot(id).SequenceEqual(original))throw new Exception("系统设置已变化，请关闭并重新打开编辑窗口。");
        var changed=Enumerable.Range(0,keys.Length).Where(i=>original[i]!=next[i]).ToList();
        if(changed.Count==0)return;
        foreach(int i in changed)if(!original[i].HasValue||!next[i].HasValue||next[i]>(i<3?uint.MaxValue:i==3?2u:i==10?6u:100u))throw new Exception(Fields[i]+" 超出范围。");
        foreach(int i in new[]{4,6}){
            if(next[i]>next[i+1])throw new Exception("处理器最小值不能超过最大值。");
            if(next[i]>original[i+1]&&changed.Remove(i+1))changed.Insert(0,i+1);
        }
        var done=new Stack<int>();
        try{
            foreach(int i in changed){
                if(Active()!=active||Read(id,i)!=original[i])throw new Exception("设置已被其他程序改动。");
                Write(id,i,next[i].Value);done.Push(i);
                if(Read(id,i)!=next[i])throw new Exception(Fields[i]+" 写入核对失败。");
            }
            if(Active()!=active)throw new Exception("正在使用的计划已变化。");
            if(id==active)Activate(id);
            if(Active()!=active||changed.Any(i=>Read(id,i)!=next[i]))throw new Exception("应用后核对失败。");
        }catch(Exception ex){
            var missed=new List<string>();
            foreach(int k in done)try{
                uint? value=Read(id,k);
                if(value==next[k])Write(id,k,original[k].Value);
                if(Read(id,k)!=original[k])missed.Add(Fields[k]);
            }catch{missed.Add(Fields[k]);}
            try{if(done.Count>0&&active==id&&Active()==id)Activate(id);}catch{missed.Add("重新应用");}
            throw new Exception(ex.Message+(missed.Count>0?"\n未能恢复："+string.Join("、",missed):done.Count>0?"\n已撤销本次写入。":""));
        }
    }
}
class GpuData {
    public uint Min,Max,Default,Limit,Enforced;
    public uint? Power;
    public string Id,Name;
    public bool CanSet;
    public static readonly uint[] Quick={200000,380000,450000};
    public static readonly string[] Labels={"50%","100%","MAX"};
    public bool Allows(uint n)=>n>=Min&&n<=Max&&n>0;
    public static string W(uint n)=>(n/1000m).ToString("0.###",CultureInfo.InvariantCulture)+" W";
    public static uint Parse(string s){
        decimal d;
        if(!decimal.TryParse(s.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out d)||d<=0||d>4294967m||d*1000!=decimal.Truncate(d*1000))throw new Exception("请输入有效瓦数，最多三位小数。");
        return (uint)(d*1000);
    }
}
class Nvidia:IDisposable {
    const string D="nvml.dll";
    [DllImport(D)]static extern int nvmlInit_v2();
    [DllImport(D)]static extern int nvmlShutdown();
    [DllImport(D)]static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
    [DllImport(D)]static extern int nvmlDeviceGetUUID(IntPtr d,StringBuilder b,uint n);
    [DllImport(D)]static extern int nvmlDeviceGetName(IntPtr d,StringBuilder b,uint n);
    [DllImport(D)]static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr d,out uint min,out uint max);
    [DllImport(D)]static extern int nvmlDeviceGetPowerManagementLimit(IntPtr d,out uint v);
    [DllImport(D)]static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr d,out uint v);
    [DllImport(D)]static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d,out uint v);
    [DllImport(D)]static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint v);
    [DllImport(D)]static extern int nvmlDeviceSetPowerManagementLimit(IntPtr d,uint v);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Ansi)]static extern IntPtr GetProcAddress(IntPtr mod,string name);
    bool initialized;
    IntPtr dev;
    static void Ok(int r){if(r!=0)throw new Exception("NVML 错误 "+r);}
    public virtual GpuData Read(){
        if(!initialized){Ok(nvmlInit_v2());initialized=true;}
        Ok(nvmlDeviceGetHandleByIndex_v2(0,out dev));
        var s=new GpuData();var buf=new StringBuilder(128);
        Ok(nvmlDeviceGetUUID(dev,buf,128));s.Id=buf.ToString();buf.Clear();
        Ok(nvmlDeviceGetName(dev,buf,128));s.Name=buf.ToString().Replace("NVIDIA GeForce ","");
        Ok(nvmlDeviceGetPowerManagementLimitConstraints(dev,out s.Min,out s.Max));
        Ok(nvmlDeviceGetPowerManagementLimit(dev,out s.Limit));
        Ok(nvmlDeviceGetPowerManagementDefaultLimit(dev,out s.Default));
        Ok(nvmlDeviceGetEnforcedPowerLimit(dev,out s.Enforced));
        uint p;if(nvmlDeviceGetPowerUsage(dev,out p)==0)s.Power=p;
        s.CanSet=GetProcAddress(GetModuleHandle(D),"nvmlDeviceSetPowerManagementLimit")!=IntPtr.Zero;
        return s;
    }
    internal virtual int Set(uint n)=>nvmlDeviceSetPowerManagementLimit(dev,n);
    public int Apply(string id,uint expected,uint target){
        var g=Read();
        if(g.Id!=id||g.Limit!=expected)return 71;
        if(!g.Allows(target)||!g.CanSet)return 72;
        if(g.Limit==target&&g.Enforced==target)return 0;
        int result=Set(target);if(result!=0)return 1000+result;
        for(int i=0;i<6;i++){
            Thread.Sleep(140);var q=Read();
            if(q.Id!=id)return 73;
            if(q.Limit==target&&q.Enforced==target)return 0;
        }
        return 73;
    }
    public void Dispose(){if(initialized){nvmlShutdown();initialized=false;}}
}
}

