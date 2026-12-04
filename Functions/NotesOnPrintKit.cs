using System;
using System.Drawing;
using System.Windows.Forms;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// Dec 5: the "Show notes / remarks on the print" tick box that sits right under the notes / remarks box on the Statement of Account, the
    /// Service Invoice, the Collection Receipt and the Trip Report. Unticked by default; saved with the record; the print shows the
    /// Notes / Remarks block only when it is ticked and the box is not empty.
    /// </summary>
    public static class NotesOnPrintKit
    {
        public const string TickText = "Show notes / remarks on the print";
        /// <summary>The theme leaves a tick box with this Tag at its own 12 pt font.</summary>
        public const string KeepFontTag = "keep12pt";

        /// <summary>The tick box in the app's normal checkbox style, 12 pt, so its text is never clipped.</summary>
        public static CheckBox MakeTick(string name)
        {
            return new CheckBox
            {
                Name = name,
                Tag = KeepFontTag,
                Text = TickText,
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI", 12F),
                ForeColor = AppTheme.TextPrimary,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 4),
                UseMnemonic = false,
                UseVisualStyleBackColor = true,
                Checked = false
            };
        }

        /// <summary>A whole notes block (caption, multi-line box, tick) for a form that has no notes box yet (statement, service invoice).</summary>
        public sealed class Block
        {
            public TableLayoutPanel Host = null!;
            public TextBox Text = null!;
            public CheckBox Tick = null!;
        }

        public static Block Build(string baseName, int maxLength = 500)
        {
            var b = new Block();
            var caption = new Label { Name = "lbl" + baseName, Text = "Notes / remarks (optional)", AutoSize = true, Dock = DockStyle.Top, Font = new Font("Segoe UI Semibold", 10F), ForeColor = AppTheme.TextSecondary, Padding = new Padding(0, 8, 0, 4), UseMnemonic = false };
            b.Text = new TextBox { Name = "txt" + baseName, Multiline = true, Dock = DockStyle.Top, Height = 72, MaxLength = maxLength, Font = new Font("Segoe UI", 10.5F), ScrollBars = ScrollBars.Vertical, PlaceholderText = "Anything the client should read on the printed form (optional)" };
            b.Tick = MakeTick("chk" + baseName + "OnPrint");
            b.Host = new TableLayoutPanel { Name = "pnl" + baseName, ColumnCount = 1, RowCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Margin = new Padding(0), Padding = new Padding(0), BackColor = Color.Transparent };
            b.Host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 3; i++) b.Host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            caption.Dock = DockStyle.Fill; b.Text.Dock = DockStyle.Fill; b.Tick.Dock = DockStyle.Fill;
            b.Host.Controls.Add(caption, 0, 0); b.Host.Controls.Add(b.Text, 0, 1); b.Host.Controls.Add(b.Tick, 0, 2);
            return b;
        }
    }
}
