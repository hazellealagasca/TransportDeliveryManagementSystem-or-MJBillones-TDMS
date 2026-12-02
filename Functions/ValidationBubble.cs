using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// Dec 2: a small validation bubble under a field (like the tooltip a browser shows for a form box): white rounded box, a pointer toward the
    /// field, an orange "!" square and the message. It is a borderless owned pop-up that never takes the focus, so the field keeps the caret.
    /// One bubble at a time. It closes when the field changes or loses focus, when the form moves, resizes, is deactivated or closed,
    /// on Esc, on a click on the bubble, or after a few seconds. If there is no usable field the old pop-up message box is shown instead.
    /// </summary>
    public sealed class ValidationBubble : Form
    {
        private static ValidationBubble? current;

        /// <summary>Raised for every bubble shown (field, message). Used by the checks.</summary>
        public static event Action<Control, string>? BubbleShown;
        public static string? LastMessage { get; private set; }
        public static bool IsShowing => current != null && !current.IsDisposed;
        public static string? CurrentMessage => IsShowing ? current!.message : null;
        public static Control? CurrentField => IsShowing ? current!.field : null;

        /// <summary>Shows the bubble under the field. Never throws; with no usable field the message goes to a pop-up box instead.</summary>
        public static void Show(Control field, string message) => ShowCore(field, null, message, true);

        /// <summary>Dec 3: shows the bubble under a screen rectangle (e.g. a grid cell) of <paramref name="host"/>. Never falls back to a pop-up: returns false when it cannot be shown.</summary>
        public static bool ShowAt(Control host, Rectangle screenRect, string message) => ShowCore(host, screenRect, message, false);

        private static bool ShowCore(Control field, Rectangle? anchor, string message, bool popupFallback)
        {
            CloseAll();
            LastMessage = message;
            Form? owner = null;
            try { owner = field?.TopLevelControl as Form; } catch { }
            if (field == null || field.IsDisposed || !field.IsHandleCreated || !field.Visible || owner == null || owner.IsDisposed || !owner.Visible || owner.WindowState == FormWindowState.Minimized)
            {
                if (popupFallback) MessageBox.Show(message, "Check this field", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            try
            {
                var b = new ValidationBubble(field, owner, message) { anchor = anchor };
                current = b;
                b.Place();
                b.Show(owner);
                try { BubbleShown?.Invoke(field, message); } catch (Exception ex) { ErrLog.Swallowed(ex); }
                return true;
            }
            catch (Exception ex)
            {
                ErrLog.Swallowed(ex);
                current = null;
                if (popupFallback) MessageBox.Show(message, "Check this field", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        /// <summary>Puts the open bubble (if any) back under its field, e.g. after the layout settled.</summary>
        public static void Reposition()
        {
            try { if (IsShowing) current!.Place(); } catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        public static void CloseAll()
        {
            var b = current;
            current = null;
            if (b == null || b.IsDisposed) return;
            try { b.Close(); } catch (Exception ex) { ErrLog.Swallowed(ex); try { b.Dispose(); } catch { } }
        }

        // ------------------------------------------------------------------ instance
        private const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80, CS_DROPSHADOW = 0x20000;
        private const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;

        private readonly Control field;
        private readonly Form owner;
        private readonly string message;
        private readonly Font font;
        private readonly List<Action> unhook = new();
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 6000 };
        private Rectangle? anchor;
        private bool arrowUp = true;
        private int arrowX, bodyTop, bodyH, textW, textH;

        private ValidationBubble(Control field, Form owner, string message)
        {
            this.field = field; this.owner = owner; this.message = message;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = false;
            AutoScaleMode = AutoScaleMode.None;
            Owner = owner;
            font = new Font("Segoe UI", Math.Max(9f, field.Font.Size), FontStyle.Regular);

            void Hook(EventHandler h, Action<EventHandler> add, Action<EventHandler> remove) { add(h); unhook.Add(() => remove(h)); }
            EventHandler close = (s, e) => CloseSelf();
            Hook(close, h => field.TextChanged += h, h => field.TextChanged -= h);
            Hook(close, h => field.Leave += h, h => field.Leave -= h);
            Hook(close, h => field.VisibleChanged += h, h => field.VisibleChanged -= h);
            Hook(close, h => field.Disposed += h, h => field.Disposed -= h);
            Hook(close, h => field.HandleDestroyed += h, h => field.HandleDestroyed -= h);
            switch (field)
            {
                case ComboBox cb: Hook(close, h => cb.SelectedIndexChanged += h, h => cb.SelectedIndexChanged -= h); break;
                case NumericUpDown n: Hook(close, h => n.ValueChanged += h, h => n.ValueChanged -= h); break;
                case DateTimePicker d: Hook(close, h => d.ValueChanged += h, h => d.ValueChanged -= h); break;
                case CheckBox c: Hook(close, h => c.CheckedChanged += h, h => c.CheckedChanged -= h); break;
                case RadioButton r: Hook(close, h => r.CheckedChanged += h, h => r.CheckedChanged -= h); break;
                case ListControl lc: Hook(close, h => lc.SelectedValueChanged += h, h => lc.SelectedValueChanged -= h); break;
            }
            KeyEventHandler esc = (s, e) => { if (e.KeyCode == Keys.Escape) CloseSelf(); };
            field.KeyDown += esc; unhook.Add(() => field.KeyDown -= esc);
            Hook(close, h => owner.LocationChanged += h, h => owner.LocationChanged -= h);
            Hook(close, h => owner.SizeChanged += h, h => owner.SizeChanged -= h);
            Hook(close, h => owner.Deactivate += h, h => owner.Deactivate -= h);
            Hook(close, h => owner.VisibleChanged += h, h => owner.VisibleChanged -= h);
            FormClosedEventHandler fc = (s, e) => CloseSelf();
            owner.FormClosed += fc; unhook.Add(() => owner.FormClosed -= fc);
            for (var p = field.Parent; p != null; p = p.Parent)
                if (p is ScrollableControl sc && sc.AutoScroll)
                {
                    ScrollEventHandler sh = (s, e) => CloseSelf();
                    sc.Scroll += sh; unhook.Add(() => sc.Scroll -= sh);
                }
            timer.Tick += (s, e) => CloseSelf();
            timer.Start();
        }

        private void CloseSelf()
        {
            try { if (!IsDisposed) Close(); } catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); CloseSelf(); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            timer.Stop();
            foreach (var u in unhook) { try { u(); } catch { } }
            unhook.Clear();
            if (ReferenceEquals(current, this)) current = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { timer.Dispose(); font.Dispose(); } catch { } }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------------ layout and paint
        private int Dp(int logical) => (int)Math.Round(logical * Math.Max(96, field.DeviceDpi) / 96.0);

        private Rectangle FieldScreenRect() => anchor ?? field.RectangleToScreen(field.ClientRectangle);

        private void Place()
        {
            int pad = Dp(10), icon = Dp(22), gap = Dp(10), arrowH = Dp(8), arrowHalf = Dp(7);
            int maxW = Dp(360);
            int textMax = maxW - 2 * pad - icon - gap;
            var sz = TextRenderer.MeasureText(message, font, new Size(textMax, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl);
            textW = Math.Min(textMax, sz.Width + 1); textH = sz.Height;
            bodyH = Math.Max(icon, textH) + 2 * pad;
            int w = 2 * pad + icon + gap + textW, h = bodyH + arrowH;

            var fr = FieldScreenRect();
            var wa = Screen.FromRectangle(fr).WorkingArea;
            int x = fr.Left;
            if (x + w > wa.Right) x = wa.Right - w;
            if (x < wa.Left) x = wa.Left;
            int anchor = fr.Left + Math.Min(Dp(18), Math.Max(Dp(8), fr.Width / 2));
            arrowX = Math.Clamp(anchor - x, Dp(6) + arrowHalf, Math.Max(Dp(6) + arrowHalf, w - Dp(6) - arrowHalf));

            int y = fr.Bottom + Dp(2);
            arrowUp = true;
            if (y + h > wa.Bottom && fr.Top - h - Dp(2) >= wa.Top) { y = fr.Top - h - Dp(2); arrowUp = false; }
            bodyTop = arrowUp ? arrowH : 0;

            SetBounds(x, y, w, h, BoundsSpecified.All);
            using var path = BuildPath(w, h, arrowH, arrowHalf);
            var old = Region;
            Region = new Region(path);
            old?.Dispose();
            Invalidate();
        }

        private GraphicsPath BuildPath(int w, int h, int arrowH, int arrowHalf)
        {
            int r = Dp(6), d = r * 2;
            int x0 = 0, x1 = w - 1, y0 = bodyTop, y1 = bodyTop + bodyH - 1;
            var p = new GraphicsPath();
            p.AddArc(x0, y0, d, d, 180, 90);
            if (arrowUp) { p.AddLine(arrowX - arrowHalf, y0, arrowX, 0); p.AddLine(arrowX, 0, arrowX + arrowHalf, y0); }
            p.AddArc(x1 - d, y0, d, d, 270, 90);
            p.AddArc(x1 - d, y1 - d, d, d, 0, 90);
            if (!arrowUp) { p.AddLine(arrowX + arrowHalf, y1, arrowX, h - 1); p.AddLine(arrowX, h - 1, arrowX - arrowHalf, y1); }
            p.AddArc(x0, y1 - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color surface = AppTheme.Surface, text = AppTheme.TextPrimary;
            Color border = ThemeManager.Mix(AppTheme.Border, AppTheme.TextSecondary, AppTheme.IsDark ? 0.15 : 0.25);
            BackColor = border;
            int pad = Dp(10), icon = Dp(22), gap = Dp(10), arrowH = Dp(8), arrowHalf = Dp(7);
            using (var path = BuildPath(Width, Height, arrowH, arrowHalf))
            using (var fill = new SolidBrush(surface))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            // orange square with a white "!"
            var ir = new Rectangle(pad, bodyTop + pad, icon, icon);
            using (var ip = new GraphicsPath())
            {
                int rr = Dp(4);
                ip.AddArc(ir.X, ir.Y, rr * 2, rr * 2, 180, 90); ip.AddArc(ir.Right - rr * 2, ir.Y, rr * 2, rr * 2, 270, 90);
                ip.AddArc(ir.Right - rr * 2, ir.Bottom - rr * 2, rr * 2, rr * 2, 0, 90); ip.AddArc(ir.X, ir.Bottom - rr * 2, rr * 2, rr * 2, 90, 90);
                ip.CloseFigure();
                using var ob = new SolidBrush(Color.FromArgb(245, 158, 11));
                g.FillPath(ob, ip);
            }
            using (var bang = new Font("Segoe UI", Math.Max(9f, field.Font.Size), FontStyle.Bold))
                TextRenderer.DrawText(g, "!", bang, ir, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            var tr = new Rectangle(pad + icon + gap, bodyTop + pad + Math.Max(0, (icon - textH) / 2), textW, textH + 2);
            TextRenderer.DrawText(g, message, font, tr, text, surface, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.Left | TextFormatFlags.Top);
        }
    }
}
