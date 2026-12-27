using System.Windows;
using System.Windows.Media.Media3D;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Itachi.Spatial;

internal sealed partial class Avatar
{
    readonly TextBlock _moodText = new() { FontFamily = new FontFamily("Segoe UI Variable Display"),
        FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
    readonly Ellipse _signal = new() { Width = 10, Height = 10, Margin = new Thickness(0, 2, 9, 0) };
    string? _lastMood;
    internal volatile bool Power;
    readonly Ellipse[] glints = [new(),new()];
    void GlowEyes()
    {
        double scale=260/camera.Width;
        for(int i=0;i<2;i++)
        {
            var light=glints[i];
            light.Opacity=iris.Opacity*(1-Math.Clamp(lastBlink,0,1));
            if(light.Opacity==0) continue;
            var m=Matrix3D.Identity;
            m.RotateAt(new Quaternion(roll.Axis,roll.Angle),new Point3D(0,325,0));
            m.RotateAt(new Quaternion(yaw.Axis,yaw.Angle),new Point3D(0,325,0));
            var p=m.Transform(new Point3D(i==0 ? -9 : 9,369,28));
            light.Width=scale*35; light.Height=scale*17;
            Canvas.SetLeft(light,130+(p.X-camera.Position.X)*scale-light.Width/2);
            Canvas.SetTop(light,200+(camera.Position.Y-p.Y)*scale-light.Height/2);
        }
    }
    readonly Canvas aura = new() { Opacity = 0 };
    readonly ScaleTransform pulse = new(1,1,130,335);

    void Energy(double t, bool active)
    {
        double target = active ? 1 : InCockpit ? .55 : 0;
        aura.Opacity = ReducedMotion || Math.Abs(target-aura.Opacity)<.01
            ? target : aura.Opacity+.2*(target-aura.Opacity);
        if (aura.Opacity>0) pulse.ScaleY = ReducedMotion ? 1 : 1+.16*Math.Sin(t*5);
    }

    static SolidColorBrush Paint(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    void MoodLabel(string mood)
    {
        if (_lastMood == mood) return;
        _lastMood = mood;
        var (word, tint) = mood switch
        {
            "listening" => ("Listening", "#82F3D1"),
            "speaking" => ("Talking", "#FEB6DA"),
            "thinking" => ("Thinking...", "#FFE0A4"),
            "happy" => ("Happy", "#FF92BD"),
            "confused" => ("Hmm...", "#FFD898"),
            _ => ("Hinata", "#D0B5FF")
        };
        _signal.Fill = Paint(tint);
        _moodText.Text = word;
    }

    FrameworkElement Portrait(Viewport3D view)
    {
        var canvas = new Canvas { Width = 260, Height = 400 };
        void Put(UIElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            canvas.Children.Add(element);
        }
        void Star(double x, double y, double size, string color)
        {
            var star = new System.Windows.Shapes.Path {
                Data = Geometry.Parse("M10,0 Q11,9 20,10 Q11,11 10,20 Q9,11 0,10 Q9,9 10,0Z"),
                Fill = Paint(color), Stretch = Stretch.Fill, Width = size, Height = size
            };
            Put(star, x, y);
        }
        void Blossom(double x, double y, double r)
        {
            var flower = new Grid { Width = 2*r, Height = 2*r };
            for (int n=0; n<5; n++)
                flower.Children.Add(new Ellipse { Fill = Paint(n%2==0 ? "#FFF1FA" : "#FFDAEB"),
                    Width = r*.83, Height = r*1.1, VerticalAlignment = VerticalAlignment.Top,
                    RenderTransform = new RotateTransform(n*72 + 15, r*.415, r) });
            flower.Children.Add(new Ellipse { Fill=Paint("#FFB881"), Width=r*.59, Height=r*.59 });
            Put(flower,x,y);
        }
        var dusk = new LinearGradientBrush(Color.FromRgb(187,160,255),Color.FromRgb(255,195,219),55);
        Put(new Ellipse { Width=246, Height=246, Fill=dusk, Opacity=.68,
            Stroke=Paint("#FFF4FE"), StrokeThickness=2 },7,43);
        Put(new Ellipse { Width=232, Height=232, Stroke=Paint("#BFFFFFFF"), StrokeThickness=1.3 },14,50);
        Put(new Ellipse { Width=218, Height=24, Fill=new RadialGradientBrush(Color.FromArgb(155,84,53,127),Colors.Transparent) },21,352);
        Star(35,75,22,"#FFF4BF");
        Star(53,61,10,"#FFFFFF");
        Star(207,103,24,"#FFFFFF");
        Star(230,130,9,"#FFEAB9");
        Blossom(181,43,15);
        Blossom(17,143,10);
        view.Width=260; view.Height=400;
        view.Clip = new RectangleGeometry(new Rect(0,0,260,374));
        view.OpacityMask = new LinearGradientBrush(Colors.Black, Colors.Transparent, new Point(0,.87),new Point(0,.955));
        Put(view,0,0);
        aura.RenderTransform = pulse;
        Put(aura,0,0);
        foreach(var glint in glints)
        {
            glint.Fill=new RadialGradientBrush {
                GradientStops={ new GradientStop(Colors.White,0), new GradientStop(Color.FromArgb(195,123,231,255),.33),
                    new GradientStop(Color.FromArgb(0,112,101,255),1) } };
            glint.Opacity=0;
            Put(glint,0,0);
        }
        foreach (double x in new[]{40d,220d})
        {
            var glow = new Ellipse { Width=82,Height=90,Fill=new RadialGradientBrush(
                Color.FromArgb(238,178,250,255),Color.FromArgb(0,80,95,255)) };
            Canvas.SetLeft(glow,x-41); Canvas.SetTop(glow,288); aura.Children.Add(glow);
            var flame = new System.Windows.Shapes.Path {
                Data=Geometry.Parse("M21,78 C-9,71 10,43 1,26 Q14,34 13,46 C28,26 15,23 24,0 Q23,20 36,39 Q42,45 38,56 L46,40 Q48,77 21,78Z"),
                Fill=new LinearGradientBrush(Color.FromArgb(70,92,110,255),Color.FromArgb(200,106,239,255),90),
                Stroke=Paint("#A4D6FBFF"),StrokeThickness=1 };
            Canvas.SetLeft(flame,x-23); Canvas.SetTop(flame,275); aura.Children.Add(flame);
        }
        Blossom(158,46,9);
        Blossom(170,56,6);
        Star(21,247,18,"#FFDFED");
        Star(223,273,16,"#FFF3BC");
        var name = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center, Children = { _signal, _moodText } };
        Put(new Border { Width=150,Height=39,CornerRadius=new CornerRadius(20), Background=Paint("#F12F2347"),
            BorderBrush=Paint("#FFDBF1"), BorderThickness=new Thickness(1.5), Child=name },55,353);
        MoodLabel("idle");
        return new Viewbox { Child=canvas, Stretch=Stretch.Uniform };
    }
}
