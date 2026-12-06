using System;
using System.Drawing;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// A store code the system made (the store was saved with the code left blank) shows as "(no code)" in a table. The real code
    /// stays the cell's value, so matching, saving and checks are unchanged. The cell being edited shows the real code, so typing
    /// over it works as usual.
    /// Dec 7: the code text must never look empty. This handler is hooked last, so it sees the colours every other handler chose, and
    /// when the text colour is too close to the cell's background (for example light text on the order table's fixed pale cells in dark
    /// mode, or the muted grey) it switches to dark text on a light cell / light text on a dark cell, selected or not.
    /// </summary>
    public static class GeneratedCodeDisplay
    {
        /// <summary>Shows generated codes in the named column of the table as "(no code)", and keeps the code column readable. Hook it after the table's other CellFormatting handlers.</summary>
        public static void Attach(DataGridView grid, string codeColumn)
        {
            grid.CellFormatting += (s, e) =>
            {
                try
                {
                    if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle == null || grid.Columns[e.ColumnIndex].Name != codeColumn) return;
                    string code = (e.Value?.ToString() ?? "").Trim();
                    var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                    if (code.Length > 0 && !ReferenceEquals(grid.CurrentCell, cell) && MJdatabase.IsGeneratedStoreCode(code))
                    {
                        e.Value = MJdatabase.NoCodeText;
                        e.CellStyle.ForeColor = AppTheme.TextSecondary;
                        e.FormattingApplied = true;
                    }
                    e.CellStyle.ForeColor = Readable(e.CellStyle.ForeColor, e.CellStyle.BackColor);
                    e.CellStyle.SelectionForeColor = Readable(e.CellStyle.SelectionForeColor, e.CellStyle.SelectionBackColor);
                }
                catch (Exception ex) { ErrLog.Swallowed(ex); }
            };
        }

        /// <summary>The text colour itself when it can be read on the background; otherwise near-black on a light background, white on a dark one.</summary>
        public static Color Readable(Color fore, Color back)
        {
            if (back.IsEmpty || back.A == 0) return fore;
            if (!fore.IsEmpty && Contrast(fore, back) >= 4.5) return fore;
            return Luminance(back) > 0.45 ? Color.FromArgb(17, 24, 39) : Color.White;
        }

        private static double Luminance(Color c)
        {
            static double L(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
        }

        private static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }
    }
}
