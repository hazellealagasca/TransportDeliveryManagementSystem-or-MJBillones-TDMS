using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    public partial class ResourcesHubView : UserControl, IRefreshable
    {
        private Button? activeTabBtn = null;
        private readonly Dictionary<string, Button> tabButtons = new Dictionary<string, Button>();
        /// <summary>Key of the tab that is showing now (used to come back to the same screen after a theme change).</summary>
        public string? CurrentTabKey => System.Linq.Enumerable.FirstOrDefault(tabButtons, k => k.Value == activeTabBtn).Key;
        private readonly Dictionary<string, UserControl> cachedViews = new Dictionary<string, UserControl>();

        public Action<Models.Truck>? OnDispatchTruckForward;

        public ResourcesHubView(string defaultTab = "Trucks")
        {
            InitializeComponent();
            UIThemeHelper.GrowToButtons(pnlTopNav, flowNavTabs); // 12 pt tabs: the strip grows (or wraps) instead of cutting them
            Pal.RemapTree(this);
            SetupTabs();
            ApplyAccess();
            UIThemeHelper.ApplyTheme(this);
            SelectTab(defaultTab);
        }

        private void SetupTabs()
        {
            AddTab("Trucks", "🚛  Trucks", () =>
            {
                var tv = new TruckManagementView();
                tv.OnDispatchTruckRequested = (truck) =>
                {
                    OnDispatchTruckForward?.Invoke(truck);
                };
                return tv;
            });

            AddTab("Crew", "👨‍✈️  Crew Management", () =>
            {
                var cv = new CrewManagementView();
                cv.OnViewCrewHistoryRequested = (crewId) =>
                {
                    ViewCrewHistory(crewId);
                };
                return cv;
            });

            AddTab("CrewHistory", "📋  Crew Trip History", () => new CrewTripHistoryView());
            AddTab("IncidentLog", "⚠️  Incident log", () => new IncidentLogView());   // Nov 17: every trip incident (damaged / missing crates), read-only
            // Resource History tab hidden on request (changes are still logged in Settings → Audit trail).
            // AddTab("History", "📜  Resource History", () => new ModuleHistoryView("Trucks & crew history", new[] { "Trucks", "Crews", "CrewRecords", "TruckMaintenance", "LookupCategories" }, isAdminOnly: true));
        }

        private void AddTab(string key, string title, Func<UserControl> viewFactory)
        {
            Button btn = new Button
            {
                Text = title,
                Tag = key,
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
            btn.Click += (s, e) =>
            {
                if (!cachedViews.TryGetValue(key, out var view))
                {
                    view = viewFactory();
                    view.Dock = DockStyle.Fill;
                    cachedViews[key] = view;
                }
                ActivateTab(btn, view);
            };

            flowNavTabs.Controls.Add(btn);
            tabButtons[key] = btn;
        }

        /// <summary>Hides the tabs this account may not open (Settings → User Accounts → Access &amp; permissions).</summary>
        private void ApplyAccess()
        {
            foreach (var kv in tabButtons) kv.Value.Visible = Permissions.Can("Resources", kv.Key) && true;
        }
        /// <summary>When the asked-for tab is hidden, explains why and picks the first tab this account can open.</summary>
        private string? AllowedTab(string key)
        {
            if (tabButtons.ContainsKey(key) && !Permissions.Can("Resources", key)) { Permissions.TellDenied(this, "Resources", key); key = ""; }
            if (tabButtons.TryGetValue(key, out var b0) && b0.Visible) return key;
            foreach (var kv in tabButtons) if (kv.Value.Visible) return kv.Key;
            return null;
        }
        public T? GetView<T>(string key) where T : UserControl => cachedViews.TryGetValue(key, out var v) ? v as T : null;
        public void SelectTab(string key)
        {
            key = AllowedTab(key) ?? "";
            if (tabButtons.TryGetValue(key, out var btn))
            {
                btn.PerformClick();
            }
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

        public void ViewCrewHistory(int crewId)
        {
            SelectTab("CrewHistory");
            if (cachedViews.TryGetValue("CrewHistory", out var view) && view is CrewTripHistoryView chv)
            {
                chv.SelectCrew(crewId);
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
