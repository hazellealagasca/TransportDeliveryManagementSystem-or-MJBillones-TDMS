using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// Makes every window follow dark mode, including small dialogs that were built before theming existed:
    /// dark title bar, themed inputs / grids / scrollbars, and a contrast fix for any label that would be unreadable.
    /// It watches for newly opened windows, so no dialog has to remember to opt in.
    /// </summary>
    public static class DarkModeKit
    {
        private static System.Windows.Forms.Timer? timer;
        private static readonly ConditionalWeakTable<Form, object> done = new ConditionalWeakTable<Form, object>();
        public static void Install()
        {
            if (timer != null) return;
            timer = new System.Windows.Forms.Timer { Interval = 200 };
            timer.Tick += (s, e) => Sweep();
            timer.Start();
        }
        private static void Sweep()
        {
            try
            {
                foreach (Form f in Application.OpenForms)
                {
                    if (f != null && !f.IsDisposed) { try { RequiredMark.Hook(f); } catch (Exception rx) { ErrLog.Swallowed(rx); } }   // red "*" on required-field labels
                    if (f == null || f.IsDisposed || done.TryGetValue(f, out _)) continue;
                    done.Add(f, true);
                    GuardAutoComplete(f);
                    if (f is LoginForm || f is MainForm) continue;
                    Apply(f);
                    if (f.Visible && f.FormBorderStyle != FormBorderStyle.None) { try { UIThemeHelper.KeepOnScreen(f); } catch (Exception kx) { ErrLog.Swallowed(kx); } }   // every window fits the working area (its content zoomed down when it is bigger)
                    // display size: windows opened after the size was chosen follow it
                    if (f.Visible && f.FormBorderStyle != FormBorderStyle.None && Math.Abs(UiZoom.Factor - 1f) > 0.001f) { try { UiZoom.Apply(f); } catch (Exception zx) { ErrLog.Swallowed(zx); } }
                }
            }
            catch (InvalidOperationException) { /* the open-forms list changed while sweeping; next tick */ }
        }
        /// <summary>
        /// Windows' suggestion list for auto-complete boxes runs on its own thread. If a window is closed while that list
        /// is open (or was just used), WinForms throws "Cross-thread operation not valid". Turning auto-complete off
        /// just before the window closes prevents it.
        /// </summary>
        public static void GuardAutoComplete(Form f)
        {
            f.FormClosing += (s, e) => { if (!e.Cancel) StopAutoComplete(f); };
        }
        /// <summary>
        /// Disposes a closed dialog. While Visual Studio is debugging, Windows' auto-complete clean-up in TextBox.Dispose
        /// can raise a false "cross-thread operation" error on a window that is already gone; that one is logged and ignored.
        /// </summary>
        public static void SafeDispose(Form f) => DisposeQuietly(f);
        /// <summary>
        /// Disposes a window or screen that has type-ahead (auto-complete) boxes. Windows' auto-complete clean-up inside
        /// TextBox.Dispose touches the box's handle in a way the debugger's cross-thread check wrongly reports as an error
        /// ("Control '' accessed from a thread other than the thread it was created on"). The check is paused only for
        /// this clean-up, on the UI thread, so the whole window is disposed properly; any other error is still raised.
        /// </summary>
        public static void DisposeQuietly(Control c)
        {
            if (c == null || c.IsDisposed) return;
            StopAutoComplete(c);
            RunWithoutFalseCrossThreadCheck(() => c.Dispose(), c.GetType().Name);
        }
        /// <summary>Runs a Dispose(bool) body (from an override) with the same protection as <see cref="DisposeQuietly"/>.</summary>
        public static void RunWithoutFalseCrossThreadCheck(Action dispose, string who)
        {
            bool old = Control.CheckForIllegalCrossThreadCalls;
            try
            {
                Control.CheckForIllegalCrossThreadCalls = false;
                dispose();
            }
            catch (InvalidOperationException ex) when ((ex.StackTrace ?? "").Contains("AutoComplete"))
            {
                AppLog.Error("DisposeQuietly(" + who + ")", ex, "auto-complete clean-up, ignored");
            }
            finally { Control.CheckForIllegalCrossThreadCalls = old; }
        }
        public static void StopAutoComplete(Control root)
        {
            try
            {
                foreach (Control c in root.Controls)
                {
                    if (c is TextBox t && (t.AutoCompleteMode != AutoCompleteMode.None || t.AutoCompleteSource != AutoCompleteSource.None))
                    {
                        t.AutoCompleteMode = AutoCompleteMode.None;
                        t.AutoCompleteSource = AutoCompleteSource.None;
                    }
                    else if (c is ComboBox cb && cb.AutoCompleteMode != AutoCompleteMode.None)
                    {
                        cb.AutoCompleteMode = AutoCompleteMode.None;
                        if (cb.AutoCompleteSource == AutoCompleteSource.CustomSource) cb.AutoCompleteSource = AutoCompleteSource.None;
                    }
                    if (c.HasChildren) StopAutoComplete(c);
                }
            }
            catch (System.Exception swx1) { ErrLog.Swallowed(swx1); }
        }
        /// <summary>Applies the active theme to a window and everything in it (safe to call more than once).</summary>
        public static void Apply(Form f)
        {
            try
            {
                ThemeManager.StyleWindowChrome(f);
                if (!ThemeManager.IsDark) return;
                // Windows already drawn from theme tokens only need native parts (scrollbars, lists); older ones get the full theme pass.
                string n = f.GetType().Name;
                bool modern = n is "DispatchDetailsDialog" or "PrintStudioDialog" or "TableCustomizeDialog" or "SpecialTripTableEditorDialog"
                    or "TruckProfileDialog" or "CrewProfileDialog" or "AttachmentViewer" or "UserProfileDialog" or "QuickAddRouteDialog";
                if (!modern) UIThemeHelper.ApplyTheme(f);
                foreach (Control c in f.Controls) Native(c);
                f.Invalidate(true);
            }
            catch (System.Exception ex) { System.Diagnostics.Debug.WriteLine($"[DarkModeKit] {f.GetType().Name}: {ex.Message}"); ErrLog.Swallowed(ex); }
        }
        /// <summary>Dark-mode native styling for a control tree built after the window opened (lazy tabs).</summary>
        public static void Native(Control c)
        {
            if (c is ListBox || c is ListView || c is TreeView || c is DataGridView || (c is ScrollableControl sc && sc.AutoScroll) || (c is TextBox t && t.Multiline))
                ThemeManager.StyleNativeControl(c);
            if (c is ListView lv) { lv.BackColor = AppTheme.Surface; lv.ForeColor = AppTheme.TextPrimary; }
            if (c is ComboBox cb) { cb.BackColor = AppTheme.InputBack; cb.ForeColor = AppTheme.TextPrimary; UIThemeHelper.StyleInput(cb); }
            if (c is DateTimePicker dtp) { dtp.CalendarForeColor = AppTheme.TextPrimary; dtp.CalendarMonthBackground = AppTheme.InputBack; dtp.CalendarTitleBackColor = AppTheme.Accent; dtp.CalendarTitleForeColor = AppTheme.OnAccent; UIThemeHelper.StyleInput(dtp); }
            if (c is TextBox tb && tb.BorderStyle != BorderStyle.None) UIThemeHelper.StyleInput(tb);
            if (c is ListBox lb && lb.BackColor.GetBrightness() > 0.8f) { lb.BackColor = AppTheme.Surface; lb.ForeColor = AppTheme.TextPrimary; }
            foreach (Control child in c.Controls) Native(child);
        }
    }
}
