using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// Dec 6: the "*" that marks a required input is drawn in bright red everywhere, from this one place. A Label has a single ForeColor,
    /// so a Paint handler redraws the label text in two parts (the text in its own colour, the "*" in red) using the label's own text flags.
    /// <see cref="Hook"/> is called for every open window by <see cref="DarkModeKit"/> (a label whose text changes later is picked up on the next
    /// sweep; the handler re-checks the text on every paint). Sizes and fonts are untouched, so nothing shifts.
    /// </summary>
    public static class RequiredMark
    {
        public static readonly Color Light = Color.FromArgb(0xE0, 0x00, 0x00);
        public static readonly Color Dark = Color.FromArgb(0xFF, 0x5A, 0x5A);
        public static Color Red => ThemeManager.IsDark ? Dark : Light;

        // "Name *", "Name *:" - the star is the last real character (a colon may follow); one line, not a note
        private static readonly Regex Marker = new Regex(@"^[^\r\n*]{1,100}?\s?\*(?<tail>:?)\s*$", RegexOptions.Compiled);
        private static readonly ConditionalWeakTable<Label, object> hooked = new ConditionalWeakTable<Label, object>();
        private static readonly MethodInfo? flagsMethod = typeof(Label).GetMethod("CreateTextFormatFlags", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

        public static bool IsMarker(Label l) => l.GetType() == typeof(Label) && !l.UseCompatibleTextRendering && l.Text != null && Marker.IsMatch(l.Text);

        public static bool IsHooked(Label l) => hooked.TryGetValue(l, out _);

        public static void Hook(Control root)
        {
            if (root is Label l)
            {
                if (IsMarker(l) && !hooked.TryGetValue(l, out _))
                {
                    hooked.Add(l, true);
                    l.Paint += OnPaint;
                    l.Invalidate();
                }
                return;
            }
            foreach (Control c in root.Controls) Hook(c);
        }

        private static Color BackOf(Control c)
        {
            for (Control? p = c; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor;
            return SystemColors.Control;
        }

        private static void OnPaint(object? sender, PaintEventArgs e)
        {
            if (sender is not Label l || !IsMarker(l)) return;
            try
            {
                string text = l.Text;
                int star = text.LastIndexOf('*');
                string head = text.Substring(0, star), tail = text.Substring(star + 1);
                Rectangle rect = l.ClientRectangle;
                rect = new Rectangle(rect.X + l.Padding.Left, rect.Y + l.Padding.Top, Math.Max(1, rect.Width - l.Padding.Horizontal), Math.Max(1, rect.Height - l.Padding.Vertical));
                var flags = flagsMethod != null ? (TextFormatFlags)flagsMethod.Invoke(l, null)! : TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                flags |= TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;   // so the clip below limits each pass
                if ((flags & (TextFormatFlags.HorizontalCenter | TextFormatFlags.Right)) != 0) return;   // only left-aligned labels are repainted
                var big = new Size(int.MaxValue / 2, int.MaxValue / 2);
                var mflags = flags & ~(TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.WordEllipsis);
                int xs = TextRenderer.MeasureText(e.Graphics, head + "*", l.Font, big, mflags).Width;   // end of the star
                int xh = TextRenderer.MeasureText(e.Graphics, head, l.Font, big, mflags).Width;          // start of the star
                int padFix = TextRenderer.MeasureText(e.Graphics, "*", l.Font, big, mflags).Width;
                int starStart = Math.Max(0, xs - padFix) ;
                int bx = rect.X + (xh + starStart) / 2;     // boundary inside the gap before the star
                int ex = rect.X + xs;                        // end of the star
                Color fore = l.Enabled ? l.ForeColor : SystemColors.GrayText;
                var g = e.Graphics;
                var saved = g.Clip;
                try
                {
                    g.FillRectangle(new SolidBrush(BackOf(l)), l.ClientRectangle);
                    var box = new Rectangle(0, 0, l.ClientSize.Width, l.ClientSize.Height);
                    g.SetClip(new Rectangle(box.X, box.Y, Math.Max(0, bx - box.X), box.Height));
                    TextRenderer.DrawText(g, text, l.Font, rect, fore, flags);
                    g.SetClip(new Rectangle(ex, box.Y, Math.Max(0, box.Right - ex), box.Height));
                    if (tail.Length > 0) TextRenderer.DrawText(g, text, l.Font, rect, fore, flags);
                    g.SetClip(new Rectangle(bx, box.Y, Math.Max(0, ex - bx), box.Height));
                    TextRenderer.DrawText(g, text, l.Font, rect, l.Enabled ? Red : SystemColors.GrayText, flags);
                }
                finally { g.Clip = saved; }
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
    }
}
