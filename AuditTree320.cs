using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
namespace SteamCardProfitScanner;

// Audit-only. No polling during normal operation and no process command lines or user data.
internal static class AuditTree320
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Entry {
        public uint Size,Usage,Pid;
        public UIntPtr Heap;
        public uint Module,Threads,Parent;
        public int Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Exe;
    }
    [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32.dll",EntryPoint="Process32FirstW",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool First(IntPtr snapshot,ref Entry entry);
    [DllImport("kernel32.dll",EntryPoint="Process32NextW",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool Next(IntPtr snapshot,ref Entry entry);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool CloseHandle(IntPtr handle);
    internal sealed record ProcessRow(int Pid,int Parent,long StartTicks,double CpuSeconds,long WorkingSetBytes,long PrivateBytes,bool WebView);
    internal sealed record Sample(double Seconds,int ProcessCount,int WebViewCount,int Unreadable,int Arrived,int Departed,double? ObservedCpuPercent,long WorkingSetBytes,long PrivateBytes);
    static Dictionary<int,int> Parents()
    {
        var handle=CreateToolhelp32Snapshot(2,0);if(handle==new IntPtr(-1))throw new Win32Exception(Marshal.GetLastWin32Error());
        try{
            var entry=new Entry{Size=(uint)Marshal.SizeOf<Entry>(),Exe=""};var rows=new Dictionary<int,int>();
            if(!First(handle,ref entry))throw new Win32Exception(Marshal.GetLastWin32Error());
            do{if(entry.Pid<=int.MaxValue&&entry.Parent<=int.MaxValue)rows[(int)entry.Pid]=(int)entry.Parent;}while(Next(handle,ref entry));
            int error=Marshal.GetLastWin32Error();if(error!=18)throw new Win32Exception(error);return rows;
        }finally{CloseHandle(handle);}
    }
    internal static (ProcessRow[] Rows,int Unreadable) Capture(int root)
    {
        var parents=Parents();var children=parents.ToLookup(x=>x.Value,x=>x.Key);var seen=new HashSet<int>();var result=new List<ProcessRow>();int unreadable=0;
        void Visit(int pid,int parent,long earliest){
            if(!seen.Add(pid))return;
            try{using var p=Process.GetProcessById(pid);long started=p.StartTime.ToUniversalTime().Ticks;if(started<earliest){unreadable++;return;}
                result.Add(new(pid,parent,started,p.TotalProcessorTime.TotalSeconds,p.WorkingSet64,p.PrivateMemorySize64,p.ProcessName.Equals("msedgewebview2",StringComparison.OrdinalIgnoreCase)));
                foreach(var child in children[pid])if(child!=pid)Visit(child,pid,started);
            }catch(Exception e)when(e is Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException){unreadable++;}
        }
        Visit(root,0,0);if(result.Count==0||result[0].Pid!=root)throw new InvalidOperationException("Audit root process missing");return(result.ToArray(),unreadable);
    }
    // CPU is an observed lower bound: processes that exited between samples cannot be queried.
    // Only matching PID AND creation timestamp contribute. Never use cumulative CPU of a reused PID.
    internal static Sample Measure(double now,ProcessRow[] rows,int unreadable,double before,ProcessRow[]? previous,int processors)
    {
        var old=(previous??Array.Empty<ProcessRow>()).ToDictionary(x=>(x.Pid,x.StartTicks));var current=rows.ToDictionary(x=>(x.Pid,x.StartTicks));
        var matched=rows.Where(x=>old.ContainsKey((x.Pid,x.StartTicks))).ToArray();
        double? cpu=previous==null||now<=before||processors<=0?null:matched.Sum(x=>Math.Max(0,x.CpuSeconds-old[(x.Pid,x.StartTicks)].CpuSeconds))/(now-before)/processors*100;
        return new(now,rows.Length,rows.Count(x=>x.WebView),unreadable,previous==null?0:current.Keys.Count(x=>!old.ContainsKey(x)),old.Keys.Count(x=>!current.ContainsKey(x)),cpu,rows.Sum(x=>x.WorkingSetBytes),rows.Sum(x=>x.PrivateBytes));
    }
    internal static double? Average(IReadOnlyList<Sample> samples)
    {
        if(samples.Count<2)return null;
        double total=0,elapsed=0;
        for(int i=1;i<samples.Count;i++){double dt=samples[i].Seconds-samples[i-1].Seconds;if(dt<=0||samples[i].ObservedCpuPercent is not double cpu)return null;total+=cpu*dt;elapsed+=dt;}
        return elapsed>0?total/elapsed:null;
    }
    internal static void Tests()
    {
        var a=new ProcessRow(1,0,1,2,100,50,false);var b=new ProcessRow(2,1,2,3,200,80,true);
        var initial=Measure(0,new[]{a,b},0,0,null,4);if(initial.ObservedCpuPercent!=null||initial.ProcessCount!=2||initial.WebViewCount!=1||initial.PrivateBytes!=130)throw new Exception("Tree baseline");
        var next=Measure(5,new[]{a with{CpuSeconds=3},b with{CpuSeconds=4}},0,0,new[]{a,b},4);if(next.ObservedCpuPercent!=10||next.Arrived!=0||next.Departed!=0||Average(new[]{initial,next})!=10)throw new Exception("Tree weighted CPU");
        var reused=Measure(5,new[]{a with{CpuSeconds=3},b with{StartTicks=3,CpuSeconds=100}},1,0,new[]{a,b},4);if(reused.ObservedCpuPercent!=5||reused.Arrived!=1||reused.Departed!=1||reused.Unreadable!=1)throw new Exception("PID reuse and incomplete coverage");
    }
}
