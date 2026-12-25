using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Linq;
using System.Windows.Input;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
namespace PowerSwitch {
class FakePlans:Plans{
    public Guid id=Fast;
    public uint?[] config={0,0,1200,2,1,70,5,75,60,60,2};
    public int fail=-1;
    public int activated=0;
    public override string Name(Guid g)=>g==Eco?"节能":g==Fast?"卓越性能":"平衡";
    public override Guid Active()=>id;
    public override uint? Read(Guid id,int i)=>config[i];
    internal override void Write(Guid id,int i,uint v){if(fail==i)throw new Exception("fail");config[i]=v;}
    internal override void Activate(Guid id){this.id=id;activated++;}
}
class FakeGPU:Nvidia {
    public uint limit=448400;
    public int code=0;
    public override GpuData Read()=>new GpuData{Id="GPU-X",Name="RTX 3080",Min=100000,Max=450000,Limit=limit,Enforced=limit,Default=380000,Power=78100,CanSet=true};
    internal override int Set(uint n){if(code==0)limit=n;return code;}
}
class TestWindow:MainWindow {
    public bool accept=true,cancel=false;
    Dictionary<string,string> kv=new Dictionary<string,string>();
    internal override string Get(string k)=>kv.ContainsKey(k)?kv[k]:null;
    internal override void Put(string k,string v){kv[k]=v;}
    internal override bool Approve(GpuData g,uint n)=>accept;
    internal override Task<int> Elevate(string id,uint old,uint next)=>Task.FromResult(cancel?76:nv.Apply(id,old,next));
    public TestWindow(Plans p,Nvidia n):base(p,n){}
}
class Tests {
    static void Check(bool ok,string t){if(!ok)throw new Exception(t);Console.WriteLine("PASS "+t);}
    static void Picture(Window w,string t){
        w.UpdateLayout();int ww=(int)w.ActualWidth,hh=(int)w.ActualHeight;
        var area=(FrameworkElement)w.Content;
        area.UpdateLayout();var b=new RenderTargetBitmap((int)area.ActualWidth,(int)area.ActualHeight,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(area.RenderSize));dc.DrawRectangle(new VisualBrush(area){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(area.RenderSize)},null,new Rect(area.RenderSize));}
        b.Render(visual);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));
        using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PowerSwitch-v1.2-"+t+".png")))enc.Save(f);
        Console.WriteLine(t+" "+area.RenderSize+" scroll: "+((MainWindow)w).Height);
    }
    static void Click(Button b){ b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b)); }
    static System.Collections.Generic.IEnumerable<Button> All(DependencyObject root){
        if(root is Button)yield return (Button)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        foreach(var b in All(VisualTreeHelper.GetChild(root,i)))yield return b;
    }
    static void ModalTest(MainWindow w,string name){
        var watch=new DispatcherTimer(){Interval=TimeSpan.FromMilliseconds(230)};
        watch.Tick+=(sender,e)=>{
            watch.Stop();
            try{Picture(w,name);}finally{w.finishDialog?.Invoke(false);}
        };watch.Start();
        Check(!w.Modal("应用 MAX 功率上限？","RTX 3080 的驱动默认上限为 380 W。提高上限后，满载时可能增加发热和供电负担。","应用 450 W",false,w.gpu.Limit,450000),"cancel modal "+name);
    }
    [STAThread] public static int Main(){
        try{
            var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var real=new Plans();
            Console.WriteLine(real.Name(real.Active()));
            foreach(var g in new[]{Plans.Fast,Plans.Eco}){
                var values=real.Snapshot(g);Console.WriteLine(string.Join(",",values));
                Check(real.Name(g)!=null&&values.All(v=>v.HasValue),"plan read");
            }
            using(var v=new Nvidia()){var state=v.Read();Console.WriteLine(state.Name+" "+state.Min+" "+state.Max+" "+state.Limit);Check(state.CanSet,"NVML binding");}
            var w=new TestWindow(real,new Nvidia()){ShowInTaskbar=false,ShowActivated=false,Left=-15000,Top=-15000,WindowStartupLocation=WindowStartupLocation.Manual};
            w.Show();w.timer.Stop();w.Animations=false;
            foreach(int th in new[]{1,2}){
                string suffix=th==1?"-light":"-dark";
                w.page=0;w.theme=th;w.Refresh(true);Picture(w,"home"+suffix);
                ModalTest(w,"modal"+suffix);
                w.Edit(Plans.Eco);w.UpdateLayout();Click((Button)w.controls[3]);Picture(w,"menu"+suffix);Check(w.popup!=null,"menu");w.dismiss();
                Click((Button)w.controls[10]);Picture(w,"boost"+suffix);Check(w.popup!=null,"boost");w.dismiss();
                w.page=0;w.Refresh(true);w.GpuPage();Picture(w,"gpu"+suffix);
            }
            w.Close();
            var p=new FakePlans();var n=new FakeGPU();var f=new TestWindow(p,n);
            f.ShowInTaskbar=false;f.ShowActivated=false;f.WindowStartupLocation=WindowStartupLocation.Manual;f.Left=-15000;f.Top=-15000;f.Show();f.timer.Stop();f.Refresh(true);
            foreach(uint x in GpuData.Quick){f.Request(x,false);Check(n.limit==x,"preset "+x);}
            foreach(var lim in new uint[]{200000,448400,450000}){
                n.limit=lim;f.page=0;f.Refresh(true);f.GpuPage();f.UpdateLayout();
                Click(All(f).Single(btn=>btn.Content as string=="恢复默认 380 W"));
                Check(n.limit==380000,"restore 380 from "+lim);
            }
            f.watts.Text="250";f.UpdateLayout();Click(All(f).Single(btn=>btn.Content as string=="恢复默认 380 W"));Check(f.watts.Text=="380","reset input when already at 380");n.limit=448400;f.page=0;f.Refresh(true);
            f.cancel=true;f.Request(200000,false);Check(n.limit==448400,"cancel UAC");f.cancel=false;
            f.accept=false;f.Request(450000,false);Check(n.limit==448400,"cancel max");f.accept=true;
            n.code=3; f.Dispatcher.BeginInvoke(new Action(()=>f.finishDialog?.Invoke(true)),DispatcherPriority.Background);f.Request(200000,false);Check(n.limit==448400,"unsupported");
            Check(n.Apply("GPU-X",448400,451000)==72&&n.Apply("GPU-X",448400,99999)==72,"bounds");
            Check(n.Apply("GPU-X",448401,200000)==71&&n.Apply("GPU-Y",448400,200000)==71,"concurrent change");
            Check(GpuData.Parse("448.4")==448400&&GpuData.Parse("200")==200000,"watts");
            var ss=p.Snapshot(Plans.Eco);var nn=(uint?[])ss.Clone();nn[1]=600;nn[5]=68;
            p.Save(Plans.Eco,Plans.Fast,ss,nn);Check(p.activated==0&&p.config[1]==600,"inactive edit");
            p.Switch(Plans.Eco);Check(p.Active()==Plans.Eco,"switch");p.Save(Plans.Eco,Plans.Eco,nn,ss);Check(p.activated==2,"active apply");
            p.fail=5;try{p.Save(Plans.Eco,Plans.Eco,ss,nn);}catch{}
            Check(p.config.SequenceEqual(ss),"rollback");nn[4]=99;
            try{p.Save(Plans.Eco,Plans.Eco,ss,nn);}catch{}
            Check(p.config.SequenceEqual(ss),"min>max");
            f.Edit(Plans.Eco);f.UpdateLayout();Click((Button)f.controls[3]);f.UpdateLayout();
            Click(All(f.popup).First());
            Check(f.popup==null&&(uint)f.controls[3].Tag==0,"select menu item");
            f.Dispatcher.BeginInvoke(new Action(()=>f.finishDialog?.Invoke(true)),DispatcherPriority.Background);f.Close();
            Console.WriteLine("COMPLETE");return 0;
        }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
    }
}
}





