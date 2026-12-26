// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace GerberToLyz
{
    public class EditorCanvas : Control
    {
        public EditorDocument Document {get;set;}
        public List<EditorItem> SelectedItems {get;set;}
        public string Tool="Select";
        public bool ShowGrid=true,Snap=true;
        public double GridStep=5;
        public double RoundedRadius=2;
        public bool TopLeftReference=true;
        public event Action<List<EditorItem>> SelectionChanged;
        public event Action<Point> ContextRequested;
        public event Action<EditorItem> ShapeCreated;
        public event Action EditStarting;
        public event Action EditFinished;
        public event Action<Pt> MousePositionChanged;
        private double zoom=1;
        private PointF pan;
        private Point startScreen,lastScreen;
        private Pt startWorld,currentWorld,originalPosition;
        private readonly Dictionary<EditorItem,Pt> originalCenters=new Dictionary<EditorItem,Pt>();
        private List<EditorItem> rangeBase=new List<EditorItem>();
        private EditorItem pendingSingle;
        private bool panning,drawing,moving,moved,selectingRange;
        public EditorCanvas()
        {
            SelectedItems=new List<EditorItem>();DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(223,231,238);
            SetStyle(ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Default;
        }
        public void Fit(){zoom=1;pan=PointF.Empty;Invalidate();}
        private double ViewScale
        {
            get
            {
                if(Document==null)return 1;
                return Math.Max(0.0001,Math.Min(Math.Max(20,Width-88)/Document.PageWidth,
                    Math.Max(20,Height-88)/Document.PageHeight))*zoom;
            }
        }
        private PointF Origin
        {
            get
            {
                if(Document==null)return PointF.Empty;
                return new PointF((float)((Width-Document.PageWidth*ViewScale)/2+pan.X),
                    (float)((Height-Document.PageHeight*ViewScale)/2+pan.Y));
            }
        }
        private PointF ScreenPoint(Pt p)
        {PointF o=Origin;double s=ViewScale;return new PointF((float)(o.X+p.X*s),(float)(o.Y+p.Y*s));}
        private Pt WorldPoint(Point p)
        {PointF o=Origin;double s=ViewScale;return new Pt((p.X-o.X)/s,(p.Y-o.Y)/s);}
        private Pt SnapPoint(Pt p)
        {
            if(!Snap||GridStep<=0)return p;
            return new Pt(Math.Round(p.X/GridStep)*GridStep,Math.Round(p.Y/GridStep)*GridStep);
        }
        private static double SegmentDistance(Pt v,Pt a,Pt b)
        {
            Pt q=b-a;double length=q.X*q.X+q.Y*q.Y;
            double t=length<1e-18?0:Math.Max(0,Math.Min(1,((v.X-a.X)*q.X+(v.Y-a.Y)*q.Y)/length));
            return Geometry.Distance(v,a+q*t);
        }
        private EditorItem Hit(Pt p)
        {
            if(Document==null)return null;
            double tolerance=6/ViewScale;
            List<EditorItem> items=Document.Items.Where(i=>i.Visible).Reverse().ToList();
            foreach(EditorItem item in items)
            {
                Bounds b=item.WorldBounds();
                if(p.X<b.MinX-tolerance||p.X>b.MaxX+tolerance||p.Y<b.MinY-tolerance||p.Y>b.MaxY+tolerance)continue;
                foreach(EditorPath path in item.Paths)
                {
                    EditorPath q=item.WorldPath(path);
                    if(q.Circle)
                    {if(Math.Abs(Geometry.Distance(p,q.Center)-q.Diameter/2)<tolerance)return item;continue;}
                    for(int i=1;i<q.Points.Count;i++)if(SegmentDistance(p,q.Points[i-1],q.Points[i])<tolerance)return item;
                }
            }
            // Interior selection for normal objects, never intercept other shapes with a page frame.
            foreach(EditorItem item in items.Where(x=>!x.Frame))
            {
                Bounds b=item.WorldBounds();
                if(p.X>=b.MinX&&p.X<=b.MaxX&&p.Y>=b.MinY&&p.Y<=b.MaxY)return item;
            }
            return null;
        }
        private void ChangeSelection(IEnumerable<EditorItem> items)
        {
            SelectedItems=items.Distinct().ToList();
            if(SelectionChanged!=null)SelectionChanged(SelectedItems.ToList());
            Invalidate();
        }
        private void UpdateRangeSelection()
        {
            double left=Math.Min(startWorld.X,currentWorld.X),right=Math.Max(startWorld.X,currentWorld.X);
            double top=Math.Min(startWorld.Y,currentWorld.Y),bottom=Math.Max(startWorld.Y,currentWorld.Y);
            ChangeSelection(rangeBase.Concat(Document.Items.Where(item=>{
                if(!item.Visible)return false;
                Bounds b=item.WorldBounds();
                return b.MinX>=left&&b.MaxX<=right&&b.MinY>=top&&b.MaxY<=bottom;
            })));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);Focus();
            if(Document==null)return;
            if(e.Button==MouseButtons.Middle){panning=true;lastScreen=e.Location;Capture=true;Cursor=Cursors.Hand;return;}
            if(e.Button!=MouseButtons.Left)return;
            startScreen=e.Location;startWorld=WorldPoint(e.Location);currentWorld=startWorld;
            if(Tool!="Select")
            {
                startWorld=SnapPoint(startWorld);currentWorld=startWorld;drawing=true;Capture=true;Invalidate();return;
            }
            EditorItem hit=Hit(startWorld);
            bool ctrl=(ModifierKeys&Keys.Control)!=0;
            if(hit==null)
            {
                rangeBase=ctrl?SelectedItems.ToList():new List<EditorItem>();
                if(!ctrl)ChangeSelection(rangeBase);
                selectingRange=true;Capture=true;Invalidate();return;
            }
            if(ctrl)
            {
                List<EditorItem> next=SelectedItems.ToList();
                if(!next.Remove(hit))next.Add(hit);
                ChangeSelection(next);return;
            }
            if(!SelectedItems.Contains(hit))ChangeSelection(new[]{hit});
            else if(SelectedItems.Count>1)pendingSingle=hit;
            originalPosition=hit.GetReferencePosition(TopLeftReference);
            originalCenters.Clear();
            foreach(EditorItem item in SelectedItems)originalCenters[item]=new Pt(item.X,item.Y);
            moving=true;moved=false;Capture=true;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);if(Document==null)return;
            Pt p=WorldPoint(e.Location);
            if(MousePositionChanged!=null)MousePositionChanged(p);
            if(panning)
            {
                pan=new PointF(pan.X+e.X-lastScreen.X,pan.Y+e.Y-lastScreen.Y);lastScreen=e.Location;
            }
            else if(drawing)currentWorld=SnapPoint(p);
            else if(selectingRange)currentWorld=p;
            else if(moving&&originalCenters.Count>0)
            {
                if(!moved&&Math.Abs(e.X-startScreen.X)+Math.Abs(e.Y-startScreen.Y)>2)
                {
                    if(EditStarting!=null)EditStarting();moved=true;
                }
                if(moved)
                {
                    Pt delta=SnapPoint(originalPosition+p-startWorld)-originalPosition;
                    double dx=Math.Max(-100000-originalCenters.Values.Min(v=>v.X),Math.Min(100000-originalCenters.Values.Max(v=>v.X),delta.X));
                    double dy=Math.Max(-100000-originalCenters.Values.Min(v=>v.Y),Math.Min(100000-originalCenters.Values.Max(v=>v.Y),delta.Y));
                    foreach(var pair in originalCenters){pair.Key.X=pair.Value.X+dx;pair.Key.Y=pair.Value.Y+dy;}
                }
            }
            else return;
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(e.Button==MouseButtons.Middle&&panning){panning=false;Capture=false;Cursor=Tool=="Select"?Cursors.Default:Cursors.Cross;return;}
            if(e.Button==MouseButtons.Right&&Document!=null&&!moving&&!drawing&&!panning&&!selectingRange)
            {
                EditorItem hit=Hit(WorldPoint(e.Location));
                if(hit==null)ChangeSelection(new EditorItem[0]);
                else if(!SelectedItems.Contains(hit))ChangeSelection(new[]{hit});
                if(ContextRequested!=null)ContextRequested(e.Location);
                return;
            }
            if(e.Button!=MouseButtons.Left)return;
            if(drawing)
            {
                drawing=false;currentWorld=SnapPoint(WorldPoint(e.Location));
                if(Math.Abs(e.X-startScreen.X)+Math.Abs(e.Y-startScreen.Y)>3)
                {
                    try
                    {
                        EditorItem item=CreateDraggedShape();
                        if(ShapeCreated!=null)ShapeCreated(item);
                    }
                    catch(Exception ex){MessageBox.Show(this,ex.Message,L.T("図形追加"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                }
            }
            if(selectingRange)
            {
                selectingRange=false;currentWorld=WorldPoint(e.Location);
                if(Math.Abs(e.X-startScreen.X)+Math.Abs(e.Y-startScreen.Y)>3)UpdateRangeSelection();
            }
            if(moving&&moved&&EditFinished!=null)EditFinished();
            else if(moving&&pendingSingle!=null)ChangeSelection(new[]{pendingSingle});
            pendingSingle=null;
            moving=false;moved=false;originalCenters.Clear();Capture=false;Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(!Capture){if(moving&&moved&&EditFinished!=null)EditFinished();moving=false;moved=false;drawing=false;panning=false;selectingRange=false;pendingSingle=null;originalCenters.Clear();Invalidate();}
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);if(Document==null)return;
            Pt p=WorldPoint(e.Location);
            zoom=Math.Max(.1,Math.Min(100,zoom*Math.Pow(1.18,e.Delta/120.0)));
            PointF s=ScreenPoint(p);pan=new PointF(pan.X+e.X-s.X,pan.Y+e.Y-s.Y);Invalidate();
        }
        private EditorItem CreateDraggedShape()
        {
            double radius=RoundedRadius;
            if(Tool=="RoundedRectangle")radius=Math.Min(radius,Math.Min(Math.Abs(currentWorld.X-startWorld.X),Math.Abs(currentWorld.Y-startWorld.Y))/2);
            return EditorItem.Primitive(Tool,startWorld,currentWorld,radius);
        }
        private void DrawPath(Graphics g,EditorPath path,Pen pen)
        {
            if(path.Circle)
            {
                PointF c=ScreenPoint(path.Center);float r=(float)(path.Diameter*ViewScale/2);
                if(r>0)g.DrawEllipse(pen,c.X-r,c.Y-r,2*r,2*r);return;
            }
            if(path.Points.Count<2)return;
            PointF[] pts=path.Points.Select(ScreenPoint).ToArray();
            g.DrawLines(pen,pts);
        }
        private void DrawItem(Graphics g,EditorItem item,bool selected)
        {
            using(Pen outer=new Pen(selected?Color.FromArgb(0,116,204):item.Frame?Color.FromArgb(151,57,182):Color.FromArgb(42,54,66),selected?2:1.15f))
            using(Pen hole=new Pen(selected?Color.FromArgb(0,116,204):Color.FromArgb(12,135,147),selected?1.8f:1.1f))
            {
                foreach(EditorPath path in item.Paths)DrawPath(g,item.WorldPath(path),path.Hole?hole:outer);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(Document==null||Width<10||Height<10)return;
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            PointF origin=Origin,end=ScreenPoint(new Pt(Document.PageWidth,Document.PageHeight));
            RectangleF page=new RectangleF(origin.X,origin.Y,end.X-origin.X,end.Y-origin.Y);
            using(Brush shadow=new SolidBrush(Color.FromArgb(42,0,20,42)))g.FillRectangle(shadow,page.X+4,page.Y+4,page.Width,page.Height);
            g.FillRectangle(Brushes.White,page);
            using(Pen border=new Pen(Color.FromArgb(135,151,165),1))g.DrawRectangle(border,page.X,page.Y,page.Width,page.Height);
            if(ShowGrid&&GridStep>0)
            {
                // Keep grid readable at any zoom; do not change actual snap interval.
                double step=GridStep;
                while(step*ViewScale<9)step*=2;
                Pt top=WorldPoint(new Point(0,0)),bottom=WorldPoint(new Point(Width,Height));
                using(Pen line=new Pen(Color.FromArgb(230,235,240)))
                {
                    double x0=Math.Max(0,Math.Ceiling(top.X/step)*step),x1=Math.Min(Document.PageWidth,bottom.X);
                    for(double x=x0;x<x1;x+=step){float sx=ScreenPoint(new Pt(x,0)).X;g.DrawLine(line,sx,Math.Max(page.Top,0),sx,Math.Min(page.Bottom,Height));}
                    double y0=Math.Max(0,Math.Ceiling(top.Y/step)*step),y1=Math.Min(Document.PageHeight,bottom.Y);
                    for(double y=y0;y<y1;y+=step){float sy=ScreenPoint(new Pt(0,y)).Y;g.DrawLine(line,Math.Max(page.Left,0),sy,Math.Min(page.Right,Width),sy);}
                }
            }
            HashSet<EditorItem> highlighted=new HashSet<EditorItem>(SelectedItems);
            foreach(EditorItem item in Document.Items.Where(v=>v.Visible&&!highlighted.Contains(v)))
                DrawItem(g,item,false);
            foreach(EditorItem selected in SelectedItems.Where(i=>i.Visible))
            {
                DrawItem(g,selected,true);
                Bounds b=selected.WorldBounds();PointF a=ScreenPoint(new Pt(b.MinX,b.MinY)),z=ScreenPoint(new Pt(b.MaxX,b.MaxY));
                using(Pen box=new Pen(Color.FromArgb(0,116,204),1){DashStyle=DashStyle.Dash})
                    g.DrawRectangle(box,a.X-3,a.Y-3,Math.Max(6,z.X-a.X+6),Math.Max(6,z.Y-a.Y+6));
                PointF center=ScreenPoint(selected.GetReferencePosition(TopLeftReference));
                using(Pen cross=new Pen(Color.FromArgb(0,116,204),1))
                {g.DrawLine(cross,center.X-5,center.Y,center.X+5,center.Y);g.DrawLine(cross,center.X,center.Y-5,center.X,center.Y+5);}
            }
            if(selectingRange)
            {
                PointF a=ScreenPoint(startWorld),b=ScreenPoint(currentWorld);
                RectangleF r=RectangleF.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
                using(Brush fill=new SolidBrush(Color.FromArgb(35,0,116,204)))g.FillRectangle(fill,r);
                using(Pen outline=new Pen(Color.FromArgb(0,116,204),1){DashStyle=DashStyle.Dash})g.DrawRectangle(outline,r.X,r.Y,r.Width,r.Height);
            }
            if(drawing)
            {
                try{DrawItem(g,CreateDraggedShape(),true);}catch(ArgumentException){}catch(FormatException){}
            }
            string label=string.Format(L.T("{0:0.###} × {1:0.###} mm   |   {2:0}%   |   上端左 (0, 0)"),Document.PageWidth,Document.PageHeight,zoom*100);
            TextRenderer.DrawText(g,label,Font,new Point(10,10),Color.FromArgb(47,69,89));
        }
    }
}
