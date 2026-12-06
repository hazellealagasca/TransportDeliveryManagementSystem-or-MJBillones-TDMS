using System;
using System.Globalization;
using System.Threading;

namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Functions
{
    /// <summary>
    /// One date / number format on every PC, whatever the Windows region is set to: Philippine English, dates MM/dd/yyyy,
    /// "." for decimals, "," for thousands, times like 3:05 PM. Set once at start-up, before any window exists.
    /// Only what the screen shows and what the current culture parses is affected: the database keeps its own fixed formats.
    /// </summary>
    public static class CultureLock
    {
        public static CultureInfo Locked { get; private set; } = CultureInfo.InvariantCulture;

        public static void Apply()
        {
            CultureInfo ci;
            try { ci = (CultureInfo)new CultureInfo("en-PH", false).Clone(); }
            catch (CultureNotFoundException) { ci = (CultureInfo)new CultureInfo("en-US", false).Clone(); }
            var dt = ci.DateTimeFormat;
            dt.ShortDatePattern = "MM/dd/yyyy";
            dt.DateSeparator = "/";
            dt.ShortTimePattern = "h:mm tt";
            dt.LongTimePattern = "h:mm:ss tt";
            dt.AMDesignator = "AM";
            dt.PMDesignator = "PM";
            var nf = ci.NumberFormat;
            nf.NumberDecimalSeparator = ".";
            nf.NumberGroupSeparator = ",";
            nf.CurrencyDecimalSeparator = ".";
            nf.CurrencyGroupSeparator = ",";
            nf.PercentDecimalSeparator = ".";
            nf.PercentGroupSeparator = ",";
            nf.NumberGroupSizes = new[] { 3 };
            nf.CurrencyGroupSizes = new[] { 3 };
            Locked = CultureInfo.ReadOnly(ci);
            CultureInfo.DefaultThreadCurrentCulture = Locked;
            CultureInfo.DefaultThreadCurrentUICulture = Locked;
            Thread.CurrentThread.CurrentCulture = Locked;
            Thread.CurrentThread.CurrentUICulture = Locked;
        }
    }
}
