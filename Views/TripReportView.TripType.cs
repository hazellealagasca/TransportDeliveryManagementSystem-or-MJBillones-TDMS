using System;
using System.Drawing;
using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Models;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Views
{
    /// <summary>
    /// Nov 10: each trip report carries its type of delivery (REF or DRY); since Nov 14 it is hidden here and a new report is REF. The Statement of Account prints it for the trip
    /// (it is not typed again there).
    /// </summary>
    public partial class TripReportView
    {
        private ComboBox cbTripType = null!;

        private Control BuildTripTypeRow()
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = AppTheme.Surface, Margin = new Padding(0), Padding = new Padding(0, Dpi(8), 0, 0) };
            var lbl = new Label { AutoSize = true, Text = "Type of delivery *", Font = new Font("Segoe UI", 9F), ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, Dpi(6), Dpi(10), 0), UseMnemonic = false };
            cbTripType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 10F), Width = Dpi(110), Margin = new Padding(0) };
            cbTripType.Items.AddRange(MJdatabase.TripTypes);
            cbTripType.SelectedIndex = 0;
            row.Controls.Add(lbl);
            row.Controls.Add(cbTripType);
            row.Visible = false;   // Nov 14: the type of delivery is not shown on the trip report; a new report is REF (the SOA keeps its own choice)
            return row;
        }

        private void ResetTripType() { if (cbTripType != null && cbTripType.Items.Count > 0) cbTripType.SelectedIndex = 0; }

        /// <summary>Shows the type saved on the trip report being opened (REF when none was chosen).</summary>
        private void ShowTripType(TripReport tr)
        {
            if (cbTripType == null) return;
            string t = MJdatabase.GetTripReportDeliveryType(tr.Id);
            if (t.Length == 0 && tr.DeliveryId > 0) t = MJdatabase.GetDeliveryTypeOfDelivery(tr.DeliveryId);   // Dec 1: no type chosen yet, so it follows the dispatch order
            int i = cbTripType.Items.IndexOf(t);
            cbTripType.SelectedIndex = i >= 0 ? i : 0;
        }

        /// <summary>Saves the chosen type on the trip report that was just saved.</summary>
        private void SaveTripType(int deliveryId, int specialTripId)
        {
            if (cbTripType == null) return;
            string type = cbTripType.Text;
            // Dec 1: a trip report with no type chosen yet takes the type picked on its dispatch order (REF or DRY).
            if (deliveryId > 0 && MJdatabase.GetNewestTripReportTypeForDelivery(deliveryId).Length == 0)
                type = MJdatabase.GetDeliveryTypeOfDelivery(deliveryId);
            MJdatabase.SetTripReportDeliveryType(deliveryId, specialTripId, type);
        }
    }
}
