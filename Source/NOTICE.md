# PcbToLyz_Editor — Version 0.01 — 1st Release

Copyright (C) 2026 Yamasho.

SPDX-License-Identifier: GPL-2.0-or-later

This version of the C# editor, including its original icon, is distributed under the GNU General Public License, version 2 or (at your option) any later version (GPL-2.0-or-later). This does not change the license of the referenced upstream exporter or revoke licenses already granted for earlier releases. See LICENSE.txt for the GPL v2 text. There is no warranty; review the license before redistributing. Preserve the upstream copyright notices.

## LYZ format reference

The C# implementation uses the LYZ binary field layout and compatibility conventions described by the open-source LaserDRW exporter for Inkscape, originally written by Scorch (Copyright (C) 2017 Scorch, www.scorchworks.com), distributed under GPL version 2 or later:
- https://github.com/daniel-thompson/laserdrw-exporter-for-inkscape
- https://github.com/daniel-thompson/laserdrw-exporter-for-inkscape/blob/master/lyz_library.py
- https://github.com/daniel-thompson/laserdrw-exporter-for-inkscape/blob/master/lyz_export.py
- https://scorchworks.com/LaserDRW_extension/laserdrw_extension.html

The converter and editor were implemented in C#. The reference Python exporter is not included or required at runtime. LyzReader.cs and LyzWriter.cs retain attribution; this release was published on 2026-12-27. No user-provided circuit designs, private LYZ files or derived private board layouts are included. The icon was created for this project.

## Independent project

This is an unofficial, independent compatibility tool. It is not affiliated with or endorsed by LaserDRW, Lihuiyu software Co., Ltd., Scorch Works, Inkscape, or their developers. Product names identify the compatible formats only. The legacy LYZ file header contains a fixed LaserDraw identifier to preserve compatibility with the reference format; it does not identify the actual author of this program or the generated file.

## Disclaimer

The software is distributed without warranty, including any warranty of merchantability or fitness for a particular purpose. LaserDRW compatibility and laser cutting must be verified separately. Inspect every path, physical dimension, orientation, placement, and cutting order in LaserDRW before fabrication. The software creates files only; it does not operate a laser cutter.
