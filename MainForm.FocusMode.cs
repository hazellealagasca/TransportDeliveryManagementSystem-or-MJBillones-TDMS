using System;
using System.Linq;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service
{
    public partial class MainForm
    {
        private bool focusMode;
        private Func<bool>? focusStillNeeded;
        /// <summary>True while a full-screen form (the dispatch order form) is open.</summary>
        public bool InFocusMode => focusMode;

        /// <summary>
        /// Full-screen form mode (Nov 6, 2026): hides the left menu and the top bar so an open form gets the whole window.
        /// The page that turned it on turns it off when its form closes (Back, Save, Esc) or the page is left.
        /// <paramref name="stillNeeded"/> (given when turning it on) says whether that form is still open and shown: when it says no,
        /// MainForm turns the mode off by itself (see <see cref="EnforceFocusMode"/>).
        /// </summary>
        public void SetFocusMode(bool on, Func<bool>? stillNeeded = null)
        {
            focusStillNeeded = on ? stillNeeded : null;
            if (focusMode == on) return;
            focusMode = on;
            SuspendLayout();
            try
            {
                if (pnlNavFlyout != null && on) pnlNavFlyout.Visible = false;
                panelSidebar.Visible = !on;
                panelHeader.Visible = !on;
                if (on) globalSearch?.HideResults();
            }
            finally { ResumeLayout(true); }
        }

        /// <summary>Dec 7: leaving a page by a link, search result, notification or menu always brings the left menu, top bar and the Operations tabs back.</summary>
        public void LeaveFocusMode()
        {
            SetFocusMode(false);
            foreach (var hub in viewCache.Values.OfType<OperationsHubView>())
            {
                try { hub.SetTabsVisible(true); } catch (Exception ex) { ErrLog.Swallowed(ex); }
            }
        }

        /// <summary>Safety net: full screen is on but the form that asked for it is gone, hidden or no longer in the window, so turn it off.</summary>
        public void EnforceFocusMode()
        {
            if (!focusMode) return;
            bool needed;
            try { needed = focusStillNeeded != null && focusStillNeeded(); }
            catch { needed = false; }
            if (!needed) LeaveFocusMode();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            EnforceFocusMode();
        }
    }
}
