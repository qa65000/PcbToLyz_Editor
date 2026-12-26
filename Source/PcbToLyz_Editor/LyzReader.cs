// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
// Geometry-only reader. Format reference: Scorch's lyz_library.py
// (Copyright (C) 2017 Scorch, www.scorchworks.com).
// The referenced upstream exporter is GPL-2.0-or-later; its license is unchanged.
// Unknown records are rejected, not skipped.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GerberToLyz
{
    public class LyzPage
    {
        public double Width,Height;
        public int Count,Length;
    }
    public static class LyzReader
    {
        private static LyzPage Header(byte[] b)
        {
            if(b.Length<221||Encoding.ASCII.GetString(b,0,4)!=".LYZ")
                throw new FormatException(L.T("LYZ形式のヘッダーがありません。"));
            int len=BitConverter.ToInt32(b,4),count=BitConverter.ToInt32(b,8);
            if(len<221||len>b.Length||count<0||count>500000||
                count>(len-221)/200||Encoding.ASCII.GetString(b,len-4,4)!="@EOF")
                throw new FormatException(L.T("LYZの長さ・図形数・終端が不正です。"));
            double width=BitConverter.ToDouble(b,169),height=BitConverter.ToDouble(b,177);
            if(!EditorDocument.Finite(width)||!EditorDocument.Finite(height)||width<=0||height<=0||width>10000||height>10000)
                throw new FormatException(L.T("LYZ作業領域サイズが不正です。"));
            return new LyzPage {Width=width,Height=height,Count=count,Length=len};
        }
        private static byte[] Load(string path)
        {
            FileInfo f=new FileInfo(path);
            if(f.Length>120000000)throw new FormatException(L.T("LYZファイルが大きすぎます。"));
            return File.ReadAllBytes(path);
        }
        public static LyzPage ReadPage(string path){return Header(Load(path));}
        private static double DoubleAt(byte[] b,int i)
        {
            double d=BitConverter.ToDouble(b,i);
            if(!EditorDocument.Finite(d)||Math.Abs(d)>100000)throw new FormatException(L.T("LYZの座標または寸法が不正です。"));
            return d;
        }
        private static Pt Rotate(Pt v,double degrees)
        {
            double a=degrees*Math.PI/180;
            return new Pt(v.X*Math.Cos(a)-v.Y*Math.Sin(a),v.X*Math.Sin(a)+v.Y*Math.Cos(a));
        }
        private static List<Pt> Rect(double w,double h,double r,bool rounded,bool bevel)
        {
            double x=w/2,y=h/2;
            if(r<=0||(!rounded&&!bevel))
                return new List<Pt>{new Pt(-x,-y),new Pt(x,-y),new Pt(x,y),new Pt(-x,y),new Pt(-x,-y)};
            r=Math.Min(r,Math.Min(x,y));
            List<Pt> pts=new List<Pt>();
            if(rounded)
            {
                pts.AddRange(Geometry.Arc(new Pt(x-r,-y+r),r,-Math.PI/2,Math.PI/2,0.01));
                pts.AddRange(Geometry.Arc(new Pt(x-r,y-r),r,0,Math.PI/2,0.01));
                pts.AddRange(Geometry.Arc(new Pt(-x+r,y-r),r,Math.PI/2,Math.PI/2,0.01));
                pts.AddRange(Geometry.Arc(new Pt(-x+r,-y+r),r,Math.PI,Math.PI/2,0.01));
            }
            else pts.AddRange(new[]{new Pt(-x+r,-y),new Pt(x-r,-y),new Pt(x,-y+r),new Pt(x,y-r),
                new Pt(x-r,y),new Pt(-x+r,y),new Pt(-x,y-r),new Pt(-x,-y+r)});
            pts.Add(pts[0]);return pts;
        }
        public static EditorItem Read(string path)
        {
            byte[] b=Load(path);LyzPage page=Header(b);
            List<EditorPath> paths=new List<EditorPath>();int p=217;
            for(int i=0;i<page.Count;i++)
            {
                if(p+200>page.Length-4)throw new FormatException(L.T("LYZ図形レコードが途中で終了しています。"));
                int type=b[p+4],dataCount=BitConverter.ToInt32(b,p+196);
                if(type==10)
                {
                    if(dataCount!=2||p+220>page.Length-4)throw new FormatException(L.T("対応外のLYZ線分レコードです。"));
                    Pt a=new Pt(BitConverter.ToInt32(b,p+200)/1000.0,BitConverter.ToInt32(b,p+204)/1000.0);
                    Pt z=new Pt(BitConverter.ToInt32(b,p+208)/1000.0,BitConverter.ToInt32(b,p+212)/1000.0);
                    if(Geometry.Distance(a,z)>Geometry.Eps)paths.Add(new EditorPath(new[]{a,z}));
                    p+=220;continue;
                }
                if(type!=0&&type!=1&&type!=2&&type!=3)
                    throw new FormatException(L.T("未対応のLYZ図形形式: type ")+type+L.T(" (図形 ")+(i+1)+L.T(")。文字・画像などは読み込めません。"));
                if(dataCount!=0)throw new FormatException(L.T("未対応のLYZ追加データが含まれています。"));
                Pt c=new Pt(DoubleAt(b,p+60),DoubleAt(b,p+68));
                double w=DoubleAt(b,p+76),h=DoubleAt(b,p+84),aDeg=DoubleAt(b,p+108),radius=DoubleAt(b,p+116);
                if(w<0.001||h<0.001||w>10000||h>10000)throw new FormatException(L.T("LYZ図形寸法が不正です。"));
                if(type==0&&Math.Abs(w-h)<1e-9)
                    paths.Add(new EditorPath{Circle=true,Center=c,Diameter=w});
                else
                {
                    List<Pt> local;
                    if(type==0)
                    {
                        double d=Math.Max(w,h);
                        local=Geometry.Circle(new Pt(),d,0.01).Points.Select(v=>new Pt(v.X*w/d,v.Y*h/d)).ToList();
                    }
                    else local=Rect(w,h,radius,type==2,type==3);
                    paths.Add(new EditorPath(local.Select(v=>c+Rotate(v,aDeg))));
                }
                p+=200;
            }
            if(p!=page.Length-4)throw new FormatException(L.T("LYZ図形の終端位置が一致しません。"));
            if(paths.Count==0)throw new FormatException(L.T("読み込める図形がありません。"));
            EditorItem item=EditorItem.FromPaths(Path.GetFileNameWithoutExtension(path),paths);
            // The file's coordinates are page-center relative. Preserve placement
            // when using a single file as an initial page; AddAuto may repack it.
            item.X+=page.Width/2;item.Y+=page.Height/2;return item;
        }
    }
}
