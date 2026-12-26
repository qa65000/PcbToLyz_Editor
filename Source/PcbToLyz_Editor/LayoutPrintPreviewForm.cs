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
    public partial class LayoutPrintPreviewForm : Form
    {
        private readonly LayoutPrintDocument.TilePlan plan;
        private int pageIndex;
        private bool resizing;
        public LayoutPrintPreviewForm()
        {
            InitializeComponent();
        }
        internal LayoutPrintPreviewForm(LayoutPrintDocument job):this()
        {
            L.ApplyControls(this);
            plan=job.MakePlan(job.DefaultPageSettings);
            surface.Job=job;
            surface.Plan=plan;
            zoomBox.Items.AddRange(new object[]{L.T("全体表示"),"50%","100%","150%","200%"});
            zoomBox.SelectedIndex=0;
            zoomBox.SelectedIndexChanged+=delegate{UpdateSurface();};
            previousButton.Click+=delegate{if(pageIndex>0){pageIndex--;UpdatePage();}};
            nextButton.Click+=delegate{if(pageIndex+1<plan.Count){pageIndex++;UpdatePage();}};
            viewport.Resize+=delegate{UpdateSurface();};
            Shown+=delegate{UpdateSurface();};
            UpdatePage();
        }
        private void UpdatePage()
        {
            pageLabel.Text=string.Format(L.T("ページ {0} / {1}"),pageIndex+1,plan.Count);
            sizeLabel.Text=string.Format(L.T("用紙 {0:0.#} × {1:0.#} mm  |  印刷可能 {2:0.#} × {3:0.#} mm"),
                plan.Paper.Width,plan.Paper.Height,plan.Printable.Width,plan.Printable.Height);
            previousButton.Enabled=pageIndex>0;
            nextButton.Enabled=pageIndex+1<plan.Count;
            surface.PageIndex=pageIndex;
            surface.Invalidate();
        }
        private void UpdateSurface()
        {
            if(resizing||surface.Job==null)return;
            resizing=true;
            try
            {
                viewport.AutoScrollPosition=Point.Empty;
                if(zoomBox.SelectedIndex<=0)
                {
                    viewport.AutoScroll=false;
                    surface.Zoom=0;
                    surface.Location=Point.Empty;
                    surface.Size=new Size(Math.Max(1,viewport.ClientSize.Width),Math.Max(1,viewport.ClientSize.Height));
                }
                else
                {
                    viewport.AutoScroll=true;
                    float zoom=new[]{0f,.5f,1f,1.5f,2f}[zoomBox.SelectedIndex];
                    float dpi;
                    using(Graphics g=surface.CreateGraphics())dpi=g.DpiX;
                    surface.Zoom=zoom*dpi/25.4f; // screen pixels per millimetre
                    surface.Location=Point.Empty;
                    surface.Size=new Size(Math.Max(viewport.ClientSize.Width,(int)Math.Ceiling(plan.Paper.Width*surface.Zoom)+48),
                        Math.Max(viewport.ClientSize.Height,(int)Math.Ceiling(plan.Paper.Height*surface.Zoom)+48));
                }
                surface.Invalidate();
            }
            finally{resizing=false;}
        }
    }

    public sealed class LayoutPreviewSurface : Control
    {
        internal LayoutPrintDocument Job;
        internal LayoutPrintDocument.TilePlan Plan;
        internal int PageIndex;
        internal float Zoom;
        public LayoutPreviewSurface()
        {
            DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(226,231,236);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(Job==null||Width<50||Height<50)return;
            float scale=Zoom>0?Zoom:Math.Min((Width-48)/Plan.Paper.Width,(Height-48)/Plan.Paper.Height);
            if(scale<=0)return;
            float w=Plan.Paper.Width*scale,h=Plan.Paper.Height*scale;
            RectangleF paper=new RectangleF((Width-w)/2,(Height-h)/2,w,h);
            using(Brush shadow=new SolidBrush(Color.FromArgb(35,0,0,0)))
                e.Graphics.FillRectangle(shadow,paper.X+4,paper.Y+4,paper.Width,paper.Height);
            Job.DrawPreviewPage(e.Graphics,Plan,PageIndex,paper);
        }
    }
}
