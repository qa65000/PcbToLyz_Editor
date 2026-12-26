// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Globalization;
using System.Resources;
using System.Windows.Forms;

namespace GerberToLyz
{
    // Neutral resources are English; Japanese resources are selected for ja-* UI cultures.
    internal static class L
    {
        private static readonly ResourceManager Resources=new ResourceManager("GerberToLyz.Strings",typeof(L).Assembly);
        public static string T(string japanese)
        {
            if(string.IsNullOrEmpty(japanese))return japanese;
            CultureInfo culture=CultureInfo.CurrentUICulture;
            if(culture.TwoLetterISOLanguageName=="ja")
            {
                ResourceSet ja=Resources.GetResourceSet(CultureInfo.GetCultureInfo("ja"),true,false);
                return ja==null?japanese:(ja.GetString(japanese)??japanese);
            }
            return Resources.GetString(japanese,CultureInfo.InvariantCulture)??japanese;
        }
        private static void ApplyMenu(ToolStripItem item)
        {
            item.Text=T(item.Text);
            ToolStripDropDownItem group=item as ToolStripDropDownItem;
            if(group!=null)foreach(ToolStripItem child in group.DropDownItems)ApplyMenu(child);
        }
        // Keep design-time Japanese text editable in the WinForms designer.
        // Translate only UI captions, never user names, text boxes or file paths.
        public static void ApplyControls(Control root)
        {
            if(root is Form||root is Label||root is ButtonBase||root is GroupBox)
                root.Text=T(root.Text);
            MenuStrip menu=root as MenuStrip;
            if(menu!=null)foreach(ToolStripItem item in menu.Items)ApplyMenu(item);
            foreach(Control child in root.Controls)ApplyControls(child);
        }
    }
}
