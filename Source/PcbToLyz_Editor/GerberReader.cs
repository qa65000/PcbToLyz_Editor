// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace GerberToLyz
{
    internal static class Numbers
    {
        public const string Num = @"[+-]?(?:\d+(?:\.\d*)?|\.\d+)";
        public static double Parse(string s)
        {
            double d=double.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);
            if (double.IsInfinity(d)||double.IsNaN(d)) throw new FormatException(L.T("数値が不正です。"));
            return d;
        }
        public static double Coord(string s,int whole,int fraction,bool trailingOmitted,bool decimalMode,double unit)
        {
            if (s.Contains(".") || decimalMode) return Parse(s)*unit;
            bool negative=s.StartsWith("-");
            string digits=s.TrimStart('+','-');
            if (whole<0 || fraction<0 || whole+fraction>12 || digits.Length>whole+fraction)
                throw new FormatException(L.T("座標桁数がフォーマット指定に合いません: ")+s);
            if (trailingOmitted) digits=digits.PadRight(whole+fraction,'0');
            return (negative?-1:1)*Parse(digits)/Math.Pow(10,fraction)*unit;
        }
        public static string Word(string s,char name)
        {
            Match m=Regex.Match(s,name+ "("+Num+")");
            return m.Success?m.Groups[1].Value:null;
        }
    }
    public static class GerberReader
    {
        public static List<CutPath> Read(string path,double tolerance)
        {
            List<CutPath> paths=new List<CutPath>();
            Dictionary<int,double> circleApertures=new Dictionary<int,double>();
            int xi=0,xf=0,yi=0,yf=0, mode=1, op=2, aperture=0;
            double unit=0; bool format=false,trailing=false,absolute=true,multi=false, havePosition=false;
            Pt pos=new Pt();
            string raw=File.ReadAllText(path);
            foreach(string token in raw.Split('*'))
            {
                string s=Regex.Replace(token.Replace("%",""),@"\s+","").ToUpperInvariant();
                if (s.Length==0 || s.StartsWith("G04") || Regex.IsMatch(s,@"^G4(?!\d)") || s.StartsWith("TF") || s.StartsWith("TA") || s.StartsWith("TO") || s.StartsWith("TD")) continue;
                try
                {
                    if (s.StartsWith("FS"))
                    {
                        Match m=Regex.Match(s,@"^FS([LT])([AI])X(\d)(\d)Y(\d)(\d)$");
                        if (!m.Success) throw new FormatException(L.T("FSフォーマット非対応"));
                        trailing=m.Groups[1].Value=="T"; absolute=m.Groups[2].Value=="A";
                        xi=int.Parse(m.Groups[3].Value); xf=int.Parse(m.Groups[4].Value);
                        yi=int.Parse(m.Groups[5].Value); yf=int.Parse(m.Groups[6].Value); format=true; continue;
                    }
                    if (s=="MOMM") {unit=1;continue;} if (s=="MOIN") {unit=25.4;continue;}
                    if (s=="LPD" || s=="IPPOS") continue;
                    if (s.StartsWith("ADD"))
                    {
                        Match m=Regex.Match(s,@"^ADD(\d+)C,("+Numbers.Num+")$");
                        // Other apertures may be used for centreline strokes, but not flashes.
                        if (m.Success) {if(unit==0)throw new FormatException(L.T("単位未指定"));circleApertures[int.Parse(m.Groups[1].Value)]=Numbers.Parse(m.Groups[2].Value)*unit;}
                        continue;
                    }
                    if(s=="M02"||s=="M00")break;
                    if(!Regex.IsMatch(s,@"^(?:[GDM]\d+|[XYIJ]"+Numbers.Num+@")+$"))
                        throw new FormatException(L.T("非対応のGerberコマンド"));
                    foreach(Match g in Regex.Matches(s,@"G(\d+)"))
                    {
                        switch(int.Parse(g.Groups[1].Value))
                        {
                            case 1:mode=1;break; case 2:mode=2;break; case 3:mode=3;break;
                            case 54:break; case 70:unit=25.4;break;case 71:unit=1;break;
                            case 74:multi=false;break;case 75:multi=true;break;
                            case 90:absolute=true;break;case 91:absolute=false;break;
                            default:throw new FormatException(L.T("非対応のGコード"));
                        }
                    }
                    if(s.Contains("M")) throw new FormatException(L.T("非対応のMコード"));
                    string d=Numbers.Word(s,'D');
                    if(d!=null)
                    {
                        int v=int.Parse(d);
                        if(v>=10) {aperture=v;continue;}
                        if(v<1||v>3)throw new FormatException(L.T("非対応のDコード"));
                        op=v;
                    }
                    string x=Numbers.Word(s,'X'), y=Numbers.Word(s,'Y'), ii=Numbers.Word(s,'I'), jj=Numbers.Word(s,'J');
                    if(x==null && y==null && ii==null && jj==null && !(op==3 && d!=null)) continue;
                    if(unit==0 || !format)throw new FormatException(L.T("MO/FSの単位・座標桁指定が必要です"));
                    double vx=x==null?(absolute?pos.X:0):Numbers.Coord(x,xi,xf,trailing,false,unit);
                    double vy=y==null?(absolute?pos.Y:0):Numbers.Coord(y,yi,yf,trailing,false,unit);
                    Pt next=absolute?new Pt(vx,vy):pos+new Pt(vx,vy);
                    if(op==1)
                    {
                        if(!havePosition)throw new FormatException(L.T("始点未指定"));
                        if(mode==1) {if(Geometry.Distance(pos,next)>Geometry.Eps) paths.Add(new CutPath(new[]{pos,next}));}
                        else
                        {
                            double i=ii==null?0:Numbers.Coord(ii,xi,xf,trailing,false,unit);
                            double j=jj==null?0:Numbers.Coord(jj,yi,yf,trailing,false,unit);
                            paths.Add(new CutPath(Geometry.GerberArc(pos,next,i,j,mode==2,multi,tolerance)));
                        }
                    }
                    if(op==3)
                    {
                        double dia;
                        if(!circleApertures.TryGetValue(aperture,out dia)||dia<=0)throw new FormatException(L.T("円形以外のフラッシュは非対応"));
                        paths.Add(Geometry.Circle(next,dia,tolerance));
                    }
                    pos=next;havePosition=true;
                }
                catch(Exception e) {throw new FormatException(Path.GetFileName(path)+" : "+s+"\r\n"+e.Message,e);}
            }
            if(paths.Count==0)throw new FormatException(L.T("Gerber外形がありません。"));
            return paths;
        }
    }
}
