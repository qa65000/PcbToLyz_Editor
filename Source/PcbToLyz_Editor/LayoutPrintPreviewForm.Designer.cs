// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System.Drawing;
using System.Windows.Forms;

namespace GerberToLyz
{
    partial class LayoutPrintPreviewForm
    {
        private Panel toolbar,viewport;
        private LayoutPreviewSurface surface;
        private Button previousButton,nextButton,printButton,closeButton;
        private ComboBox zoomBox;
        private Label pageLabel,sizeLabel;
        private void InitializeComponent()
        {
            this.toolbar=new Panel();
            this.viewport=new Panel();
            this.surface=new LayoutPreviewSurface();
            this.previousButton=new Button();
            this.nextButton=new Button();
            this.printButton=new Button();
            this.closeButton=new Button();
            this.zoomBox=new ComboBox();
            this.pageLabel=new Label();
            this.sizeLabel=new Label();
            this.SuspendLayout();
            this.toolbar.SuspendLayout();
            this.viewport.SuspendLayout();
            this.toolbar.Location=new Point(0,0);
            this.toolbar.Size=new Size(1000,45);
            this.toolbar.Dock=DockStyle.Top;
            this.previousButton.Location=new Point(10,8);
            this.previousButton.Size=new Size(78,29);
            this.previousButton.Text="前ページ";
            this.nextButton.Location=new Point(94,8);
            this.nextButton.Size=new Size(78,29);
            this.nextButton.Text="次ページ";
            this.pageLabel.Location=new Point(182,13);
            this.pageLabel.Size=new Size(122,22);
            this.zoomBox.Location=new Point(306,10);
            this.zoomBox.Size=new Size(114,26);
            this.zoomBox.DropDownStyle=ComboBoxStyle.DropDownList;
            this.printButton.Location=new Point(814,8);
            this.printButton.Size=new Size(82,29);
            this.printButton.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            this.printButton.Text="印刷";
            this.printButton.DialogResult=DialogResult.OK;
            this.closeButton.Location=new Point(906,8);
            this.closeButton.Size=new Size(82,29);
            this.closeButton.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            this.closeButton.Text="閉じる";
            this.closeButton.DialogResult=DialogResult.Cancel;
            this.sizeLabel.Dock=DockStyle.Bottom;
            this.sizeLabel.Height=26;
            this.sizeLabel.TextAlign=ContentAlignment.MiddleCenter;
            this.viewport.Dock=DockStyle.Fill;
            this.viewport.AutoScroll=false;
            this.viewport.BackColor=Color.FromArgb(226,231,236);
            this.surface.Location=Point.Empty;
            this.surface.Size=new Size(1000,669);
            this.viewport.Controls.Add(this.surface);
            this.toolbar.Controls.AddRange(new Control[]{this.previousButton,this.nextButton,this.pageLabel,this.zoomBox,this.printButton,this.closeButton});
            this.Controls.Add(this.viewport);
            this.Controls.Add(this.sizeLabel);
            this.Controls.Add(this.toolbar);
            this.AutoScaleMode=AutoScaleMode.Font;
            this.AutoScaleDimensions=new SizeF(7F,15F);
            this.Font=new Font("Meiryo UI",9F);
            this.ClientSize=new Size(1000,740);
            this.MinimumSize=new Size(730,450);
            this.Text="印刷プレビュー";
            this.StartPosition=FormStartPosition.CenterParent;
            this.ShowInTaskbar=false;
            this.ShowIcon=false;
            this.CancelButton=this.closeButton;
            this.toolbar.ResumeLayout(false);
            this.viewport.ResumeLayout(false);
            this.ResumeLayout(false);
        }
    }
}
