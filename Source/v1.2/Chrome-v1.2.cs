using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using static PowerSwitch.GpuData;
namespace PowerSwitch {
partial class MainWindow {
    Border backdrop;
    Grid shell;
    internal Grid popup,dialog;
    internal Action<bool> finishDialog;
    internal Action dismiss;
    internal bool Animations=true;
    internal bool Covered=>dialog!=null||popup!=null;
    string raised=>dark?"#1E2D43":"#FFFFFF";
    string hover=>dark?"#2D4260":"#F0F4FA";
    string selectedColor=>dark?"#284573":"#E5EEFF";
    string rim=>dark?"#425674":"#D2DEEE";
    static DropShadowEffect Shadow(int blur,int depth,double opacity)=>new DropShadowEffect{Color=Color.FromRgb(6,18,40),BlurRadius=blur,ShadowDepth=depth,Direction=270,Opacity=opacity};
    void FloatIn(UIElement e,double delta=0){
        if(!Animations||!SystemParameters.ClientAreaAnimation)return;
        var anim=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(150)){FillBehavior=FillBehavior.Stop};
        e.BeginAnimation(OpacityProperty,anim);
        if(delta!=0){
            var t=new TranslateTransform();e.RenderTransform=t;
            t.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(delta,0,TimeSpan.FromMilliseconds(150)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }
    }
    static System.Windows.Shapes.Path Stroke(string data,string color,double thickness=1.65){
        return new System.Windows.Shapes.Path{Stroke=B(color),StrokeThickness=thickness,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Data=Geometry.Parse(data),VerticalAlignment=V.Center,HorizontalAlignment=H.Center};
    }
    static void Label(DependencyObject el,string s)=>System.Windows.Automation.AutomationProperties.SetName(el,s);
    void SetupWindow(){
        WindowStyle=WindowStyle.None;AllowsTransparency=true;ResizeMode=ResizeMode.CanMinimize;Background=Brushes.Transparent;
        var area=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min(area.Width/600,area.Height/660));
        Width=600*scale;Height=660*scale;
        var root=new Grid{Width=600,Height=660};
        shell=new Grid{Width=556,Height=616,Clip=new RectangleGeometry(new Rect(0,0,556,616),22,22)};
        backdrop=new Border{CornerRadius=new CornerRadius(22),Width=556,Height=616,Effect=Shadow(19,6,.36)};
        root.Children.Add(backdrop);root.Children.Add(shell);
        host=new Grid();host.Children.Add(scroll);shell.Children.Add(host);
        Content=new Viewbox{Child=root,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly};
        Deactivated+=(s,e)=>dismiss?.Invoke();
        PreviewKeyDown+=(s,e)=>{
            if(Covered){
                if(e.Key==Key.Escape){e.Handled=true;if(dialog!=null)finishDialog?.Invoke(false);else dismiss?.Invoke();}
                else if(e.Key==Key.F5)e.Handled=true;
                return;
            }
            if(busy)return;
            if(e.Key==Key.Escape&&page!=0){e.Handled=true;Back();}
            else if(e.Key==Key.F5&&page==0){Refresh(true);e.Handled=true;}
        };
        Closing+=(s,e)=>{
            if(Covered){e.Cancel=true;dismiss?.Invoke();finishDialog?.Invoke(false);return;}
            if(busy){e.Cancel=true;return;}
            if(!dirty)return;
            e.Cancel=true;
            Dispatcher.BeginInvoke(new Action(()=>{
                if(!Covered&&Confirm("放弃尚未保存的修改并退出？")){dirty=false;Close();}
            }));
        };
    }
    Button IconBtn(string shape,string name,Action action,bool danger=false){
        var icon=Stroke(shape,muted);var b=Btn(icon,action,"#00000000",muted,32);
        b.Width=34;b.Padding=new Thickness(0);Label(b,name);
        b.MouseEnter+=(s,e)=>{b.Background=B(danger?"#D33D50":field);icon.Stroke=B(danger?"#FFFFFF":fg);};
        b.MouseLeave+=(s,e)=>{b.Background=Brushes.Transparent;icon.Stroke=B(muted);};
        return b;
    }
    const string Cross="M1,1 L11,11 M11,1 L1,11";
    void WindowControls(Grid bar,int i){
        bar.Background=Brushes.Transparent;
        bar.MouseLeftButtonDown+=(s,e)=>{
            if(e.Handled||busy||Covered||e.ButtonState!=MouseButtonState.Pressed)return;
            var dep=e.OriginalSource as DependencyObject;
            while(dep!=null&&dep!=bar){if(dep is Button)return;dep=VisualTreeHelper.GetParent(dep);}
            if(dep==bar){e.Handled=true;DragMove();}
        };
        var group=Stack(true);group.VerticalAlignment=V.Center;
        group.Children.Add(new Border{Background=B(line),Width=1,Height=19,Margin=new Thickness(16,0,9,0)});
        group.Children.Add(IconBtn("M0,0 L12,0","最小化",()=>WindowState=WindowState.Minimized));
        var close=IconBtn(Cross,"关闭",Close,true);close.Margin=new Thickness(4,0,-2,0);group.Children.Add(close);
        At(bar,group,i);
    }
    void Subhead(string title){
        var r=Row(36,13,0,-1);r.Height=36;
        var b=Btn(Stroke("M1,7 L14,7 M1,7 L7,1 M1,7 L7,13",fg),Back,field,fg,34);Label(b,"返回");At(r,b,0);
        At(r,T(title,19,fg,true),2);WindowControls(r,3);Add(body,r);
    }
    Button Details(Guid id){
        var s=Stack(true);
        var tune=Stroke("M1,4 L17,4 M1,12 L17,12 M6,1.8 L6,6.2 M12,9.8 L12,14.2",muted,1.9);
        tune.Margin=new Thickness(0,0,8,0);s.Children.Add(tune);s.Children.Add(T("详细设置",14,fg,true));
        var b=Btn(s,()=>Edit(id),field,fg,38);Label(b,(id==Plans.Eco?"节能":"卓越性能")+"详细设置");return b;
    }
    Button MakeDropdown(int index,string[] items){
        var b=Btn("",()=>{},field,fg,37);b.Padding=Pad(14,0);b.Tag=orig[index];b.BorderBrush=B(line);
        var label=T("",14,fg,true);var caret=Stroke("M1,1 L5.5,5.5 L10,1",muted);
        caret.RenderTransformOrigin=new Point(.5,.5);
        var inside=Row(0,15);At(inside,label,0);At(inside,caret,1);
        b.Content=inside;b.SizeChanged+=(s,e)=>inside.Width=Math.Max(20,b.ActualWidth-34);
        Action<bool> paint=(open)=>{
            int idx=b.Tag==null?-1:(int)(uint)b.Tag;
            label.Text=idx>=0&&idx<items.Length?items[idx]:b.Tag?.ToString()??"不支持";
            b.BorderBrush=B(open?blue:line);b.BorderThickness=new Thickness(open?1.65:1);
            caret.Stroke=B(open?blue:muted);caret.RenderTransform=new RotateTransform(open?180:0);
        };
        paint(false);
        b.Click+=(s,e)=>{
            if(Covered||busy)return;
            paint(true);OpenList(b,items,()=>paint(false));
        };
        return b;
    }
    void OpenList(Button b,string[] items,Action restore){
        var pt=b.TranslatePoint(new Point(0,0),shell);
        var choices=Stack();double width=b.ActualWidth;
        int cur=b.Tag==null?-1:(int)(uint)b.Tag;
        var buttons=new Button[items.Length];
        int pos=cur>=0&&cur<items.Length?cur:0;
        var layer=new Grid{Background=Brushes.Transparent};popup=layer;
        KeyboardNavigation.SetTabNavigation(layer,KeyboardNavigationMode.Cycle);
        var pop=Box(choices,raised,18,6,6,rim);pop.Width=width;
        var floating=new Grid{HorizontalAlignment=H.Left,VerticalAlignment=V.Top};
        var shadow=Box(null,raised,18);shadow.Effect=Shadow(16,5,dark?.5:.25);
        floating.Children.Add(shadow);floating.Children.Add(pop);
        layer.Children.Add(floating);
        Action done=()=>{
            if(popup!=layer)return;
            popup=null;dismiss=null;shell.Children.Remove(layer);restore();
            if(IsActive)b.Focus();
        };
        dismiss=done;
        layer.MouseDown+=(s,e)=>{if(e.OriginalSource==layer){e.Handled=true;done();}};
        layer.PreviewMouseWheel+=(s,e)=>{e.Handled=true;};
        for(int i=0;i<items.Length;i++){
            int k=i;bool selected=cur==k;
            var r=Row(0,20);r.Width=width-42;
            At(r,T(items[i],14,selected?blue:fg,selected),0);
            if(selected)At(r,Stroke("M0,6 L5,11 L14,1",blue,2.1),1);
            var option=Btn(r,()=>{if(!selected){b.Tag=(uint)k;dirty=true;}done();},selected?selectedColor:raised,selected?blue:fg,38);
            Label(option,items[k]);buttons[k]=option;option.Padding=new Thickness(0);
            option.MouseEnter+=(s,e)=>{if(!selected)option.Background=B(hover);};
            option.MouseLeave+=(s,e)=>{if(!selected)option.Background=B(raised);};
            option.GotKeyboardFocus+=(s,e)=>pos=k;
            Add(choices,option,k==0?0:4);
        }
        layer.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Down||e.Key==Key.Up||e.Key==Key.Home||e.Key==Key.End){
                int count=buttons.Length;
                pos=e.Key==Key.Home?0:e.Key==Key.End?count-1:(pos+count+(e.Key==Key.Down?1:-1))%count;
                buttons[pos].Focus();e.Handled=true;
            }
        };
        double height=items.Length*42+10;
        bool above=pt.Y+b.ActualHeight+height+8>shell.ActualHeight;
        floating.Margin=new Thickness(pt.X,Math.Max(6,above?pt.Y-height-6:pt.Y+b.ActualHeight+6),0,0);
        shell.Children.Add(layer);FloatIn(floating,above?5:-5);buttons[pos].Focus();
    }


    internal void Alert(string s)=>Modal("操作未完成",s,null,true);
    bool Confirm(string s)=>Modal(s.StartsWith("外部")?"重新加载设置？":"放弃本次编辑？",s,s.StartsWith("外部")?"重新加载":s.Contains("退出")?"放弃并退出":"放弃并返回");
    internal virtual bool Approve(GpuData prior,uint target){
        return Modal(target==450000?"应用 MAX 功率上限？":"调整显卡功率上限？",
            prior.Name+" 的驱动默认上限为 "+W(prior.Default)+"。提高上限后，满载时可能增加发热和供电负担。","应用 "+W(target),false,prior.Limit,target);
    }
    internal bool Modal(string title,string message,string action,bool failed=false,uint before=0,uint after=0){
        if(dialog!=null||!IsVisible)return false;
        dismiss?.Invoke();
        var previous=Keyboard.FocusedElement;
        bool accepted=false;
        var loop=new DispatcherFrame();
        var layer=new Grid{Background=B(dark?"#A5030D1C":"#61192941")};
        KeyboardNavigation.SetTabNavigation(layer,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(layer,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(layer,KeyboardNavigationMode.Contained);
        Action<bool> end=ok=>{accepted=ok;loop.Continue=false;};
        var floating=new Grid{Width=432,VerticalAlignment=V.Center,HorizontalAlignment=H.Center};
        var shadow=Box(null,raised,22);shadow.Effect=Shadow(24,8,.40);floating.Children.Add(shadow);
        var p=Stack();var box=Box(p,raised,22,25,21,rim);
        var header=Row(42,14,0,34);
        string warn=failed?(dark?"#FF929B":"#B72140"):warning;
        var icon=Stroke("M1,23 L14,1 L27,23 Z M14,9 L14,14 M14,18 L14,18.5",warn,1.9);
        At(header,Box(icon,failed?(dark?"#542636":"#FFE9EB"):(dark?"#4B3B2A":"#FFF1D7"),13),0);
        header.Height=42;At(header,T(title,19,fg,true),2);
        var xBtn=IconBtn(Cross,"关闭弹窗",()=>end(false),true);
        xBtn.Click+=(s,e)=>end(false);
        At(header,xBtn,3);Add(p,header);
        if(after>0){
            var compare=Row(0,56,0);
            for(int i=0;i<2;i++){
                var col=Stack();col.HorizontalAlignment=i==0?H.Left:H.Center;
                Add(col,T(i==0?"当前上限":"目标上限",13,muted));
                Add(col,T(W(i==0?before:after),23,i==0?fg:blue,true),4);
                At(compare,col,2*i);
            }
            At(compare,Stroke("M0,6 L30,6 M24,0 L30,6 L24,12",muted,1.8),1);
            Add(p,Box(compare,field,14,21,12),18);
        }
        var text=T(message,15,fg);text.TextWrapping=TextWrapping.Wrap;text.TextTrimming=TextTrimming.None;text.LineHeight=24;
        var detail=new ScrollViewer{MaxHeight=204,Content=text,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
        Add(p,detail,16);
        var actions=Row(0,108,11,151);
        var cancel=Btn("取消",()=>{},field,fg,41);
        cancel.Click+=(s,e)=>end(false);
        if(action!=null)At(actions,cancel,1);
        var primary=Btn(action??"知道了",()=>{},blue,accentOn,41);
        primary.Click+=(s,e)=>end(true);At(actions,primary,3);Add(p,actions,21);
        floating.Children.Add(box);layer.Children.Add(floating);
        dialog=layer;finishDialog=end;
        bool enabled=host.IsEnabled;
        try{
            host.IsEnabled=false;shell.Children.Add(layer);FloatIn(layer);FloatIn(floating,6);
            (action==null?primary:cancel).Focus();
            Dispatcher.PushFrame(loop);
        }finally{
            shell.Children.Remove(layer);host.IsEnabled=enabled;dialog=null;finishDialog=null;
            if(IsActive&&previous!=null)Keyboard.Focus(previous);
        }
        return accepted;
    }
}
}


