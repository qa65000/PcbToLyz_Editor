// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Windows.Forms;
namespace GerberToLyz
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
//			System.Threading.Thread.CurrentThread.CurrentUICulture =
//				new System.Globalization.CultureInfo("en-US");
			
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new EditorForm());
        }
    }
}
