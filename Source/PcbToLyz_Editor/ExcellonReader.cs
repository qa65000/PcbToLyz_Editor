// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace GerberToLyz
{
    public static class ExcellonReader
    {
        public static List<CutPath> Read(string path,double tol,double kerf,int overrideWhole,int overrideFraction,string overrideZeros,List<string> warnings)
        {
            List<CutPath> result=new List<CutPath>();
            Dictionary<int,double> tools=new Dictionary<int,double>();
            double unit=0; int whole=-1,fraction=-1,tool=0;
            bool decimalMode=false, trailing=false, zerosKnown=false, absolute=true, routeDown=false, havePos=false;
            int mode=5, routeSegments=0; Pt pos=new Pt();
            bool warnedFormat=false;
            int row=0;
            foreach(string raw in File.ReadLines(path))
            {
                row++;
                string line=raw.Trim().ToUpperInvariant();
                if(line.StartsWith(";"))
                {
                    Match fmt=Regex.Match(line,@"(?:FILE_FORMAT\s*=\s*|FORMAT\s*=\s*\{\s*)(\d+)\s*:\s*(\d+)");
                    if(fmt.Success){whole=int.Parse(fmt.Groups[1].Value);fraction=int.Parse(fmt.Groups[2].Value);}
                    if(line.Contains("FORMAT=") && line.Contains("DECIMAL")) decimalMode=true;
                    if(line.Contains("SUPPRESS LEADING")){trailing=false;zerosKnown=true;}
                    if(line.Contains("SUPPRESS TRAILING")){trailing=true;zerosKnown=true;}
                    if(line.Contains("KEEP ZEROS")){trailing=false;zerosKnown=true;}
                    continue;
                }
                string s=Regex.Replace(line.Split(';')[0],@"\s+","");
                if(s.Length==0)continue;
                try
                {
                    if(s.StartsWith("METRIC")||s.StartsWith("INCH")||s=="M71"||s=="M72")
                    {
                        unit=s.StartsWith("METRIC")||s=="M71"?1:25.4;
                        if(s.Contains(",LZ")) {trailing=true;zerosKnown=true;}
                        if(s.Contains(",TZ")) {trailing=false;zerosKnown=true;}
                        Match m=Regex.Match(s,@",(0+)\.(0+)");
                        if(m.Success){whole=m.Groups[1].Length;fraction=m.Groups[2].Length;}
                        continue;
                    }
                    if(s=="M48"||s=="M95"||s=="%"||s=="FMAT,2"||s=="VER,1"||s=="M47")continue;
                    if(s=="M30"||s=="M00"){if(routeDown)throw new FormatException(L.T("ルート終了M16がありません"));break;}
                    if(s=="G90"||s=="G91"||s=="ICI,ON"||s=="ICI,OFF"){absolute=s=="G90"||s=="ICI,OFF";continue;}
                    Match tm=Regex.Match(s,@"^T(\d+)(?:C("+Numbers.Num+@")(?:[FS]"+Numbers.Num+@")*)?$");
                    if(tm.Success)
                    {
                        if(routeDown)throw new FormatException(L.T("ルート中の工具変更"));
                        int id=int.Parse(tm.Groups[1].Value);
                        if(tm.Groups[2].Success)
                        {
                            if(unit==0)throw new FormatException(L.T("工具径の単位が未指定"));
                            double dia=Numbers.Parse(tm.Groups[2].Value)*unit;
                            if(dia<=0)throw new FormatException(L.T("工具径が0以下"));
                            tools[id]=dia;
                        }
                        else tool=id;
                        continue;
                    }
                    if(s=="M15"){if(routeDown||!havePos)throw new FormatException(L.T("ルート開始位置が不正"));routeDown=true;routeSegments=0;continue;}
                    if(s=="M16"||s=="M17"){if(!routeDown||routeSegments!=1)throw new FormatException(L.T("単一直線ルートのみ対応（1本の長穴）"));routeDown=false;continue;}
                    if(unit==0)throw new FormatException(L.T("METRIC/INCH単位が未指定"));
                    int wi=overrideWhole>=0?overrideWhole:(whole>=0?whole:(unit==1?3:2));
                    int fi=overrideFraction>=0?overrideFraction:(fraction>=0?fraction:(unit==1?3:4));
                    bool dec=overrideZeros=="Decimal"||(overrideZeros=="Auto"&&decimalMode);
                    bool tr=overrideZeros=="Trailing"||(overrideZeros=="Auto"&&trailing);
                    if(!warnedFormat && !dec && Regex.IsMatch(s,@"[XY][+-]?\d+(?![\d.])(?:[XYG]|$)") &&
                        (whole<0||!zerosKnown) && (overrideWhole<0||overrideZeros=="Auto"))
                    {
                        warnings.Add(Path.GetFileName(path)+L.T(": 整数座標の桁・ゼロ省略指定が不足しています。既定 ")+wi+":"+fi+" / "+(tr?L.T("後方"):L.T("前方"))+L.T("ゼロ省略を使用。寸法を確認してください。"));
                        warnedFormat=true;
                    }
                    if(s.Contains("G85"))
                    {
                        if(routeDown)throw new FormatException(L.T("ルート中のG85"));
                        string[] parts=s.Split(new[]{"G85"},StringSplitOptions.None);
                        if(parts.Length!=2 || parts[1].Length==0)throw new FormatException(L.T("G85長穴形式不正"));
                        Pt a=parts[0].Length==0?(havePos?pos:throwPosition()):ReadPoint(parts[0],pos,absolute,wi,fi,tr,dec,unit);
                        Pt b=ReadPoint(parts[1],a,absolute,wi,fi,tr,dec,unit);
                        Add(result,tools,tool,a,b,tol,kerf,true);pos=b;havePos=true;continue;
                    }
                    Match g=Regex.Match(s,@"^G(0?[015])");
                    if(g.Success)
                    {
                        int m=int.Parse(g.Groups[1].Value);
                        // Reject other commands (G02/G03/G81 etc.) rather than treating them as drill coordinates.
                        string rest=s.Substring(g.Length);
                        if(rest.Length>0 && rest[0]!='X' && rest[0]!='Y')throw new FormatException(L.T("非対応Gコード"));
                        mode=m;s=rest;if(s.Length==0)continue;
                    }
                    if(!Regex.IsMatch(s,@"^(?:[XY]"+Numbers.Num+@")+$"))throw new FormatException(L.T("非対応Excellonコマンド"));
                    Pt next=ReadPoint(s,pos,absolute,wi,fi,tr,dec,unit);
                    if(mode==5) {if(routeDown)throw new FormatException(L.T("ルート中のドリル"));Add(result,tools,tool,next,next,tol,kerf,false);}
                    else if(mode==1)
                    {
                        if(!routeDown||!havePos||routeSegments!=0)throw new FormatException(L.T("複数区間・円弧ルートは非対応です"));
                        Add(result,tools,tool,pos,next,tol,kerf,true);routeSegments++;
                    }
                    else if(mode==0 && routeDown)throw new FormatException(L.T("ルート中の早送り"));
                    pos=next;havePos=true;
                }
                catch(Exception e){throw new FormatException(Path.GetFileName(path)+" : "+row+L.T("行目 ")+s+"\r\n"+e.Message,e);}
            }
            if(routeDown)throw new FormatException(L.T("ルート終了M16がありません。"));
            // Empty NPTH files are valid when another drill file contains holes.
            return result;
        }
        private static Pt throwPosition(){throw new FormatException(L.T("長穴始点なし"));}
        private static Pt ReadPoint(string s,Pt prev,bool absolute,int whole,int fraction,bool tr,bool dec,double unit)
        {
            if(!Regex.IsMatch(s,@"^(?:[XY]"+Numbers.Num+@")+$"))throw new FormatException(L.T("座標形式不正"));
            string x=Numbers.Word(s,'X'), y=Numbers.Word(s,'Y');
            Pt p=new Pt(x==null?(absolute?prev.X:0):Numbers.Coord(x,whole,fraction,tr,dec,unit),
                        y==null?(absolute?prev.Y:0):Numbers.Coord(y,whole,fraction,tr,dec,unit));
            return absolute?p:prev+p;
        }
        private static void Add(List<CutPath> result,Dictionary<int,double> tools,int t,Pt a,Pt b,double tol,double kerf,bool slot)
        {
            double dia;
            if(!tools.TryGetValue(t,out dia))throw new FormatException(L.T("工具T")+t+L.T("の径が未定義です。"));
            if(dia-kerf<=0.001)throw new FormatException(L.T("工具径 ")+dia+L.T(" mm がカット幅補正値以下です。"));
            CutPath p=slot?Geometry.Capsule(a,b,dia-kerf,tol):Geometry.Circle(a,dia-kerf,tol);
            p.Drill=true;p.Slot=slot;p.Diameter=dia;result.Add(p);
        }
    }
}
