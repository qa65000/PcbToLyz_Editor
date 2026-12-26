// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Linq;

namespace GerberToLyz
{
    // Both real printing and the independent screen preview use one tile plan
    // and one renderer, in millimetres. The preview never uses a printer EMF.
    public sealed class LayoutPrintDocument : PrintDocument
    {
        private const float MmPerHundredthInch=25.4f/100f;
        private const float Edge=0.25f;
        private const float Overlap=2.0f;
        private const int MaxPages=100;
        private readonly EditorDocument layout;
        private int tileIndex;
        private TilePlan plan;

        internal struct TilePlan
        {
            // Full sheet and printable rectangle, in millimetres.
            public SizeF Paper;
            public RectangleF Printable;
            public float Width,Height,StepX,StepY;
            public int Columns,Rows;
            public int Count {get{return Columns*Rows;}}
        }
        public LayoutPrintDocument(EditorDocument document)
        {
            layout=document;
            OriginAtMargins=false;
        }
        private static bool Finite(float value)
        {return !float.IsNaN(value)&&!float.IsInfinity(value);}
        private static bool Fits(RectangleF area,RectangleF paper)
        {
            // One hundredth inch tolerance for driver rounding.
            return area.Left>=-1&&area.Top>=-1&&area.Right<=paper.Width+1&&area.Bottom<=paper.Height+1;
        }
        internal static RectangleF ResolvePrintableArea(RectangleF area,SizeF paperSize,int landscapeAngle)
        {
            RectangleF paper=new RectangleF(PointF.Empty,paperSize);
            if(!Finite(paper.Width)||!Finite(paper.Height)||paper.Width<=0||paper.Height<=0||
                !Finite(area.X)||!Finite(area.Y)||!Finite(area.Width)||!Finite(area.Height)||area.Width<=0||area.Height<=0)
                throw new InvalidOperationException(L.T("プリンターの印刷可能範囲が不正です。"));

            // The .NET contract already applies orientation to PrintableArea.
            // Do not blindly swap width and height. Only correct a rectangle
            // which exceeds the oriented sheet but fits after a 90-degree rotation.
            if(!Fits(area,paper))
            {
                RectangleF rotated=landscapeAngle==270
                    ?new RectangleF(area.Top,paper.Height-area.Right,area.Height,area.Width)
                    :new RectangleF(paper.Width-area.Bottom,area.Left,area.Height,area.Width);
                if(Fits(rotated,paper))area=rotated;
            }
            // Never plan beyond the sheet; also accommodates borderless drivers.
            return RectangleF.Intersect(paper,area);
        }
        internal TilePlan MakePlan(PageSettings settings)
        {
            Rectangle bounds=settings.Bounds;
            SizeF paperSize=new SizeF(bounds.Width,bounds.Height);
            RectangleF area=ResolvePrintableArea(settings.PrintableArea,paperSize,settings.PrinterSettings.LandscapeAngle);
            return MakePlan(paperSize,area,layout.PageWidth,layout.PageHeight);
        }
        internal static TilePlan MakePlan(SizeF paperSize,RectangleF printable,double layoutWidth,double layoutHeight)
        {
            RectangleF area=new RectangleF(printable.X*MmPerHundredthInch,printable.Y*MmPerHundredthInch,
                printable.Width*MmPerHundredthInch,printable.Height*MmPerHundredthInch);
            float w=area.Width-2*Edge,h=area.Height-2*Edge;
            if(w<=Overlap||h<=Overlap||!Finite(w)||!Finite(h))
                throw new InvalidOperationException(L.T("プリンターの印刷可能範囲が不正です。"));
            TilePlan result=new TilePlan{Paper=new SizeF(paperSize.Width*MmPerHundredthInch,paperSize.Height*MmPerHundredthInch),
                Printable=area,Width=w,Height=h,StepX=w-Overlap,StepY=h-Overlap};
            double columns=layoutWidth<=w?1:1+Math.Ceiling((layoutWidth-w)/result.StepX);
            double rows=layoutHeight<=h?1:1+Math.Ceiling((layoutHeight-h)/result.StepY);
            if(columns*rows>MaxPages)throw new InvalidOperationException(L.T("原寸印刷が100ページを超えます。大きいプリンター用紙を選択してください。"));
            result.Columns=(int)columns;result.Rows=(int)rows;return result;
        }
        public int EstimatePageCount(){return MakePlan(DefaultPageSettings).Count;}
        protected override void OnBeginPrint(PrintEventArgs e)
        {
            base.OnBeginPrint(e);tileIndex=0;
        }
        protected override void OnPrintPage(PrintPageEventArgs e)
        {
            base.OnPrintPage(e);
            if(tileIndex==0)plan=MakePlan(e.PageSettings);
            Graphics g=e.Graphics;
            GraphicsState state=g.Save();
            try
            {
                g.PageUnit=GraphicsUnit.Millimeter;
                g.PageScale=1; // 1 world millimetre = 1 physical millimetre.
                DrawTile(g,plan,tileIndex);
            }
            finally{g.Restore(state);}
            tileIndex++;
            e.HasMorePages=tileIndex<plan.Count;
        }
        // Draw on a screen Graphics using a uniform scale solely for display.
        // There is no dependency on the portrait/landscape clip of PreviewPrintController.
        internal void DrawPreviewPage(Graphics g,TilePlan p,int index,RectangleF screenPage)
        {
            if(index<0||index>=p.Count||screenPage.Width<=0||screenPage.Height<=0)return;
            GraphicsState state=g.Save();
            try
            {
                g.PageUnit=GraphicsUnit.Pixel;g.PageScale=1;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.FillRectangle(Brushes.White,screenPage);
                g.DrawRectangle(Pens.DimGray,screenPage.X,screenPage.Y,screenPage.Width,screenPage.Height);
                g.SetClip(screenPage,CombineMode.Intersect);
                float scale=Math.Min(screenPage.Width/p.Paper.Width,screenPage.Height/p.Paper.Height);
                // Map physical millimetres to pixels at the screen zoom.
                g.TranslateTransform(screenPage.X,screenPage.Y);
                g.ScaleTransform(scale,scale);
                g.TranslateTransform(p.Printable.X,p.Printable.Y);
                DrawTile(g,p,index);
            }
            finally{g.Restore(state);}
        }
        // The Graphics origin is the printable-area origin and its world unit
        // is one layout millimetre (physical mm in print, scaled mm in preview).
        private void DrawTile(Graphics g,TilePlan p,int index)
        {
            int col=index%p.Columns,row=index/p.Columns;
            float startX=col*p.StepX,startY=row*p.StepY;
            GraphicsState state=g.Save();
            try
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.SetClip(new RectangleF(Edge,Edge,p.Width,p.Height),CombineMode.Intersect);
                float x=p.Columns==1?(float)Math.Max(0,(p.Width-layout.PageWidth)/2):0;
                float y=p.Rows==1?(float)Math.Max(0,(p.Height-layout.PageHeight)/2):0;
                g.TranslateTransform(Edge+x-startX,Edge+y-startY);
                g.SetClip(new RectangleF(-0.1f,-0.1f,(float)layout.PageWidth+0.2f,(float)layout.PageHeight+0.2f),CombineMode.Intersect);
                using(Pen pen=new Pen(Color.Black,0.15f))
                {
                    pen.LineJoin=LineJoin.Round;
                    foreach(EditorItem item in layout.Items.Where(v=>v.Visible).OrderBy(v=>v.Frame?1:0))
                    {
                        Bounds b=item.WorldBounds();
                        if(b.MaxX<startX-0.2||b.MaxY<startY-0.2||b.MinX>startX+p.Width+0.2||b.MinY>startY+p.Height+0.2)continue;
                        foreach(EditorPath path in item.Paths)
                        {
                            EditorPath q=item.WorldPath(path);
                            if(q.Circle)
                            {
                                float d=(float)q.Diameter,r=d/2;
                                g.DrawEllipse(pen,(float)q.Center.X-r,(float)q.Center.Y-r,d,d);
                            }
                            else if(q.Points.Count>1)
                                g.DrawLines(pen,q.Points.Select(v=>new PointF((float)v.X,(float)v.Y)).ToArray());
                        }
                    }
                }
            }
            finally{g.Restore(state);}
        }
    }
}
