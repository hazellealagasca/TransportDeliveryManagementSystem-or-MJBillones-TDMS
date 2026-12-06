using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    public partial class OperationsHubView : UserControl, IRefreshable
    {
        private Button? activeTabBtn = null;
        private readonly Dictionary<string, Button> tabButtons = new Dictionary<string, Button>();
        /// <summary>Key of the tab that is showing now (used to come back to the same screen after a theme change).</summary>
        public string? CurrentTabKey => System.Linq.Enumerable.FirstOrDefault(tabButtons, k => k.Value == activeTabBtn).Key;
        private readonly Dictionary<string, UserControl> cachedViews = new Dictionary<string, UserControl>();

        public Action<int, string, int, DateTime>? OnLogIncidentForward;
        public Action<Models.Delivery>? OnCreateInvoiceForward;

        public OperationsHubView(string defaultTab = "Dispatch")
        {
            InitializeComponent();
            UIThemeHelper.GrowToButtons(pnlTopNav, flowNavTabs); // 12 pt tabs: the strip grows (or wraps) instead of cutting them
            Pal.RemapTree(this);
            SetupTabs();
            UIThemeHelper.ApplyTheme(this);
            SelectTab(defaultTab);
            }
            /// <summary>Full-screen form mode: hides the Operations tab strip while a page's form is open.</summary>
            public bool TabsAreVisible => pnlTopNav.Visible;
            public void SetTabsVisible(bool visible) { if (pnlTopNav.Visible != visible) pnlTopNav.Visible = visible; }

        private void SetupTabs()
        {
            AddTab("Dispatch", "🚚  Loading Schedule & Dispatch", () =>
            {
                var dv = new DispatchManagementView();
                dv.OnRecordTripRequested = (del) =>
                {
                    SelectTab("TripReports");
                };
                dv.OnNavigateToCompletedRequested = () =>
                {
                    SelectTab("Completed");
                };
                dv.OnCreateInvoiceRequested = (del) =>
                {
                    OnCreateInvoiceForward?.Invoke(del);
                };
                return dv;
            });

            // Completed Dispatches is now the "Completed" tab inside Order History.
            AddTab("SpecialTrips", "🌟  Special Trip", () => new SpecialTripHistoryView());
            AddTab("Incidents", "⚠️  Incident & Damage Logs", () =>
            {
                var iv = new IncidentReportView();
                iv.OnNavigateToTripReportRequested = (delId, dispNum) =>
                {
                    FilterTripReportsByDispatch(dispNum);
                };
                return iv;
            });

            AddTab("TripReports", "📝  Trip Reports", () =>
            {
                var tv = new TripReportView();
                // Nov 28: the Trip Reports tab is hidden: closing a trip report form returns to the dispatch list
                tv.OnFormClosedToList = () => { if (!IsDisposed && tabButtons.TryGetValue("TripReports", out var tb) && !tb.Visible && activeTabBtn == tb) SelectTab("Dispatch"); };
                tv.OnLogIncidentRequested = (delId, dispNum, missing, date) =>
                {
                    PrefillIncidentFromTrip(delId, dispNum, missing, date);
                    OnLogIncidentForward?.Invoke(delId, dispNum, missing, date);
                };
                return tv;
            });

            AddTab("History", "📜  Order History", () =>
            {
                var hv = new OrderHistoryView();
                hv.OnIncidentsRequested = (delId, dispNum) => FilterIncidentsByDispatch(dispNum);
                hv.OnTripReportRequested = (delId, dispNum) => FilterTripReportsByDispatch(dispNum);
                hv.OnCreateInvoiceRequested = (del) => OnCreateInvoiceForward?.Invoke(del);
                return hv;
            });
            // Settings → Features & Pop-ups can hide Special trips and Incident logs; their records are kept.
            Features.Bind(this, () =>
            {
                ApplyAccess();
                string? cur = activeTabBtn?.Tag as string;
                if ((cur == "SpecialTrips" && !Features.On(Features.SpecialTrips)) || (cur == "Incidents" && !Features.On(Features.Incidents))) SelectTab("Dispatch");
            }, Features.SpecialTrips, Features.Incidents);
        }

        private readonly Dictionary<string, Action> tabOpeners = new();
        private void AddTab(string key, string title, Func<UserControl> viewFactory)
        {
            Button btn = new Button
            {
                Text = title,
                Tag = key,
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowOnly,
                MinimumSize = new Size(160, 32),
                Padding = new Padding(12, 0, 12, 0),
                Margin = new Padding(0, 0, 8, 0),
                FlatStyle = FlatStyle.Flat,
                Font = UITheme.ButtonFont("Segoe UI Semibold", FontStyle.Bold),
                BackColor = Pal.White,
                ForeColor = Pal.C(71, 85, 105),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Pal.C(226, 232, 240);
            void Open()
            {
                if (activeTabBtn != null && activeTabBtn != btn)
                {
                    if (!CheckAndPromptUnsavedBeforeLeaving()) return;
                }
                if (!cachedViews.TryGetValue(key, out var view))
                {
                    view = viewFactory();
                    view.Dock = DockStyle.Fill;
                    cachedViews[key] = view;
                }
                ActivateTab(btn, view);
            }
            btn.Click += (s, e) => Open();
            tabOpeners[key] = Open; // Nov 28: a hidden tab (Trip Reports) can still be opened: PerformClick does nothing on a hidden button

            flowNavTabs.Controls.Add(btn);
            tabButtons[key] = btn;
        }

        /// <summary>The cached view behind a tab (created when the tab was first opened).</summary>
        public T? GetView<T>(string key) where T : UserControl => cachedViews.TryGetValue(key, out var v) ? v as T : null;
        public static bool SuppressUnsavedPrompt { get; set; } = false;

        public bool CheckAndPromptUnsavedBeforeLeaving()
        {
            if (SuppressUnsavedPrompt) return true;
            if (pnlContentHost.Controls.Count > 0 && pnlContentHost.Controls[0] is DispatchManagementView dvCurr)
            {
                if (dvCurr.HasUnsavedChanges())
                {
                    // The order is kept as a draft, so there is nothing to lose: save it and let the person go.
                    dvCurr.AutoSaveDraft();
                    try { ToastHelper.ShowToast(FindForm() ?? (Control)this, "Dispatch draft saved. It will be offered when you open the order form again.", ToastType.Info); } catch (System.Exception swx1) { ErrLog.Swallowed(swx1); }
                }
            }
            return true;
        }

        /// <summary>Hides the tabs this account may not open (Settings → User Accounts → Access &amp; permissions).</summary>
        private void ApplyAccess()
        {
            foreach (var kv in tabButtons) kv.Value.Visible = Permissions.Can("Operations", kv.Key) && FeatureAllows(kv.Key);
        }
        /// <summary>When the asked-for tab is hidden, explains why and picks the first tab this account can open.</summary>
        private string? AllowedTab(string key)
        {
            if (tabButtons.ContainsKey(key) && !Permissions.Can("Operations", key)) { Permissions.TellDenied(this, "Operations", key); key = ""; }
            if (tabButtons.TryGetValue(key, out var b0) && b0.Visible) return key;
            if (key == "TripReports" && Permissions.Can("Operations", key)) return key;   // Nov 28: hidden tab, still opened from the dispatch list
            foreach (var kv in tabButtons) if (kv.Value.Visible) return kv.Key;
            return null;
        }
        private static bool FeatureAllows(string key) => key switch
        {
            "SpecialTrips" => Features.On(Features.SpecialTrips),
            "Incidents" => Features.On(Features.Incidents),
            "TripReports" => false, // Nov 28: no Trip Reports tab; a trip report is opened from the dispatch list (For trip report) and still works
            _ => true
        };
        public void SelectTab(string key)
        {
            if (key == "Loading") key = "Dispatch";
            if (key == "SpecialTrips" && !Features.On(Features.SpecialTrips)) { Features.TellOff(this, "Special trips"); key = "Dispatch"; }
            if (key == "Incidents" && !Features.On(Features.Incidents)) { Features.TellOff(this, "Incident & damage logs"); key = "Dispatch"; }
            bool completed = key == "Completed";
            if (completed) key = "History";
            key = AllowedTab(key) ?? "";
            if (key != "History") completed = false;
            if (tabOpeners.TryGetValue(key, out var open)) open();
            if (completed && cachedViews.TryGetValue("History", out var hv) && hv is OrderHistoryView oh) oh.ShowCompleted();
        }

        private void ActivateTab(Button btn, UserControl view)
        {
            // Nov 6: leaving a tab with unsaved typing asks first (Yes clears the form).
            if (pnlContentHost.Controls.Count > 0 && pnlContentHost.Controls[0] != view && !FormGuard.ConfirmLeave(pnlContentHost.Controls[0])) return;
            if (activeTabBtn != null)
            {
                activeTabBtn.BackColor = Pal.White;
                activeTabBtn.ForeColor = Pal.C(71, 85, 105);
                activeTabBtn.FlatAppearance.BorderColor = Pal.C(226, 232, 240);
            }

            activeTabBtn = btn;
            activeTabBtn.BackColor = Pal.C(15, 23, 42);
            activeTabBtn.ForeColor = Pal.White;
            activeTabBtn.FlatAppearance.BorderColor = Pal.C(15, 23, 42);
            pnlContentHost.SuspendLayout();
            pnlContentHost.Controls.Clear();
            view.Dock = DockStyle.Fill;
            pnlContentHost.Controls.Add(view); UiZoom.ApplyChild(view);
            pnlContentHost.ResumeLayout(true);

            if (view is IRefreshable refreshable)
            {
                refreshable.RefreshData();
            }
        }

        public void EditDeliveryInDispatch(Delivery delivery)
        {
            SelectTab("Dispatch");
            if (cachedViews.TryGetValue("Dispatch", out var view) && view is DispatchManagementView dsp)
            {
                dsp.EditDeliveryOrder(delivery);
            }
        }

        public void DispatchLoadingSchedule(LoadingSchedule schedule)
        {
            SelectTab("Dispatch");
            if (cachedViews.TryGetValue("Dispatch", out var view) && view is DispatchManagementView dsp)
            {
                dsp.InitiateDispatchForSchedule(schedule);
            }
        }

        public void PreSelectTruckForDispatch(int truckId)
        {
            SelectTab("Dispatch");
            if (cachedViews.TryGetValue("Dispatch", out var view) && view is DispatchManagementView dsp)
            {
                dsp.PreSelectTruck(truckId);
            }
        }

        public void PrefillIncidentFromTrip(int deliveryId, string dispatchNumber, int missingCrates, DateTime tripDate)
        {
            if (!Features.On(Features.Incidents)) { Features.TellOff(this, "Incident & damage logs"); return; }
            SelectTab("Incidents");
            if (cachedViews.TryGetValue("Incidents", out var view) && view is IncidentReportView inc)
            {
                inc.PrefillFromTripVariance(deliveryId, dispatchNumber, missingCrates, tripDate);
            }
        }

        public void FilterIncidentsByDispatch(string dispatchNumber)
        {
            if (!Features.On(Features.Incidents)) { Features.TellOff(this, "Incident & damage logs"); return; }
            SelectTab("Incidents");
            if (cachedViews.TryGetValue("Incidents", out var view) && view is IncidentReportView inc)
            {
                inc.FilterByDispatch(dispatchNumber);
            }
        }

        public void OpenTripReportForDispatch(Delivery delivery)
        {
            SelectTab("TripReports");
            if (cachedViews.TryGetValue("TripReports", out var view) && view is TripReportView trip)
            {
                trip.OpenForDispatch(delivery.DispatchNumber);
            }
        }
        public void FilterTripReportsByDispatch(string dispatchNumber)
        {
            SelectTab("TripReports");
            if (cachedViews.TryGetValue("TripReports", out var view) && view is TripReportView trip)
            {
                trip.FilterByDispatch(dispatchNumber);
            }
        }

        public void RefreshData()
        {
            if (pnlContentHost.Controls.Count > 0 && pnlContentHost.Controls[0] is IRefreshable active)
            {
                active.RefreshData();
            }
        }
    }
}
