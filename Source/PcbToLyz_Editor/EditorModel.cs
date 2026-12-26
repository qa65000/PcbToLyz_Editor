// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace GerberToLyz
{
    // Editor coordinates: mm, X right and Y down, origin at top left of the page.
    public class EditorPath
    {
        public List<Pt> Points = new List<Pt>();
        public bool Hole, Circle;
        public Pt Center;
        public double Diameter;
        public EditorPath() {}
        public EditorPath(IEnumerable<Pt> points) { Points.AddRange(points); }
        public EditorPath Copy()
        {
            return new EditorPath(Points) {Hole=Hole,Circle=Circle,Center=Center,Diameter=Diameter};
        }
        public void AddBounds(Bounds b)
        {
            if(Circle)
            {
                b.Add(new Pt(Center.X-Diameter/2,Center.Y-Diameter/2));
                b.Add(new Pt(Center.X+Diameter/2,Center.Y+Diameter/2));
            }
            else foreach(Pt p in Points)b.Add(p);
        }
    }

    public class EditorItem
    {
        public string Name=L.T("図形");
        public List<EditorPath> Paths = new List<EditorPath>();
        public double X,Y,ScaleX=1,ScaleY=1,Angle;
        public bool MirrorX,MirrorY,Frame,Visible=true;
        public bool RoundedRectangle;
        public double CornerRadius;
        [XmlIgnore] public double BaseWidth {get{return LocalBounds().Width;}}
        [XmlIgnore] public double BaseHeight {get{return LocalBounds().Height;}}
        [XmlIgnore] public double Width {get{return BaseWidth*ScaleX;}}
        [XmlIgnore] public double Height {get{return BaseHeight*ScaleY;}}
        public Bounds LocalBounds()
        {
            Bounds b=new Bounds();foreach(EditorPath p in Paths)p.AddBounds(b);return b;
        }
        // Local paths are centered on the base bounding box. Positive rotation is clockwise.
        public Pt Transform(Pt p)
        {
            double a=Angle*Math.PI/180;
            double x=p.X*ScaleX*(MirrorX?-1:1),y=p.Y*ScaleY*(MirrorY?-1:1);
            return new Pt(X+x*Math.Cos(a)-y*Math.Sin(a),Y+x*Math.Sin(a)+y*Math.Cos(a));
        }
        public EditorPath WorldPath(EditorPath p)
        {
            EditorPath q=new EditorPath {Hole=p.Hole};
            if(p.Circle)
            {
                // Generate display/export geometry from the exact stored circle.
                if(Math.Abs(ScaleX-ScaleY)<1e-9)
                {
                    q.Circle=true;q.Center=Transform(p.Center);q.Diameter=p.Diameter*ScaleX;
                    q.Points=Geometry.Circle(q.Center,q.Diameter,0.01).Points;
                }
                else
                {
                    // Tessellate at final size so scaling does not magnify approximation error.
                    List<Pt> units=Geometry.Circle(new Pt(),p.Diameter*Math.Max(ScaleX,ScaleY),0.01).Points;
                    double s=Math.Max(ScaleX,ScaleY);
                    foreach(Pt v in units)q.Points.Add(Transform(p.Center+v*(1/s)));
                }
            }
            else foreach(Pt v in p.Points)q.Points.Add(Transform(v));
            return q;
        }
        public Bounds WorldBounds()
        {
            Bounds b=new Bounds();
            double a=Angle*Math.PI/180,co=Math.Cos(a),si=Math.Sin(a);
            foreach(EditorPath p in Paths)
            {
                if(p.Circle)
                {
                    Pt c=Transform(p.Center);
                    double r=p.Diameter/2;
                    double rx=r*Math.Sqrt(ScaleX*ScaleX*co*co+ScaleY*ScaleY*si*si);
                    double ry=r*Math.Sqrt(ScaleX*ScaleX*si*si+ScaleY*ScaleY*co*co);
                    b.Add(new Pt(c.X-rx,c.Y-ry));b.Add(new Pt(c.X+rx,c.Y+ry));
                }
                else foreach(Pt v in p.Points)b.Add(Transform(v));
            }
            return b;
        }
        // The page origin is always top-left. This selects the object's position reference.
        public Pt GetReferencePosition(bool topLeft)
        {
            if(!topLeft)return new Pt(X,Y);
            Bounds b=WorldBounds();
            return new Pt(b.MinX,b.MinY);
        }
        public void SetReferencePosition(bool topLeft,Pt target)
        {
            Pt old=GetReferencePosition(topLeft);
            X+=target.X-old.X;Y+=target.Y-old.Y;
        }
        public void ResizeRoundedRectangle(double w,double h,double r)
        {
            if(!EditorDocument.Finite(w)||!EditorDocument.Finite(h)||!EditorDocument.Finite(r)||
                w<0.002||h<0.002||r<0.001||r>Math.Min(w,h)/2+1e-8)
                throw new ArgumentException(L.T("角丸半径 R は 0.001 mm 以上、幅・高さの小さい方の半分以下にしてください。"));
            r=Math.Min(r,Math.Min(w,h)/2);
            double x=-w/2,y=-h/2;
            Pt[] centers={new Pt(x+w-r,y+r),new Pt(x+w-r,y+h-r),new Pt(x+r,y+h-r),new Pt(x+r,y+r)};
            List<Pt> points=new List<Pt>();
            for(int k=0;k<4;k++)
                foreach(Pt p in Geometry.Arc(centers[k],r,(k-1)*Math.PI/2,Math.PI/2,0.01))
                    if(points.Count==0||Geometry.Distance(points[points.Count-1],p)>Geometry.Eps)points.Add(p);
            if(Geometry.Distance(points[points.Count-1],points[0])<=Geometry.Eps)
                points[points.Count-1]=points[0];
            else points.Add(points[0]);
            Paths=new List<EditorPath>{new EditorPath(points)};
            ScaleX=ScaleY=1;RoundedRectangle=true;CornerRadius=r;
        }
        public EditorItem Copy()
        {
            return new EditorItem {Name=Name,Paths=Paths.Select(p=>p.Copy()).ToList(),X=X,Y=Y,
                ScaleX=ScaleX,ScaleY=ScaleY,Angle=Angle,MirrorX=MirrorX,MirrorY=MirrorY,Frame=Frame,Visible=Visible,RoundedRectangle=RoundedRectangle,CornerRadius=CornerRadius};
        }
        public static EditorItem FromPaths(string name,IEnumerable<EditorPath> source)
        {
            EditorItem item=new EditorItem {Name=name,Paths=source.Select(p=>p.Copy()).ToList()};
            if(item.Paths.Count==0)throw new FormatException(L.T("図形がありません。"));
            Bounds b=item.LocalBounds();Pt center=b.Center;
            foreach(EditorPath p in item.Paths)
            {
                for(int i=0;i<p.Points.Count;i++)p.Points[i]=p.Points[i]-center;
                if(p.Circle)p.Center=p.Center-center;
            }
            item.X=center.X;item.Y=center.Y;return item;
        }
        public static EditorItem FromConversion(string name,Conversion c)
        {
            List<EditorPath> paths=new List<EditorPath>();
            foreach(CutPath p in c.Paths)
            {
                EditorPath q=new EditorPath(p.Points.Select(v=>new Pt(v.X,-v.Y)));
                q.Hole=p.Drill;
                if(p.Drill&&!p.Slot)
                {
                    Bounds b=Bounds.Of(new[]{p});q.Circle=true;
                    q.Center=new Pt(b.Center.X,-b.Center.Y);q.Diameter=p.Diameter-c.Kerf;
                }
                paths.Add(q);
            }
            return FromPaths(name,paths);
        }
        public static EditorItem Primitive(string kind,Pt a,Pt b,double radius=2)
        {
            if(kind=="Line")
            {
                if(Geometry.Distance(a,b)<0.001)throw new ArgumentException(L.T("線の長さが短すぎます。"));
                return FromPaths(L.T("直線"),new[]{new EditorPath(new[]{a,b})});
            }
            double x=Math.Min(a.X,b.X),y=Math.Min(a.Y,b.Y),w=Math.Abs(a.X-b.X),h=Math.Abs(a.Y-b.Y);
            if(kind=="Circle")
            {
                double size=Math.Max(w,h);w=h=size;
                x=b.X<a.X?a.X-size:a.X;y=b.Y<a.Y?a.Y-size:a.Y;
            }
            if(w<0.001||h<0.001)throw new ArgumentException(L.T("幅・高さが小さすぎます。"));
            Pt center=new Pt(x+w/2,y+h/2);
            if(kind=="Circle")
            {
                EditorPath path=new EditorPath {Circle=true,Center=center,Diameter=w};
                return FromPaths(L.T("円"),new[]{path});
            }
            if(kind=="Ellipse")
            {
                double diameter=Math.Max(w,h);
                EditorPath path=new EditorPath(Geometry.Circle(new Pt(),diameter,0.01).Points.Select(v=>
                    new Pt(center.X+v.X*w/diameter,center.Y+v.Y*h/diameter)));
                return FromPaths(L.T("楕円"),new[]{path});
            }
            if(kind=="RoundedRectangle")
            {
                EditorItem item=new EditorItem{Name=L.T("角丸四角形"),X=center.X,Y=center.Y};
                item.ResizeRoundedRectangle(w,h,radius);
                return item;
            }
            if(kind!="Rectangle")throw new ArgumentException(L.T("不明な図形"));
            return FromPaths(L.T("四角形"),new[]{new EditorPath(new[]{new Pt(x,y),new Pt(x+w,y),new Pt(x+w,y+h),new Pt(x,y+h),new Pt(x,y)})});
        }
    }

    public class EditorDocument
    {
        public double PageWidth=250,PageHeight=200;
        public List<EditorItem> Items = new List<EditorItem>();
        public bool NativeCircles=true;
        public static string NumberBase(string name)
        {
            name=(name??"").Trim();
            int dash=name.LastIndexOf('-');int number;
            if(dash>0&&int.TryParse(name.Substring(dash+1),NumberStyles.None,CultureInfo.InvariantCulture,out number)&&number>0)
                return name.Substring(0,dash);
            return string.IsNullOrWhiteSpace(name)?L.T("図形"):name;
        }
        public string NextNumberedName(string name,EditorItem except=null)
        {
            string prefix=(name??"").Trim();
            if(prefix.Length==0)prefix=L.T("図形");
            string start=prefix+"-";
            int largest=0;
            HashSet<string> used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(EditorItem item in Items)
            {
                if(item==except||item.Name==null)continue;
                used.Add(item.Name);
                int n;
                if(item.Name.StartsWith(start,StringComparison.OrdinalIgnoreCase)&&
                    int.TryParse(item.Name.Substring(start.Length),NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>largest)
                    largest=n;
            }
            // Use long to avoid overflow if a user supplies an extremely large suffix.
            long next=(long)largest+1;string candidate;
            do{candidate=start+next.ToString(CultureInfo.InvariantCulture);next++;}while(used.Contains(candidate));
            return candidate;
        }
        public string UniqueName(string requested,EditorItem except)
        {
            string name=(requested??"").Trim();
            if(name.Length==0)name=L.T("図形");
            return Items.Any(i=>i!=except&&string.Equals(i.Name,name,StringComparison.OrdinalIgnoreCase))
                ?NextNumberedName(NumberBase(name),except):name;
        }
        public bool EnsureUniqueNames()
        {
            bool changed=false;
            HashSet<string> seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(EditorItem item in Items)
            {
                string original=item.Name;
                string name=(original??"").Trim();
                if(name.Length==0||!seen.Add(name))
                {
                    item.Name=NextNumberedName(NumberBase(name),item);
                    seen.Add(item.Name);changed=true;
                }
                else if(original!=name){item.Name=name;changed=true;}
            }
            return changed;
        }
        public EditorDocument Copy()
        {
            return new EditorDocument {PageWidth=PageWidth,PageHeight=PageHeight,NativeCircles=NativeCircles,Items=Items.Select(p=>p.Copy()).ToList()};
        }
        public List<string> OutOfPage()
        {
            List<string> bad=new List<string>();
            foreach(EditorItem item in Items.Where(v=>v.Visible))
            {
                Bounds b=item.WorldBounds();
                if(b.MinX<-0.00001||b.MinY<-0.00001||b.MaxX>PageWidth+0.00001||b.MaxY>PageHeight+0.00001)bad.Add(item.Name);
            }
            return bad;
        }
        public EditorItem CreateFrame(double inset,bool rounded,double radius)
        {
            if(!Finite(inset)||inset<0||PageWidth-2*inset<0.001||PageHeight-2*inset<0.001)
                throw new ArgumentException(L.T("外枠の余白が大きすぎるか、不正です。"));
            if(rounded&&(!Finite(radius)||radius<0.001||radius>Math.Min(PageWidth-2*inset,PageHeight-2*inset)/2+1e-8))
                throw new ArgumentException(L.T("外枠の角丸半径 R は 0.001 mm 以上、余白を除いた外枠の幅・高さの小さい方の半分以下にしてください。"));
            EditorItem item=EditorItem.Primitive(rounded?"RoundedRectangle":"Rectangle",
                new Pt(inset,inset),new Pt(PageWidth-inset,PageHeight-inset),radius);
            item.Frame=true;
            item.Name=rounded?L.T("作業領域外枠（角丸）"):L.T("作業領域外枠");
            return item;
        }
        public void AddAuto(EditorItem item)
        {
            Bounds b=item.WorldBounds();
            // Auto place without rescaling: start at 5 mm, then to right, then next row.
            double x=5,y=5;
            var existing=Items.Where(i=>!i.Frame&&i.Visible).ToList();
            if(existing.Count>0)
            {
                double right=existing.Max(i=>i.WorldBounds().MaxX);
                if(right+5+b.Width<=PageWidth-5)x=right+5;
                else y=existing.Max(i=>i.WorldBounds().MaxY)+5;
            }
            item.X+=x-b.MinX;item.Y+=y-b.MinY;
            Items.Add(item);
        }
        public Conversion ToConversion()
        {
            Validate();
            var outside=OutOfPage();
            if(outside.Count>0)throw new InvalidOperationException(L.T("作業領域外にある図形: ")+string.Join(", ",outside.ToArray())+L.T("。作業領域内に移動するか作業領域サイズを変更してください。"));
            Conversion c=new Conversion();c.Kerf=0;
            // All paths share the explicitly selected page center. Native circles are
            // emitted from exact transformed center/diameter. Cut frames last.
            foreach(EditorItem item in Items.Where(v=>v.Visible).OrderBy(v=>v.Frame?1:0))
            {
                foreach(EditorPath p in item.Paths.OrderBy(v=>v.Hole?0:1))
                {
                    EditorPath q=item.WorldPath(p);
                    CutPath cut=new CutPath(q.Points.Select(v=>new Pt(v.X,-v.Y)));
                    cut.NativeCircle=q.Circle;cut.NativeCenter=new Pt(q.Center.X,-q.Center.Y);
                    cut.Diameter=q.Diameter;
                    // Native circles need not be drills, and non-uniform scaled holes
                    // become line paths: use a separate native marker, not Drill.
                    c.Paths.Add(cut);
                }
            }
            Bounds fixedPage=new Bounds();fixedPage.Add(new Pt(0,-PageHeight));fixedPage.Add(new Pt(PageWidth,0));
            c.Bounds=fixedPage;c.NominalBounds=fixedPage;return c;
        }
        public byte[] Encode()
        {
            byte[] b=LyzWriter.Encode(ToConversion(),0,true,true,NativeCircles);
            LyzWriter.Validate(b);return b;
        }
        public static bool Finite(double d){return !double.IsNaN(d)&&!double.IsInfinity(d);}
        public void Validate()
        {
            if(!Finite(PageWidth)||!Finite(PageHeight)||PageWidth<0.001||PageHeight<0.001||PageWidth>10000||PageHeight>10000)
                throw new FormatException(L.T("作業領域の寸法は 0.001～10000 mm です。"));
            if(Items==null||Items.Count>10000)throw new FormatException(L.T("図形数が多すぎます。"));
            long count=0;
            foreach(EditorItem i in Items)
            {
                if(i==null||i.Paths==null||i.Paths.Count==0||!Finite(i.X)||!Finite(i.Y)||
                    !Finite(i.ScaleX)||!Finite(i.ScaleY)||i.ScaleX<=0||i.ScaleY<=0||
                    !Finite(i.Angle)||Math.Abs(i.X)>100000||Math.Abs(i.Y)>100000||i.ScaleX>100000||i.ScaleY>100000)
                    throw new FormatException(L.T("図形の座標または拡大率が不正です。"));
                foreach(EditorPath p in i.Paths)
                {
                    if(p==null||p.Points==null)throw new FormatException(L.T("図形データ不正"));
                    if(p.Circle)
                    {
                        if(!Finite(p.Diameter)||p.Diameter<0.001||p.Diameter*Math.Min(i.ScaleX,i.ScaleY)<0.001||p.Diameter*Math.Max(i.ScaleX,i.ScaleY)>10000||
                            !Finite(p.Center.X)||!Finite(p.Center.Y))throw new FormatException(L.T("円の寸法が不正です。"));
                    }
                    else if(p.Points.Count<2)throw new FormatException(L.T("線分の頂点が不足しています。"));
                    count+=p.Points.Count+1;
                    if(count>1000000)throw new FormatException(L.T("総頂点数の上限を超えました。"));
                    foreach(Pt v in p.Points)if(!Finite(v.X)||!Finite(v.Y)||Math.Abs(v.X)>100000||Math.Abs(v.Y)>100000)
                        throw new FormatException(L.T("頂点座標不正"));
                }
                if(i.RoundedRectangle&&(!Finite(i.CornerRadius)||i.CornerRadius<0.001||
                    i.CornerRadius>Math.Min(i.Width,i.Height)/2+1e-8||i.Paths.Count!=1))
                    throw new FormatException(L.T("角丸四角形の半径が不正です。"));
                Bounds b=i.WorldBounds();
                if(!Finite(b.Width)||!Finite(b.Height)||b.Width>10000||b.Height>10000)
                    throw new FormatException(L.T("図形寸法が不正です。"));
            }
        }
        public void Save(string path)
        {
            Validate();
            XmlSerializer s=new XmlSerializer(typeof(EditorDocument));
            using(MemoryStream f=new MemoryStream())
            {
                s.Serialize(f,this);
                File.WriteAllBytes(path,f.ToArray());
            }
        }
        public static EditorDocument Load(string path)
        {
            XmlSerializer s=new XmlSerializer(typeof(EditorDocument));
            XmlReaderSettings settings=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=100000000};
            using(XmlReader r=XmlReader.Create(path,settings))
            {
                EditorDocument result=(EditorDocument)s.Deserialize(r);result.Validate();return result;
            }
        }
    }
}
