using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    /// <summary>
    /// The statement sheet's totals block, drawn under the trips table exactly like the printed statement: labels on the left,
    /// the values under the Amount column. It follows the table's columns and scrolling.
    /// </summary>
    public sealed class SoaSheetTotalsPanel : Control, IZoomAware
    {
        private readonly DataGridView grid;
        private readonly Func<decimal[]> values;   // total sales (fuel included), VAT, net of VAT, withholding, total due, then the fuel total (beside the first line)
        private static readonly string[] NewLabels = { "Total Sales + Fuel surcharge (VAT Inclusive)", "Less: VAT (12%)", "Amount: Net of VAT", "Less: Withholding Tax (2%)", "TOTAL AMOUNT DUE" };
        /// <summary>The lines of a statement saved before Nov 12 (fuel outside the VAT), as the print shows them.</summary>
        internal static readonly string[] OldLabels = { "Total Sales (VAT Inclusive)", "Less: VAT", "Amount: Net of VAT", "Fuel surcharge", "Add: VAT", "Less: Withholding Tax", "TOTAL AMOUNT DUE" };
        internal const string OldRuleNote = "Saved before Nov 12 with the older computation (fuel outside VAT). Its amounts stay as saved.";
        private readonly Func<bool>? oldRule;   // true: the statement was saved under the old rule, show its seven old lines + a note
        private bool IsOld => oldRule?.Invoke() ?? false;
        private string[] Labels => IsOld ? OldLabels : NewLabels;

        private float Sc => DeviceDpi / 96f * UiZoom.Factor;
        private int D(int v) => (int)Math.Round(v * Sc);
        /// <summary>Dec 3: the new-rule table's text sizes (pt at 100 %): the main rows and the smaller bracketed VAT pair.</summary>
        public static readonly float MainPt = 12F, SubPt = 10F;
        private static float lhZoom = -1f; private static int lhText;
        /// <summary>One row: at least 26 px, or the 12 pt text's height plus 14 px, whichever is bigger, so nothing clips.</summary>
        public int LineHeight
        {
            get
            {
                if (lhZoom != UiZoom.Factor)
                {
                    using var f = new Font("Segoe UI Semibold", MainPt * UiZoom.Factor);
                    lhText = TextRenderer.MeasureText("Ag", f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;
                    lhZoom = UiZoom.Factor;
                }
                return Math.Max((int)Math.Round(26 * Sc), lhText + D(14));
            }
        }
        public void ZoomChanged() { Height = TotalHeight; AfterResize?.Invoke(); Invalidate(); }

        /// <summary>Dec 3: where the new-rule table is drawn (panel coordinates), for the paint and for the checks.</summary>
        public sealed class TotalsLayout
        {
            public Rectangle Table, LabelColumn, ValueColumn;
            public Rectangle[] MainRows = Array.Empty<Rectangle>();   // total sales, withholding, total due (in that order)
            public Rectangle Group, LeftBracket, RightBracket;        // the VAT / net of VAT sub-group between big brackets
            public Rectangle[] SubRows = Array.Empty<Rectangle>();    // the two sub rows (inside Group)
            public Rectangle[] SubLabels = Array.Empty<Rectangle>(), SubValues = Array.Empty<Rectangle>();   // the sub rows' label and value areas (both left of the value column)
            public int ColonX;                                       // x of the colon column
            public int RowHeight;
        }

        /// <summary>The table's geometry: as wide as its text needs (about 450 at 100 %), pushed to the right edge, never wider than the panel.</summary>
        public TotalsLayout BuildLayout()
        {
            int h = Math.Max(Math.Min(LineHeight, (Height - 2) / NewLabels.Length), 16);
            decimal[] v = values();
            using var normal = new Font("Segoe UI", MainPt * UiZoom.Factor);
            using var strong = new Font("Segoe UI", MainPt * UiZoom.Factor, FontStyle.Bold);
            const TextFormatFlags m =TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int labW = 0;
            foreach (var i in new[] { 0, 3 }) labW = Math.Max(labW, TextRenderer.MeasureText(NewLabels[i], normal, Size.Empty, m).Width);
            labW = Math.Max(labW, TextRenderer.MeasureText(NewLabels[4], strong, Size.Empty, m).Width) + D(24);
            int valText = 0;
            foreach (var x in v.Take(5)) valText = Math.Max(valText, TextRenderer.MeasureText(x.ToString("N2", CultureInfo.InvariantCulture), strong, Size.Empty, m).Width);
            int colonW = D(12);
            using var subF = new Font("Segoe UI", SubPt * UiZoom.Factor);
            int subLab = Math.Max(TextRenderer.MeasureText(NewLabels[1], subF, Size.Empty, m).Width, TextRenderer.MeasureText(NewLabels[2], subF, Size.Empty, m).Width);
            int subVal = 0;
            foreach (var x in v.Skip(1).Take(2)) subVal = Math.Max(subVal, TextRenderer.MeasureText(x.ToString("N2", CultureInfo.InvariantCulture), subF, Size.Empty, m).Width);
            subLab += D(8); subVal += D(10);   // room for the text's own padding so nothing is cut with "..."
            int bx = D(6), bw = D(7), vpad = Math.Max(D(3), 2), gap = D(8);
            // the bracket group lives entirely in the label column: [ labels : values ]
            int groupNeed = bx + bw + gap + subLab + colonW + subVal + gap + bw + bx + gap;
            labW = Math.Max(labW, groupNeed);
            // Dec 4: the amount column is always as wide as the widest amount in the 12 pt bold font plus its padding; a narrow window shrinks the label column, never the amounts
            int valW = Math.Max(D(110), valText + AmountPadding());
            int want = Math.Max(D(450), labW + valW);
            int tw = Math.Min(want, Width);
            valW = Math.Min(valW, tw);
            int x0 = Width - tw;
            var L = new TotalsLayout { RowHeight = h, Table = new Rectangle(x0, 0, tw, h * NewLabels.Length + 1) };
            L.LabelColumn = new Rectangle(x0, 0, tw - valW, L.Table.Height);
            L.ValueColumn = new Rectangle(x0 + tw - valW, 0, valW, L.Table.Height);
            // rows: 0 total sales, 1-2 the VAT / net sub-group, 3 withholding, 4 total due
            L.MainRows = new[] { new Rectangle(x0, 0, tw, h), new Rectangle(x0, h * 3, tw, h), new Rectangle(x0, h * 4, tw, h) };
            L.Group = new Rectangle(x0, h, L.LabelColumn.Width, h * 2);   // the group box is the label column's two rows; the value column stays empty there
            L.SubRows = new[] { new Rectangle(x0, h, L.LabelColumn.Width, h), new Rectangle(x0, h * 2, L.LabelColumn.Width, h) };
            int rbLeft = L.ValueColumn.Left - bx - bw;                 // the right bracket ends just left of the column divider
            L.RightBracket = new Rectangle(rbLeft, h + vpad, bw, h * 2 - vpad * 2);
            int valRight = rbLeft - gap;
            L.ColonX = valRight - subVal - colonW;                     // the colon column is [ColonX, ColonX + colonW], the values follow it
            int labRight = L.ColonX;
            int leftX = Math.Max(x0 + 2, labRight - subLab - gap - bw);   // the left bracket sits a little left of the longer label
            L.LeftBracket = new Rectangle(leftX, h + vpad, bw, h * 2 - vpad * 2);
            L.SubLabels = new[] { new Rectangle(leftX + bw, h, labRight - leftX - bw, h), new Rectangle(leftX + bw, h * 2, labRight - leftX - bw, h) };
            L.SubValues = new[] { new Rectangle(L.ColonX + colonW, h, valRight - L.ColonX - colonW, h), new Rectangle(L.ColonX + colonW, h * 2, valRight - L.ColonX - colonW, h) };
            return L;
        }
        /// <summary>Dec 4: room kept around an amount in the value column (the text is drawn this far in from each side, plus a little spare).</summary>
        public int AmountPadding() => D(8) * 2 * 2 + 4;
        /// <summary>Dec 4: how the amounts are drawn: no ellipsis and no padding, so a figure is never shortened.</summary>
        public const TextFormatFlags AmountFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.Right;
        /// <summary>Dec 4: the amount font (12 pt bold) and text, for the checks.</summary>
        public static Font AmountFont() => new Font("Segoe UI", MainPt * UiZoom.Factor, FontStyle.Bold);
        public static string AmountText(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);
        /// <summary>Dec 4: the padding the amount is drawn inside the value column (each side), for the checks.</summary>
        public int AmountInset() => D(8) * 2;
        public int TotalHeight => LineHeight * Labels.Length + 2 + (IsOld ? LineHeight : 0);
        /// <summary>Re-reads the rule and fits the panel to its lines.</summary>
        public void Relayout() { int h = TotalHeight; if (Height != h) { Height = h; AfterResize?.Invoke(); } Invalidate(); }

        public SoaSheetTotalsPanel(DataGridView grid, Func<decimal[]> values, Func<bool>? oldRule = null)
        {
            this.grid = grid; this.values = values; this.oldRule = oldRule;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Dock = DockStyle.Bottom;
            Height = TotalHeight;
            BackColor = AppTheme.Surface;
            grid.Scroll += (s, e) => Invalidate();
            grid.ColumnWidthChanged += (s, e) => Invalidate();
            grid.SizeChanged += (s, e) => Invalidate();
            grid.ColumnDisplayIndexChanged += (s, e) => Invalidate();
        }

        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Action? AfterResize { get; set; }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Height = TotalHeight; AfterResize?.Invoke(); }
        protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Height = TotalHeight; AfterResize?.Invoke(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            if (!IsOld) { PaintNew(g); return; }
            if (!grid.Columns.Contains("colAmount")) return;
            var amt = grid.GetColumnDisplayRectangle(grid.Columns["colAmount"]!.Index, true);
            if (amt.Width <= 0) return;
            decimal[] v0 = values();
            bool old = IsOld;
            string[] lines = old ? OldLabels : NewLabels;
            decimal[] v = old && v0.Length > 5 ? new[] { v0[0], v0[1], v0[2], v0[5], v0[1], v0[3], v0[4] } : v0;   // values arrive as sales, VAT, net, withholding, due, fuel
            using var line = new Pen(grid.GridColor);
            using var normal = new Font("Segoe UI", 8.75F * UiZoom.Factor);
            using var strong = new Font("Segoe UI Semibold", 8.75F * UiZoom.Factor);
            int h = Math.Max(Math.Min(LineHeight, (Height - 2) / (lines.Length + (old ? 1 : 0))), 16);   // the lines always fit the panel (it may have been sized before the screen scaling was known)
            for (int i = 0; i < lines.Length; i++)
            {
                bool last = i == lines.Length - 1;
                int y = i * h;
                var labelCell = new Rectangle(0, y, amt.Left, h);
                var valCell = new Rectangle(amt.Left, y, amt.Width, h);
                g.DrawRectangle(line, labelCell.X, labelCell.Y, labelCell.Width - 1, labelCell.Height);
                g.DrawRectangle(line, valCell.X, valCell.Y, valCell.Width - 1, valCell.Height);
                var f = last ? strong : normal;
                TextRenderer.DrawText(g, lines[i], f, Rectangle.Inflate(labelCell, -8, 0), AppTheme.TextPrimary, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                string val = i < v.Length ? v[i].ToString("N2", CultureInfo.InvariantCulture) : "";
                TextRenderer.DrawText(g, val, f, Rectangle.Inflate(valCell, -8, 0), AppTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            if (old)
            {
                using var small = new Font("Segoe UI", 8.25F * UiZoom.Factor, FontStyle.Italic);
                TextRenderer.DrawText(g, OldRuleNote, small, new Rectangle(0, lines.Length * h, Width, h), AppTheme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        /// <summary>Dec 3: the new-rule table on the right: label | value rows, with the VAT / net of VAT pair set smaller between big brackets.</summary>
        private void PaintNew(Graphics g)
        {
            var L = BuildLayout();
            decimal[] v = values();
            string F(int i) => i < v.Length ? v[i].ToString("N2", CultureInfo.InvariantCulture) : "";
            using var line = new Pen(grid.GridColor);
            using var normal = new Font("Segoe UI", MainPt * UiZoom.Factor);
            using var strong = new Font("Segoe UI", MainPt * UiZoom.Factor, FontStyle.Bold);
            using var sub = new Font("Segoe UI", SubPt * UiZoom.Factor);
            const TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            int pad = D(8);
            // main rows: label | value
            var mainIdx = new[] { 0, 3, 4 };
            for (int k = 0; k < 3; k++)
            {
                var r = L.MainRows[k]; int i = mainIdx[k];
                var lab = new Rectangle(r.Left, r.Top, L.LabelColumn.Width, r.Height);
                var val = new Rectangle(L.ValueColumn.Left, r.Top, L.ValueColumn.Width, r.Height);
                g.DrawRectangle(line, lab.X, lab.Y, lab.Width, lab.Height);
                g.DrawRectangle(line, val.X, val.Y, val.Width, val.Height);
                var font = i == 4 ? strong : normal;
                TextRenderer.DrawText(g, NewLabels[i], font, Rectangle.Inflate(lab, -pad, 0), AppTheme.TextPrimary, f | TextFormatFlags.Right);
                TextRenderer.DrawText(g, F(i), font, Rectangle.Inflate(val, -pad * 2, 0), AppTheme.TextPrimary, AmountFlags);
            }
            // the sub-group: one box, brackets left and right, label : value stacked inside
            // the group box: the label column's two rows hold the bracket group, the value column is empty beside it
            g.DrawRectangle(line, L.Group.X, L.Group.Y, L.Group.Width, L.Group.Height);
            g.DrawRectangle(line, L.ValueColumn.X, L.Group.Y, L.ValueColumn.Width, L.Group.Height);
            int colonW = D(12);
            for (int k = 0; k < 2; k++)
            {
                int i = 1 + k;
                var colon = new Rectangle(L.ColonX, L.SubRows[k].Top, colonW, L.SubRows[k].Height);
                const TextFormatFlags sf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, NewLabels[i], sub, L.SubLabels[k], AppTheme.TextPrimary, sf | TextFormatFlags.Right);
                TextRenderer.DrawText(g, ":", sub, colon, AppTheme.TextPrimary, sf | TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, F(i), sub, L.SubValues[k], AppTheme.TextPrimary, sf | TextFormatFlags.Right);
            }
            float pw = Math.Max(2f, D(2) + 0.5f);   // bold printed-bracket strokes
            using var br = new Pen(AppTheme.TextPrimary, pw) { LineJoin = System.Drawing.Drawing2D.LineJoin.Miter };
            int arm = Math.Max(D(5), 4);
            var lb = L.LeftBracket; var rb = L.RightBracket;
            float lx = lb.Left + pw / 2f, rx = rb.Right - pw / 2f;
            var oldMode = g.SmoothingMode; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            g.DrawLines(br, new[] { new PointF(lx + arm, lb.Top), new PointF(lx, lb.Top), new PointF(lx, lb.Bottom), new PointF(lx + arm, lb.Bottom) });
            g.DrawLines(br, new[] { new PointF(rx - arm, rb.Top), new PointF(rx, rb.Top), new PointF(rx, rb.Bottom), new PointF(rx - arm, rb.Bottom) });
            g.SmoothingMode = oldMode;
        }
    }
}
