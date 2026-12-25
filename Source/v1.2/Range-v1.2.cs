using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
namespace PowerSwitch {
partial class MainWindow {
    ControlTemplate RangeStyle(){
        string xaml=@"<ControlTemplate TargetType='Slider' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Grid Background='Transparent'>
<Grid.Resources>
    <ControlTemplate TargetType='RepeatButton' x:Key='bar'><Grid Background='Transparent'><Border VerticalAlignment='Center' Height='5' CornerRadius='2.5' Background='{TemplateBinding Background}'/></Grid></ControlTemplate>
</Grid.Resources>
<Border Background='TRACK' CornerRadius='3' Height='5' VerticalAlignment='Center'/>
<Track Name='PART_Track' IsDirectionReversed='{TemplateBinding IsDirectionReversed}'>
    <Track.DecreaseRepeatButton>
        <RepeatButton Command='{x:Static Slider.DecreaseLarge}' Background='ACCENT' Focusable='False' Template='{StaticResource bar}'/>
    </Track.DecreaseRepeatButton>
    <Track.Thumb>
        <Thumb Width='19' Height='19' Cursor='Hand'>
            <Thumb.Template>
                <ControlTemplate TargetType='Thumb'><Ellipse Fill='BG' StrokeThickness='4' Stroke='ACCENT'/></ControlTemplate>
            </Thumb.Template>
        </Thumb>
    </Track.Thumb>
    <Track.IncreaseRepeatButton>
        <RepeatButton Command='{x:Static Slider.IncreaseLarge}' Background='TRACK' Focusable='False' Template='{StaticResource bar}'/>
    </Track.IncreaseRepeatButton>
</Track>
</Grid></ControlTemplate>";
        return (ControlTemplate)XamlReader.Parse(xaml.Replace("TRACK",line).Replace("ACCENT",blue).Replace("BG",card));
    }
}
}
