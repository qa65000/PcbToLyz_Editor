// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (C) 2026 Yamasho
// Licensed under the GNU General Public License, version 2 or (at your option) any later version.
// Refer to LICENSE.txt and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GerberToLyz
{
    internal class IniFile
    {
        private readonly string file;
        private readonly Dictionary<string,string> data=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public IniFile(string fileName)
        {
            file=fileName;
            if(File.Exists(file))
                foreach(string line in File.ReadAllLines(file,Encoding.UTF8))
                {
                    int i=line.IndexOf('=');
                    if(i>0)data[line.Substring(0,i).Trim()]=line.Substring(i+1);
                }
        }
        public string Get(string key,string fallback){string s;return data.TryGetValue(key,out s)?s:fallback;}
        public decimal GetDecimal(string key,decimal fallback){decimal d;return decimal.TryParse(Get(key,""),NumberStyles.Number,CultureInfo.InvariantCulture,out d)?d:fallback;}
        public void Set(string key,object value){data[key]=Convert.ToString(value,CultureInfo.InvariantCulture);}
        public void Save()
        {
            List<string> lines=new List<string>();lines.Add("[GerberToLyz]");
            foreach(KeyValuePair<string,string> kv in data)lines.Add(kv.Key+"="+kv.Value);
            File.WriteAllLines(file,lines,Encoding.UTF8);
        }
    }
}
