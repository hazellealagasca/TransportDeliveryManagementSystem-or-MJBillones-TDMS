using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service
{
    /// <summary>
    /// Shrink to fit: when the window is too small for the page at the display size the user chose (a small screen, a high Windows scaling such as
    /// 150 % / 175 %), the app lowers its OWN zoom to the largest step at which the header and the page fit without clipping, and lifts it again
    /// (up to the user's choice) when there is room: on maximize, on a move to a bigger monitor, on a Windows scaling change, on a page change.
    /// The user's choice is never changed or saved by this.
    /// </summary>
    public partial class MainForm
    {
        private System.Windows.Forms.Timer? tmrFit, tmrBars;
        private bool fitBusy;
        /// <summary>True between ResizeBegin and ResizeEnd (the user is dragging the window edge): no zoom, font or bar-height change happens.</summary>
        internal bool userResizing;
        // Hysteresis: after the zoom was lowered for a page at a window size, it is raised again only when the window has clearly more room (8 %) or the page / user choice changed.
        private string? shrinkPage; private Size shrinkSize; private float shrinkChosen;
        private readonly Dictionary<string, float> fitCache = new();

        private void HookZoomFit()
        {
            tmrFit = new System.Windows.Forms.Timer { Interval = 250 };
            tmrFit.Tick += (s, e) => { tmrFit!.Stop(); FitZoomToWindow(); };
            // Screens build and open their forms on their own (a new client page, a truck form): every few moments the bottom action bars are re-checked, so a button is never cut off.
            tmrBars = new System.Windows.Forms.Timer { Interval = 600 };
            tmrBars.Tick += (s, e) => { if (!fitBusy && !userResizing && Visible && WindowState != FormWindowState.Minimized && !UserIsPicking()) { try { UiZoom.FitBars(panelMainContent); var pg = CurrentPage; if (pg != null && !ComboHasFocus()) { string k = FitKey(pg); if (k != lastFitKey) ScheduleFit(); else if ((DateTime.UtcNow - lastForcedFit).TotalSeconds > 2 && !forcedOnce.Contains(k) && LayoutScan.HasGeometryProblem(panelMainContent)) { lastForcedFit = DateTime.UtcNow; forcedOnce.Add(k); if (forcedOnce.Count > 200) forcedOnce.Clear(); fitCache.Remove(k); ScheduleFit(); } } } catch (Exception ex) { ErrLog.Swallowed(ex); } } };   // another tab / step opened: check the fit again
            tmrBars.Start();
            Action applied = ScheduleFit;
            UiZoom.Applied += applied;
            Resize += (s, e) => { if (!userResizing) ScheduleFit(); };   // while the edge is dragged nothing changes; one check on ResizeEnd (maximize / restore are not drags, so they check right away, debounced)
            ResizeBegin += (s, e) => { userResizing = true; tmrFit?.Stop(); };
            ResizeEnd += (s, e) => { userResizing = false; ScheduleFit(); };
            panelHeader.Resize += (s, e) => FitHeaderLeft();
            DpiChanged += (s, e) => { fitCache.Clear(); shrinkPage = null; ClampMinimumSize(); ScheduleFit(); };
            Shown += (s, e) => { ClampMinimumSize(); ScheduleFit(); };
            LocationChanged += (s, e) => { if (IsHandleCreated) ClampMinimumSize(); };
            UiZoom.SetFitLimit(float.MaxValue);   // a new window starts with no limit (it works its own out once it is shown)
            Disposed += (s, e) => { UiZoom.Applied -= applied; tmrFit?.Stop(); tmrBars?.Stop(); UiZoom.SetFitLimit(float.MaxValue); };
            FormClosed += (s, e) => { UiZoom.Applied -= applied; tmrFit?.Stop(); tmrFit?.Dispose(); tmrBars?.Stop(); tmrBars?.Dispose(); UiZoom.SetFitLimit(float.MaxValue); };
        }

        /// <summary>The smallest window (1024 x 650 at 100 %) never exceeds the screen's working area, so the window always fits on a small or heavily scaled screen.</summary>
        private void ClampMinimumSize()
        {
            try
            {
                var wa = UiZoom.WorkArea(this);
                var want = new Size(Math.Min(S(1024), wa.Width), Math.Min(S(650), wa.Height));
                if (MinimumSize != want) MinimumSize = want;
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        /// <summary>
        /// The top bar never needs more room than the window has: the title / user block on the left gives way (down to what it needs for the menu button, the title and
        /// the user badge) before the right-hand buttons are pushed off the window. The search box in the middle hides itself when it has no room.
        /// </summary>
        private void FitHeaderLeft()
        {
            try
            {
                if (pnlHeaderLeft == null || panelHeader == null || panelHeader.ClientSize.Width <= 0) return;
                int flowW = pnlKpiFlow != null && pnlKpiFlow.Visible ? pnlKpiFlow.Width + pnlKpiFlow.Margin.Horizontal : 0;
                int need = S(240);
                if (userBadge != null) need = Math.Max(need, userBadge.Right + S(14));
                if (lblHeaderTitle != null) need = Math.Max(need, lblHeaderTitle.Left + lblHeaderTitle.PreferredWidth + S(14));
                int most = compactHeader ? Math.Max(S(460), need) : S(460);
                int want = Math.Max(need, Math.Min(most, panelHeader.ClientSize.Width - flowW));
                if (pnlHeaderLeft.Width != want) pnlHeaderLeft.Width = want;
                PlaceGlobalSearch();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        /// <summary>Asks for a re-check of the display size a moment from now (many resize events become one check).</summary>
        internal void ScheduleFit()
        {
            if (fitBusy || userResizing || IsDisposed || tmrFit == null) return;
            tmrFit.Stop(); tmrFit.Start();
        }

        private readonly HashSet<string> forcedOnce = new();

        private static ComboBox? FocusedCombo(Form? f)
        {
            Control? c = f;
            for (int i = 0; i < 20 && c is ContainerControl cc; i++) { var next = cc.ActiveControl; if (next == null) break; c = next; }
            return c as ComboBox;
        }
        /// <summary>A ComboBox (in this window or the active dialog) has the focus.</summary>
        private bool ComboHasFocus() => FocusedCombo(this) != null || (Form.ActiveForm != null && Form.ActiveForm != this && FocusedCombo(Form.ActiveForm) != null);
        /// <summary>The user is in the middle of something: a drop-down is open, a mouse button is down, or a dialog is open. No refit then.</summary>
        private bool UserIsPicking()
        {
            try
            {
                if (Control.MouseButtons != MouseButtons.None) return true;
                var af = Form.ActiveForm;
                if (af != null && af != this) return true;
                var cb = FocusedCombo(this);
                return cb != null && cb.DroppedDown;
            }
            catch { return false; }
        }

        private string lastFitKey = "";
        private DateTime lastForcedFit = DateTime.MinValue;
        /// <summary>What the fit depends on: the page, how much of it is showing (another tab / step), the window size, the chosen zoom and the Windows scaling.</summary>
        private string FitKey(Control page)
        {
            int shown = 0;
            void Count(Control c) { foreach (Control k in c.Controls) if (k.Visible) { shown = unchecked(shown * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(k)); if (k is not (DataGridView or ComboBox or TextBoxBase)) Count(k); } }
            Count(page);
            return $"{page.GetType().Name}|{shown}|{ClientSize.Width}x{ClientSize.Height}|{UiZoom.Chosen:0.00}|{UiZoom.SimScale:0.00}|{DeviceDpi}";
        }

        private Control? CurrentPage => panelMainContent.Controls.Count > 0 ? panelMainContent.Controls[0] : null;

        /// <summary>True when the top bar and the page show everything at the current display size (nothing pushed out, squeezed away or overlapping).</summary>
        private bool ShellFits()
        {
            var page = CurrentPage;
            UiZoom.FitBars(panelMainContent);
            panelHeader.PerformLayout();
            panelMainContent.PerformLayout();
            if (LayoutScan.HasGeometryProblem(panelHeader)) return false;
            if (page != null && LayoutScan.HasGeometryProblem(panelMainContent)) return false;
            return true;
        }

        /// <summary>Picks the largest display size (not above the user's choice) at which <see cref="ShellFits"/> holds.</summary>
        public void FitZoomToWindow()
        {
            if (fitBusy || userResizing || IsDisposed || !IsHandleCreated || !Visible || WindowState == FormWindowState.Minimized) return;
            if (ClientSize.Width < 200 || ClientSize.Height < 200) return;
            if (Control.MouseButtons != MouseButtons.None || FocusedCombo(this)?.DroppedDown == true) { ScheduleFit(); return; }   // a drop-down is open or a click is under way: try again a moment later
            var page = CurrentPage;
            if (page == null) return;
            fitBusy = true;
            try
            {
                float chosen = UiZoom.Chosen;
                var steps = UiZoom.Steps.Where(s => s <= chosen + 0.001f).OrderBy(s => s).ToList();
                if (steps.Count == 0) return;
                string key = FitKey(page);
                lastFitKey = key;
                bool dbg = Environment.GetEnvironmentVariable("TDMS_FIT_LOG") == "1";
                if (fitCache.TryGetValue(key, out float known) && Math.Abs(known - UiZoom.Effective) < 0.001f) { if (dbg) Console.Error.WriteLine("fit cached " + key); return; }
                if (dbg) Console.Error.WriteLine("fit run " + key + " eff " + UiZoom.Effective);
                void Use(float step) => UiZoom.SetFitLimit(Math.Abs(step - chosen) < 0.001f ? float.MaxValue : step);
                int idx = steps.FindIndex(s => Math.Abs(s - UiZoom.Effective) < 0.001f);
                if (idx < 0) idx = steps.Count - 1;
                int start = idx;
                bool fitsNow = ShellFits();
                bool sameShrink = shrinkPage == page.GetType().Name && Math.Abs(shrinkChosen - chosen) < 0.001f && idx < steps.Count - 1;
                bool clearRoom = !sameShrink || ClientSize.Width >= shrinkSize.Width * 1.08 || ClientSize.Height >= shrinkSize.Height * 1.08;
                if (fitsNow)
                {
                    // room to grow back toward the user's choice (only with clear spare room when it was lowered for this page)?
                    while (clearRoom && idx < steps.Count - 1)
                    {
                        Use(steps[idx + 1]);
                        if (ShellFits()) idx++;
                        else { Use(steps[idx]); break; }
                    }
                }
                else
                {
                    int fitAt = -1;
                    for (int i = idx - 1; i >= 0; i--)
                    {
                        Use(steps[i]);
                        bool ok = ShellFits();
                        if (dbg) Console.Error.WriteLine($"  step {steps[i]} fits={ok} first={LayoutScan.Geometry(panelMainContent, "p").FirstOrDefault()}");
                        if (ok) { fitAt = i; break; }
                    }
                    if (fitAt >= 0) { idx = fitAt; shrinkPage = page.GetType().Name; shrinkSize = ClientSize; shrinkChosen = chosen; }
                    else { Use(steps[start]); idx = start; }   // nothing helps (the page has a problem of its own): keep the user's size
                }
                if (idx == steps.Count - 1) shrinkPage = null;
                fitCache[key] = UiZoom.Effective;
                if (fitCache.Count > 200) fitCache.Clear();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            finally { fitBusy = false; }
        }
    }
}
