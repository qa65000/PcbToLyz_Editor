// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GerberToLyz
{
    public partial class MainForm : Form
    {
        private readonly IniFile ini;
        private Conversion current;
        private ConvertOptions options;
        private bool loading=true;
        private bool importMode;
        private int combinedExportMode;
        public Conversion ImportedConversion {get;private set;}
        public string ImportedName {get;private set;}
        public MainForm() : this(false) {}
        public MainForm(bool importMode)
        {
            this.importMode=importMode;
            InitializeComponent();
            L.ApplyControls(this);
            zeros.DropDownWidth=160;exportMode.DropDownWidth=190;
            rotation.Items.AddRange(new object[]{"0","90","180","270"});rotation.SelectedIndex=0;
            zeros.Items.AddRange(new object[]{L.T("自動 (Auto)"),L.T("小数 (Decimal)"),L.T("前方ゼロ省略"),L.T("後方ゼロ省略")});zeros.SelectedIndex=0;
            format.Items.AddRange(new object[]{L.T("自動"),"2:4","2:5","3:2","3:3","3:4","4:2","4:4","4:6"});format.SelectedIndex=0;
            exportMode.Items.AddRange(new object[]{L.T("外形＋ドリル"),L.T("ドリルのみ"),L.T("外形のみ")});exportMode.SelectedIndex=0;
            ini=new IniFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GerberToLyz.ini"));
            LoadSettings();
            combinedExportMode=exportMode.SelectedIndex;
            btnOutline.Click+=delegate{BrowseOutline();};
            btnClearOutline.Click+=delegate{outlineText.Clear();};
            exportMode.SelectionChangeCommitted+=delegate
            {
                if(HasOutline&&HasDrills)combinedExportMode=exportMode.SelectedIndex;
            };
            btnDrill.Click+=delegate{BrowseDrill();};
            btnRemove.Click+=delegate{while(drillList.SelectedIndices.Count>0)drillList.Items.RemoveAt(drillList.SelectedIndices[0]);Dirty();};
            btnClear.Click+=delegate{drillList.Items.Clear();Dirty();};
            btnUpdate.Click+=delegate{Build(true);};
            btnExport.Click+=delegate{if(this.importMode)ImportToEditor();else Export();};
            if(importMode){Text=L.T("PCBデータをエディターに追加");btnExport.Text=L.T("エディターに追加");}
            btnFit.Click+=delegate{preview.Fit();};
            outlineText.TextChanged+=delegate
            {
                string path=outlineText.Text.Trim();
                if(File.Exists(path))RememberInputFolder(path);
                Dirty();
            };
            foreach(NumericUpDown n in new[]{arcTol,joinTol,kerf,margin})n.ValueChanged+=delegate{Dirty();};
            foreach(CheckBox check in new[]{mirrorX,mirrorY,drillFirst})check.CheckedChanged+=delegate{Dirty();};
            foreach(ComboBox combo in new[]{rotation,zeros,format})combo.SelectedIndexChanged+=delegate{Dirty();};
            DragEnter+=OnFileDragEnter;DragDrop+=OnFileDragDrop;
            foreach(Control ctrl in new Control[]{preview,outlineText,drillList}){ctrl.AllowDrop=true;ctrl.DragEnter+=OnFileDragEnter;ctrl.DragDrop+=OnFileDragDrop;}
            FormClosing+=delegate{SaveSettings();};
            loading=false;
            Dirty();
        }
        private void OnFileDragEnter(object sender,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;}
        private void OnFileDragDrop(object sender,DragEventArgs e)
        {
            string[] files=(string[])e.Data.GetData(DataFormats.FileDrop);
            foreach(string path in files)
            {
                string ext=Path.GetExtension(path).ToLowerInvariant();
                if(new[]{".gbr",".gml",".gko",".gm1",".ger",".pho"}.Contains(ext)){outlineText.Text=path;RememberInputFolder(path);}
                else if(new[]{".drl",".txt",".xln",".exc",".ncd"}.Contains(ext)){AddDrill(path);RememberInputFolder(path);}
                else MessageBox.Show(this,L.T("非対応拡張子: ")+Path.GetFileName(path));
            }
            Dirty();
        }
        private void AddDrill(string path)
        {
            if(!drillList.Items.Cast<string>().Contains(path,StringComparer.OrdinalIgnoreCase))drillList.Items.Add(path);
        }
        private void BrowseOutline()
        {
            using(OpenFileDialog d=new OpenFileDialog())
            {
                d.Filter=L.T("Gerber外形 (*.gbr;*.gml;*.gko;*.gm1;*.ger;*.pho)|*.gbr;*.gml;*.gko;*.gm1;*.ger;*.pho|すべてのファイル (*.*)|*.*");
                SetInputDirectory(d,"OutlineFolder","DrillFolder");
                if(d.ShowDialog(this)==DialogResult.OK){outlineText.Text=d.FileName;RememberInputFolder(d.FileName);}
            }
        }
        private void BrowseDrill()
        {
            using(OpenFileDialog d=new OpenFileDialog())
            {
                d.Multiselect=true;d.Filter=L.T("Excellon (*.drl;*.txt;*.xln;*.exc;*.ncd)|*.drl;*.txt;*.xln;*.exc;*.ncd|すべてのファイル (*.*)|*.*");
                SetInputDirectory(d,"DrillFolder","OutlineFolder");
                if(d.ShowDialog(this)==DialogResult.OK){foreach(string f in d.FileNames)AddDrill(f);RememberInputFolder(d.FileName);Dirty();}
            }
        }
        // Both input dialogs follow the last explicitly selected PCB folder.
        // Retain the original INI keys for compatibility with previous versions.
        private void RememberInputFolder(string filePath)
        {
            if(!File.Exists(filePath))return;
            string folder=Path.GetDirectoryName(Path.GetFullPath(filePath));
            if(!Directory.Exists(folder))return;
            ini.Set("OutlineFolder",folder);
            ini.Set("DrillFolder",folder);
        }
        private void SetInputDirectory(FileDialog d,string key,string fallbackKey)
        {
            string folder=ini.Get(key,"");
            if(!Directory.Exists(folder))folder=ini.Get(fallbackKey,"");
            SetDirectory(d,folder);
            d.RestoreDirectory=true;
        }
        private static void SetDirectory(FileDialog d,string folder){if(Directory.Exists(folder))d.InitialDirectory=folder;}
        private bool HasOutline {get{return !string.IsNullOrWhiteSpace(outlineText.Text);}}
        private bool HasDrills {get{return drillList.Items.Count>0;}}
        private string SourceFile()
        {
            return HasOutline?outlineText.Text.Trim():(HasDrills?(string)drillList.Items[0]:"");
        }
        private void UpdateInputMode()
        {
            bool outline=HasOutline, drills=HasDrills;
            exportMode.Enabled=outline&&drills;
            exportMode.SelectedIndex=outline&&drills?combinedExportMode:drills?1:outline?2:0;
            btnUpdate.Enabled=outline||drills;
            btnClearOutline.Enabled=outline;
        }
        private void Dirty()
        {
            if(loading)return;current=null;preview.Data=null;btnExport.Enabled=false;
            UpdateInputMode();
            summary.Text=L.T("未変換");
            status.Text=HasOutline||HasDrills?L.T("プレビュー更新を押してください。"):L.T("外形GerberまたはExcellonドリルを選択してください。");
            log.Text="";
        }
        private ConvertOptions Options()
        {
            ConvertOptions o=new ConvertOptions();
            o.ArcTolerance=(double)arcTol.Value;o.JoinTolerance=(double)joinTol.Value;
            o.Kerf=(double)kerf.Value;o.Margin=(double)margin.Value;o.DrillFirst=drillFirst.Checked;
            o.MirrorX=mirrorX.Checked;o.MirrorY=mirrorY.Checked;o.Rotation=int.Parse(rotation.Text);
            o.DrillZeros=new[]{"Auto","Decimal","Leading","Trailing"}[zeros.SelectedIndex];
            if(format.SelectedIndex>0){string[] f=format.Text.Split(':');o.DrillWhole=int.Parse(f[0]);o.DrillFraction=int.Parse(f[1]);}
            return o;
        }
        private bool Build(bool showError)
        {
            try
            {
                Cursor=Cursors.WaitCursor;options=Options();
                current=Converter.Build(outlineText.Text.Trim(),drillList.Items.Cast<string>(),options);
                preview.Data=current;
                if(current.Contours==0) {exportMode.SelectedIndex=1;exportMode.Enabled=false;}
                else if(current.Holes+current.Slots==0) {exportMode.SelectedIndex=2;exportMode.Enabled=false;}
                else {exportMode.Enabled=true;exportMode.SelectedIndex=combinedExportMode;}
                btnExport.Enabled=true;
                summary.Text=string.Format(L.T("図面 {0:F3} × {1:F3} mm   穴 {2}   長穴 {3}   外形 {4}   線分 {5:N0}"),
                    current.Bounds.Width,current.Bounds.Height,current.Holes,current.Slots,current.Contours,current.SegmentCount);
                string tools=string.Join(" / ",current.Paths.Where(p=>p.Drill).GroupBy(p=>p.Diameter).OrderBy(g=>g.Key).Select(g=>string.Format("φ{0:0.###} × {1}",g.Key,g.Count())).ToArray());
                log.Text=L.T("工具径 (mm): ")+(tools.Length==0?L.T("なし"):tools)+"\r\n"+
                    string.Format(L.T("LYZ作業領域: {0:F3} × {1:F3} mm (余白込み)\r\n"),current.Bounds.Width+options.Margin,current.Bounds.Height+options.Margin)+
                    (current.Warnings.Count==0?L.T("警告なし"):string.Join("\r\n",current.Warnings.ToArray()));
                status.Text=current.Warnings.Count==0?L.T("変換準備完了"):L.T("警告あり：ログを確認してください。");
                return true;
            }
            catch(Exception ex)
            {
                current=null;preview.Data=null;btnExport.Enabled=false;summary.Text=L.T("変換エラー");status.Text=L.T("変換失敗");log.Text=ex.Message;
                if(showError)MessageBox.Show(this,ex.Message,L.T("変換エラー"),MessageBoxButtons.OK,MessageBoxIcon.Error);
                return false;
            }
            finally{Cursor=Cursors.Default;}
        }
        private void ImportToEditor()
        {
            if(!Build(true))return;
            if(current.Warnings.Count>0&&MessageBox.Show(this,string.Join("\r\n",current.Warnings.ToArray())+L.T("\r\n\r\nこのデータを追加しますか？"),L.T("確認"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
            bool drills=exportMode.SelectedIndex!=2, outline=exportMode.SelectedIndex!=1;
            current.Paths=current.Paths.Where(p=>p.Drill?drills:outline).ToList();
            if(current.Paths.Count==0){MessageBox.Show(this,L.T("選択された図形がありません。"));return;}
            current.Bounds=global::GerberToLyz.Bounds.Of(current.Paths);
            ImportedConversion=current;
            ImportedName=Path.GetFileNameWithoutExtension(SourceFile());
            DialogResult=DialogResult.OK;
            Close();
        }
        private void Export()
        {
            // Re-read source files to avoid exporting stale preview data after on-disk edits.
            if(!Build(true))return;
            if(current.Warnings.Count>0&&MessageBox.Show(this,string.Join("\r\n",current.Warnings.ToArray())+L.T("\r\n\r\nこのデータを出力しますか？"),L.T("確認"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
            bool drills=exportMode.SelectedIndex!=2, outline=exportMode.SelectedIndex!=1;
            using(SaveFileDialog d=new SaveFileDialog())
            {
                d.Filter="LaserDRW (*.lyz)|*.lyz";d.DefaultExt="lyz";d.AddExtension=true;d.OverwritePrompt=true;
                string name=Path.GetFileNameWithoutExtension(SourceFile());
                d.FileName=name+(outline?(drills?"":"_outline"):"_drill")+".lyz";
                SetDirectory(d,ini.Get("OutputFolder",Path.GetDirectoryName(SourceFile())));
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                try
                {
                    string full=Path.GetFullPath(d.FileName);
                    if((HasOutline&&string.Equals(full,Path.GetFullPath(outlineText.Text.Trim()),StringComparison.OrdinalIgnoreCase))||
                        drillList.Items.Cast<string>().Any(f=>string.Equals(full,Path.GetFullPath(f),StringComparison.OrdinalIgnoreCase)))
                        throw new IOException(L.T("入力ファイルに上書きできません。"));
                    LyzWriter.Save(full,current,options.Margin,drills,outline,nativeCircles.Checked);
                    ini.Set("OutputFolder",Path.GetDirectoryName(full));SaveSettings();
                    status.Text=L.T("出力完了: ")+full;
                    MessageBox.Show(this,L.T("LYZを出力しました。\r\nLaserDRWで寸法・向き・切断順を確認してください。\r\n")+full,L.T("出力完了"),MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
                catch(Exception ex){MessageBox.Show(this,ex.Message,L.T("出力エラー"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
            }
        }
        private static void SetNum(NumericUpDown n,decimal d){n.Value=Math.Min(n.Maximum,Math.Max(n.Minimum,d));}
        private static void SetIndex(ComboBox c,decimal d){c.SelectedIndex=Math.Max(0,Math.Min(c.Items.Count-1,(int)d));}
        private void LoadSettings()
        {
            SetNum(arcTol,ini.GetDecimal("ArcTolerance",0.01m));SetNum(joinTol,ini.GetDecimal("JoinTolerance",0.35m));
            SetNum(kerf,ini.GetDecimal("Kerf",0));SetNum(margin,ini.GetDecimal("Margin",2));
            mirrorX.Checked=ini.Get("MirrorX","False")=="True";mirrorY.Checked=ini.Get("MirrorY","False")=="True";
            drillFirst.Checked=ini.Get("DrillFirst","True")=="True";
            nativeCircles.Checked=ini.Get("NativeCircles","True")=="True";
            SetIndex(rotation,ini.GetDecimal("Rotation",0));SetIndex(zeros,ini.GetDecimal("Zeros",0));SetIndex(format,ini.GetDecimal("Format",0));
            SetIndex(exportMode,ini.GetDecimal("ExportMode",0));
        }
        private void SaveSettings()
        {
            try
            {
                ini.Set("ArcTolerance",arcTol.Value);ini.Set("JoinTolerance",joinTol.Value);ini.Set("Kerf",kerf.Value);ini.Set("Margin",margin.Value);
                ini.Set("NativeCircles",nativeCircles.Checked);ini.Set("MirrorX",mirrorX.Checked);ini.Set("MirrorY",mirrorY.Checked);ini.Set("DrillFirst",drillFirst.Checked);
                ini.Set("Rotation",rotation.SelectedIndex);ini.Set("Zeros",zeros.SelectedIndex);ini.Set("Format",format.SelectedIndex);ini.Set("ExportMode",combinedExportMode);
                ini.Save();
            }
            catch(Exception ex){status.Text=L.T("設定保存不可: ")+ex.Message;}
        }
    }
}
