using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using System.ComponentModel;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using static PowerSwitch.GpuData;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
namespace PowerSwitch {
static class Start {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int show);
    internal const string Caption="PowerSwitch  ·  电源计划切换器";
    [STAThread] public static int Main(string[] args){
        if(args.Length!=0){
            uint prior,target;
            if(args.Length!=4||args[0]!="--gpu-limit"||!uint.TryParse(args[2],out prior)||!uint.TryParse(args[3],out target))return 70;
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 74;
            try{using(var n=new Nvidia())return n.Apply(args[1],prior,target);}catch{return 75;}
        }
        bool owner;
        using(var mutex=new Mutex(true,@"Local\PowerSwitch_797C5C46_11",out owner)){
            if(!owner){IntPtr h=FindWindow(null,Caption);if(h!=IntPtr.Zero){ShowWindow(h,9);SetForegroundWindow(h);}return 0;}
            try{
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{var w=app.MainWindow as MainWindow;if(w!=null&&w.IsVisible&&!w.Covered){e.Handled=true;w.Alert(e.Exception.GetBaseException().Message);}};
                return app.Run(new MainWindow(new Plans(),new Nvidia()));
            }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"PowerSwitch");return 1;}
        }
    }
}
partial class MainWindow:Window {
    internal Plans plans;
    internal Nvidia nv;
    internal GpuData gpu;
    internal int theme;
    internal int page;
    internal Guid plan;
    internal Guid active;
    Guid editActive;
    string themeKey=@"Software\PowerSwitch\1.1";
    internal const uint RestoreWattsMw=380000;
    uint?[] orig;
    bool dirty,busy,building;
    string[] init=new string[11];
    internal Control[] controls=new Control[11];
    StackPanel body;
    Grid host;
    ScrollViewer scroll;
    TextBlock status,loadTxt,capTxt,usageTxt,gpuStatus;
    internal TextBox watts;
    Slider slider;
    internal DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
    Dictionary<Guid,string> names=new Dictionary<Guid,string>();
    string bg,card,field,fg,muted,line,green,blue,accentOn,tint,warning;
    bool dark;
    string lastKey="";
    string error="";
    static readonly string[] ThemeNames={"跟随系统","浅色","深色"};

    internal virtual string Get(string k){
        try{using(var r=Registry.CurrentUser.OpenSubKey(themeKey))return r?.GetValue(k) as string;}catch{return null;}
    }
    internal virtual void Put(string k,string v){
        using(var r=Registry.CurrentUser.CreateSubKey(themeKey)){if(v==null)r.DeleteValue(k,false);else r.SetValue(k,v);}
    }
    bool SystemDark(){try{return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;}catch{return false;}}
    void Colors(){
        dark=theme==2||(theme==0&&SystemDark());
        bg=dark?"#111A2A":"#F4F7FC";card=dark?"#192539":"#FFFFFF";field=dark?"#25344C":"#EDF2F8";
        fg=dark?"#F2F6FF":"#12243F";muted=dark?"#B3C3DB":"#52667F";line=dark?"#344662":"#DDE5EE";
        blue=dark?"#A7C2FF":"#2B54CB";green=dark?"#67E4BB":"#027454";accentOn=dark?bg:"#FFFFFF";warning=dark?"#FFD182":"#995100";
        backdrop.Background=B(bg);Foreground=B(fg);
    }
    static Brush B(string s){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();return b;}
    static Thickness Pad(double x,double y)=>new Thickness(x,y,x,y);
    static TextBlock T(string s,double size,string color,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=B(color),VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static StackPanel Stack(bool across=false)=>new StackPanel{Orientation=across?Orientation.Horizontal:Orientation.Vertical};
    static Border Box(UIElement child,string color,int radius=10,int px=0,int py=0,string stroke=null){
        var b=new Border{Child=child,CornerRadius=new CornerRadius(radius),Background=B(color),Padding=Pad(px,py)};
        if(stroke!=null){b.BorderBrush=B(stroke);b.BorderThickness=new Thickness(1);}
        return b;
    }
    static Grid Row(params double[] sizes){
        var g=new Grid();
        foreach(var w in sizes)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):w<0?GridLength.Auto:new GridLength(w)});
        return g;
    }
    static void At(Grid row,UIElement e,int index){Grid.SetColumn(e,index);row.Children.Add(e);}
    static void Add(Panel p,FrameworkElement e,double top=0){e.Margin=new Thickness(e.Margin.Left,top,e.Margin.Right,e.Margin.Bottom);p.Children.Add(e);}
    static ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Border x:Name='a' CornerRadius='11' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
<ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/></Border>
<ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'>
<Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='a' Storyboard.TargetProperty='Opacity' To='0.83' Duration='0:0:0.15'/></Storyboard></BeginStoryboard></Trigger.EnterActions>
<Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='a' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.15' FillBehavior='Stop'/></Storyboard></BeginStoryboard></Trigger.ExitActions>
</Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='a' Property='BorderBrush' Value='#829EFC'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='a' Property='Opacity' Value='0.65'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter TargetName='a' Property='Opacity' Value='0.50'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate>");
    Button Btn(object content,Action click,string color=null,string text=null,int height=36,double size=14,string edge=null){
        var b=new Button{Content=content,Template=template,BorderThickness=new Thickness(1),Padding=Pad(7,0),Background=B(color??field),Foreground=B(text??fg),BorderBrush=B(edge??"#00000000"),FontSize=size,FontWeight=FontWeights.SemiBold,Height=height,VerticalAlignment=V.Center,Cursor=Cursors.Hand};
        b.Click+=(s,e)=>{try{if(!busy)click();}catch(Exception ex){Alert(ex.Message);}};
        return b;
    }

    void Info(string s,bool warn=false){if(status==null)return;status.Text=s;status.ToolTip=s;status.Foreground=B(warn?warning:muted);}
    static FrameworkElement Glyph(bool eco,string color,int size){
        string data=eco?"M2,25 C-3,11 11,10 27,2 C31,19 23,32 7,27 L20,13 L4,25 L0,30 Z":"M17,0 L2,18 L13,18 L10,32 L29,11 L17,11 L21,0 Z";
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=B(color),Width=size,Height=size,Stretch=Stretch.Uniform,HorizontalAlignment=H.Center,VerticalAlignment=V.Center};
    }
    public MainWindow(Plans p,Nvidia n){
        plans=p;nv=n;Title=Start.Caption;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Microsoft YaHei UI,Microsoft YaHei,Segoe UI");
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        int.TryParse(Get("Theme"),out theme);if(theme<0||theme>2)theme=0;
        scroll=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        SetupWindow();
        SourceInitialized+=(s,e)=>Colors();
        Loaded+=(s,e)=>{Refresh(true);timer.Start();};
        Activated+=(s,e)=>{if(IsLoaded&&!busy&&!Covered&&page==0)Refresh(false);};
        timer.Tick+=(s,e)=>{if(WindowState!=WindowState.Minimized&&!busy&&!Covered&&IsVisible){if(page==0)Refresh(false);else if(page==2)PollGpu();}};

        Closed+=(s,e)=>{timer.Stop();nv.Dispose();};
    }
    void Begin(int id){
        page=id;dirty=false;building=true;Colors();
        body=Stack();body.Margin=new Thickness(22,16,22,17);scroll.Content=body;scroll.ScrollToTop();
        status=null;loadTxt=null;capTxt=null;usageTxt=null;gpuStatus=null;
    }
    void Back(){
        if(dirty&&!Confirm("放弃本次编辑并返回？"))return;
        page=0;Refresh(true);
    }

    void Foot(string msg){
        var row=Row(0,68);status=T("",12,muted);At(row,status,0);
        var b=Btn("刷新",()=>{if(page==0)Refresh(true);else PollGpu();},bg,blue,30,13);
        At(row,b,1);Add(body,row,8);Info(msg);
    }
    void ReadGpu(){try{gpu=nv.Read();}catch{gpu=null;}}
    internal void Refresh(bool force){
        if(page!=0||busy||Covered)return;
        error="";active=Guid.Empty;names.Clear();
        string sub1="",sub2="";
        try{
            active=plans.Active();
            foreach(var id in new[]{Plans.Eco,Plans.Fast,active}.Distinct())names[id]=plans.Name(id);
            sub1=Timers(Plans.Eco);sub2=Timers(Plans.Fast);
        }catch(Exception ex){error=ex.Message;active=Guid.Empty;}
        ReadGpu();
        string key=active+"|"+sub1+sub2+string.Join("|",names.Values)+error+(gpu==null?"N/A":gpu.Id+"|"+gpu.Limit+"|"+gpu.Enforced+"|"+gpu.CanSet)+"|"+(theme==0&&SystemDark());
        if(!force&&key==lastKey){UpdateReadings();return;}
        lastKey=key;Begin(0);
        var bar=Row(0,-1,-1);
        var brand=Stack(true);var logo=Box(Glyph(false,accentOn,19),blue,10,6,6);logo.VerticalAlignment=V.Center;logo.Margin=new Thickness(0,0,9,0);brand.Children.Add(logo);brand.Children.Add(T("PowerSwitch",19,fg,true));brand.Children.Add(T("   v1.2",13,muted));At(bar,brand,0);
        var modes=Stack(true);
        for(int i=0;i<3;i++){
            int choice=i;
            var btn=Btn(ThemeNames[i],()=>{theme=choice;Refresh(true);try{Put("Theme",theme.ToString());}catch{Info("主题已更改，无法保存偏好。",true);}},theme==i?(dark?"#425778":card):field,theme==i?(dark?fg:blue):muted,30,13);
            btn.Width=i==0?74:52;modes.Children.Add(btn);
        }
        At(bar,Box(modes,field,12,3,3),1);WindowControls(bar,2);Add(body,bar);
        bool eco=active==Plans.Eco,known=eco||active==Plans.Fast;
        string title=active==Guid.Empty?"状态未知":names[active]??active.ToString();
        string color=eco?green:blue;
        tint=known?(eco?(dark?"#153F3B":"#DCF5EB"):(dark?"#203865":"#E1EBFF")):field;
        var banner=Row(83,0);
        var sign=Box(known?Glyph(eco,accentOn,30):T("?",22,accentOn,true),color,30);sign.Width=sign.Height=60;sign.HorizontalAlignment=H.Left;At(banner,sign,0);
        var titles=Stack();Add(titles,T("当前电源计划",14,muted));var name=T(title,28,fg,true);name.ToolTip=title;Add(titles,name,2);At(banner,titles,1);
        var waves=new Grid{Background=B(tint),ClipToBounds=true,Height=108};
        waves.SizeChanged+=(s,e)=>waves.Clip=new RectangleGeometry(new Rect(waves.RenderSize),22,22);var pattern=new Canvas{Width=300,Height=108,HorizontalAlignment=H.Right,Opacity=dark?.18:.16};
        for(int i=0;i<15;i++){
            int j=i*4;
            var path=new System.Windows.Shapes.Path{Stroke=B(color),StrokeThickness=1.2,Data=Geometry.Parse($"M {j},116 C {145+i*5},118 {144+j},{i*8-60} 318,{34+i*5}")};
            pattern.Children.Add(path);
        }
        waves.Children.Add(pattern);banner.Margin=Pad(23,0);banner.VerticalAlignment=V.Center;waves.Children.Add(banner);Add(body,Box(waves,tint,22),16);
        var options=Stack();
        foreach(var id in new[]{Plans.Eco,Plans.Fast}){
            bool isEco=id==Plans.Eco;string c=isEco?green:blue;
            string label=isEco?"节能":"卓越性能";
            bool ok=names.ContainsKey(id)&&names[id]!=null&&active!=Guid.Empty;
            var r=Row(36,0,106,12,133);r.Height=82;
            At(r,Glyph(isEco,c,22),0);
            var caption=Stack();caption.Margin=new Thickness(8,0,5,0);caption.VerticalAlignment=V.Center;
            var nm=T(ok?names[id]:label,17,fg,true);nm.ToolTip=nm.Text;Add(caption,nm);
            var sub=T(ok?(isEco?sub1:sub2):"计划不可用",13,muted);sub.ToolTip=sub.Text;Add(caption,sub,4);
            At(r,caption,1);var edit=Details(id);edit.IsEnabled=ok;At(r,edit,2);
            if(active==id){
                var check=T("✓  使用中",14,c,true);check.HorizontalAlignment=H.Center;At(r,check,4);
            }else{
                var b=Btn("切换到"+label,()=>{try{plans.Switch(id);}finally{Refresh(true);}Info("已确认切换到"+names[id]);},c,accentOn,40,14);b.IsEnabled=ok;At(r,b,4);
            }
            if(!isEco)Add(options,new Border{Height=1,Background=B(line)});
            Add(options,r);
        }
        Add(body,Box(options,card,22,20,0,line),14);
        var section=Stack();var top=Row(0,-1);
        var info=Stack();Add(info,T((gpu?.Name??"NVIDIA")+"  ·  功率上限",16,fg,true));
        loadTxt=T("",14,muted);Add(info,loadTxt,7);At(top,info,0);
        var detail=Btn("手动调节  ›",GpuPage,field,blue,37,14);detail.Width=113;detail.IsEnabled=gpu!=null;At(top,detail,1);
        Add(section,top);Add(section,QuickRow(),19);Add(body,Box(section,card,22,20,19,line),14);
        UpdateReadings();
        var end=Row(-1,0,74);
        At(end,Btn("系统电源选项 ↗",()=>Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,"control.exe"),"powercfg.cpl"){UseShellExecute=false}),bg,muted,33,13),0);
        status=T("",12,muted);status.TextAlignment=TextAlignment.Center;At(end,status,1);At(end,Btn("刷新",()=>Refresh(true),bg,muted,33,13),2);
        Add(body,end,14);
        Info(error.Length>0?error:"功率档位仅调整显卡",error.Length>0);building=false;
    }
    string Timers(Guid id){
        var a=plans.Read(id,0);var b=plans.Read(id,1);
        Func<uint?,string> fmt=q=>!q.HasValue?"未知":q.Value==0?"从不":q.Value%60==0?q.Value/60+" 分":q.Value+" 秒";
        return a==0&&b==0?"从不自动关屏或睡眠":fmt(a)+"关屏 · "+fmt(b)+"睡眠";
    }
    Grid QuickRow(){
        var quick=Row(0,10,0,10,0);
        for(int i=0;i<3;i++){
            uint v=Quick[i];bool selected=gpu!=null&&gpu.Limit==v&&gpu.Enforced==v;
            var face=Stack();
            var lab=T(Labels[i],13,selected?accentOn:muted,true);lab.HorizontalAlignment=H.Center;
            var value=T(W(v),19,selected?accentOn:fg,true);value.HorizontalAlignment=H.Center;
            Add(face,lab);Add(face,value,1);
            var b=Btn(face,()=>Request(v,false),selected?blue:field,selected?accentOn:fg,page==0?68:60,14);
            System.Windows.Automation.AutomationProperties.SetName(b,Labels[i]+" "+W(v));
            b.IsEnabled=gpu!=null&&gpu.CanSet&&gpu.Allows(v);if(selected)b.Cursor=Cursors.Arrow;
            b.ToolTip=i==0?"固定为 200 W，50% 为快捷档名。":"将显卡功率上限设为 "+W(v);
            At(quick,b,i*2);
        }
        return quick;
    }
    void UpdateReadings(){
        if(loadTxt==null)return;
        loadTxt.Text=gpu==null?"无法读取显卡，电源计划仍可独立使用。":"上限 "+W(gpu.Limit)+"    ·    "+(gpu.Limit!=gpu.Enforced?"执行 "+W(gpu.Enforced):"功耗 "+PowerText());
    }
    string PowerText()=>gpu.Power.HasValue?(gpu.Power.Value/1000m).ToString("0.0")+" W":"未知";


    TextBox Input(string text){
        var t=new TextBox{Text=text,FontSize=14,Height=34,Foreground=B(fg),CaretBrush=B(fg),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=Pad(8,2),VerticalContentAlignment=V.Center,MaxLength=12,VerticalAlignment=V.Center};
        t.GotKeyboardFocus+=(s,e)=>t.SelectAll();return t;
    }
    internal void Edit(Guid id){
        editActive=plans.Active();orig=plans.Snapshot(id);
        plan=id;Begin(1);Subhead((plans.Name(id)??"计划")+" · 详细设置");
        var row=Row(0,-1);At(row,T("交流供电 · 时间填 0 表示从不",13,muted),0);
        At(row,T(id==editActive?"使用中，保存后立即应用":"未启用，保存后下次使用",13,id==Plans.Eco?green:blue,true),1);Add(body,row,14);
        var basic=Stack();
        for(int i=0;i<4;i++){
            var r=Row(0,210);At(r,T(Plans.Fields[i]+(i<3?"（分钟）":""),14,fg),0);
            At(r,Field(i),1);Add(basic,r,i==0?0:7);
        }
        Add(body,Box(basic,card,22,21,15,line),12);
        var advanced=Stack();
        var headings=Row(0,108,10,108,10,108);
        At(headings,T("处理器",14,fg,true),0);
        for(int j=0;j<3;j++)At(headings,T(new[]{"最小值 %","最大值 %","能效偏好"}[j],13,muted),1+2*j);
        Add(advanced,headings);
        for(int j=0;j<2;j++){
            var r=Row(0,108,10,108,10,108);At(r,T("类别 "+j,14,fg),0);At(r,Field(4+2*j),1);At(r,Field(5+2*j),3);At(r,Field(8+j),5);Add(advanced,r,8);
        }
        var boost=Row(0,226);At(boost,T("处理器睿频模式",14,fg),0);At(boost,Field(10),1);Add(advanced,boost,10);
        Add(advanced,T("能效偏好 0–100，数值越高越偏向节能。",12,muted),9);
        Add(body,Box(advanced,card,22,21,14,line),12);
        var buttons=Row(-1,0,84,10,140);
        At(buttons,Btn("撤销编辑",()=>{if(plans.Active()!=editActive||!plans.Snapshot(plan).SequenceEqual(orig)){if(!Confirm("外部设置已变化，重新读取并撤销编辑？"))return;}Edit(plan);},bg,blue),0);
        At(buttons,Btn("取消",Back),2);At(buttons,Btn(editActive==id?"保存并应用":"仅保存",Save,id==Plans.Eco?green:blue,accentOn,41),4);Add(body,buttons,15);
        building=false;
    }
    FrameworkElement Field(int i){
        Control el;
        if(i==3||i==10){
            string[] list=i==3?new[]{"关闭","中等节能","最大节能"}:new[]{"禁用","启用","积极","高效启用","高效积极","积极（保证性能）","高效积极（保证性能）"};
            el=MakeDropdown(i,list);
        }else{
            init[i]=orig[i].HasValue?(i<3?(orig[i].Value/60m).ToString("0.######",CultureInfo.InvariantCulture):orig[i].Value.ToString()):"不可用";
            var box=Input(init[i]);box.TextChanged+=(s,e)=>{if(!building)dirty=true;};el=box;
        }
        System.Windows.Automation.AutomationProperties.SetName(el,Plans.Fields[i]);
        controls[i]=el;el.IsEnabled=orig[i].HasValue;if(el is Button)return el;return Box(el,field,11,3,1,line);
    }

    internal void Save(){
        var next=(uint?[])orig.Clone();
        for(int i=0;i<11;i++){
            if(!orig[i].HasValue)continue;
            if(i==3||i==10){next[i]=(uint)controls[i].Tag;continue;}
            string s=((TextBox)controls[i]).Text.Trim();if(s==init[i])continue;
            decimal n;
            if(!decimal.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||n<0||n>(i<3?71582788:100)||(i>=3&&decimal.Truncate(n)!=n))
                throw new Exception("请检查「"+Plans.Fields[i]+"」，"+(i<3?"时间需为非负分钟数。":"请输入 0–100 的整数。"));
            if(i<3&&n>0&&n*60m<0.5m)throw new Exception("时间不能小于 1 秒。");
            next[i]=(uint)decimal.Round(i<3?n*60m:n,0,MidpointRounding.AwayFromZero);
        }
        plans.Save(plan,editActive,orig,next);dirty=false;Back();Info("已核对并保存计划设置。");
    }

    string mw(uint value)=>(value/1000m).ToString("0.###",CultureInfo.InvariantCulture);
    internal void GpuPage(){
        if(gpu==null)return;
        Begin(2);Subhead("显卡功率上限");
        var metrics=Stack();
        Add(metrics,T("NVIDIA  ·  "+gpu.Name,16,fg,true));
        var r=Row(0,0,0);string[] labels={"当前上限","驱动默认值","显卡功耗"};
        for(int i=0;i<3;i++){
            var group=Stack();Add(group,T(labels[i],13,muted));
            var v=T(i==1?W(gpu.Default):"",21,i==0?blue:fg,true);if(i==0)capTxt=v;if(i==2)usageTxt=v;
            Add(group,v,4);At(r,group,i);
        }
        Add(metrics,r,15);Add(body,Box(metrics,card,22,20,17,line),15);
        var panel=Stack();Add(panel,T("快捷应用",14,fg,true));Add(panel,QuickRow(),9);
        Add(panel,T("50% 是固定的 200 W 档位。点击档位后请求写入。",12,muted),8);
        var input=Row(0,104,28);At(input,T("自定义上限",15,fg,true),0);
        watts=Input(mw(gpu.Limit));At(input,Box(watts,field,7,2,1,line),1);At(input,T("  W",14,fg,true),2);Add(panel,input,11);
        slider=new Slider{Minimum=gpu.Min/1000.0,Maximum=gpu.Max/1000.0,Value=gpu.Limit/1000.0,SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true,TickFrequency=1,IsSnapToTickEnabled=true,Height=26,Template=RangeStyle()};
        bool moving=false;
        watts.TextChanged+=(s,e)=>{if(moving)return;moving=true;try{uint v=GpuData.Parse(watts.Text);if(gpu.Allows(v))slider.Value=v/1000.0;}catch{}finally{moving=false;}};
        slider.ValueChanged+=(s,e)=>{if(!moving){moving=true;watts.Text=slider.Value.ToString("0.###",CultureInfo.InvariantCulture);moving=false;}};
        Add(panel,slider,10);var range=Row(0,-1);At(range,T(W(gpu.Min),12,muted),0);At(range,T(W(gpu.Max),12,muted),1);Add(panel,range);
        Add(body,Box(panel,card,22,20,17,line),11);
        var buttons=Row(0,12,0);
        var restore=Btn("恢复默认 380 W",()=>Request(RestoreWattsMw,true),field,fg,41,14);
        restore.IsEnabled=gpu.CanSet&&gpu.Allows(RestoreWattsMw);
        At(buttons,restore,0);
        var apply=Btn("应用上限",()=>Request(GpuData.Parse(watts.Text),false),blue,accentOn,41,14);
        apply.IsEnabled=gpu.CanSet;At(buttons,apply,2);
        Add(body,buttons,12);gpuStatus=T("",12,muted);Add(body,gpuStatus,11);
        Foot("退出不会自动恢复。显卡与 Windows 计划独立。");RenderGpu();building=false;
    }
    void RenderGpu(){
        capTxt.Text=W(gpu.Limit);usageTxt.Text=PowerText();
        gpuStatus.Text=!gpu.CanSet?"当前驱动未提供写入接口。":"实际执行上限 "+W(gpu.Enforced)+"   ·   修改需管理员权限";
        gpuStatus.Foreground=B(gpu.Enforced!=gpu.Limit||!gpu.CanSet?warning:muted);
    }
    void PollGpu(){
        var old=gpu;ReadGpu();
        if(gpu==null||old==null||old.Id!=gpu.Id){Back();Info("显卡状态变化，请重新确认。",true);return;}
        if(old.Limit!=gpu.Limit||old.Enforced!=gpu.Enforced||old.Min!=gpu.Min||old.Max!=gpu.Max){GpuPage();Info("显卡设置已变化，请重新确认。",true);}else RenderGpu();
    }
    internal virtual Task<int> Elevate(string id,uint old,uint target){
        var psi=new ProcessStartInfo(Application.ResourceAssembly.Location,"--gpu-limit "+id+" "+old+" "+target){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
        return Task.Run(()=>{using(var p=Process.Start(psi)){p.WaitForExit();return p.ExitCode;}});
    }

    internal async void Request(uint target,bool restore){
        if(busy||gpu==null||Covered)return;
        if(restore)target=RestoreWattsMw;
        try{
            var prior=nv.Read();
            if(prior.Id!=gpu.Id||prior.Limit!=gpu.Limit){if(page==2)PollGpu();else Refresh(true);Info("显卡设置已变化，请再次选择。",true);return;}
            if(!prior.CanSet||!prior.Allows(target))throw new Exception("驱动允许范围："+W(prior.Min)+" – "+W(prior.Max));
            if(prior.Limit==target&&prior.Enforced==target){if(page==2)watts.Text=mw(target);Info("当前已是 "+W(target));return;}
            if(target>prior.Default&&!Approve(prior,target))return;
            busy=true;host.IsEnabled=false;Info("等待授权和显卡读回…");
            int rc;string note="";bool failed=true;
            try{rc=await Elevate(prior.Id,prior.Limit,target);}
            catch(Win32Exception ex)when(ex.NativeErrorCode==1223){rc=76;}
            catch(Exception ex){rc=77;note=ex.Message;}
            ReadGpu();
            bool matches=gpu!=null&&gpu.Id==prior.Id;
            bool applied=matches&&gpu.Limit==target&&gpu.Enforced==target;
            if(rc==0&&applied){failed=false;note=(restore?"已恢复 ":"已验证上限 ")+W(target);}
            else if(rc==76)note="已取消授权，未执行写入。";
            else if(rc==71)note="显卡或上限已变化，操作取消。";
            else if(rc==1003||rc==72)note="驱动不支持此功率设置。";
            else if(rc==1004||rc==74)note="权限不足，无法写入。";
            else if(rc!=77)note="未确认写入，请核对读数。代码 "+rc;

            busy=false;host.IsEnabled=true;
            if(page==2&&gpu!=null)GpuPage();else{page=0;Refresh(true);}
            Info(note,failed);if(failed&&rc!=76)Alert(note);else if(!failed&&status!=null)status.Foreground=B(green);
        }catch(Exception ex){Alert(ex.Message);}finally{busy=false;host.IsEnabled=true;}
    }
}
}







