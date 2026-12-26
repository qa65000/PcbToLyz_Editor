// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GerberToLyz
{
    public class PreviewControl : Control
    {
        private Conversion conversion;
        private double zoom=1;
        private PointF pan;
        private Point dragStart;
        private bool dragging;
        // Reserve five text lines at the top for the information label and blank space.
        private const int HeaderLines=5;
        private const int FitPadding=32;
        private Rectangle DrawingArea()
        {
            int header=Math.Min(ClientSize.Height,Math.Max(36,Font.Height*HeaderLines));
            return new Rectangle(0,header,ClientSize.Width,Math.Max(0,ClientSize.Height-header));
        }
        public PreviewControl()
        {
            DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(20,28,38);ForeColor=Color.White;
            SetStyle(ControlStyles.Selectable,true);TabStop=true;
        }
        public Conversion Data
        {
            get{return conversion;}
            set{conversion=value;Fit();}
        }
        public void Fit(){zoom=1;pan=PointF.Empty;Invalidate();}
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Rectangle view=DrawingArea();
            if(conversion==null||view.Width<=0||view.Height<=0||!view.Contains(e.Location))return;
            double old=zoom;
            zoom=Math.Max(0.25,Math.Min(50,zoom*Math.Pow(1.2,e.Delta/120.0)));
            double ratio=zoom/old;
            double centerX=view.Left+view.Width/2.0,centerY=view.Top+view.Height/2.0;
            pan=new PointF((float)(e.X-centerX-(e.X-centerX-pan.X)*ratio),
                           (float)(e.Y-centerY-(e.Y-centerY-pan.Y)*ratio));
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();base.OnMouseDown(e);
            if(conversion!=null&&DrawingArea().Contains(e.Location)&&(e.Button==MouseButtons.Left||e.Button==MouseButtons.Middle))
            {dragging=true;dragStart=e.Location;Capture=true;}
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);if(dragging){pan=new PointF(pan.X+e.X-dragStart.X,pan.Y+e.Y-dragStart.Y);dragStart=e.Location;Invalidate();}
        }
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);dragging=false;}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            if(conversion==null)
            {
                TextRenderer.DrawText(g,L.T("外形またはドリルファイル（両方でも可）を選択し、プレビュー更新を押してください。"),Font,ClientRectangle,Color.LightGray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);return;
            }
            Bounds b=conversion.Bounds;Pt c=b.Center;
            Rectangle view=DrawingArea();
            if(view.Width<=0||view.Height<=0)return;
            int padX=Math.Min(FitPadding,Math.Max(0,(view.Width-1)/2));
            int padY=Math.Min(FitPadding,Math.Max(0,(view.Height-1)/2));
            double scale=Math.Min((view.Width-2.0*padX)/Math.Max(b.Width,0.1),
                                  (view.Height-2.0*padY)/Math.Max(b.Height,0.1))*zoom;
            if(scale<=0)return;
            double centerX=view.Left+view.Width/2.0,centerY=view.Top+view.Height/2.0;
            Func<Pt,PointF> map=delegate(Pt v){return new PointF((float)((v.X-c.X)*scale+centerX+pan.X),(float)((c.Y-v.Y)*scale+centerY+pan.Y));};
            double grid=scale<0.8?50:scale<3?10:scale<12?5:1;
            // Keep the grid and PCB paths completely outside the reserved header,
            // even when zooming/panning. Restore the original clip before the label.
            GraphicsState state=g.Save();
            try
            {
                g.SetClip(view,CombineMode.Intersect);
                using(Pen pen=new Pen(Color.FromArgb(42,56,68)))
                {
                    double left=c.X+(view.Left-centerX-pan.X)/scale, right=left+view.Width/scale;
                    double top=c.Y+(centerY+pan.Y-view.Top)/scale,bottom=top-view.Height/scale;
                    if((right-left)/grid<1000)
                        for(double x=Math.Ceiling(left/grid)*grid;x<=right;x+=grid){PointF p=map(new Pt(x,0));g.DrawLine(pen,p.X,view.Top,p.X,view.Bottom);}
                    if((top-bottom)/grid<1000)
                        for(double y=Math.Ceiling(bottom/grid)*grid;y<=top;y+=grid){PointF p=map(new Pt(0,y));g.DrawLine(pen,view.Left,p.Y,view.Right,p.Y);}
                }
                using(Pen outer=new Pen(Color.FromArgb(255,110,105),1.6f))
                using(Pen drill=new Pen(Color.FromArgb(96,211,238),1.15f))
                {
                    foreach(CutPath p in conversion.Paths)
                    {
                        PointF[] pts=new PointF[p.Points.Count];
                        for(int i=0;i<pts.Length;i++)pts[i]=map(p.Points[i]);
                        if(pts.Length>=2)g.DrawLines(p.Drill?drill:outer,pts);
                    }
                }
            }
            finally{g.Restore(state);}
            string note=string.Format(L.T("加工範囲 {0:F3} × {1:F3} mm   |   グリッド {2:0.###} mm"),b.Width,b.Height,grid);
            TextRenderer.DrawText(g,note,Font,new Point(14,14),Color.White);
        }
    }
}
