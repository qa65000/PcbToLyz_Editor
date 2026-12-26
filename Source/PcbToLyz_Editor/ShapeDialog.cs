// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Windows.Forms;

namespace GerberToLyz
{
    public partial class ShapeDialog : Form
    {
        public EditorItem Item {get;private set;}
        private readonly string[] kinds={"Rectangle","RoundedRectangle","Circle","Ellipse","Line"};
        public bool TopLeftReference { get { return topLeftBox.Checked; } }
        public ShapeDialog(double pageWidth,double pageHeight,string kind,double radius,bool topLeft)
        {
            InitializeComponent();
            L.ApplyControls(this);
            kindBox.Items.AddRange(new object[]{L.T("四角形"),L.T("角丸四角形"),L.T("円"),L.T("楕円"),L.T("直線")});
            kindBox.SelectedIndex=Math.Max(0,Array.IndexOf(kinds,kind));
            xBox.Value=(decimal)Math.Min(10000,pageWidth/2);yBox.Value=(decimal)Math.Min(10000,pageHeight/2);
            widthBox.Value=(decimal)Math.Max(.001,Math.Min(pageWidth/2,40));heightBox.Value=(decimal)Math.Max(.001,Math.Min(pageHeight/2,30));
            radiusBox.Value=(decimal)Math.Max(0.001,Math.Min(5000,radius));
            topLeftBox.Checked=topLeft;
            SyncCircle();
            if(topLeft){xBox.Value-=widthBox.Value/2;yBox.Value-=heightBox.Value/2;}
            UpdateLabels();
            topLeftBox.CheckedChanged+=delegate
            {
                decimal direction=TopLeftReference?-1m:1m;
                xBox.Value=Math.Max(xBox.Minimum,Math.Min(xBox.Maximum,xBox.Value+direction*widthBox.Value/2));
                yBox.Value=Math.Max(yBox.Minimum,Math.Min(yBox.Maximum,yBox.Value+direction*heightBox.Value/2));
                UpdateLabels();
            };
            kindBox.SelectedIndexChanged+=delegate{SyncCircle();};
            widthBox.ValueChanged+=delegate{SyncCircle();};
            okButton.Click+=delegate{AcceptShape();};cancelButton.Click+=delegate{DialogResult=DialogResult.Cancel;Close();};
            SyncCircle();
        }
        private void UpdateLabels()
        {
            labelX.Text=(TopLeftReference?L.T("左上"):L.T("中心"))+" X (mm)";
            labelY.Text=(TopLeftReference?L.T("左上"):L.T("中心"))+" Y (mm)";
        }
        private void SyncCircle()
        {
            bool circle=kinds[kindBox.SelectedIndex]=="Circle";
            radiusBox.Enabled=kinds[kindBox.SelectedIndex]=="RoundedRectangle";
            heightBox.Enabled=!circle;if(circle)heightBox.Value=widthBox.Value;
        }
        private void AcceptShape()
        {
            try
            {
                double x=(double)xBox.Value,y=(double)yBox.Value,w=(double)widthBox.Value,h=(double)heightBox.Value;
                Item=EditorItem.Primitive(kinds[kindBox.SelectedIndex],new Pt(0,0),new Pt(w,h),(double)radiusBox.Value);
                Item.Frame=frameBox.Checked;Item.SetReferencePosition(TopLeftReference,new Pt(x,y));
                DialogResult=DialogResult.OK;Close();
            }
            catch(Exception e){MessageBox.Show(this,e.Message,L.T("図形追加"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}
