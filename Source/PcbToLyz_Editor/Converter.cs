// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GerberToLyz
{
    public class ConvertOptions
    {
        public double ArcTolerance=0.01, JoinTolerance=0.35, Kerf=0, Margin=2;
        public bool MirrorX=false, MirrorY=false, DrillFirst=true;
        public int Rotation=0, DrillWhole=-1, DrillFraction=-1;
        public string DrillZeros="Auto";
    }
    public class Conversion
    {
        public List<CutPath> Paths=new List<CutPath>();
        public List<string> Warnings=new List<string>();
        public Bounds Bounds, NominalBounds;
        public int Holes, Slots, Contours;
        public double Kerf;
        public int SegmentCount {get {return Paths.Sum(p=>p.Points.Count-1);}}
    }
    public static class Converter
    {
        public static Conversion Build(string gerber,IEnumerable<string> drills,ConvertOptions o)
        {
            if(o.ArcTolerance<=0 || o.JoinTolerance<0 || o.Kerf<0 || o.Margin<0)throw new ArgumentException(L.T("補正・精度設定不正"));
            bool hasOutline=!string.IsNullOrWhiteSpace(gerber);
            List<string> drillFiles=(drills??Enumerable.Empty<string>()).Where(f=>!string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if(!hasOutline&&drillFiles.Count==0)throw new ArgumentException(L.T("外形GerberまたはExcellonドリルを1つ以上選択してください。"));
            if(hasOutline&&!File.Exists(gerber))throw new FileNotFoundException(L.T("指定された外形Gerberが見つかりません。\r\n")+gerber,gerber);
            foreach(string f in drillFiles)if(!File.Exists(f))throw new FileNotFoundException(L.T("指定されたドリルファイルが見つかりません。\r\n")+f,f);
            Conversion c=new Conversion();c.Kerf=o.Kerf;
            List<CutPath> outline=hasOutline
                ?Geometry.Join(GerberReader.Read(gerber,o.ArcTolerance),o.JoinTolerance,c.Warnings)
                :new List<CutPath>();
            foreach(CutPath p in outline)Geometry.Validate(p);
            for(int i=0;i<outline.Count;i++)
                for(int j=i+1;j<outline.Count;j++)
                    for(int a=1;a<outline[i].Points.Count;a++)
                        for(int b=1;b<outline[j].Points.Count;b++)
                            if(Geometry.Intersects(outline[i].Points[a-1],outline[i].Points[a],outline[j].Points[b-1],outline[j].Points[b]))
                                throw new FormatException(L.T("外形輪郭どうしが交差しています。"));
            foreach(CutPath p in outline) p.Depth=outline.Count(q=>q!=p&&Geometry.Contains(q,p.Points[0]));
            List<CutPath> holes=new List<CutPath>();
            foreach(string f in drillFiles)
                holes.AddRange(ExcellonReader.Read(f,o.ArcTolerance,o.Kerf,o.DrillWhole,o.DrillFraction,o.DrillZeros,c.Warnings));
            if(outline.Count==0&&holes.Count==0)throw new FormatException(L.T("加工対象の外形・穴・長穴がありません。"));
            // With no outline, the compensated drill geometry itself determines the
            // transformation center. Multiple drill files retain their relative positions.
            c.NominalBounds=Bounds.Of(outline.Count>0?outline:holes);
            int outside=outline.Count==0?0:holes.Count(h=>h.Points.Any(v=>outline.Count(p=>Geometry.Contains(p,v))%2==0));
            if(outside>0)c.Warnings.Add(outside+L.T(" 個の穴または長穴が外形の外側／内側切り抜きにかかっています。原点・単位・桁数を確認してください。"));
            c.Holes=holes.Count(p=>!p.Slot);c.Slots=holes.Count(p=>p.Slot);c.Contours=outline.Count;
            List<CutPath> outlines=outline.OrderByDescending(p=>p.Depth).ThenBy(p=>Math.Abs(Geometry.Area(p)))
                .Select(p=>Geometry.Offset(p,(p.Depth%2==0?1:-1)*o.Kerf/2)).ToList();
            if(o.DrillFirst){c.Paths.AddRange(holes);c.Paths.AddRange(outlines);}
            else {c.Paths.AddRange(outlines);c.Paths.AddRange(holes);}
            Pt center=c.NominalBounds.Center;
            double radians=o.Rotation*Math.PI/180,cos=Math.Cos(radians),sin=Math.Sin(radians);
            foreach(CutPath p in c.Paths)
                for(int i=0;i<p.Points.Count;i++)
                {
                    Pt v=p.Points[i]-center;
                    if(o.MirrorX)v.X=-v.X;if(o.MirrorY)v.Y=-v.Y;
                    p.Points[i]=new Pt(v.X*cos-v.Y*sin,v.X*sin+v.Y*cos);
                }
            c.Bounds=Bounds.Of(c.Paths);
            if(c.Bounds.Width>10000||c.Bounds.Height>10000)throw new FormatException(L.T("出力寸法が10mを超えています。座標設定を確認してください。"));
            if(c.Bounds.Width<=0||c.Bounds.Height<=0)throw new FormatException(L.T("出力寸法が不正です。"));
            return c;
        }
    }
}
