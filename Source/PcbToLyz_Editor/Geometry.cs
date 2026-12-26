// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GerberToLyz
{
    // All internal geometry uses millimetres, Cartesian Y-up.
    public struct Pt
    {
        public double X, Y;
        public Pt(double x, double y) { X = x; Y = y; }
        public static Pt operator +(Pt a, Pt b) { return new Pt(a.X + b.X, a.Y + b.Y); }
        public static Pt operator -(Pt a, Pt b) { return new Pt(a.X - b.X, a.Y - b.Y); }
        public static Pt operator *(Pt a, double s) { return new Pt(a.X * s, a.Y * s); }
        public double Length { get { return Math.Sqrt(X * X + Y * Y); } }
        public static double Cross(Pt a, Pt b) { return a.X * b.Y - a.Y * b.X; }
    }
    public class CutPath
    {
        public List<Pt> Points = new List<Pt>();
        public bool Drill;
        public bool Slot;
        public int Depth;
        public double Diameter;
        public bool NativeCircle; // Editor-native circle, independent of drill classification.
        public Pt NativeCenter;
        public CutPath() { }
        public CutPath(IEnumerable<Pt> pts) { Points.AddRange(pts); }
    }
    public class Bounds
    {
        public double MinX = double.PositiveInfinity, MinY = double.PositiveInfinity;
        public double MaxX = double.NegativeInfinity, MaxY = double.NegativeInfinity;
        public double Width { get { return MaxX - MinX; } }
        public double Height { get { return MaxY - MinY; } }
        public Pt Center { get { return new Pt((MinX + MaxX) / 2, (MinY + MaxY) / 2); } }
        public void Add(Pt p)
        {
            MinX = Math.Min(MinX, p.X); MaxX = Math.Max(MaxX, p.X);
            MinY = Math.Min(MinY, p.Y); MaxY = Math.Max(MaxY, p.Y);
        }
        public static Bounds Of(IEnumerable<CutPath> paths)
        {
            Bounds b = new Bounds();
            foreach (CutPath p in paths) foreach (Pt v in p.Points) b.Add(v);
            return b;
        }
    }
    public static class Geometry
    {
        public const double Eps = 0.0000001;
        public static double Distance(Pt a, Pt b) { return (a - b).Length; }
        public static double Area(CutPath p)
        {
            double a = 0;
            for (int i = 1; i < p.Points.Count; i++) a += Pt.Cross(p.Points[i-1], p.Points[i]);
            return a / 2;
        }
        // Insert extrema as well as tolerance-based subdivisions, keeping exact nominal bounds.
        public static List<Pt> Arc(Pt center, double r, double start, double sweep, double tol)
        {
            if (r <= Eps || tol <= 0) throw new FormatException(L.T("円弧半径または近似精度が不正です。"));
            double maxStep = Math.Min(Math.PI / 12, 2 * Math.Acos(Math.Max(-1, Math.Min(1, 1 - tol / r))));
            if (maxStep < Eps) throw new FormatException(L.T("円弧近似精度が細かすぎます。"));
            int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / maxStep));
            if (count > 100000) throw new FormatException(L.T("円弧の分割数が多すぎます。"));
            List<double> t = new List<double>();
            for (int i = 0; i <= count; i++) t.Add((double)i/count);
            double end = start + sweep;
            if (Math.Abs(sweep) > Eps)
                for (int k = (int)Math.Floor(Math.Min(start,end)/(Math.PI/2)); k <= (int)Math.Ceiling(Math.Max(start,end)/(Math.PI/2)); k++)
                {
                    double f = (k*Math.PI/2-start)/sweep;
                    if (f > Eps && f < 1-Eps) t.Add(f);
                }
            t.Sort();
            List<Pt> pts = new List<Pt>();
            foreach (double f in t)
            {
                double a = start + sweep*f;
                Pt p = center + new Pt(Math.Cos(a)*r, Math.Sin(a)*r);
                if (pts.Count == 0 || Distance(pts[pts.Count-1],p)>Eps) pts.Add(p);
            }
            return pts;
        }
        public static double Sweep(Pt s, Pt e, Pt c, bool cw)
        {
            double a = Math.Atan2(s.Y-c.Y,s.X-c.X), b = Math.Atan2(e.Y-c.Y,e.X-c.X);
            double d = b-a;
            if (cw) { while (d >= -Eps) d -= 2*Math.PI; }
            else { while (d <= Eps) d += 2*Math.PI; }
            return d;
        }
        public static List<Pt> GerberArc(Pt s, Pt e, double i, double j, bool cw, bool multi, double tol)
        {
            Pt center = s + new Pt(i,j);
            if (!multi)
            {
                double best = double.PositiveInfinity;
                foreach (int ix in new[] {-1,1}) foreach (int iy in new[] {-1,1})
                {
                    Pt c = s+new Pt(ix*Math.Abs(i),iy*Math.Abs(j));
                    double err = Math.Abs(Distance(s,c)-Distance(e,c));
                    if (Math.Abs(Sweep(s,e,c,cw)) <= Math.PI/2 + 0.001 && err < best) { best=err; center=c; }
                }
                if (double.IsInfinity(best)) throw new FormatException(L.T("G74の円弧中心を決定できません。"));
            }
            double r = Distance(s,center);
            if (Math.Abs(r-Distance(e,center)) > Math.Max(0.005,r*0.00001))
                throw new FormatException(L.T("Gerber円弧の始点・終点半径が一致しません。"));
            List<Pt> pts = Arc(center,r,Math.Atan2(s.Y-center.Y,s.X-center.X),Sweep(s,e,center,cw),tol);
            pts[0]=s; pts[pts.Count-1]=e;
            return pts;
        }
        public static CutPath Circle(Pt c, double diameter, double tol)
        {
            CutPath p = new CutPath(Arc(c,diameter/2,0,2*Math.PI,tol));
            p.Points[p.Points.Count-1]=p.Points[0]; return p;
        }
        public static CutPath Capsule(Pt a, Pt b, double diameter, double tol)
        {
            if (Distance(a,b) < Eps) return Circle(a,diameter,tol);
            double angle = Math.Atan2(b.Y-a.Y,b.X-a.X);
            CutPath p = new CutPath(Arc(b,diameter/2,angle-Math.PI/2,Math.PI,tol));
            p.Points.AddRange(Arc(a,diameter/2,angle+Math.PI/2,Math.PI,tol));
            p.Points.Add(p.Points[0]); return p;
        }
        public static List<CutPath> Join(List<CutPath> segments, double tolerance, List<string> warnings)
        {
            List<CutPath> pending = new List<CutPath>(segments), result = new List<CutPath>();
            int gaps=0; double maxGap=0;
            while (pending.Count>0)
            {
                CutPath p = new CutPath(pending[0].Points); pending.RemoveAt(0);
                while (true)
                {
                    Pt end=p.Points[p.Points.Count-1]; double close=Distance(end,p.Points[0]);
                    if (close<Eps && p.Points.Count>3) { p.Points[p.Points.Count-1]=p.Points[0]; break; }
                    double best=double.PositiveInfinity; int index=-1; bool reverse=false;
                    for (int i=0;i<pending.Count;i++)
                    {
                        List<Pt> q=pending[i].Points;
                        double d=Distance(end,q[0]), dr=Distance(end,q[q.Count-1]);
                        if (d<best) {best=d;index=i;reverse=false;}
                        if (dr<best) {best=dr;index=i;reverse=true;}
                    }
                    if (p.Points.Count>3 && close<=tolerance && close<=best)
                    {
                        if (close>Eps) { gaps++; maxGap=Math.Max(maxGap,close); Pt mid=(p.Points[0]+end)*0.5; p.Points[0]=mid; p.Points[p.Points.Count-1]=mid; }
                        else p.Points[p.Points.Count-1]=p.Points[0];
                        break;
                    }
                    if (index<0 || best>tolerance) throw new FormatException(L.T("PCB外形が閉じていません。終点 (")+end.X.ToString("F3")+", "+end.Y.ToString("F3")+L.T(") mm。外形データまたは接続許容値を確認してください。"));
                    List<Pt> next=new List<Pt>(pending[index].Points); pending.RemoveAt(index);
                    if (reverse) next.Reverse();
                    if (best>Eps) {gaps++;maxGap=Math.Max(maxGap,best);p.Points[p.Points.Count-1]=(end+next[0])*0.5;p.Points.AddRange(next.Skip(1));}
                    else p.Points.AddRange(next.Skip(1));
                }
                if (p.Points.Count<4 || Math.Abs(Area(p))<Eps) throw new FormatException(L.T("面積ゼロの外形です。"));
                result.Add(p);
            }
            if (gaps>0) warnings.Add(string.Format(L.T("外形の隙間 {0} 箇所の端点を中点に合わせました（最大 {1:F3} mm）。加工前に確認してください。"),gaps,maxGap));
            return result;
        }
        public static bool Contains(CutPath p, Pt v)
        {
            bool inside=false;
            for(int i=1;i<p.Points.Count;i++)
            {
                Pt a=p.Points[i-1],b=p.Points[i];
                if ((a.Y>v.Y)!=(b.Y>v.Y) && v.X<(b.X-a.X)*(v.Y-a.Y)/(b.Y-a.Y)+a.X) inside=!inside;
            }
            return inside;
        }
        public static bool Intersects(Pt a, Pt b, Pt c, Pt d)
        {
            // Non-adjacent crossing, including touching and collinear overlap.
            if (Math.Max(a.X,b.X)+Eps<Math.Min(c.X,d.X) || Math.Max(c.X,d.X)+Eps<Math.Min(a.X,b.X) ||
                Math.Max(a.Y,b.Y)+Eps<Math.Min(c.Y,d.Y) || Math.Max(c.Y,d.Y)+Eps<Math.Min(a.Y,b.Y)) return false;
            double x=Pt.Cross(b-a,c-a), y=Pt.Cross(b-a,d-a), z=Pt.Cross(d-c,a-c), w=Pt.Cross(d-c,b-c);
            return ((x<=Eps && y>=-Eps)||(y<=Eps && x>=-Eps)) && ((z<=Eps && w>=-Eps)||(w<=Eps && z>=-Eps));
        }
        public static void Validate(CutPath p)
        {
            int n=p.Points.Count-1;
            if (n<3 || Math.Abs(Area(p))<Eps) throw new FormatException(L.T("輪郭の面積がありません。"));
            if (n>10000) throw new FormatException(L.T("外形の頂点が多すぎます。円弧精度を調整してください。"));
            for (int i=0;i<n;i++)
                for (int j=i+2;j<n;j++)
                    if (!(i==0 && j==n-1) && Intersects(p.Points[i],p.Points[i+1],p.Points[j],p.Points[j+1]))
                        throw new FormatException(L.T("外形または補正後の輪郭が自己交差しています。"));
        }
        // Miter offset of a simple closed polygon; positive moves outward.
        public static CutPath Offset(CutPath p,double distance)
        {
            if (Math.Abs(distance)<Eps) return p;
            double sign=Area(p)>0?1:-1;
            int n=p.Points.Count-1;
            CutPath q=new CutPath(); q.Depth=p.Depth;
            for(int i=0;i<n;i++)
            {
                Pt v=p.Points[i], e=v-p.Points[(i+n-1)%n], f=p.Points[(i+1)%n]-v;
                e=e*(1/e.Length); f=f*(1/f.Length);
                Pt a=new Pt(e.Y,-e.X)*(sign*distance), b=new Pt(f.Y,-f.X)*(sign*distance);
                double cross=Pt.Cross(e,f);
                Pt k;
                if (Math.Abs(cross)<Eps)
                {
                    if (e.X*f.X+e.Y*f.Y<0) throw new FormatException(L.T("折り返し部分は補正できません。"));
                    k=v+a;
                }
                else k=v+a+e*(Pt.Cross(b-a,f)/cross);
                if (Distance(v,k)>Math.Abs(distance)*10) throw new FormatException(L.T("鋭角のカット幅補正量が過大です。補正値を0にして確認してください。"));
                q.Points.Add(k);
            }
            q.Points.Add(q.Points[0]);
            Validate(q);
            if (Area(q)*Area(p)<=0) throw new FormatException(L.T("カット幅補正により輪郭が消滅しました。"));
            return q;
        }
    }
}
