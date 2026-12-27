global using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace Itachi.Spatial;

// Reader for Hinata's bundled Blender export. Only embedded, tightly packed glTF data.
internal sealed partial class Avatar : Window
{

    readonly List<(MeshGeometry3D mesh, Point3DCollection rest, int[] moving)> faces = [];
    readonly ScaleTransform3D opening = new(1,1,.001,0,0,351.6);
    double lastBlink=-1,lastMouth=-1,lastSmile=-1;
    // Rotate each sleeve progressively about its shoulder. Keep the waist and skirt fixed.
    static Vector3D Relax(Vector3D point, Vector3D v, bool normal)
    {
        var x=Math.Abs(point.X);
        if(x<34 || point.Z<198 || (point.Z<245 && x<70)) return v;
        var side=Math.Sign(point.X);
        double weight=Math.Clamp((x-34)/30,0,1);
        weight=weight*weight*(3-2*weight);
        double a=-side*.602*weight, c=Math.Cos(a), sin=Math.Sin(a);
        double px=normal?0:side*41, pz=normal?0:309;
        return new Vector3D(px+(v.X-px)*c-(v.Z-pz)*sin,v.Y,pz+(v.X-px)*sin+(v.Z-pz)*c);
    }
    public volatile float AnchorX, AnchorY, Diameter;
    public volatile bool InCockpit;
    bool dragged;
    double expressionStrength;
    void Follow()
    {
        if (Diameter<=0 || (dragged && !InCockpit)) return;
        var scale=VisualTreeHelper.GetDpi(this);
        var work=SystemParameters.WorkArea;
        double height=Math.Min(work.Height*.60, Math.Max(145,Diameter/scale.DpiScaleY));
        double width=height*.65;
        double left=Math.Clamp(AnchorX/scale.DpiScaleX-width/2,work.Left,Math.Max(work.Left,work.Right-width));
        double top=Math.Clamp(AnchorY/scale.DpiScaleY-height/2,work.Top,Math.Max(work.Top,work.Bottom-height));
        if(Math.Abs(Height-height)>1) { Width=width; Height=height; }
        if(Math.Abs(Left-left)>1) Left=left;
        if(Math.Abs(Top-top)>1) Top=top;
    }
    // Local deformation in this GLB's object space (Z up, -Y forward).
    void Face(double blink,double mouth,double smile)
    {
        if(!poseDirty && lastBlink==blink && lastMouth==mouth && lastSmile==smile) return;
        poseDirty=false;
        (lastBlink,lastMouth,lastSmile)=(blink,mouth,smile);
        opening.ScaleZ = .001 + mouth;
        foreach(var (mesh,rest,moving) in faces)
        {
            var points=rest.Clone();
            foreach(int i in moving)
            {
                var p=rest[i]; double x=Math.Abs(p.X), z=p.Z;
                double eye=Math.Clamp((10-Math.Abs(x-9))/3,0,1)*Math.Clamp((10-Math.Abs(z-369))/4,0,1);
                double lip=Math.Clamp((9-x)/4,0,1)*Math.Clamp((7-Math.Abs(z-351))/4,0,1);
                double brow=Math.Clamp((4-Math.Abs(z-379))/3,0,1)*Math.Clamp((10-Math.Abs(x-9))/4,0,1);
                p.Z += brow*(smile<0 ? (p.X<0?2.2:-.6)*-smile : smile) + (368.5-z)*blink*eye + lip*(mouth*Math.Clamp((z-351.6)*1.6,-1,1)*.75 + smile*(x-2)*.55);
                points[i]=p;
            }
            if (combat>0 && mesh==body) Strike(points,rest);
            mesh.Positions=points;
        }
    }
    readonly AxisAngleRotation3D roll = new(new Vector3D(0,0,1),0), yaw = new(new Vector3D(0,1,0),0);
    readonly DispatcherTimer timer = new();
    long blink = Environment.TickCount64 + 3400;
    public volatile string Mood = "idle";
    public volatile float Level;
    public volatile bool Conceal;
    public volatile bool Stop;
    long expressionUntil;
    string expression = "";
    public void React(bool happy)
    {
        expression = happy ? "happy" : "confused";
        Interlocked.Exchange(ref expressionUntil, Environment.TickCount64 + 2100);
    }

    public Avatar()
    {
        Title = "Hinata"; Width = 260; Height = 400;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowActivated = false; ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize;
        Left = SystemParameters.WorkArea.Right - Width - 14; Top = SystemParameters.WorkArea.Bottom - Height - 14;
        MouseLeftButtonDown += (_,e) => { if(e.ClickCount==2) { attackAt=Environment.TickCount64; return; } if (!InCockpit && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed) { dragged=true; DragMove(); } };
        MouseRightButtonUp += (_,_) => { dragged=false; Follow(); };
        var model = LoadModel();
        var b = model.Bounds;
        camera = new OrthographicCamera(new Point3D(b.X+b.SizeX/2,273,550),new Vector3D(0,0,-1),new Vector3D(0,1,0),
            182);
        model.Children.Add(new AmbientLight(Color.FromRgb(224,219,228)));
        model.Children.Add(new DirectionalLight(Color.FromRgb(110,102,95),new Vector3D(.45,-.65,-1)));
        Content = Portrait(new Viewport3D { Camera = camera, Children = { new ModelVisual3D { Content = model } } });
        timer.Tick += (_,_) => Tick();
        timer.Interval = TimeSpan.FromMilliseconds(150); timer.Start();
        Closed += (_,_) => Dispatcher.InvokeShutdown();
    }

    internal void Snapshot(bool pose, bool punch=false)
    {
        if (pose) { Power=true; Fight(1000); Fight(punch ? 1930 : 2480); yaw.Angle=punch ? -24 : 24; GlowEyes(); Face(0,.1,-.4); } MoodLabel(pose ? "listening" : "idle"); var view=(FrameworkElement)Content;
        view.Measure(new Size(Width,Height)); view.Arrange(new Rect(0,0,Width,Height)); view.UpdateLayout();
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Width*2,(int)Height*2,192,192,PixelFormats.Pbgra32);
        bitmap.Render(view);
        if (pose && File.Exists("sky.raw"))
        {
            var sky=System.Windows.Media.Imaging.BitmapSource.Create(1280,720,96,96,PixelFormats.Pbgra32,null,File.ReadAllBytes("sky.raw"),5120);
            var scene=new DrawingVisual();
            using(var dc=scene.RenderOpen())
            {
                dc.DrawImage(sky,new Rect(0,0,1280,720));
                dc.DrawImage(bitmap,new Rect(492,132,296,456));
            }
            bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
            bitmap.Render(scene);
        }
        var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream=File.Create(punch ? "punch.png" : pose ? "avatar-pose.png" : "avatar-check.png"); png.Save(stream);
    }

    internal volatile bool ReducedMotion;
    void Tick()
    {
        if (Stop) { Close(); return; }
        if (Conceal) { if (IsVisible) Hide(); timer.Interval = TimeSpan.FromMilliseconds(200); return; }
        if (!IsVisible) Show();
        Follow();
        long t = Environment.TickCount64;
        string state = Mood is "speaking" or "listening" or "thinking" ? Mood :
            t < Interlocked.Read(ref expressionUntil) ? expression : "idle";
        MoodLabel(state);
        var dt = t-blink;
        if (dt > 175) blink = t + Random.Shared.Next(2800,6200);
        double desired=t<Interlocked.Read(ref expressionUntil)?(expression=="happy"?1:-1):
            state switch {"listening"=>.45,"thinking"=>-.4,"speaking"=>.33,_=>.12};
        expressionStrength+=.42*(desired-expressionStrength);
        Fight(t);
        Face(dt is >= 0 and < 175 ? .96*Math.Max(0,1-Math.Abs(dt-85)/85d) : 0,
            state=="speaking" ? Math.Round(Math.Min(1,Level*3),2) : 0,
            Math.Round(expressionStrength,2));
        double phase = t*.001;
        Energy(phase,Power || combat>0 || state=="happy" || InCockpit && state=="speaking");
        aura.Opacity *= 1-combat;
        double tilt = state switch { "confused"=>13, "happy"=>-8, "thinking"=>7, "listening"=>-5, _=>0 };
        double turn = state == "thinking" ? -11 : state == "listening" ? 5 : 0;
        if (!ReducedMotion)
        {
            tilt += state switch {
                "happy" => 4*Math.Sin(phase*7),
                "speaking" => 2*Math.Sin(phase*4)*Math.Min(1,Level*4),
                "listening" => Math.Sin(phase*3),
                _ => InCockpit ? .9*Math.Sin(phase*1.6) : 0 };
            if (InCockpit) turn += 3*Math.Sin(phase*1.2);
        }
        double Ease(double a,double b) => ReducedMotion || Math.Abs(a-b)<.05 ? b : a+.23*(b-a);
        roll.Angle=Ease(roll.Angle,tilt*(1-combat));
        yaw.Angle=Ease(yaw.Angle,turn*(1-combat)+combat*24*(rightHit-leftHit));
        GlowEyes();
        timer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(blink-t,30,combat>0 || state=="speaking" || InCockpit || Math.Abs(desired-expressionStrength)>.03 ? 42 : 160));
    }

    Model3DGroup LoadModel()
    {
        using var file = new BinaryReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory,"Hinata.glb")));
        if (file.ReadUInt32()!=0x46546c67 || file.ReadInt32()!=2) throw new InvalidDataException();
        file.ReadInt32(); int len=file.ReadInt32(); file.ReadInt32();
        using var doc=JsonDocument.Parse(file.ReadBytes(len));
        var j=doc.RootElement;
        len=file.ReadInt32(); file.ReadInt32(); var bin=file.ReadBytes(len);
        int Offset(JsonElement a) => (j.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()].TryGetProperty("byteOffset",out var start)?start.GetInt32():0)
            + (a.TryGetProperty("byteOffset",out var n)?n.GetInt32():0);
        Model3DGroup Node(int id)
        {
            var node=j.GetProperty("nodes")[id];
            var group=new Model3DGroup();
            var tr=new Transform3DGroup(); group.Transform=tr;
            if(id==0)
            {
                tr.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1,0,0),-90)));
                tr.Children.Add(new RotateTransform3D(roll,0,325,0));
                tr.Children.Add(new RotateTransform3D(yaw,0,325,0));
            }
            if(node.TryGetProperty("children",out var children)) foreach(var child in children.EnumerateArray()) group.Children.Add(Node(child.GetInt32()));
            if(!node.TryGetProperty("mesh",out var index)) return group;
            foreach(var p in j.GetProperty("meshes")[index.GetInt32()].GetProperty("primitives").EnumerateArray())
            {
                var mesh=new MeshGeometry3D();
                JsonElement Access(JsonElement key)=>j.GetProperty("accessors")[key.GetInt32()];
                foreach(var kind in new[]{"POSITION","NORMAL"})
                {
                    var a=Access(p.GetProperty("attributes").GetProperty(kind)); int start=Offset(a);
                    int count=a.GetProperty("count").GetInt32();
                    for(int i=0;i<count;i++,start+=12)
                    {
                        var vec=new Vector3D(BitConverter.ToSingle(bin,start),BitConverter.ToSingle(bin,start+4),BitConverter.ToSingle(bin,start+8));
                        if(kind=="POSITION") mesh.Positions.Add((Point3D)vec);
                        else
                        {
                            var point=(Vector3D)mesh.Positions[i];
                            if(count>1000) limb.Add(Region(point));
                            mesh.Normals.Add(Relax(point,vec,true));
                            mesh.Positions[i]=(Point3D)Relax(point,point,false);
                        }
                    }
                }
                var ix=Access(p.GetProperty("indices")); int pos=Offset(ix), size=ix.GetProperty("count").GetInt32();
                if(ix.GetProperty("componentType").GetInt32()!=5125) throw new InvalidDataException();
                for(int i=0;i<size;i++) mesh.TriangleIndices.Add(BitConverter.ToInt32(bin,pos+i*4));
                var uv=Access(p.GetProperty("attributes").GetProperty("TEXCOORD_0"));
                int q=Offset(uv);
                for(int i=0;i<mesh.Positions.Count;i++,q+=8)
                    mesh.TextureCoordinates.Add(new Point(BitConverter.ToSingle(bin,q),BitConverter.ToSingle(bin,q+4)+1));
                var image=j.GetProperty("images")[p.GetProperty("material").GetInt32()];
                var view=j.GetProperty("bufferViews")[image.GetProperty("bufferView").GetInt32()];
                using var stream=new MemoryStream(bin,Offset(image),view.GetProperty("byteLength").GetInt32());
                var bitmap=new System.Windows.Media.Imaging.BitmapImage();
                bitmap.BeginInit(); bitmap.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.StreamSource=stream; bitmap.EndInit();
                var brush=new ImageBrush(bitmap){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1)};
                var mat=new DiffuseMaterial(brush); mat.Freeze();
                var rest=mesh.Positions; rest.Freeze();
                var moving=Enumerable.Range(0,rest.Count).Where(i=>(id==3 || mesh.TextureCoordinates[i].Y%1 < .38) && rest[i].Y < -19 && rest[i].Z is >345 and <384 && Math.Abs(rest[i].X)<20).ToArray();
                faces.Add((mesh,rest,moving));
                Material surface=mat;
                if(rest.Count>1000) body=mesh;
                else surface=new MaterialGroup { Children={mat,new EmissiveMaterial(iris)} };
                group.Children.Add(new GeometryModel3D(mesh,surface){BackMaterial=surface});
            }
            return group;
        }
        var root=Node(0);
        var mouth=new MeshGeometry3D();
        mouth.Positions.Add(new Point3D(0,-33.3,351.6));
        for(int i=0;i<=32;i++)
        {
            double angle=i*Math.PI/16;
            mouth.Positions.Add(new Point3D(3.3*Math.Cos(angle),-33.3,351.6+1.5*Math.Sin(angle)));
            if(i>0) { mouth.TriangleIndices.Add(0); mouth.TriangleIndices.Add(i); mouth.TriangleIndices.Add(i+1); }
        }
        var inner=new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(88,40,53)));
        root.Children.Add(new GeometryModel3D(mouth,inner){BackMaterial=inner,Transform=opening});
        return root;
    }
}



