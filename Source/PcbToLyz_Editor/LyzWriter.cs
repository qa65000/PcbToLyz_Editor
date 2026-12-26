// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
// LaserDRW vector encoding, based on the publicly documented field layout in
// Scorch's lyz_library.py (Copyright (C) 2017 Scorch, www.scorchworks.com).
// This version of the C# implementation is distributed under GPL-2.0-or-later.
// The referenced upstream exporter is GPL-2.0-or-later; its license is unchanged.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GerberToLyz
{
    public static class LyzWriter
    {
        public const int HeaderSize=217, RecordSize=220;
        private static void At(BinaryWriter w,long offset,int value){w.BaseStream.Position=offset;w.Write(value);}
        private static void At(BinaryWriter w,long offset,double value){w.BaseStream.Position=offset;w.Write(value);}
        private static void At(BinaryWriter w,long offset,byte[] value){w.BaseStream.Position=offset;w.Write(value);}
        private static int Microns(double x){return checked((int)Math.Round(x*1000,MidpointRounding.AwayFromZero));}
        public static byte[] Encode(Conversion conversion,double margin,bool includeDrills,bool includeOutline,bool nativeCircles=true)
        {
            if(margin<0||margin>1000)throw new ArgumentException(L.T("余白が不正です。"));
            Bounds b=conversion.Bounds;Pt center=b.Center;
            List<byte[]> records=new List<byte[]>();
            foreach(CutPath path in conversion.Paths)
            {
                if(path.Drill?!includeDrills:!includeOutline)continue;
                if(nativeCircles && (path.NativeCircle || (path.Drill && !path.Slot)))
                {
                    Bounds hb=Bounds.Of(new[]{path});
                    Pt cc=path.NativeCircle?path.NativeCenter:hb.Center;
                    double diameter=path.NativeCircle?path.Diameter:path.Diameter-conversion.Kerf;
                    byte[] rec=new byte[200];
                    using(BinaryWriter w=new BinaryWriter(new MemoryStream(rec)))
                    {
                        // Native circle record layout; see NOTICE.md for format references.
                        // Common document-origin fields remain zero, as in the vector exporter.
                        At(w,4,new byte[]{0,75,0,0,0,134,0,0,14});
                        At(w,16,16);At(w,20,96.0);
                        At(w,60,cc.X-center.X);At(w,68,center.Y-cc.Y);
                        At(w,76,diameter);At(w,84,diameter);
                        At(w,92,0.025);At(w,100,0.127);At(w,108,path.NativeCircle?0.0:0.75);
                        At(w,148,4);At(w,160,new byte[]{255,255,255,0});
                        At(w,180,new byte[]{255,255,255,255});
                    }
                    records.Add(rec);
                    continue;
                }
                for(int i=1;i<path.Points.Count;i++)
                {
                    Pt a=path.Points[i-1]-center,z=path.Points[i]-center;
                    int x1=Microns(a.X),y1=Microns(-a.Y),x2=Microns(z.X),y2=Microns(-z.Y);
                    if(x1==x2&&y1==y2)continue;
                    byte[] rec=new byte[RecordSize];
                    using(BinaryWriter w=new BinaryWriter(new MemoryStream(rec)))
                    {
                        At(w,4,new byte[]{10,75,0,0,0,134,2,0,6});
                        At(w,16,16);At(w,20,96.0);At(w,92,0.025);At(w,100,0.127);
                        At(w,148,4);At(w,160,new byte[]{255,255,255,0});
                        At(w,180,new byte[]{255,255,255,255});At(w,192,2);At(w,196,2);
                        At(w,200,x1);At(w,204,y1);At(w,208,x2);At(w,212,y2);
                    }
                    records.Add(rec);
                    if(records.Count>500000)throw new FormatException(L.T("ベクター数が多すぎます。円弧精度を調整してください。"));
                }
            }
            if(records.Count==0)throw new FormatException(L.T("選択された出力対象に図形がありません。"));
            if(records.Count>500000)throw new FormatException(L.T("図形数が多すぎます。"));
            int len=checked(HeaderSize+records.Sum(r=>r.Length)+4);
            byte[] data=new byte[len];
            using(MemoryStream ms=new MemoryStream(data))
            using(BinaryWriter w=new BinaryWriter(ms))
            {
                At(w,0,Encoding.ASCII.GetBytes(".LYZ"));At(w,4,len);At(w,8,records.Count);
                // Legacy format identifier retained for compatibility, not a claim of authorship.
                At(w,16,Encoding.ASCII.GetBytes("Creater: LaserDraw.exe(Lihuiyu software Co., Ltd.)"));
                At(w,75,new byte[]{2});At(w,79,new byte[]{128});
                At(w,80,Encoding.ASCII.GetBytes("Description: LaserDraw Graphics File."));
                At(w,143,new byte[]{176,8,210,125,0,65,206,0,0,19,17,126,0,36,35,23,0,2});
                At(w,169,b.Width+margin);At(w,177,b.Height+margin);
                for(int k=0;k<4;k++)At(w,185+8*k,margin/2);
                w.BaseStream.Position=HeaderSize;
                foreach(byte[] rec in records)w.Write(rec);
                At(w,len-4,Encoding.ASCII.GetBytes("@EOF"));
            }
            return data;
        }
        public static void Save(string file,Conversion conversion,double margin,bool drills,bool outline,bool nativeCircles=true)
        {
            byte[] data=Encode(conversion,margin,drills,outline,nativeCircles);
            // Generate and validate completely before overwriting an existing file.
            Validate(data);
            File.WriteAllBytes(file,data);
        }
        public static void Validate(byte[] data)
        {
            if(data.Length<HeaderSize+4||Encoding.ASCII.GetString(data,0,4)!=".LYZ"||
                BitConverter.ToInt32(data,4)!=data.Length||Encoding.ASCII.GetString(data,data.Length-4,4)!="@EOF")
                throw new InvalidDataException(L.T("LYZヘッダーまたはEOF不正"));
            int count=BitConverter.ToInt32(data,8);
            if(count<=0||count>(data.Length-HeaderSize-4)/200)throw new InvalidDataException(L.T("LYZ図形数不正"));
            int p=HeaderSize;
            for(int i=0;i<count;i++)
            {
                if(p+200>data.Length-4)throw new InvalidDataException(L.T("LYZレコード長不正"));
                byte type=data[p+4];
                if(type==0)
                {
                    if(BitConverter.ToInt32(data,p+196)!=0||BitConverter.ToDouble(data,p+76)<=0||
                        BitConverter.ToDouble(data,p+84)<=0)throw new InvalidDataException(L.T("LYZ円レコード不正"));
                    p+=200;
                }
                else if(type==10)
                {
                    if(p+RecordSize>data.Length-4||BitConverter.ToInt32(data,p+196)!=2)throw new InvalidDataException(L.T("LYZ線分レコード不正"));
                    p+=RecordSize;
                }
                else throw new InvalidDataException(L.T("LYZ図形タイプ不正"));
            }
            if(p!=data.Length-4)throw new InvalidDataException(L.T("LYZ終端位置不正"));
        }
    }
}
