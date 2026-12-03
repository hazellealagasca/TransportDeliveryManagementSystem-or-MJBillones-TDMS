using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// The "adding-machine tape" of the Ledger Desk: label ········ figure rows with dotted leaders, and one solid brand-colour slab with the
    /// amount that matters. Read-only and painted (no input boxes), so it can never be typed over or scrolled into a different number.
    /// </summary>
    public sealed class TapeCard : Control, IZoomAware
    {
        private string title = "";
        private List<(string Label, string Value)> rows = new();
        private string slabLabel = "", slabValue = "", slabNote = "";
        /// <summary>Shown when there are no rows yet.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden), System.ComponentModel.Browsable(false)]
        public string EmptyText { get; set; } = "Pick a statement or invoice to see what it adds up to.";
        /// <summary>Nov 28: true shows only the coloured total slab (no heading, no label rows). Used by the Statement of Account form.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden), System.ComponentModel.Browsable(false)]
        public bool SlabOnly { get; set; }
        /// <summary>Dec 3: with <see cref="SlabOnly"/>, the slab is a compact card pushed to the right edge (about as wide as the statement's totals table), a darker strip on its left edge, plain surface to its left.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden), System.ComponentModel.Browsable(false)]
        public bool SlabCompactRight { get; set; }
        /// <summary>Extra gap between the card's right edge and the control's right side (to line it up with a table in a padded card above).</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden), System.ComponentModel.Browsable(false)]
        public int SlabRightInset { get; set; }
        /// <summary>Where the TOTAL AMOUNT DUE slab is drawn, in the control's own coordinates (empty when there is none).</summary>
        public Rectangle SlabBounds => SlabOnly && slabValue.Length > 0 ? SlabRect(D(24), D(14)) : Rectangle.Empty;
        /// <summary>Dec 3: with <see cref="SlabCompactRight"/>, the screen rectangle (left and width are used) of the table the card sits under; the card takes that left edge and width, so the two line up however wide the table grows.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden), System.ComponentModel.Browsable(false)]
        public Func<Rectangle>? SlabAlignScreen { get; set; }
        private Rectangle SlabRect(int pad, int y)
        {
            int w = Width - pad * 2;
            if (SlabOnly && SlabCompactRight && SlabAlignScreen != null && IsHandleCreated)
            {
                var r = SlabAlignScreen();
                if (r.Width > 0)
                {
                    int x = PointToClient(new Point(r.Left, 0)).X;
                    int aw = Math.Min(r.Width, Width);
                    x = Math.Max(0, Math.Min(x, Width - aw));
                    return new Rectangle(x, y, aw, D(84));
                }
            }
            if (SlabOnly && SlabCompactRight)
            {
                w = Math.Min(w, D(450));
                return new Rectangle(Width - pad - SlabRightInset - w, y, w, D(84));
            }
            return new Rectangle(pad, y, w, D(84));
        }
        public TapeCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Dock = DockStyle.Top;
            TabStop = false;
            Height = D(120);
        }
        private int D(int v) => (int)Math.Round(v * DeviceDpi / 96f * UiZoomFactor);
        private static float UiZoomFactor => UiZoom.Factor;

        /// <summary>Sets what the card shows; pass no rows for the empty state.</summary>
        public void Set(string heading, IEnumerable<(string Label, string Value)> lines, string slabCaption, string slabAmount, string slabSub)
        {
            title = heading; rows = lines.ToList(); slabLabel = slabCaption; slabValue = slabAmount; slabNote = slabSub;
            int want = SlabOnly ? D(14) + D(84) + D(14)
                : D(46) + Math.Max(1, rows.Count) * D(30) + D(12) + (slabValue.Length > 0 ? D(98) : 0) + D(14);
            if (Height != want) Height = want;
            Invalidate();
        }

        public void ZoomChanged() => Set(title, rows, slabLabel, slabValue, slabNote);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(AppTheme.Surface);
            if (!(SlabOnly && SlabCompactRight)) using (var pen = new Pen(AppTheme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            int pad = D(24);
            if (SlabOnly) { PaintSlab(g, pad, D(14), f); return; }
            using var cap = new Font("Segoe UI Semibold", 8.75F * UiZoomFactor);
            TextRenderer.DrawText(g, title.ToUpperInvariant(), cap, new Rectangle(pad, D(14), Width - pad * 2, D(22)), AppTheme.TextMuted, f);
            using (var pen = new Pen(AppTheme.Border)) g.DrawLine(pen, pad, D(42), Width - pad, D(42));
            int y = D(48);
            using var lab = new Font("Segoe UI", 10F * UiZoomFactor);
            using var val = new Font("Segoe UI Semibold", 10.5F * UiZoomFactor);
            if (rows.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, lab, new Rectangle(pad, y, Width - pad * 2, D(30)), AppTheme.TextMuted, f);
                y += D(30);
            }
            foreach (var (l, v) in rows)
            {
                var lsz = TextRenderer.MeasureText(g, l, lab, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                var vsz = TextRenderer.MeasureText(g, v, val, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                int vw = Math.Min(vsz.Width + D(4), Width - pad * 2 - lsz.Width - D(24));
                TextRenderer.DrawText(g, l, lab, new Rectangle(pad, y, lsz.Width + D(4), D(30)), AppTheme.TextSecondary, f);
                TextRenderer.DrawText(g, v, val, new Rectangle(Width - pad - vw, y, vw, D(30)), AppTheme.TextPrimary, (f & ~TextFormatFlags.EndEllipsis) | TextFormatFlags.Right);
                int x1 = pad + lsz.Width + D(10), x2 = Width - pad - vw - D(8);
                if (x2 > x1)
                    using (var dot = new Pen(AppTheme.BorderStrong, 1.5f) { DashStyle = DashStyle.Dot }) g.DrawLine(dot, x1, y + D(22), x2, y + D(22));
                y += D(30);
            }
            if (slabValue.Length == 0) return;
            PaintSlab(g, pad, y + D(12), f);
        }

        private void PaintSlab(Graphics g, int pad, int y, TextFormatFlags f)
        {
            if (slabValue.Length == 0) return;
            var slab = SlabRect(pad, y);
            using (var path = RoundRect(slab, D(12)))
            using (var br = new LinearGradientBrush(slab, AppTheme.AccentPressed, AppTheme.Accent, 35f))
            {
                g.FillPath(br, path);
                if (SlabOnly && SlabCompactRight)   // the slightly darker strip down the left edge
                {
                    var old = g.Clip;
                    g.SetClip(path, CombineMode.Intersect);
                    var d = AppTheme.AccentPressed;
                    using (var strip = new SolidBrush(Color.FromArgb(d.R * 3 / 4, d.G * 3 / 4, d.B * 3 / 4)))
                        g.FillRectangle(strip, slab.Left, slab.Top, D(9), slab.Height);
                    g.Clip = old;
                }
            }
            Color ink = AppTheme.OnAccent;
            using var sc = new Font("Segoe UI Semibold", 8.25F * UiZoomFactor);
            using var sv = new Font("Segoe UI Semibold", 24F * UiZoomFactor);
            using var sn = new Font("Segoe UI", 9F * UiZoomFactor);
            TextRenderer.DrawText(g, slabLabel.ToUpperInvariant(), sc, new Rectangle(slab.Left + D(18), slab.Top + D(10), slab.Width - D(36), D(18)), ink, f | TextFormatFlags.Right);
            TextRenderer.DrawText(g, slabValue, sv, new Rectangle(slab.Left + D(18), slab.Top + D(26), slab.Width - D(36), D(38)), ink, (f & ~TextFormatFlags.EndEllipsis) | TextFormatFlags.Right);
            TextRenderer.DrawText(g, slabNote, sn, new Rectangle(slab.Left + D(18), slab.Top + D(62), slab.Width - D(36), D(18)), ink, f | TextFormatFlags.Right);
        }

        private static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
