// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System.Drawing;
using System.Windows.Forms;
namespace GerberToLyz
{
    partial class ShapeDialog
    {
        private ComboBox kindBox;
        private NumericUpDown xBox,yBox,widthBox,heightBox,radiusBox;
        private CheckBox frameBox,topLeftBox;
        private Button okButton,cancelButton;
        private Label labelKind,labelX,labelY,labelW,labelH,labelRadius;
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(ShapeDialog));
            this.kindBox=new ComboBox();
            this.xBox=new NumericUpDown();this.yBox=new NumericUpDown();
            this.widthBox=new NumericUpDown();this.heightBox=new NumericUpDown();
            this.radiusBox=new NumericUpDown();this.labelRadius=new Label();this.topLeftBox=new CheckBox();
            this.frameBox=new CheckBox();this.okButton=new Button();this.cancelButton=new Button();
            this.labelKind=new Label();this.labelX=new Label();this.labelY=new Label();this.labelW=new Label();this.labelH=new Label();
            ((System.ComponentModel.ISupportInitialize)(this.xBox)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.yBox)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.widthBox)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.heightBox)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.radiusBox)).BeginInit();
            this.SuspendLayout();
            this.labelKind.Location=new Point(16,18);this.labelKind.Size=new Size(125,24);this.labelKind.Text="図形";
            this.kindBox.Location=new Point(150,15);this.kindBox.Size=new Size(170,26);this.kindBox.DropDownStyle=ComboBoxStyle.DropDownList;
            this.labelX.Location=new Point(16,56);this.labelX.Size=new Size(130,24);this.labelX.Text="中心 X (mm)";
            this.xBox.Location=new Point(150,52);this.xBox.Size=new Size(170,26);this.xBox.DecimalPlaces=3;this.xBox.Minimum=-10000;this.xBox.Maximum=10000;
            this.labelY.Location=new Point(16,92);this.labelY.Size=new Size(130,24);this.labelY.Text="中心 Y (mm)";
            this.yBox.Location=new Point(150,88);this.yBox.Size=new Size(170,26);this.yBox.DecimalPlaces=3;this.yBox.Minimum=-10000;this.yBox.Maximum=10000;
            this.labelW.Location=new Point(16,128);this.labelW.Size=new Size(130,24);this.labelW.Text="幅 / φ (mm)";
            this.widthBox.Location=new Point(150,124);this.widthBox.Size=new Size(170,26);this.widthBox.DecimalPlaces=3;this.widthBox.Minimum=0;this.widthBox.Maximum=10000;
            this.labelH.Location=new Point(16,164);this.labelH.Size=new Size(130,24);this.labelH.Text="高さ (mm)";
            this.heightBox.Location=new Point(150,160);this.heightBox.Size=new Size(170,26);this.heightBox.DecimalPlaces=3;this.heightBox.Maximum=10000;
            this.labelRadius.Location=new Point(16,200);this.labelRadius.Size=new Size(130,24);this.labelRadius.Text="角丸 R (mm)";
            this.radiusBox.Location=new Point(150,196);this.radiusBox.Size=new Size(170,26);this.radiusBox.DecimalPlaces=3;this.radiusBox.Minimum=0.001m;this.radiusBox.Maximum=5000m;this.radiusBox.Value=2m;this.radiusBox.Increment=0.5m;
            this.topLeftBox.Location=new Point(16,232);this.topLeftBox.Size=new Size(304,24);this.topLeftBox.Text="図形の左上を座標基準にする";
            this.topLeftBox.Name="topLeftBox";this.radiusBox.Name="radiusBox";this.labelRadius.Name="labelRadius";
            this.frameBox.Location=new Point(16,262);this.frameBox.Size=new Size(304,24);this.frameBox.Text="最後に切断する";
            this.frameBox.Visible=false;this.frameBox.TabStop=false;
            this.okButton.Location=new Point(150,266);this.okButton.Size=new Size(80,32);this.okButton.Text="追加";
            this.cancelButton.Location=new Point(236,266);this.cancelButton.Size=new Size(84,32);this.cancelButton.Text="取消";
            this.Controls.Add(this.labelKind);this.Controls.Add(this.kindBox);this.Controls.Add(this.labelX);this.Controls.Add(this.labelY);
            this.Controls.Add(this.labelW);this.Controls.Add(this.labelH);this.Controls.Add(this.xBox);this.Controls.Add(this.yBox);
            this.Controls.Add(this.widthBox);this.Controls.Add(this.heightBox);this.Controls.Add(this.frameBox);
            this.Controls.Add(this.labelRadius);this.Controls.Add(this.radiusBox);this.Controls.Add(this.topLeftBox);
            this.Controls.Add(this.okButton);this.Controls.Add(this.cancelButton);
            this.AcceptButton=this.okButton;this.CancelButton=this.cancelButton;
            this.AutoScaleMode=AutoScaleMode.Font;this.AutoScaleDimensions=new SizeF(7F,15F);
            this.Font=new Font("Meiryo UI",9F);this.ClientSize=new Size(338,314);
            this.FormBorderStyle=FormBorderStyle.FixedDialog;this.MaximizeBox=false;this.MinimizeBox=false;this.StartPosition=FormStartPosition.CenterParent;
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Text="図形を数値で追加";
            ((System.ComponentModel.ISupportInitialize)(this.xBox)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.yBox)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.widthBox)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.heightBox)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.radiusBox)).EndInit();
            this.ResumeLayout(false);
        }
    }
}
