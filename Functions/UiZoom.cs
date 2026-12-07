using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>A control that draws and sizes itself (custom-painted): <see cref="UiZoom"/> tells it to re-measure instead of scaling it from outside.</summary>
    public interface IZoomAware { void ZoomChanged(); }

    /// <summary>
    /// "Display size": makes the text and controls of a screen bigger or smaller (80 – 150 %) without touching Windows scaling.
    /// Pure Windows Forms. <see cref="Apply"/> always computes from the control's ORIGINAL (remembered) values, so zooming never compounds and 100 % restores
    /// the exact original sizes. It changes fonts, fixed sizes, grid row / header heights, table row / column sizes, padding and margins only:
    /// never a value, a rule, a calculation or a printout. The choice is remembered per PC (per Windows user), not in the shared database.
    /// </summary>
    public static class UiZoom
    {
        public static readonly float[] Steps = { 0.6f, 0.7f, 0.8f, 0.9f, 1.0f, 1.1f, 1.25f, 1.5f };
        /// <summary>The size the user picked (remembered per PC).</summary>
        private static float factor = 1f;
        /// <summary>The largest size the window can hold right now (the main window lowers it on a small / heavily scaled screen and lifts it again when there is room). Never remembered.</summary>
        private static float fitLimit = float.MaxValue;
        /// <summary>Tests only: Windows display scaling on top of this PC's own (1 = none). Multiplies every size the zoom computes.</summary>
        public static float SimScale { get; set; } = 1f;
        /// <summary>Tests only: the working area of the simulated screen (null = the real one).</summary>
        public static Rectangle? WorkAreaOverride { get; set; }
        /// <summary>The working area a window may use: the real screen's, or the simulated one in tests.</summary>
        public static Rectangle WorkArea(Control c) => WorkAreaOverride ?? Screen.FromControl(c).WorkingArea;
        /// <summary>The size in use: the user's pick, limited by <see cref="FitLimit"/> (before the simulated Windows scaling).</summary>
        public static float Effective { get { if (!loaded) Load(); return Math.Min(factor, fitLimit); } }
        /// <summary>The user's own pick, whatever the window can hold.</summary>
        public static float Chosen { get { if (!loaded) Load(); return factor; } }
        public static float FitLimit => fitLimit;
        /// <summary>Lowers (or lifts, with float.MaxValue) the size the window can hold. Raises Changed when the size in use changes.</summary>
        public static void SetFitLimit(float limit)
        {
            if (!loaded) { if (PersistToDisk) Load(); else loaded = true; }
            float before = Effective;
            fitLimit = limit >= Steps[Steps.Length - 1] ? float.MaxValue : Nearest(limit);
            if (Math.Abs(Effective - before) > 0.001f) Changed?.Invoke();
        }
        /// <summary>False in tests: the choice is not written to this PC's settings file.</summary>
        public static bool PersistToDisk { get; set; } = true;
        private static bool loaded;
        /// <summary>Current factor, 0.8 – 1.5 (1.0 = the normal size).</summary>
        public static float Factor { get { if (!loaded) Load(); return Math.Min(factor, fitLimit) * SimScale; } }
        /// <summary>Raised after the factor changed (on the caller's thread).</summary>
        public static event Action? Changed;
        /// <summary>Raised after a screen or window was scaled (<see cref="Apply"/>): layout code that depends on the display size (a centred form column) recomputes here.</summary>
        public static event Action? Applied;
        private static readonly ConditionalWeakTable<Control, HashSet<string>> appliedHooks = new();
        /// <summary>Runs <paramref name="act"/> after every scaling pass for as long as <paramref name="owner"/> lives (one hook per key).</summary>
        public static void OnApplied(Control owner, string key, Action act)
        {
            var set = appliedHooks.GetOrCreateValue(owner);
            if (!set.Add(key)) return;
            Action h = () => { if (!owner.IsDisposed) { try { act(); } catch (Exception ex) { ErrLog.Swallowed(ex); } } };
            Applied += h;
            owner.Disposed += (s, e) => Applied -= h;
        }

        private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MJ Billones Transport", "TDMS", "ui-zoom.txt");

        public static void Load()
        {
            loaded = true;
            try
            {
                if (File.Exists(FilePath) && float.TryParse(File.ReadAllText(FilePath).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f))
                    factor = Nearest(f);
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); factor = 1f; }
        }

        private static float Nearest(float f) => Steps.OrderBy(s => Math.Abs(s - f)).First();

        public static void Set(float f)
        {
            if (!loaded) { if (PersistToDisk) Load(); else loaded = true; }
            f = Nearest(f);
            if (Math.Abs(f - factor) < 0.001f) return;
            float before = Effective;
            factor = f;
            if (PersistToDisk) try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, f.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            if (Math.Abs(Effective - before) > 0.001f) Changed?.Invoke();
        }
        public static void StepUp() { int i = Array.IndexOf(Steps, Effective); if (i < Steps.Length - 1) Set(Steps[i + 1]); }
        public static void StepDown() { int i = Array.IndexOf(Steps, Effective); if (i > 0 && Steps[i - 1] >= 0.8f - 0.001f) Set(Steps[i - 1]); }
        public static void Reset() => Set(1f);
        public static string Label => $"{Math.Round(Effective * 100)}%";

        // ---------------------------------------------------------------- applying
        /// <summary>
        /// What a control looked like before zooming (Font, Size, ...) and what we last set it to (Last*). When the current value is not what we
        /// last set, some other code changed it meanwhile (for example a form opening resets a padding): that value becomes the new original,
        /// so zooming never overwrites later layout decisions with stale values.
        /// </summary>
        private sealed class Base
        {
            public Font? Font, LastFont;
            public Size Size, Min, LastSize, LastMin; public Point Loc, LastLoc;
            public Padding Pad, Margin, LastPad, LastMargin;
            public int RowH, HeaderH, LastRowH, LastHeaderH;
            public Font? CellFont, HeaderFont, LastCellFont, LastHeaderFont;
            public (SizeType T, float W)[]? Rows, Cols, LastRows, LastCols;
            public bool Applied, FontAmbient;
        }
        private static readonly ConditionalWeakTable<Control, Base> bases = new();
        private static readonly Dictionary<(string, float, FontStyle, GraphicsUnit), Font> fonts = new();

        private static Font Scaled(Font b, float f)
        {
            var key = (b.FontFamily.Name, (float)Math.Round(b.Size * f, 2), b.Style, b.Unit);
            lock (fonts)
            {
                if (!fonts.TryGetValue(key, out var font)) fonts[key] = font = new Font(b.FontFamily, key.Item2, b.Style, b.Unit);
                return font;
            }
        }
        private static int S(int v, float f) => (int)Math.Round(v * f);
        private static Size S(Size s, float f) => new(S(s.Width, f), S(s.Height, f));
        private static Padding S(Padding p, float f) => new(S(p.Left, f), S(p.Top, f), S(p.Right, f), S(p.Bottom, f));

        /// <summary>Scales <paramref name="root"/> and everything inside it to the current display size.</summary>
        public static void Apply(Control? root)
        {
            if (root == null || root.IsDisposed) return;
            if (root is Form fm) { ApplyForm(fm); return; }
            using (new RedrawFreeze(root))
            {
                root.SuspendLayout();
                try { Walk(root, Factor, true); }
                finally { root.ResumeLayout(true); }
                Applied?.Invoke(); FitText(root); GrowTables(root);
            }
        }

        /// <summary>
        /// Scales a screen that was just put inside an already scaled host (a tab inside a hub): its own font follows the host's font,
        /// its sizes / paddings / explicit fonts are scaled like any other child.
        /// </summary>
        public static void ApplyChild(Control? view)
        {
            if (view == null || view.IsDisposed) return;
            using (new RedrawFreeze(view))
            {
                view.SuspendLayout();
                try { Walk(view, Factor, false); }
                finally { view.ResumeLayout(true); }
                Applied?.Invoke(); FitText(view); GrowTables(view);
            }
        }

        private sealed class FormBase { public Size Client, LastClient; }

        /// <summary>Zooms a window that is bigger than the screen's working area down so that all of it fits (used when a window is placed).</summary>
        public static void FitFormToWorkArea(Form fm) { if (fm != null && !fm.IsDisposed) ApplyForm(fm); }
        private static readonly ConditionalWeakTable<Form, FormBase> formBases = new();

        /// <summary>A window (dialog): its content is scaled like a screen, absolutely placed controls are moved with it, and the window grows or shrinks with the content.</summary>
        private static void ApplyForm(Form fm)
        {
            float f = Factor;
            var fb = formBases.GetValue(fm, x => new FormBase { Client = x.ClientSize, LastClient = x.ClientSize });

            if (fm.ClientSize != fb.LastClient) { fb.Client = fm.ClientSize; fb.LastClient = fm.ClientSize; } // sized by someone else since: that is the new original
            bool normal = fm.WindowState == FormWindowState.Normal;
            using (new RedrawFreeze(fm))
            {
                fm.SuspendLayout();
                try
                {
                    var before = fm.ClientSize;
                    if (normal && fm.FormBorderStyle is not FormBorderStyle.None)
                    {
                        var wa = WorkArea(fm);
                        var chrome = new Size(fm.Width - fm.ClientSize.Width, fm.Height - fm.ClientSize.Height);
                        var want = S(fb.Client, f);
                        int maxW = Math.Max(200, wa.Width - chrome.Width), maxH = Math.Max(150, wa.Height - chrome.Height);
                        // A window bigger than the screen is zoomed down (never below half) instead of being cut off: its whole content then fits.
                        float shrink = Math.Min(1f, Math.Min((float)maxW / Math.Max(1, want.Width), (float)maxH / Math.Max(1, want.Height)));
                        if (shrink < 0.999f) { f = Math.Max(0.5f, f * shrink); want = S(fb.Client, f); }
                        want = new Size(Math.Min(want.Width, maxW), Math.Min(want.Height, maxH));
                        var mn = fm.MinimumSize;
                        if (mn.Width > want.Width + chrome.Width || mn.Height > want.Height + chrome.Height) fm.MinimumSize = new Size(Math.Min(mn.Width, want.Width + chrome.Width), Math.Min(mn.Height, want.Height + chrome.Height));   // a minimum bigger than the screen would keep it off-screen
                        fm.ClientSize = want;
                        fb.LastClient = fm.ClientSize;
                        if (fm.Visible)
                        {
                            var loc = new Point(fm.Left - (fm.ClientSize.Width - before.Width) / 2, fm.Top - (fm.ClientSize.Height - before.Height) / 2);
                            loc.X = Math.Max(wa.Left, Math.Min(loc.X, wa.Right - fm.Width)); loc.Y = Math.Max(wa.Top, Math.Min(loc.Y, wa.Bottom - fm.Height));
                            fm.Location = loc;
                        }
                    }
                    Walk(fm, f, true, true);
                }
                finally { fm.ResumeLayout(true); }
                Applied?.Invoke(); FitText(fm); GrowTables(fm);
            }
        }

        /// <summary>
        /// After scaling, a one-line caption or button whose text is a little wider than its box (the box is a share of the window width, the text grew
        /// with the font) gets a slightly smaller font so the whole text shows (never below 80 % of the zoomed size). Undone by the next zoom pass,
        /// which always starts from the remembered original font. Only controls with their own font are touched.
        /// </summary>
        private static void FitText(Control c)
        {
            if (Math.Abs(Factor - 1f) < 0.001f) return;
            try { FitWalk(c); } catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        private static void FitWalk(Control c)
        {
            if (c is IZoomAware) return;
            if (c.Visible && c.Width > 8 && bases.TryGetValue(c, out var b) && b.Applied && !b.FontAmbient && b.Font != null && ReferenceEquals(c.Font, b.LastFont))
            {
                int extra = 0; bool eligible = false;
                switch (c)
                {
                    case Label l: eligible = !l.AutoSize && !l.AutoEllipsis && l.Image == null; break;
                    case CheckBox cb: eligible = !cb.AutoSize && !cb.AutoEllipsis && cb.Image == null && cb.Appearance == Appearance.Normal; extra = 22; break;
                    case RadioButton rb: eligible = !rb.AutoSize && !rb.AutoEllipsis && rb.Image == null && rb.Appearance == Appearance.Normal; extra = 22; break;
                    case Button: break; // Dec 3: a button keeps its full 12 pt size; it grows (UIThemeHelper.FitButtonToText) instead of shrinking its text
                }
                if (eligible && c.Text.Length > 0 && !c.Text.Contains('\n') && c.Height < c.Font.Height * 2 + 8)
                {
                    int avail = c.ClientSize.Width - c.Padding.Horizontal - extra;
                    int need = TextRenderer.MeasureText(c.Text, c.Font, new Size(int.MaxValue, 0), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                    if (avail > 8 && need > avail)
                    {
                        float ratio = Math.Max(0.8f, (float)avail / need * 0.97f);
                        c.Font = Scaled(b.Font, Factor * ratio); b.LastFont = c.Font;
                    }
                }
            }
            if (NoRecurse(c)) return;
            foreach (Control k in c.Controls) FitWalk(k);
        }

        /// <summary>A bar that was made taller / wider to fit its buttons (UITheme): that size is ours, not a new original to scale from.</summary>
        /// <summary>True once a scaling pass has run over this control (the top bar and sidebar of the main window never are).</summary>
        internal static bool IsZoomed(Control c) => bases.TryGetValue(c, out var b) && b.Applied;
        internal static void NoteGrown(Control c) { if (bases.TryGetValue(c, out var b)) b.LastSize = c.Size; }


        /// <summary>
        /// Dec 3 (12 pt buttons): a table-layout row of a fixed height that holds a button (or a custom chip, or a flow of them) grows to the height that
        /// control needs, and a top / bottom docked table grows by the same amount. Done after every scaling pass, from the remembered rows, so it never compounds.
        /// </summary>
        private static void GrowTables(Control c)
        {
            try { GrowTablesWalk(c); } catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
        /// <summary>Makes every bottom / top action bar under <paramref name="root"/> tall enough for its buttons (idempotent; run after any layout change).</summary>
        public static void FitBars(Control root) { if (root != null && !root.IsDisposed) GrowTables(root); }
        /// <summary>The height a button needs. A button that is docked / anchored top+bottom takes its height FROM its bar or row, so its current height can never be a reason to grow that bar
        /// (that fed itself: bar grows, button stretches, bar grows again, forever); its own preferred height is used instead.</summary>
        private static int BtnH(Control b)
        {
            bool stretched = b.Dock is DockStyle.Fill or DockStyle.Left or DockStyle.Right || (b.Anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom);
            if (!stretched) return b.Height;
            return Math.Min(b.Height, b.Font.Height + 14);   // from the font, never from the current height (a measured preferred height follows the stretched height and grew the bar 4 px every tick)
        }
        private static int RowNeed(Control k)
        {
            if (k is FlowLayoutPanel f)
            {
                int h = 0;
                foreach (Control g in f.Controls) if (g.Visible && (g is Button || g is FilterChip)) h = Math.Max(h, BtnH(g) + g.Margin.Vertical);
                return h == 0 ? 0 : h + f.Padding.Vertical + k.Margin.Vertical;
            }
            if (k is Button || k is FilterChip) return BtnH(k) + k.Margin.Vertical;
            return 0;
        }
        private static void GrowTablesWalk(Control c)
        {
            if (c is IZoomAware || !c.Visible) return;
            // a docked child left at an old size (its parent was resized while layout was suspended): lay the parent out again
            if (c is Panel stale && stale.HasChildren)
            {
                var dr = stale.DisplayRectangle;
                int tb = 0;
                foreach (Control k in stale.Controls) if (k.Visible && k.Dock is DockStyle.Top or DockStyle.Bottom) tb += k.Height;
                foreach (Control k in stale.Controls)
                    if (k.Visible && k.Dock != DockStyle.None && (k.Bottom > dr.Bottom + 1 || k.Right > dr.Right + 1 || (k.Dock == DockStyle.Fill && k.Height + tb < dr.Height - 1))) { stale.PerformLayout(); break; }
            }
            // an action bar (a panel docked to the bottom / top with buttons in it, directly or in a row) whose height was written for smaller buttons: the bar grows to its tallest button plus its padding
            if (c.GetType() == typeof(Panel) && c.Dock is DockStyle.Bottom or DockStyle.Top && !c.AutoSize)
            {
                int need = 0;
                foreach (Control k in c.Controls)
                {
                    if (!k.Visible) continue;
                    if (k is Button kb) need = Math.Max(need, BtnH(kb) + kb.Margin.Vertical);
                    else if (k is FlowLayoutPanel kf) foreach (Control g in kf.Controls) if (g.Visible && g is Button) need = Math.Max(need, g.Height + g.Margin.Vertical + kf.Padding.Vertical);
                }
                if (need > 0 && need + c.Padding.Vertical > c.Height) { c.Height = need + c.Padding.Vertical; NoteGrown(c); c.PerformLayout(); }
            }
            // a row of buttons in a bar whose height was written for smaller buttons: the row grows to its tallest button (a button is never cut off at the bottom)
            if (c is FlowLayoutPanel fl && !fl.AutoSize && fl.Dock is DockStyle.None or DockStyle.Top or DockStyle.Bottom)
            {
                int need = 0;
                foreach (Control g in fl.Controls) if (g.Visible && g is Button) need = Math.Max(need, g.Height + g.Margin.Vertical);
                if (need > 0) need += fl.Padding.Vertical;
                if (need > fl.Height) { fl.Height = need; NoteGrown(fl); }
            }
            if (c is TableLayoutPanel t && t.RowStyles.Count > 0)
            {
                int added = 0;
                for (int i = 0; i < t.RowStyles.Count; i++)
                {
                    if (t.RowStyles[i].SizeType != SizeType.Absolute) continue;
                    int need = 0;
                    foreach (Control k in t.Controls) if (k.Visible && t.GetRow(k) == i && t.GetRowSpan(k) == 1) need = Math.Max(need, RowNeed(k));
                    int cur = (int)Math.Round(t.RowStyles[i].Height);
                    if (need > cur) { added += need - cur; t.RowStyles[i].Height = need; }
                }
                if (added > 0)
                {
                    if (t.Dock is DockStyle.Top or DockStyle.Bottom && !t.AutoSize) t.Height += added;
                    if (bases.TryGetValue(t, out var b))
                    {
                        b.LastSize = t.Size;
                        b.LastRows = t.RowStyles.Cast<RowStyle>().Select(r => (r.SizeType, r.Height)).ToArray();
                    }
                }
            }
            if (NoRecurse(c)) return;
            foreach (Control k in c.Controls) GrowTablesWalk(k);
        }

        private static bool NoRecurse(Control c) => c is DataGridView or NumericUpDown or DomainUpDown or ComboBox or DateTimePicker or TextBoxBase or ScrollBar;

        private static void Walk(Control c, float f, bool isRoot, bool abs = false)
        {
            if (c is IZoomAware za) { try { za.ZoomChanged(); } catch (Exception ex) { ErrLog.Swallowed(ex); } return; }
            // A container with AutoScaleMode.Font rescales ITS CHILDREN whenever its font changes, which would scale everything twice. Zoom does the scaling itself.
            if (c is ContainerControl cc && cc.AutoScaleMode != AutoScaleMode.None) cc.AutoScaleMode = AutoScaleMode.None;
            var g0 = c as DataGridView;
            var b = bases.GetValue(c, ctl => new Base
            {
                FontAmbient = ctl.Parent != null && ReferenceEquals(ctl.Font, ctl.Parent.Font), // follows its parent's font: the parent's font is scaled instead
                Font = ctl.Font, LastFont = ctl.Font, Loc = ctl.Location, LastLoc = ctl.Location, Size = ctl.Size, LastSize = ctl.Size, Min = ctl.MinimumSize, LastMin = ctl.MinimumSize,
                Pad = ctl.Padding, LastPad = ctl.Padding, Margin = ctl.Margin, LastMargin = ctl.Margin,
                RowH = g0?.RowTemplate.Height ?? 0, LastRowH = g0?.RowTemplate.Height ?? 0, HeaderH = g0?.ColumnHeadersHeight ?? 0, LastHeaderH = g0?.ColumnHeadersHeight ?? 0,
                CellFont = g0?.DefaultCellStyle.Font, LastCellFont = g0?.DefaultCellStyle.Font, HeaderFont = g0?.ColumnHeadersDefaultCellStyle.Font, LastHeaderFont = g0?.ColumnHeadersDefaultCellStyle.Font,
                Rows = (ctl as TableLayoutPanel)?.RowStyles.Cast<RowStyle>().Select(r => (r.SizeType, r.Height)).ToArray(),
                Cols = (ctl as TableLayoutPanel)?.ColumnStyles.Cast<ColumnStyle>().Select(r => (r.SizeType, r.Width)).ToArray(),
                LastRows = (ctl as TableLayoutPanel)?.RowStyles.Cast<RowStyle>().Select(r => (r.SizeType, r.Height)).ToArray(),
                LastCols = (ctl as TableLayoutPanel)?.ColumnStyles.Cast<ColumnStyle>().Select(r => (r.SizeType, r.Width)).ToArray()
            });
            if (c is TableLayoutPanel tl0 && b.Rows != null && b.Cols != null)
            {
                // a form opening / closing changes which column is Absolute or Percent: whatever it is now is the new original
                var curRows = tl0.RowStyles.Cast<RowStyle>().Select(r => (r.SizeType, r.Height)).ToArray();
                var curCols = tl0.ColumnStyles.Cast<ColumnStyle>().Select(r => (r.SizeType, r.Width)).ToArray();
                if (!curRows.SequenceEqual(b.LastRows!)) { b.Rows = curRows; b.LastRows = curRows; }
                if (!curCols.SequenceEqual(b.LastCols!)) { b.Cols = curCols; b.LastCols = curCols; }
            }
            // Something else changed it since we last set it: that is the new original.
            bool scaleFont = isRoot || !b.FontAmbient || c is Button; // a button never follows its parent's font: it has its own 12 pt
            if (scaleFont && !ReferenceEquals(c.Font, b.LastFont)) { b.Font = c.Font; b.LastFont = c.Font; }
            // Dec 3: every button starts from the 12 pt base (family and weight kept), so zooming scales 12 pt x factor and never compounds a stray size.
            if (c is Button && b.Font != null && Math.Abs(b.Font.SizeInPoints - UITheme.ButtonFontSize) > 0.01f) b.Font = UITheme.AsButtonFont(b.Font);
            // Only the dimension we control counts as "changed by someone else" (a docked control's other dimension is set by the layout all the time).
            bool stretchW = c.Dock == DockStyle.None && (c.Anchor & AnchorStyles.Left) != 0 && (c.Anchor & AnchorStyles.Right) != 0;
            bool stretchH = c.Dock == DockStyle.None && (c.Anchor & AnchorStyles.Top) != 0 && (c.Anchor & AnchorStyles.Bottom) != 0;
            bool useW = c.Dock is DockStyle.None or DockStyle.Left or DockStyle.Right && !stretchW;
            bool useH = c.Dock is DockStyle.None or DockStyle.Top or DockStyle.Bottom && !stretchH;
            useW = useW && !stretchW; useH = useH && !stretchH;
            if (useW && c.Width != b.LastSize.Width) { b.Size = new Size(c.Width, b.Size.Height); b.LastSize = new Size(c.Width, b.LastSize.Height); }
            if (useH && c.Height != b.LastSize.Height) { b.Size = new Size(b.Size.Width, c.Height); b.LastSize = new Size(b.LastSize.Width, c.Height); }
            if (c.MinimumSize != b.LastMin) { b.Min = c.MinimumSize; b.LastMin = c.MinimumSize; }
            if (c.Padding != b.LastPad) { b.Pad = c.Padding; b.LastPad = c.Padding; }
            if (c.Margin != b.LastMargin) { b.Margin = c.Margin; b.LastMargin = c.Margin; }
            bool locFree = abs && !isRoot && c.Dock == DockStyle.None && c.Anchor == (AnchorStyles.Top | AnchorStyles.Left) && c.Parent is not (TableLayoutPanel or FlowLayoutPanel);
            if (locFree && c.Location != b.LastLoc) { b.Loc = c.Location; b.LastLoc = c.Location; }
            if (g0 != null)
            {
                if (g0.RowTemplate.Height != b.LastRowH) { b.RowH = g0.RowTemplate.Height; b.LastRowH = b.RowH; }
                if (g0.ColumnHeadersHeight != b.LastHeaderH) { b.HeaderH = g0.ColumnHeadersHeight; b.LastHeaderH = b.HeaderH; }
                if (!ReferenceEquals(g0.DefaultCellStyle.Font, b.LastCellFont)) { b.CellFont = g0.DefaultCellStyle.Font; b.LastCellFont = b.CellFont; }
                if (!ReferenceEquals(g0.ColumnHeadersDefaultCellStyle.Font, b.LastHeaderFont)) { b.HeaderFont = g0.ColumnHeadersDefaultCellStyle.Font; b.LastHeaderFont = b.HeaderFont; }
            }
            if (Math.Abs(f - 1f) < 0.001f && !b.Applied && c is Button && b.Font != null && !ReferenceEquals(c.Font, b.Font)) { c.Font = b.Font; b.LastFont = c.Font; }
            if (Math.Abs(f - 1f) < 0.001f && !b.Applied) { if (!NoRecurse(c)) foreach (Control child in c.Controls) Walk(child, f, false, abs); return; } // at 100 % nothing was changed yet: only remember the originals
            b.Applied = true;
            if (scaleFont && b.Font != null) { c.Font = Scaled(b.Font, f); b.LastFont = c.Font; }
            if (!isRoot)
            {
                c.Padding = S(b.Pad, f); b.LastPad = c.Padding;
                c.Margin = S(b.Margin, f); b.LastMargin = c.Margin;
                if (locFree) { c.Location = new Point(S(b.Loc.X, f), S(b.Loc.Y, f)); b.LastLoc = c.Location; }
                if (!c.AutoSize && c is not Form)
                {
                    if (useW) { c.Width = S(b.Size.Width, f); b.LastSize = new Size(c.Width, b.LastSize.Height); }
                    if (useH) { c.Height = S(b.Size.Height, f); b.LastSize = new Size(b.LastSize.Width, c.Height); }
                }
                c.MinimumSize = S(b.Min, f); b.LastMin = c.MinimumSize;
                if (c is Button fitBtn) { UIThemeHelper.FitButtonToText(fitBtn); b.LastSize = fitBtn.Size; } // 12 pt buttons: tall / wide enough for their text
            }
            if (g0 != null)
            {
                if (g0.ColumnHeadersHeightSizeMode != DataGridViewColumnHeadersHeightSizeMode.AutoSize && b.HeaderH > 0) { g0.ColumnHeadersHeight = S(b.HeaderH, f); b.LastHeaderH = g0.ColumnHeadersHeight; }
                if (b.RowH > 0)
                {
                    g0.RowTemplate.Height = S(b.RowH, f); b.LastRowH = g0.RowTemplate.Height;
                    foreach (DataGridViewRow r in g0.Rows) if (!r.IsNewRow) r.Height = S(b.RowH, f);
                }
                if (b.CellFont != null) { g0.DefaultCellStyle.Font = Scaled(b.CellFont, f); b.LastCellFont = g0.DefaultCellStyle.Font; }
                if (b.HeaderFont != null) { g0.ColumnHeadersDefaultCellStyle.Font = Scaled(b.HeaderFont, f); b.LastHeaderFont = g0.ColumnHeadersDefaultCellStyle.Font; }
            }
            else if (c is TableLayoutPanel t && b.Rows != null && b.Cols != null)
            {
                for (int i = 0; i < t.RowStyles.Count && i < b.Rows.Length; i++) if (t.RowStyles[i].SizeType == SizeType.Absolute && b.Rows[i].T == SizeType.Absolute) t.RowStyles[i].Height = b.Rows[i].W * f;
                for (int i = 0; i < t.ColumnStyles.Count && i < b.Cols.Length; i++) if (t.ColumnStyles[i].SizeType == SizeType.Absolute && b.Cols[i].T == SizeType.Absolute) t.ColumnStyles[i].Width = b.Cols[i].W * f;
                b.LastRows = t.RowStyles.Cast<RowStyle>().Select(r => (r.SizeType, r.Height)).ToArray();
                b.LastCols = t.ColumnStyles.Cast<ColumnStyle>().Select(r => (r.SizeType, r.Width)).ToArray();
            }
            if (NoRecurse(c)) return;
            foreach (Control child in c.Controls) Walk(child, f, false, abs);
        }
    }
}
