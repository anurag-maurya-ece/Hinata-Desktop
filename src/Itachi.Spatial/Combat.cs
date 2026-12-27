using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Itachi.Spatial;

internal sealed partial class Avatar
{
    readonly SolidColorBrush iris = new(Color.FromArgb(0,138,225,255));
    readonly List<(double arm,double leg)> limb = [];
    OrthographicCamera camera = null!;
    MeshGeometry3D body = null!;
    long attackAt=-10000;
    double combat, leftHit, rightHit;
    bool wasPowered, wasOpen, poseDirty;

    static double Blend(double value)
    {
        double v=Math.Clamp(value,0,1);
        return v*v*(3-2*v);
    }

    // Classify the original spread sleeves before relaxing them beside the hips.
    static (double,double) Region(Vector3D p)
    {
        double x=Math.Abs(p.X);
        double arm=Blend((x-36)/23)*Blend((p.Z-247)/25 + Math.Max(0,x-65)/12)*Blend((p.Z-195)/7);
        double leg=Blend((191-p.Z)/42)*Blend((x-1)/9);
        return (arm,leg);
    }

    void Fight(long now)
    {
        if ((Power && !wasPowered) || (InCockpit && !wasOpen)) attackAt=now;
        wasPowered=Power; wasOpen=InCockpit;
        double t=(now-attackAt)*.001;
        double Beat(double center,double span) => Blend(1-Math.Abs(t-center)/span);
        double mix=ReducedMotion ? 0 : Blend(t/.55)*Blend((2.58-t)/.68);
        iris.Opacity=Power || mix>0 ? 1 : 0;
        iris.Color=Power || mix>0 ? Color.FromRgb(140,229,255) : Colors.Transparent;
        if (mix==0 && combat==0) return;
        combat=mix; poseDirty=true;
        leftHit=Beat(.93,.34); rightHit=Beat(1.48,.36);
        camera.Width=182+157*mix;
        camera.Position=new Point3D(camera.Position.X,273-53*mix,550);
    }

    void Strike(Point3DCollection points, Point3DCollection rest)
    {
        for(int i=0;i<rest.Count;i++)
        {
            var p=rest[i];
            var (arm,leg)=limb[i];
            double side=Math.Sign(p.X);
            if (arm>0)
            {
                double hit=side<0 ? leftHit : rightHit;
                double weight=combat*arm;
                double bend=Blend((269-p.Z)/36);
                double elbow=weight*bend*(1.90-1.78*hit);
                Rotate(ref p,248,elbow);
                Rotate(ref p,309,weight*(.56+hit*1.05));
                double angle=side*weight*(.38*hit-.24*(1-hit));
                double x=p.X-side*47;
                p.X=side*47+x*Math.Cos(angle)-p.Y*Math.Sin(angle);
                p.Y=x*Math.Sin(angle)+p.Y*Math.Cos(angle);
            }
            if (leg>0)
            {
                double angle=side*combat*leg*.09;
                double x=p.X-side*26, z=p.Z-173;
                p.X=side*26+x*Math.Cos(angle)-z*Math.Sin(angle);
                p.Z=173+x*Math.Sin(angle)+z*Math.Cos(angle);
                p.Y-=combat*leg*Blend((172-rest[i].Z)/158)*side*22;
            }
            p.Z-=combat*Blend(rest[i].Z/140)*Blend((335-rest[i].Z)/80)*12;
            points[i]=p;
        }
        static void Rotate(ref Point3D p,double pivot,double angle)
        {
            double z=p.Z-pivot, y=p.Y;
            p.Y=y*Math.Cos(angle)+z*Math.Sin(angle);
            p.Z=pivot+z*Math.Cos(angle)-y*Math.Sin(angle);
        }
    }
}
