<p align="center">
  <img src="images/icon.png" width="112" alt="PcbToLyz_Editor icon">
</p>

<h1 align="center">PcbToLyz_Editor</h1>

<p align="center">
  <strong>PCB Gerber &amp; Excellon → LaserDRW LYZ</strong><br>
  Windows · C# WinForms · .NET Framework 4.8 · GPL-2.0-or-later
</p>

<p align="center">
  <a href="README.ja.md">日本語</a> ·
  <a href="PcbToLyz_Editor_BinVer0.0.1.zip">Download Windows ZIP (Ver.0.01)</a> ·
  <a href="LICENSE.txt">License</a> ·
  <a href="NOTICE.md">Credits</a>
</p>

**Version 0.01 · 1st Release · 27 December 2026**

PcbToLyz_Editor is a free, open-source Windows utility for converting PCB outlines and drill data into LaserDRW-compatible vector LYZ files. It combines Gerber/Excellon conversion with a graphical layout editor, making it possible to arrange several PCBs, draw additional cutting shapes and export the layout for laser processing.

![PcbToLyz_Editor working area with an imported PCB](images/imported-pcb.png)

## Download and run

1. Download the [compiled Windows ZIP](PcbToLyz_Editor_BinVer0.0.1.zip) and extract it to a writable folder.
2. Make sure .NET Framework 4.8 (or a compatible later 4.x release) is installed.
3. Run `PcbToLyz_Editor.exe`. Keep the `ja` resource folder next to the executable if you want Japanese UI, and retain the included license and notice files.

The program uses the Windows UI language: Japanese for Japanese Windows UI, English otherwise. No Python runtime or Inkscape extension is required.

## From KiCad to LYZ

### 1. Prepare the PCB outline and drill data

Design the PCB shape in KiCad or another PCB CAD tool. Export the closed board outline (for example, KiCad's Edge.Cuts Gerber file) and the Excellon drill file(s). Either file type may also be used by itself.

<p align="center">
  <img src="images/kicad-sample.png" width="600" alt="Sample rectangular outline with four mounting holes in KiCad">
</p>
<p align="center"><em>Example: a rectangular outline with four mounting holes.</em></p>

### 2. Start PcbToLyz_Editor

Set the working area to match the available material. The default size is 250 × 200 mm. Choose **Import Data → Add PCB...**, select the Gerber and/or drill files, update the preview, and add the result to the editor.

![PcbToLyz_Editor at startup](images/editor-start.png)

### 3. Arrange the imported geometry

Move, rotate, duplicate or group imported PCBs. Use the toolbar to add rectangles, rounded rectangles, circles, ellipses or lines. Enter precise dimensions or positions in the properties panel.

The outline and drill holes are combined into a single editable item when imported. You can add an optional cutting frame and adjust the material layout.

### 4. Export to LaserDRW

Choose **File → Export LYZ...** to save the vector LYZ file. Open the result in LaserDRW and check the dimensions, orientation, placement and cutting paths before fabrication. Use **File → Print Preview...** if you also need a physical-size paper template.

## Key features

| PCB data conversion | Layout editor |
| --- | --- |
| Gerber RS-274X closed PCB outlines | Multiple PCB/LYZ imports |
| Excellon drills and straight slots | Mouse and numeric drawing |
| Gerber or drill data can be used independently | Position, size, rotation and mirroring |
| Kerf and arc-tolerance adjustments | Grid, snapping, grouping, copy/paste and Undo/Redo |
| Native LYZ circle output | Custom working area and rounded cutting frames |
| Vector LYZ output | Actual-size printing and editable .lyzp projects |

## Detailed features

- Import a Gerber outline alone, one or more Excellon drill files alone, or both; support circular holes and single straight slots (G85 / straight routing).
- Import multiple LYZ files, drag and drop, group/ungroup geometry, duplicate/delete, and undo/redo.
- Draw rectangles, rounded rectangles, circles, ellipses and straight lines with the mouse or numerical input.
- Edit position, width, height, rotation, mirroring, and corner radius. Switch between top-left and center reference positions without moving the shape.
- Adjustable grid and snapping, working area size and rectangular/rounded cutting frames.
- Kerf compensation, drill units/coordinate format settings, native circle output.
- Save an editable .lyzp project and export LYZ.
- File, Edit and Import Data menus; clipboard cut/copy/paste and unique sequential shape names.
- Live working area dimension changes, actual-size (1:1) printing and print preview.
- Japanese UI when the Windows UI culture is Japanese; English otherwise.

## Build

1. Clone or download this repository and open **PcbToLyz_Editor.sln** in the source folder in Visual Studio 2022.
2. Install the .NET desktop development workload and .NET Framework 4.8 SDK / Targeting Pack.
3. Build Release / Any CPU.
4. Run the generated `PcbToLyz_Editor.exe` in the project’s `bin/Release` directory.

C# 5, .NET Framework 4.8, WinForms with separate designer source files. Strings.resx contains English resources; Strings.ja.resx contains Japanese resources. Include the generated ja satellite-assembly folder when distributing the compiled application. No external DLL, NuGet package, or Python runtime is required. The original laser-cutter icon (`LaserCutter.ico`, 16–256 px) is configured for embedding in the executable and form resources.

## Quick start

The UI automatically uses Japanese or English according to the Windows UI culture.

1. Choose **Import Data > Add PCB...**, select the Gerber outline and/or drill files (both file dialogs share the last selected input folder without changing already selected files), adjust conversion settings if necessary and click **Update Preview**. Check the dimensions and warnings.
2. Click **Add to Editor**. One imported PCB becomes one group. Choose **Import Data > Add LYZ...** to import an existing LYZ file.
3. Choose **Select** to move items. Use the drawing toolbar or **Numeric Add** to create shapes. New shape names use sequential suffixes, e.g. Circle-1, Circle-2, Rectangle-1.
4. Edit coordinates, size, rotation and other properties on the right, then click **Apply Shape Settings**. **Edit** includes Undo, Redo, Cut, Copy, Paste, Duplicate, Delete, Group, Ungroup and ordering. Paste and Duplicate offset the shape by up to 5 mm where space permits. The Windows clipboard uses Unicode text with an application-specific XML header. Existing unique names and imported file names are retained; duplicate names in old projects are corrected when loaded.
5. Change the working area dimensions directly; typed values are committed with Enter or when focus leaves the field. Add a cutting frame with **Add Frame**, if needed. Enable **Round corners** and enter its own R (mm) to create a rounded cutting frame. The option affects newly added frames only; existing frames stay unchanged. The frame radius must not exceed half the shorter frame dimension.
6. Use **File > Save As** to save a project and **File > Open** to reopen it. Choose **File > Export LYZ...** to write the cutting file.

Shortcuts: Ctrl+N/O/S, Ctrl+Shift+S, Ctrl+P, Ctrl+Z/Y, Ctrl+X/C/V, Ctrl+D, Ctrl+G (Group), Ctrl+Shift+G (Ungroup), Delete and Esc. Text/numeric inputs retain their usual editing shortcuts.

The default working area is 250 × 200 mm. Top-left reference mode and grid visibility are enabled, snapping is enabled and aspect ratio lock is disabled, grid spacing is 5 mm, the frame inset and both corner radii are 2 mm, rounding the frame is disabled by default, and native circle output is enabled. Settings are stored beside the executable in `GerberToLyzEditor.ini` and `GerberToLyz.ini`. The original INI filenames are retained for compatibility.

The working area origin is always at the top left; X increases to the right, Y down. In top-left reference mode, the reference position is the upper-left corner of the object's rotated bounding box. Width and height describe the unrotated shape. Snapping follows the selected reference position. Rounded-rectangle radius is retained in physical millimetres when resized; its maximum is half the shorter side.

## Selection and grouping
- Ctrl+click toggles shapes; drag from empty space to box-select fully enclosed visible shapes. Ctrl+box-select adds to the selection. Ctrl/Shift also work in the shape list.
- Drag selected shapes together, or right-click a shape (or the list) to copy, paste, duplicate, delete, group and ungroup. Multi-shape copies preserve relative positions.
- Grouping stores the selected shapes as world-space paths in one editable item. Ungrouping separates paths; original individual names and editable corner-radius metadata are not retained after grouping (Undo restores the original items). Group shapes with matching visibility and internal settings only.
- The Corner R (mm) toolbar field sits next to Rounded Rectangle and is enabled only in that drawing mode. Working Area and Create Cutting Frame use separate settings. ABOUT shows the version, copyright, and license.

## Actual-size (1:1) printing

1. Use **File > Printer Page Setup...** to choose printer paper size and orientation independently of the working area size.
2. Choose **File > Print Preview...**. The independent screen preview uses the same tile plan and geometry renderer as actual printing, rather than the printer-backed Windows preview metafile; it shows oriented paper and printable dimensions, page navigation, zoom and print controls. Only visible/output-enabled shapes are rendered, in black, without grid, selection or canvas background.
3. Choose **File > Print...** to select a printer and print without scaling. Oversized layouts are tiled left-to-right then top-to-bottom, with 2 mm overlap (maximum 100 pages). Axes that fit on one page are centered.
4. Disable driver options such as Fit to Page, scaling or N-up. For PDF printing, choose Actual Size / 100% in the PDF viewer. Measure a known test shape on paper before relying on physical dimensions.

Printing blocks shapes outside the working area. Canvas zoom has no effect on print scale. Actual precision depends on printer, driver and paper. Printer settings are kept for the current session.

## Supported formats and limitations

The Gerber parser targets closed RS-274X PCB outlines and does not support arbitrary filled or complex aperture artwork. The drill parser supports circular holes and single straight slots. The LYZ reader supports record types 0 (ellipse/circle), 1 (rectangle), 2 (rounded rectangle), 3 (bevel rectangle), and 10 (two-point line). Text, raster graphics and other unsupported records are rejected.

Circles may be emitted as native records or line paths; other output geometry is emitted as line paths. Curves target 0.01 mm chord tolerance (scaling may enlarge approximation error); line coordinates are rounded to 0.001 mm. The .lyzp format preserves editing information such as groups and corner radius; exported LYZ does not.

Objects outside the page prevent export. Hidden objects are excluded. Cutting frames are written last, but LaserDRW may optimize the actual cutting order. Overlapping paths are not automatically removed. The program does not control the laser, speed, power or device communication.

**Important:** Always verify dimensions, placement, orientation, paths, material suitability and cut order in LaserDRW before fabrication.

## Disclaimer (No Warranty and Limitation of Liability)

To the extent permitted by applicable law and unless otherwise agreed in writing, this software is provided as is, without any express or implied warranty. The developer and copyright holders make no warranty as to the accuracy, completeness, merchantability, fitness for a particular purpose, compatibility or correct operation with other software or equipment, or absence of defects in this software or the files it generates.

To the extent permitted by applicable law and unless otherwise agreed in writing, the developer and copyright holders shall not be liable for damages arising from the use of, or inability to use, this software or its generated files. This includes, without limitation, direct, indirect, special, incidental or consequential damages; equipment failure or malfunction; loss or corruption of data; accidents, personal injury or property damage; interruption of production or business; loss of profits; and claims by third parties.

This software creates files only; it does not operate or control a laser cutter. Before fabrication, verify the generated files in LaserDRW, including dimensions, placement, orientation, cutting paths and order, as well as material suitability and equipment compatibility. Follow the equipment manufacturer's instructions and applicable safety requirements.

This notice explains the no-warranty and liability-limitation provisions of the applicable GNU General Public License (GPL). It does not modify the GPL or restrict any rights granted by it, and does not exclude any liability that cannot lawfully be excluded.

## License and credits

Copyright (C) 2026 Yamasho. GPL-2.0-or-later (GNU General Public License version 2 or later). See [LICENSE.txt](LICENSE.txt). No warranty.

Special thanks to Scorch Works for the open-source [LaserDRW exporter for Inkscape](https://scorchworks.com/LaserDRW_extension/laserdrw_extension.html), which served as the reference for the LYZ format. Copyright (C) 2017 Scorch. The reference exporter retains its original GPL-2.0-or-later license; see [NOTICE.md](NOTICE.md) for the source references and attribution. No runtime dependency on the Python reference exporter is included.

This is an independent, unofficial compatibility tool, not affiliated with or endorsed by LaserDRW or its vendor.
