// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Xml;
using System.Xml.Serialization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GerberToLyz
{
    public partial class EditorForm : Form
    {
        private EditorDocument document=new EditorDocument();
        private readonly List<EditorDocument> undo=new List<EditorDocument>(),redo=new List<EditorDocument>();
        private List<EditorItem> selection=new List<EditorItem>();
        private EditorItem selected
        {
            get{return selection.Count==1?selection[0]:null;}
            set{selection=value==null?new List<EditorItem>():new List<EditorItem>{value};}
        }
        private bool loading,dirty;
        private bool lastWidth=true;
        private string projectPath="";
        private readonly IniFile ini;
        private readonly string[] kinds={"Select","Rectangle","RoundedRectangle","Circle","Ellipse","Line"};
        private Button[] toolButtons;
        private const int UndoLimit=15;
        private const string MultiClipboardHeader="GerberToLyz.EditorItems.Xml.v1\r\n";
        private const string ShapeClipboardHeader="GerberToLyz.EditorItem.Xml.v1\r\n";
        private PrinterSettings printSettings;
        private PageSettings printerPageSettings;
        public EditorForm()
        {
            InitializeComponent();
            L.ApplyControls(this);
            ini=new IniFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GerberToLyzEditor.ini"));
            decimal savedPageWidth=ini.GetDecimal("PageWidth",250m);
            decimal savedPageHeight=ini.GetDecimal("PageHeight",200m);
            // Migrate the previous default on the first run of this version.
            // Non-default saved page sizes remain unchanged.
            string defaultsRevision=ini.Get("PageDefaultsRevision","");
            if(defaultsRevision!="250x200"&&defaultsRevision!="2.3"&&savedPageWidth==300m&&savedPageHeight==200m)
                savedPageWidth=250m;
            document.PageWidth=(double)Math.Max(0.001m,Math.Min(10000m,savedPageWidth));
            document.PageHeight=(double)Math.Max(0.001m,Math.Min(10000m,savedPageHeight));
            nativeBox.Checked=document.NativeCircles=ini.Get("NativeCircles","True")=="True";
            gridBox.Checked=ini.Get("Grid","True")=="True";
            snapBox.Checked=ini.Get("Snap","True")=="True";
            gridStep.Value=Math.Max(gridStep.Minimum,Math.Min(gridStep.Maximum,ini.GetDecimal("GridStep",5)));
            insetBox.Value=Math.Max(insetBox.Minimum,Math.Min(insetBox.Maximum,ini.GetDecimal("Inset",2)));
            roundedFrameBox.Checked=ini.Get("RoundedFrame","False")=="True";
            frameRadiusBox.Value=Math.Max(frameRadiusBox.Minimum,Math.Min(frameRadiusBox.Maximum,ini.GetDecimal("FrameCornerRadius",2)));
            lblFrameRadius.Enabled=frameRadiusBox.Enabled=roundedFrameBox.Checked;
            roundedFrameBox.CheckedChanged+=delegate{lblFrameRadius.Enabled=frameRadiusBox.Enabled=roundedFrameBox.Checked;};
            topLeftBox.Checked=ini.Get("TopLeftReference","True")=="True";
            drawRadiusBox.Value=Math.Max(drawRadiusBox.Minimum,Math.Min(drawRadiusBox.Maximum,ini.GetDecimal("RoundedRadius",2)));
            toolButtons=new[]{toolSelect,toolRect,toolRoundRect,toolCircle,toolEllipse,toolLine};
            for(int i=0;i<toolButtons.Length;i++)
            {
                string kind=kinds[i];toolButtons[i].Click+=delegate{SetTool(kind);};
            }
            menuNew.Click+=delegate{NewProject();};menuOpen.Click+=delegate{OpenProject();};menuSave.Click+=delegate{SaveProject(false);};
            menuSaveAs.Click+=delegate{SaveProject(true);};menuExit.Click+=delegate{Close();};
            menuBoard.Click+=delegate{AddBoard();};menuLyz.Click+=delegate{AddLyz();};menuPageLyz.Click+=delegate{PageFromLyz();};
            menuExport.Click+=delegate{Export();};
            menuPrintSetup.Click+=delegate{ConfigurePrinterPage();};menuPrintPreview.Click+=delegate{PrintLayout(true);};menuPrint.Click+=delegate{PrintLayout(false);};
            numericButton.Click+=delegate{AddNumeric();};frameButton.Click+=delegate{AddFrame();};
            pageW.ValueChanged+=delegate{if(!loading)ApplyPage();};pageH.ValueChanged+=delegate{if(!loading)ApplyPage();};
            applyButton.Click+=delegate{ApplyItem();};
            menuDuplicate.Click+=delegate{Duplicate();};menuDelete.Click+=delegate{DeleteSelected();};
            menuGroup.Click+=delegate{GroupSelected();};menuUngroup.Click+=delegate{Ungroup();};menuUndo.Click+=delegate{Undo();};menuRedo.Click+=delegate{Redo();};
            menuCopy.Click+=delegate{CopySelected();};menuCut.Click+=delegate{if(CopySelected())DeleteSelected();};
            menuPaste.Click+=delegate{PasteShape();};menuFront.Click+=delegate{Reorder(-1);};menuBack.Click+=delegate{Reorder(1);};
            editMenu.DropDownOpening+=delegate{UpdateEditMenu(true);};
            menuAbout.Click+=delegate{ShowAbout();};
            contextCopy.Click+=delegate{CopySelected();};contextPaste.Click+=delegate{PasteShape();};
            contextDuplicate.Click+=delegate{Duplicate();};contextDelete.Click+=delegate{DeleteSelected();};
            contextGroup.Click+=delegate{GroupSelected();};contextUngroup.Click+=delegate{Ungroup();};
            foreach(ToolStripItem item in shapeContextMenu.Items)if(!(item is ToolStripSeparator))item.Text=L.T(item.Text);
            shapeContextMenu.Opening+=delegate{UpdateEditMenu(true);};
            upButton.Click+=delegate{Reorder(-1);};downButton.Click+=delegate{Reorder(1);};
            fitButton.Click+=delegate{canvas.Fit();};
            nativeBox.CheckedChanged+=delegate{if(loading)return;Remember();document.NativeCircles=nativeBox.Checked;RefreshUi();};
            gridBox.CheckedChanged+=delegate{ApplyView();};snapBox.CheckedChanged+=delegate{ApplyView();};gridStep.ValueChanged+=delegate{ApplyView();};
            topLeftBox.CheckedChanged+=delegate{ChangeReference();};
            drawRadiusBox.ValueChanged+=delegate{ApplyView();};
            widthBox.ValueChanged+=delegate{if(!loading)UpdateAspect(true);};heightBox.ValueChanged+=delegate{if(!loading)UpdateAspect(false);};
            itemList.SelectedIndexChanged+=delegate{
                if(!loading)SetSelection(itemList.SelectedIndices.Cast<int>().Where(i=>i>=0&&i<document.Items.Count).Select(i=>document.Items[i]),false);
            };
            itemList.MouseUp+=delegate(object sender,MouseEventArgs e){
                if(e.Button!=MouseButtons.Right)return;
                int index=itemList.IndexFromPoint(e.Location);
                if(index<0)SetSelection(new EditorItem[0],true);
                else if(!selection.Contains(document.Items[index]))SetSelection(new[]{document.Items[index]},true);
                shapeContextMenu.Show(itemList,e.Location);
            };
            canvas.SelectionChanged+=delegate(List<EditorItem> items){SetSelection(items,true);};
            canvas.ContextRequested+=delegate(Point point){shapeContextMenu.Show(canvas,point);};
            canvas.ShapeCreated+=delegate(EditorItem item){AddItem(item,false);SetTool("Select");};
            canvas.EditStarting+=Remember;canvas.EditFinished+=delegate{RefreshUi();};
            canvas.MousePositionChanged+=delegate(Pt p){mouseLabel.Text=string.Format("X {0:0.000}  Y {1:0.000} mm",p.X,p.Y);};
            foreach(Control c in new Control[]{this,canvas,itemList})
            {
                c.AllowDrop=true;c.DragEnter+=FileDragEnter;c.DragDrop+=FileDragDrop;
            }
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!ConfirmDiscard()){e.Cancel=true;return;}SaveSettings();};
            ApplyView();SetTool("Select");RefreshUi();canvas.Fit();
        }
        private void SetTool(string kind)
        {
            canvas.Tool=kind;canvas.Cursor=kind=="Select"?Cursors.Default:Cursors.Cross;
            lblDrawRadius.Enabled=drawRadiusBox.Enabled=kind=="RoundedRectangle";
            for(int i=0;i<toolButtons.Length;i++)
            {
                bool active=kinds[i]==kind;
                toolButtons[i].BackColor=active?Color.FromArgb(23,93,158):Color.White;
                toolButtons[i].ForeColor=active?Color.White:Color.FromArgb(37,59,80);
            }
            helpLabel.Text=kind=="Select"?L.T("Ctrl+クリック・範囲選択  |  ドラッグ移動  |  右クリックで編集"):(kind=="RoundedRectangle"?L.T("ドラッグで角丸四角形を描画（小さい図形では R を自動縮小）"):L.T("キャンバス上でドラッグして図形を描画"));
        }
        private void ApplyView()
        {canvas.ShowGrid=gridBox.Checked;canvas.Snap=snapBox.Checked;canvas.GridStep=(double)gridStep.Value;canvas.RoundedRadius=(double)drawRadiusBox.Value;canvas.TopLeftReference=topLeftBox.Checked;UpdateReferenceLabels();canvas.Invalidate();}
        private void UpdateReferenceLabels()
        {
            lblX.Text=(topLeftBox.Checked?L.T("左上"):L.T("中心"))+" X (mm)";
            lblY.Text=(topLeftBox.Checked?L.T("左上"):L.T("中心"))+" Y (mm)";
        }
        private void ChangeReference()
        {
            if(selected!=null)
            {
                Pt old=selected.GetReferencePosition(canvas.TopLeftReference);
                Pt next=selected.GetReferencePosition(topLeftBox.Checked);
                SetNum(xBox,(double)xBox.Value+next.X-old.X);
                SetNum(yBox,(double)yBox.Value+next.Y-old.Y);
            }
            ApplyView();
        }
        private void Remember()
        {
            undo.Add(document.Copy());if(undo.Count>UndoLimit)undo.RemoveAt(0);
            redo.Clear();dirty=true;
        }
        private void Undo()
        {
            if(undo.Count==0)return;
            redo.Add(document.Copy());document=undo[undo.Count-1];undo.RemoveAt(undo.Count-1);selected=null;dirty=true;RefreshUi();
        }
        private void Redo()
        {
            if(redo.Count==0)return;
            undo.Add(document.Copy());document=redo[redo.Count-1];redo.RemoveAt(redo.Count-1);selected=null;dirty=true;RefreshUi();
        }
        private void RefreshUi()
        {
            loading=true;
            try
            {
                selection=selection.Where(document.Items.Contains).Distinct().ToList();
                canvas.Document=document;canvas.SelectedItems=selection.ToList();
                SetNum(pageW,document.PageWidth);SetNum(pageH,document.PageHeight);nativeBox.Checked=document.NativeCircles;
                itemList.BeginUpdate();itemList.Items.Clear();
                foreach(EditorItem i in document.Items)itemList.Items.Add((frameBox.Visible&&i.Frame?L.T("[最後に切断] "):"")+(i.Visible?"":L.T("[非表示] "))+i.Name+" ("+i.Paths.Count+")");
                SyncListSelection();itemList.EndUpdate();
                RefreshProperties();
                var outside=document.OutOfPage();
                string warn=outside.Count==0?"":(L.T("   作業領域外: ")+outside.Count+L.T(" 図形（出力不可）"));
                statusLabel.Text=string.Format(L.T("図形 {0}  |  作業領域 {1:0.###} × {2:0.###} mm{3}"),document.Items.Count,document.PageWidth,document.PageHeight,warn);
                statusLabel.ForeColor=outside.Count==0?Color.FromArgb(42,57,72):Color.Firebrick;
                menuExport.Enabled=document.Items.Any(i=>i.Visible)&&outside.Count==0;
                menuPrint.Enabled=menuPrintPreview.Enabled=document.Items.Any(i=>i.Visible)&&outside.Count==0;
                UpdateEditMenu();
                Text="PcbToLyz_Editor Ver.0.01"+(string.IsNullOrEmpty(projectPath)?"":" - "+Path.GetFileName(projectPath))+(dirty?" *":"");
            }
            finally{loading=false;canvas.Invalidate();}
        }
        private void SyncListSelection()
        {
            itemList.ClearSelected();
            HashSet<EditorItem> highlighted=new HashSet<EditorItem>(selection);
            for(int i=0;i<document.Items.Count;i++)
                if(highlighted.Contains(document.Items[i]))itemList.SetSelected(i,true);
        }
        private void SetSelection(IEnumerable<EditorItem> items,bool updateList)
        {
            selection=items.Where(document.Items.Contains).Distinct().ToList();
            canvas.SelectedItems=selection.ToList();
            loading=true;
            try
            {
                if(updateList){itemList.BeginUpdate();try{SyncListSelection();}finally{itemList.EndUpdate();}}
                RefreshProperties();
            }
            finally{loading=false;canvas.Invalidate();}
        }
        private void RefreshProperties()
        {
            bool has=selected!=null;
            properties.Enabled=has;UpdateEditMenu();
            upButton.Enabled=has&&document.Items.IndexOf(selected)>0;
            downButton.Enabled=has&&document.Items.IndexOf(selected)<document.Items.Count-1;
            if(!has){nameBox.Text=selection.Count>1?string.Format(L.T("{0} 図形を選択中"),selection.Count):"";return;}
            nameBox.Text=selected.Name;
            Pt position=selected.GetReferencePosition(topLeftBox.Checked);
            SetNum(xBox,position.X);SetNum(yBox,position.Y);
            cornerRadiusBox.Enabled=selected.RoundedRectangle;
            SetNum(cornerRadiusBox,selected.RoundedRectangle?selected.CornerRadius:0);
            SetNum(widthBox,selected.Width);SetNum(heightBox,selected.Height);SetNum(angleBox,NormalizeAngle(selected.Angle));
            widthBox.Enabled=selected.BaseWidth>Geometry.Eps;
            heightBox.Enabled=selected.BaseHeight>Geometry.Eps;
            mirrorXBox.Checked=selected.MirrorX;mirrorYBox.Checked=selected.MirrorY;
            frameBox.Checked=selected.Frame;visibleBox.Checked=selected.Visible;
        }
        private static double NormalizeAngle(double d){d%=360;if(d>180)d-=360;if(d<-180)d+=360;return d;}
        private static void SetNum(NumericUpDown control,double value)
        {
            if(!EditorDocument.Finite(value))return;
            control.Value=Math.Max(control.Minimum,Math.Min(control.Maximum,(decimal)Math.Max(-1000000,Math.Min(1000000,value))));
        }
        private void UpdateAspect(bool fromWidth)
        {
            if(!aspectBox.Checked||selected==null||selected.Width<Geometry.Eps||selected.Height<Geometry.Eps)return;
            lastWidth=fromWidth;
            loading=true;
            try
            {
                if(fromWidth)SetNum(heightBox,(double)widthBox.Value*selected.Height/selected.Width);
                else SetNum(widthBox,(double)heightBox.Value*selected.Width/selected.Height);
            }
            finally{loading=false;}
        }
        private void ApplyItem()
        {
            if(selected==null)return;
            try
            {
                EditorItem next=selected.Copy();
                next.Name=document.UniqueName(string.IsNullOrWhiteSpace(nameBox.Text)?L.T("図形"):nameBox.Text.Trim(),selected);
                Pt target=next.GetReferencePosition(topLeftBox.Checked);
                if(Math.Abs((double)xBox.Value-target.X)>0.00050001)target.X=(double)xBox.Value;
                if(Math.Abs((double)yBox.Value-target.Y)>0.00050001)target.Y=(double)yBox.Value;
                if(Math.Abs((double)angleBox.Value-NormalizeAngle(next.Angle))>0.00500001)next.Angle=(double)angleBox.Value;
                bool changeW=next.BaseWidth>Geometry.Eps&&Math.Abs((double)widthBox.Value-next.Width)>0.00050001;
                bool changeH=next.BaseHeight>Geometry.Eps&&Math.Abs((double)heightBox.Value-next.Height)>0.00050001;
                if(changeW&&widthBox.Value<=0)throw new ArgumentException(L.T("幅は0より大きい値を入力してください。"));
                if(changeH&&heightBox.Value<=0)throw new ArgumentException(L.T("高さは0より大きい値を入力してください。"));
                if(aspectBox.Checked&&next.Width>Geometry.Eps&&next.Height>Geometry.Eps&&(changeW||changeH))
                {
                    double factor=(changeW&&!changeH)||(changeW&&lastWidth)?(double)widthBox.Value/next.Width:(double)heightBox.Value/next.Height;
                    next.ScaleX*=factor;next.ScaleY*=factor;
                }
                else
                {
                    if(changeW)next.ScaleX=(double)widthBox.Value/next.BaseWidth;
                    if(changeH)next.ScaleY=(double)heightBox.Value/next.BaseHeight;
                }
                if(next.RoundedRectangle)
                {
                    double r=Math.Abs((double)cornerRadiusBox.Value-next.CornerRadius)>0.00050001?(double)cornerRadiusBox.Value:next.CornerRadius;
                    if(changeW||changeH||Math.Abs(r-next.CornerRadius)>1e-10)
                        next.ResizeRoundedRectangle(next.Width,next.Height,r);
                }
                next.MirrorX=mirrorXBox.Checked;next.MirrorY=mirrorYBox.Checked;next.Frame=frameBox.Checked;next.Visible=visibleBox.Checked;
                next.SetReferencePosition(topLeftBox.Checked,target);
                EditorDocument test=new EditorDocument{PageWidth=document.PageWidth,PageHeight=document.PageHeight};test.Items.Add(next);test.Validate();
                int index=document.Items.IndexOf(selected);Remember();document.Items[index]=next;selected=next;RefreshUi();
            }
            catch(Exception ex){Error(ex);}
        }
        private void ApplyPage()
        {
            double w=(double)pageW.Value,h=(double)pageH.Value;
            if(loading||w==document.PageWidth&&h==document.PageHeight)return;
            Remember();document.PageWidth=w;document.PageHeight=h;RefreshUi();canvas.Fit();
        }
        private void AddItem(EditorItem item,bool auto,bool numberBase=true)
        {
            EditorDocument test=new EditorDocument();test.Items.Add(item);test.Validate();
            if(document.Items.Count>=10000)throw new InvalidOperationException(L.T("図形数の上限です。"));
            item.Name=numberBase?document.NextNumberedName(item.Name):document.UniqueName(item.Name,null);
            Remember();
            if(auto)document.AddAuto(item);else document.Items.Add(item);
            selected=item;RefreshUi();
        }
        private void AddNumeric()
        {
            using(ShapeDialog d=new ShapeDialog(document.PageWidth,document.PageHeight,canvas.Tool,(double)drawRadiusBox.Value,topLeftBox.Checked))
            if(d.ShowDialog(this)==DialogResult.OK)
            {
                try{topLeftBox.Checked=d.TopLeftReference;AddItem(d.Item,false);SetTool("Select");}catch(Exception ex){Error(ex);}
            }
        }
        private void AddFrame()
        {
            try
            {
                EditorItem item=document.CreateFrame((double)insetBox.Value,roundedFrameBox.Checked,(double)frameRadiusBox.Value);
                AddItem(item,false);SetTool("Select");
            }
            catch(Exception ex){Error(ex);}
        }
        private List<EditorItem> SelectedInOrder()
        {
            return document.Items.Where(selection.Contains).ToList();
        }
        private void Duplicate()
        {
            if(selection.Count==0)return;
            try{InsertCopiedItems(SelectedInOrder().Select(i=>i.Copy()).ToList());}
            catch(Exception e){Error(e);}
        }
        private bool IsShapeClipboard(string value)
        {
            return value.StartsWith(ShapeClipboardHeader,StringComparison.Ordinal)||value.StartsWith(MultiClipboardHeader,StringComparison.Ordinal);
        }
        private bool HasShapeClipboard()
        {
            try{return Clipboard.ContainsText(TextDataFormat.UnicodeText)&&IsShapeClipboard(Clipboard.GetText(TextDataFormat.UnicodeText));}
            catch(System.Runtime.InteropServices.ExternalException){return false;}
        }
        private bool CanGroup()
        {
            return selection.Count>1&&selection.All(i=>i.Frame==selection[0].Frame&&i.Visible==selection[0].Visible);
        }
        private void UpdateEditMenu(bool checkClipboard=false)
        {
            bool has=selection.Count>0,single=selected!=null;
            menuCopy.Enabled=menuCut.Enabled=menuDuplicate.Enabled=menuDelete.Enabled=has;
            if(checkClipboard)menuPaste.Enabled=HasShapeClipboard();
            menuGroup.Enabled=CanGroup();
            menuUngroup.Enabled=single&&selected.Paths.Count>1;
            menuFront.Enabled=single&&document.Items.IndexOf(selected)>0;
            menuBack.Enabled=single&&document.Items.IndexOf(selected)<document.Items.Count-1;
            menuUndo.Enabled=undo.Count>0;menuRedo.Enabled=redo.Count>0;
            contextCopy.Enabled=contextDuplicate.Enabled=contextDelete.Enabled=has;
            contextPaste.Enabled=menuPaste.Enabled;contextGroup.Enabled=menuGroup.Enabled;contextUngroup.Enabled=menuUngroup.Enabled;
        }
        private bool CopySelected()
        {
            if(selection.Count==0)return false;
            try
            {
                List<EditorItem> items=SelectedInOrder();
                bool single=items.Count==1;
                XmlSerializer serializer=new XmlSerializer(single?typeof(EditorItem):typeof(List<EditorItem>));
                string xml;
                using(StringWriter writer=new StringWriter(CultureInfo.InvariantCulture))
                {serializer.Serialize(writer,single?(object)items[0]:items);xml=writer.ToString();}
                Clipboard.SetText((single?ShapeClipboardHeader:MultiClipboardHeader)+xml,TextDataFormat.UnicodeText);
                menuPaste.Enabled=contextPaste.Enabled=true;return true;
            }
            catch(Exception e){Error(e);return false;}
        }
        private void InsertCopiedItems(List<EditorItem> items)
        {
            if(items.Count==0)return;
            EditorDocument test=new EditorDocument{PageWidth=document.PageWidth,PageHeight=document.PageHeight,NativeCircles=document.NativeCircles,Items=items};
            test.Validate();
            // A common translation preserves the relative positions of all copied shapes.
            double dx=Math.Max(0,Math.Min(5,document.PageWidth-items.Max(i=>i.WorldBounds().MaxX)));
            double dy=Math.Max(0,Math.Min(5,document.PageHeight-items.Max(i=>i.WorldBounds().MaxY)));
            test.Items=document.Items.ToList();
            foreach(EditorItem item in items)
            {
                item.X+=dx;item.Y+=dy;item.Name=test.NextNumberedName(EditorDocument.NumberBase(item.Name));
                test.Items.Add(item);
            }
            test.Validate();
            Remember();document.Items=test.Items;selection=items;SetTool("Select");RefreshUi();
        }
        private void PasteShape()
        {
            try
            {
                string value=Clipboard.ContainsText(TextDataFormat.UnicodeText)?Clipboard.GetText(TextDataFormat.UnicodeText):"";
                if(!IsShapeClipboard(value))return;
                if(value.Length>100000000)throw new FormatException(L.T("クリップボードの図形データが大きすぎます。"));
                bool multi=value.StartsWith(MultiClipboardHeader,StringComparison.Ordinal);
                string xml=value.Substring((multi?MultiClipboardHeader:ShapeClipboardHeader).Length);
                XmlReaderSettings settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=100000000};
                List<EditorItem> items;
                using(StringReader text=new StringReader(xml))
                using(XmlReader reader=XmlReader.Create(text,settings))
                    items=multi?(List<EditorItem>)new XmlSerializer(typeof(List<EditorItem>)).Deserialize(reader):
                        new List<EditorItem>{(EditorItem)new XmlSerializer(typeof(EditorItem)).Deserialize(reader)};
                InsertCopiedItems(items);
            }
            catch(Exception e){Error(e);}
        }
        private void DeleteSelected()
        {
            if(selection.Count==0)return;
            Remember();document.Items.RemoveAll(selection.Contains);selected=null;RefreshUi();
        }
        private void GroupSelected()
        {
            if(selection.Count<2)return;
            if(!CanGroup()){MessageBox.Show(this,L.T(frameBox.Visible?"最後に切断する設定・表示状態が異なる図形は同じグループにできません。":"設定・表示状態が異なる図形は同じグループにできません。"));return;}
            try
            {
                List<EditorItem> items=SelectedInOrder();
                EditorItem group=EditorItem.FromPaths(document.NextNumberedName(L.T("グループ")),items.SelectMany(i=>i.Paths.Select(p=>i.WorldPath(p))));
                group.Frame=items[0].Frame;group.Visible=items[0].Visible;
                int index=document.Items.IndexOf(items[0]);
                EditorDocument test=new EditorDocument{PageWidth=document.PageWidth,PageHeight=document.PageHeight,NativeCircles=document.NativeCircles,Items=document.Items.Where(i=>!selection.Contains(i)).ToList()};
                test.Items.Insert(index,group);test.Validate();
                Remember();document.Items=test.Items;selected=group;SetTool("Select");RefreshUi();
            }
            catch(Exception e){Error(e);}
        }
        private void Reorder(int step)
        {
            if(selected==null)return;
            int i=document.Items.IndexOf(selected),j=i+step;
            if(j<0||j>=document.Items.Count)return;
            Remember();document.Items.RemoveAt(i);document.Items.Insert(j,selected);RefreshUi();
        }
        private void Ungroup()
        {
            if(selected==null||selected.Paths.Count<2)return;
            if(document.Items.Count+selected.Paths.Count-1>10000){MessageBox.Show(this,L.T("グループ解除後の図形数が上限を超えます。"));return;}
            try
            {
                List<EditorItem> parts=new List<EditorItem>();int n=0;
                foreach(EditorPath p in selected.Paths)
                {
                    EditorPath q=selected.WorldPath(p);
                    EditorItem item=EditorItem.FromPaths(selected.Name+" "+(++n),new[]{q});
                    item.Frame=selected.Frame;item.Visible=selected.Visible;parts.Add(item);
                }
                int at=document.Items.IndexOf(selected);
                EditorDocument test=new EditorDocument{PageWidth=document.PageWidth,PageHeight=document.PageHeight,NativeCircles=document.NativeCircles,Items=document.Items.ToList()};
                test.Items.RemoveAt(at);
                for(int k=0;k<parts.Count;k++)
                {
                    parts[k].Name=test.UniqueName(parts[k].Name,null);
                    test.Items.Insert(at+k,parts[k]);
                }
                test.Validate();Remember();document.Items=test.Items;selection=parts;RefreshUi();
            }
            catch(Exception ex){Error(ex);}
        }
        private void AddBoard()
        {
            using(MainForm dialog=new MainForm(true))
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK||dialog.ImportedConversion==null)return;
                try{AddItem(EditorItem.FromConversion(dialog.ImportedName,dialog.ImportedConversion),true,false);SetTool("Select");}
                catch(Exception ex){Error(ex);}
            }
        }
        private void AddLyz()
        {
            using(OpenFileDialog f=new OpenFileDialog{Filter="LaserDRW (*.lyz)|*.lyz",Multiselect=true})
            {
                SetFolder(f,"ImportFolder");
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                ImportLyzFiles(f.FileNames);ini.Set("ImportFolder",Path.GetDirectoryName(f.FileName));
            }
        }
        private void ImportLyzFiles(IEnumerable<string> files)
        {
            List<EditorItem> items=new List<EditorItem>();List<string> errors=new List<string>();
            foreach(string f in files)
            {
                try{items.Add(LyzReader.Read(f));}
                catch(Exception e){errors.Add(Path.GetFileName(f)+": "+e.Message);}
            }
            foreach(EditorItem i in items)
                try{AddItem(i,!keepPositionBox.Checked,false);}catch(Exception e){errors.Add(i.Name+": "+e.Message);}
            if(items.Count>0)SetTool("Select");
            if(errors.Count>0)MessageBox.Show(this,string.Join("\r\n",errors.ToArray()),L.T("読み込みエラー"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        private void PageFromLyz()
        {
            using(OpenFileDialog f=new OpenFileDialog{Filter="LaserDRW (*.lyz)|*.lyz"})
            {
                SetFolder(f,"ImportFolder");if(f.ShowDialog(this)!=DialogResult.OK)return;
                try
                {
                    LyzPage p=LyzReader.ReadPage(f.FileName);
                    Remember();document.PageWidth=p.Width;document.PageHeight=p.Height;RefreshUi();canvas.Fit();
                    statusLabel.Text=L.T("作業領域サイズのみ読み込み: ")+Path.GetFileName(f.FileName);
                }
                catch(Exception e){Error(e);}
            }
        }
        private void FileDragEnter(object sender,DragEventArgs e)
        {if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;}
        private void FileDragDrop(object sender,DragEventArgs e)
        {
            string[] files=(string[])e.Data.GetData(DataFormats.FileDrop);
            if(files.Length==1&&Path.GetExtension(files[0]).Equals(".lyzp",StringComparison.OrdinalIgnoreCase)){LoadProject(files[0]);return;}
            var lyz=files.Where(f=>Path.GetExtension(f).Equals(".lyz",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(lyz.Length>0)ImportLyzFiles(lyz);
            if(lyz.Length!=files.Length)MessageBox.Show(this,L.T("LYZはドラッグ＆ドロップできます。Gerber/Excellonは「PCB追加」から指定してください。"));
        }
        private void NewProject()
        {
            if(!ConfirmDiscard())return;
            document=new EditorDocument{PageWidth=document.PageWidth,PageHeight=document.PageHeight,NativeCircles=document.NativeCircles};
            projectPath="";dirty=false;selected=null;undo.Clear();redo.Clear();RefreshUi();canvas.Fit();
        }
        private void OpenProject()
        {
            using(OpenFileDialog f=new OpenFileDialog{Filter=L.T("LYZ編集プロジェクト (*.lyzp)|*.lyzp")})
            {SetFolder(f,"ProjectFolder");if(f.ShowDialog(this)==DialogResult.OK)LoadProject(f.FileName);}
        }
        private void LoadProject(string path)
        {
            if(!ConfirmDiscard())return;
            try
            {
                EditorDocument loaded=EditorDocument.Load(path);
                bool namesChanged=loaded.EnsureUniqueNames();
                document=loaded;projectPath=path;selected=null;undo.Clear();redo.Clear();dirty=namesChanged;
                ini.Set("ProjectFolder",Path.GetDirectoryName(path));RefreshUi();canvas.Fit();
            }
            catch(Exception e){Error(e);}
        }
        private bool SaveProject(bool saveAs)
        {
            ValidateChildren();
            string path=projectPath;
            if(saveAs||string.IsNullOrEmpty(path))
            {
                using(SaveFileDialog f=new SaveFileDialog{Filter=L.T("LYZ編集プロジェクト (*.lyzp)|*.lyzp"),DefaultExt="lyzp",AddExtension=true,OverwritePrompt=true})
                {
                    SetFolder(f,"ProjectFolder");f.FileName=string.IsNullOrEmpty(path)?"drawing.lyzp":Path.GetFileName(path);
                    if(f.ShowDialog(this)!=DialogResult.OK)return false;path=f.FileName;
                }
            }
            try{document.Save(path);projectPath=path;dirty=false;ini.Set("ProjectFolder",Path.GetDirectoryName(path));RefreshUi();return true;}
            catch(Exception e){Error(e);return false;}
        }
        private bool ConfirmDiscard()
        {
            if(!dirty)return true;
            DialogResult r=MessageBox.Show(this,L.T("未保存の編集があります。保存しますか？"),L.T("確認"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
            return r==DialogResult.No||(r==DialogResult.Yes&&SaveProject(false));
        }
        private void Export()
        {
            try
            {
                ValidateChildren();
                byte[] bytes=document.Encode();
                using(SaveFileDialog f=new SaveFileDialog{Filter="LaserDRW (*.lyz)|*.lyz",DefaultExt="lyz",AddExtension=true,OverwritePrompt=true})
                {
                    SetFolder(f,"OutputFolder");f.FileName=string.IsNullOrEmpty(projectPath)?"drawing.lyz":Path.GetFileNameWithoutExtension(projectPath)+".lyz";
                    if(f.ShowDialog(this)!=DialogResult.OK)return;
                    File.WriteAllBytes(f.FileName,bytes);ini.Set("OutputFolder",Path.GetDirectoryName(f.FileName));
                    statusLabel.Text=L.T("LYZ出力完了: ")+f.FileName;
                    MessageBox.Show(this,L.T("LYZを出力しました。LaserDRWで作業領域・加工寸法・向き・切断順序を確認してください。"),L.T("出力"),MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
            }
            catch(Exception e){Error(e);}
        }
        private void EnsurePrinterSettings()
        {
            if(printSettings!=null)return;
            PrinterSettings settings=new PrinterSettings();
            PageSettings page=(PageSettings)settings.DefaultPageSettings.Clone();
            page.Landscape=document.PageWidth>document.PageHeight;
            printSettings=settings;printerPageSettings=page;
        }
        private void ConfigurePrinterPage()
        {
            try
            {
                EnsurePrinterSettings();
                using(PageSetupDialog d=new PageSetupDialog())
                {
                    d.PrinterSettings=(PrinterSettings)printSettings.Clone();
                    d.PageSettings=(PageSettings)printerPageSettings.Clone();
                    d.PageSettings.PrinterSettings=d.PrinterSettings;
                    d.AllowMargins=false;d.AllowOrientation=true;d.AllowPaper=true;d.AllowPrinter=true;
                    if(d.ShowDialog(this)==DialogResult.OK)
                    {printSettings=d.PrinterSettings;printerPageSettings=d.PageSettings;}
                }
            }
            catch(Exception e){Error(e);}
        }
        private void PrintLayout(bool preview)
        {
            try
            {
                ValidateChildren();
                if(!document.Items.Any(i=>i.Visible))return;
                if(document.OutOfPage().Count!=0)throw new InvalidOperationException(L.T("作業領域外の図形があります。作業領域内に移動してから印刷してください。"));
                document.Validate();EnsurePrinterSettings();
                bool printFromPreview=false;
                using(LayoutPrintDocument job=new LayoutPrintDocument(document.Copy()))
                {
                    job.PrinterSettings=(PrinterSettings)printSettings.Clone();
                    job.DefaultPageSettings=(PageSettings)printerPageSettings.Clone();
                    job.DefaultPageSettings.PrinterSettings=job.PrinterSettings;
                    job.DocumentName=string.IsNullOrEmpty(projectPath)?"PcbToLyz_Editor":Path.GetFileNameWithoutExtension(projectPath);
                    if(!preview)
                    {
                        using(PrintDialog dialog=new PrintDialog())
                        {
                            dialog.Document=job;dialog.UseEXDialog=true;
                            dialog.AllowSomePages=false;dialog.AllowSelection=false;dialog.AllowCurrentPage=false;
                            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                        }
                    }
                    job.DefaultPageSettings.PrinterSettings=job.PrinterSettings;
                    if(!job.PrinterSettings.IsValid)throw new InvalidOperationException(L.T("使用できるプリンターがありません。"));
                    int pages=job.EstimatePageCount();
                    if(!preview&&pages>1&&MessageBox.Show(this,string.Format(L.T("原寸1:1で {0} ページに分割して印刷します。続行しますか？"),pages),L.T("印刷"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                    if(preview)
                    {
                        using(LayoutPrintPreviewForm dialog=new LayoutPrintPreviewForm(job))
                            printFromPreview=dialog.ShowDialog(this)==DialogResult.OK;
                    }
                    else job.Print();
                    printSettings=(PrinterSettings)job.PrinterSettings.Clone();
                    printerPageSettings=(PageSettings)job.DefaultPageSettings.Clone();
                }
                if(printFromPreview)PrintLayout(false);
            }
            catch(Exception e){Error(e);}
        }
        private void SetFolder(FileDialog f,string key){string path=ini.Get(key,"");if(Directory.Exists(path))f.InitialDirectory=path;}
        private void SaveSettings()
        {
            try{ini.Set("PageDefaultsRevision","250x200");ini.Set("PageWidth",document.PageWidth);ini.Set("PageHeight",document.PageHeight);ini.Set("NativeCircles",document.NativeCircles);
                ini.Set("Grid",gridBox.Checked);ini.Set("Snap",snapBox.Checked);ini.Set("GridStep",gridStep.Value);ini.Set("Inset",insetBox.Value);ini.Set("RoundedFrame",roundedFrameBox.Checked);ini.Set("FrameCornerRadius",frameRadiusBox.Value);ini.Set("TopLeftReference",topLeftBox.Checked);ini.Set("RoundedRadius",drawRadiusBox.Value);ini.Save();}
            catch(Exception e){MessageBox.Show(this,L.T("設定保存不可: ")+e.Message);}
        }
        private void ShowAbout()
        {
            System.Reflection.Assembly assembly=typeof(EditorForm).Assembly;
            var versionInfo=(System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(assembly,typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            string version=versionInfo==null?assembly.GetName().Version.ToString():versionInfo.InformationalVersion;
            string copyright="Copyright (C) 2026 Yamasho";
            MessageBox.Show(this,"PcbToLyz_Editor\r\nVersion "+version+"\r\n\r\n"+copyright+
                "\r\nLYZ format reference: Copyright (C) 2017 Scorch\r\n\r\nLicense: GNU General Public License Version 2 or later (GPL-2.0-or-later)",
                "ABOUT",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        private void Error(Exception e){MessageBox.Show(this,e.Message,L.T("エラー"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            if(keyData==(Keys.Control|Keys.Shift|Keys.S)){SaveProject(true);return true;}
            if(keyData==(Keys.Control|Keys.S)){SaveProject(false);return true;}
            if(keyData==(Keys.Control|Keys.P)){PrintLayout(false);return true;}
            if(keyData==(Keys.Control|Keys.O)){OpenProject();return true;}
            if(keyData==(Keys.Control|Keys.N)){NewProject();return true;}
            if(keyData==Keys.Escape){SetTool("Select");return true;}
            if(!properties.ContainsFocus&&!pageGroup.ContainsFocus&&!frameGroup.ContainsFocus&&!viewGroup.ContainsFocus&&!drawRadiusBox.ContainsFocus)
            {
                if(keyData==(Keys.Control|Keys.C)){CopySelected();return true;}
                if(keyData==(Keys.Control|Keys.X)){if(CopySelected())DeleteSelected();return true;}
                if(keyData==(Keys.Control|Keys.V)){PasteShape();return true;}
                if(keyData==(Keys.Control|Keys.Z)){Undo();return true;}
                if(keyData==(Keys.Control|Keys.Y)){Redo();return true;}
                if(keyData==(Keys.Control|Keys.D)){Duplicate();return true;}
                if(keyData==(Keys.Control|Keys.G)){GroupSelected();return true;}
                if(keyData==(Keys.Control|Keys.Shift|Keys.G)){Ungroup();return true;}
                if(keyData==Keys.Delete){DeleteSelected();return true;}
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
    }
}
