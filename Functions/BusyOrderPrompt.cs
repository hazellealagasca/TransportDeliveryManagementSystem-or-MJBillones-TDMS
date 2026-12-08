using System.Windows.Forms;
using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>Warning shown when a truck, driver or aide on an open dispatch is asked to change status.
    /// Offers "Open order", which goes straight to that dispatch (straight to the truck / crew step, reassign only); OK just closes.</summary>
    public static class BusyOrderPrompt
    {
        public static void Show(IWin32Window? owner, string text, string caption, (int Id, string Number)? order, Views.ReassignTarget target = Views.ReassignTarget.Truck)
        {
            if (order == null)
            {
                MessageBox.Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string no = string.IsNullOrWhiteSpace(order.Value.Number) ? "" : order.Value.Number;
            var r = MessageBox.Ask(owner, text + (no.Length > 0 ? $"\n\nOpen order: {no}" : ""), caption, MessageBoxIcon.Warning,
                new[] { ("Open order", DialogResult.Yes), ("OK", DialogResult.Cancel) });
            if (r != DialogResult.Yes) return;
            var d = RowMenu.FindDelivery(order.Value.Id, no);
            var main = MainForm.Instance;
            if (d == null || main == null)
            {
                MessageBox.Show(owner, $"Order {no} could not be found. It may have been deleted.", "Order not found", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            main.NavigateToOperations("Dispatch");
            main.GetOperationsView<Views.DispatchManagementView>("Dispatch")?.OpenForReassign(d.Id, target);
        }
    }
}
