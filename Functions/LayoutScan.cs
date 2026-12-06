using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// Finds layout problems in a control tree: text that does not fit its box, controls sticking out of a parent that does not scroll,
    /// docked bars squeezed out of a parent that is too small, controls bigger than their table cell, controls overlapping each other.
    /// The main window uses <see cref="Geometry"/> to decide whether the page fits at the current display size (it lowers its own zoom when not);
    /// the DpiScale_* checks use <see cref="All"/>.
    /// </summary>
    public static class LayoutScan
    {
        private static string NameOf(Control c) => string.IsNullOrEmpty(c.Name) ? c.GetType().Name : c.Name;

        private static string Describe(Control c, string screen, string why)
        {
            string text = c.Text is { Length: > 0 } t ? $" '{(t.Length > 28 ? t.Substring(0, 28) + "..." : t).Replace("\r", " ").Replace("\n", " ")}'" : "";
            string par = c.Parent == null ? "" : NameOf(c.Parent) + "/";
            if (Environment.GetEnvironmentVariable("TDMS_DPI_DUMP") == "1")
            {
                var sb = new System.Text.StringBuilder();
                for (Control? a = c; a != null && sb.Length < 700; a = a.Parent)
                {
                    sb.Append($" <- {a.GetType().Name}[{NameOf(a)}] dock={a.Dock} auto={(a as Panel)?.AutoSize ?? (a as FlowLayoutPanel)?.AutoSize ?? false} b={a.Bounds} pad={a.Padding} mar={a.Margin}");
                    if (a.Parent is Form) break;
                }
                par += "{" + sb + "}/";
            }
            return $"{screen} > {par}{NameOf(c)}{text}: {why}";
        }

        /// <summary>Everything: geometry problems and clipped text.</summary>
        public static List<string> All(Control root, string screen) { var l = Geometry(root, screen); l.AddRange(TextProblems(root, screen)); return l; }

        public static bool HasGeometryProblem(Control root) => Geometry(root, "", firstOnly: true).Count > 0;

        // ------------------------------------------------------------------ geometry
        public static List<string> Geometry(Control root, string screen, bool firstOnly = false)
        {
            var found = new List<string>();
            void Add(Control c, string why) => found.Add(Describe(c, screen, why));
            bool Stop() => firstOnly && found.Count > 0;

            void Walk(Control c, bool inScroll)
            {
                if (Stop() || !c.Visible) return;
                bool scroll = inScroll || (c is ScrollableControl sc && sc.AutoScroll);
                if (c.Width < 4 || c.Height < 4)
                {
                    // a page or card that a bar above / below pushed down to nothing (a hidden Fill area); empty helper panels and dividers are fine
                    if (c.Parent != null && c.Dock == DockStyle.Fill && c.Parent is not TabControl && !scroll && c.Controls.Cast<Control>().Any(k => k.Visible) && c.Parent.ClientSize.Width > 40 && c.Parent.ClientSize.Height > 40)
                        Add(c, $"squeezed to nothing ({c.Size}) in a parent of {c.Parent.ClientSize}");
                    return;
                }
                if (c.Parent != null && !scroll && c.Parent is not (Form or TabControl) && c.Dock == DockStyle.None && c.Parent is not TableLayoutPanel)
                {
                    var pr = c.Parent.ClientRectangle;
                    if (c.Right > pr.Right + 1 || c.Bottom > pr.Bottom + 1 || c.Left < pr.Left - 1 || c.Top < pr.Top - 1)
                        Add(c, $"sticks out of '{NameOf(c.Parent)}' (control {c.Bounds}, parent {pr.Size})");
                }
                else if (c.Parent is TableLayoutPanel tlp && !scroll) CheckCell(tlp, c, Add);
                // docked bars that do not all fit in the parent (the bottom action bar pushed out of sight)
                if (!scroll && c is not (TableLayoutPanel or FlowLayoutPanel or DataGridView or TabControl or SplitContainer) && c.HasChildren)
                {
                    int needH = 0, needW = 0;
                    foreach (Control k in c.Controls)
                    {
                        if (!k.Visible) continue;
                        if (k.Dock is DockStyle.Top or DockStyle.Bottom) needH += k.Height;
                        else if (k.Dock is DockStyle.Left or DockStyle.Right) needW += k.Width;
                    }
                    var dr = c.DisplayRectangle;
                    if (needH > dr.Height + 1 && c.ClientSize.Height > 0) Add(c, $"docked top/bottom bars need {needH} px but the parent has {dr.Height}");
                    if (needW > dr.Width + 1 && c.ClientSize.Width > 0) Add(c, $"docked left/right bars need {needW} px but the parent has {dr.Width}");
                    // docked controls pushed outside the parent
                    foreach (Control k in c.Controls)
                    {
                        if (!k.Visible || k.Dock == DockStyle.None) continue;
                        if (k.Bottom > dr.Bottom + 1 || k.Right > dr.Right + 1) Add(k, $"docked control runs out of '{NameOf(c)}' (control {k.Bounds}, parent {dr.Size})");
                    }
                }
                CheckOverlap(c, Add);
                if (c is DataGridView or ComboBox or NumericUpDown or TextBoxBase or ScrollBar) return;
                foreach (Control k in c.Controls) Walk(k, scroll);
            }
            foreach (Control k in root.Controls) Walk(k, false);
            return found;
        }

        private static bool IsInput(Control c) => c is Button or Label or CheckBox or RadioButton or TextBox or ComboBox or NumericUpDown or DateTimePicker or DataGridView or ListBox;

        private static void CheckOverlap(Control parent, Action<Control, string> add)
        {
            if (parent is TableLayoutPanel or FlowLayoutPanel or TabControl or SplitContainer || parent.Controls.Count < 2 || parent.Controls.Count > 60) return;
            var kids = parent.Controls.Cast<Control>().Where(k => k.Visible && k.Dock == DockStyle.None && IsInput(k) && k.Width > 6 && k.Height > 6).ToList();
            for (int i = 0; i < kids.Count; i++)
                for (int j = i + 1; j < kids.Count; j++)
                {
                    var a = kids[i]; var b = kids[j];
                    var r = Rectangle.Intersect(a.Bounds, b.Bounds);
                    if (r.Width <= 3 || r.Height <= 3) continue;
                    // a caption sitting on its own input (transparent label) or a button inside a grid-less panel is not what we look for: only two controls that both show something
                    if (a is Label { BackColor.A: 0 } || b is Label { BackColor.A: 0 }) { if (a is Label && b is Label == false && r.Width * r.Height < 0.15 * Math.Min(a.Width * a.Height, b.Width * b.Height)) continue; }
                    add(a, $"overlaps '{NameOf(b)}' ({r.Width}x{r.Height} px)");
                }
        }

        private static void CheckCell(TableLayoutPanel t, Control c, Action<Control, string> add)
        {
            try
            {
                int col = t.GetColumn(c), row = t.GetRow(c);
                if (col < 0 || row < 0) return;
                var widths = t.GetColumnWidths(); var heights = t.GetRowHeights();
                var dr = t.DisplayRectangle; int x = dr.Left + widths.Take(col).Sum(), y = dr.Top + heights.Take(row).Sum();
                int w = widths.Skip(col).Take(Math.Max(1, t.GetColumnSpan(c))).Sum(), h = heights.Skip(row).Take(Math.Max(1, t.GetRowSpan(c))).Sum();
                var cell = new Rectangle(x, y, w, h);
                if (c.Bounds.Right > cell.Right + 2 || c.Bounds.Bottom > cell.Bottom + 2) add(c, $"bigger than its table cell (control {c.Bounds.Size}, cell {cell.Size})");
            }
            catch { }
        }

        // ------------------------------------------------------------------ text
        public static List<string> TextProblems(Control root, string screen)
        {
            var found = new List<string>();
            void Add(Control c, string why) => found.Add(Describe(c, screen, why));
            void Walk(Control c)
            {
                if (!c.Visible || c.Width < 4 || c.Height < 4) return;
                switch (c)
                {
                    case Label l when !l.AutoSize && !l.AutoEllipsis && l.Text.Length > 0 && l.Image == null: CheckText(l, l.Padding, 0, Add); break;
                    case CheckBox cb when !cb.AutoSize && !cb.AutoEllipsis && cb.Text.Length > 0 && cb.Image == null && cb.Appearance == Appearance.Normal: CheckText(cb, cb.Padding, 22, Add); break;
                    case RadioButton rb when !rb.AutoSize && !rb.AutoEllipsis && rb.Text.Length > 0 && rb.Image == null && rb.Appearance == Appearance.Normal: CheckText(rb, rb.Padding, 22, Add); break;
                    case Button b when !b.AutoSize && !b.AutoEllipsis && b.Text.Length > 0 && b.Image == null && b.BackgroundImage == null: CheckText(b, b.Padding, 10, Add); break;
                    case TextBox tb when !tb.Multiline: { int need = (int)Math.Ceiling(tb.Font.GetHeight(tb.DeviceDpi)) + (tb.BorderStyle == BorderStyle.None ? 0 : 4); if (tb.Height < need) Add(tb, $"box height {tb.Height} < text height {need}"); break; }
                    case ComboBox cx: { int need = (int)Math.Ceiling(cx.Font.GetHeight(cx.DeviceDpi)) + 2;   // the control sets its own height from its font; only a box clearly shorter than its text counts
                     if (cx.Height < need) Add(cx, $"box height {cx.Height} < text height {need}"); break; }
                    case NumericUpDown nu: { int need = (int)Math.Ceiling(nu.Font.GetHeight(nu.DeviceDpi)) + 4; if (nu.Height < need) Add(nu, $"box height {nu.Height} < text height {need}"); break; }
                    case DateTimePicker dp: { int need = (int)Math.Ceiling(dp.Font.GetHeight(dp.DeviceDpi)) + 4; if (dp.Height < need) Add(dp, $"box height {dp.Height} < text height {need}"); break; }
                    case DataGridView g: CheckGrid(g, Add); break;
                }
                if (c is DataGridView or ComboBox or NumericUpDown or TextBoxBase or ScrollBar) return;
                foreach (Control k in c.Controls) Walk(k);
            }
            foreach (Control k in root.Controls) Walk(k);
            return found;
        }

        private static void CheckText(Control c, Padding pad, int extraW, Action<Control, string> add)
        {
            var f = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            string text = c.Text;
            int availW = c.ClientSize.Width - pad.Horizontal - extraW, availH = c.ClientSize.Height - pad.Vertical;
            if (availW < 4) { add(c, $"no room for its text (width {c.ClientSize.Width})"); return; }
            var one = TextRenderer.MeasureText(text, c.Font, new Size(int.MaxValue, 0), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            var wrapped = TextRenderer.MeasureText(text, c.Font, new Size(availW, 0), f);
            bool explicitLines = text.Contains('\n');
            if (!explicitLines && one.Width <= availW) { if (one.Height > availH + 1 && availH > 0 && c is not Label) add(c, $"text cut: needs height {one.Height}, has {availH}"); return; }
            if (wrapped.Height > availH + 1) add(c, $"text cut: needs {(explicitLines ? wrapped.Width : one.Width)}x{wrapped.Height}, has {availW}x{availH}");
            else if (c is Button or CheckBox or RadioButton && !explicitLines && wrapped.Height > one.Height + 1 && availH < wrapped.Height + 2) add(c, $"text wraps in a short box ({availW}x{availH})");
        }

        private static void CheckGrid(DataGridView g, Action<Control, string> add)
        {
            int cellH = (g.DefaultCellStyle.Font ?? g.Font).Height + 2;
            if (g.RowTemplate.Height < cellH && g.RowTemplate.Height > 0) add(g, $"row height {g.RowTemplate.Height} < text height {cellH}");
            int hdrH = (g.ColumnHeadersDefaultCellStyle.Font ?? g.Font).Height + 4;
            if (g.ColumnHeadersVisible && g.ColumnHeadersHeightSizeMode != DataGridViewColumnHeadersHeightSizeMode.AutoSize && g.ColumnHeadersHeight < hdrH) add(g, $"header height {g.ColumnHeadersHeight} < text height {hdrH}");
            var hf = g.ColumnHeadersDefaultCellStyle.Font ?? g.Font;
            var cut = new List<string>();
            foreach (DataGridViewColumn col in g.Columns)
            {
                if (!col.Visible || string.IsNullOrWhiteSpace(col.HeaderText) || col.AutoSizeMode is DataGridViewAutoSizeColumnMode.Fill or DataGridViewAutoSizeColumnMode.AllCells or DataGridViewAutoSizeColumnMode.ColumnHeader or DataGridViewAutoSizeColumnMode.DisplayedCells) continue;
                if (g.ColumnHeadersDefaultCellStyle.WrapMode == DataGridViewTriState.True) continue;
                if (g.AutoSizeColumnsMode is DataGridViewAutoSizeColumnsMode.Fill or DataGridViewAutoSizeColumnsMode.AllCells or DataGridViewAutoSizeColumnsMode.ColumnHeader && col.AutoSizeMode == DataGridViewAutoSizeColumnMode.NotSet) continue;
                int need = TextRenderer.MeasureText(col.HeaderText, hf, new Size(int.MaxValue, 0), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + 10;
                if (col.Width < need - 6 && col.Width > 0) cut.Add($"'{col.HeaderText}' {col.Width}<{need}");
            }
            if (cut.Count > 0) add(g, $"column header(s) cut: {string.Join(", ", cut.Take(4))}{(cut.Count > 4 ? $" (+{cut.Count - 4})" : "")}");
        }
    }
}
