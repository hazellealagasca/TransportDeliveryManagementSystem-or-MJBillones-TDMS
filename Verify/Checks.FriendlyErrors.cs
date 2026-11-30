using Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database;

namespace TDMS.Verify;

/// <summary>Dec 1: technical errors (SQLite etc.) are never shown; the message box swaps in a plain message, and an old database is upgraded.</summary>
public static partial class Checks
{
    [Check]
    public static string FriendlyErrors_SqliteTextIsNeverShown()
    {
        string t = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MessageBox.FriendlyText("Failed to load Statements of Account: SQLite Error 1: 'no such column: ClientAddress'.", out bool technical);
        var bad = new List<string>();
        if (!technical) bad.Add("not flagged technical");
        foreach (var w in new[] { "SQLite", "no such column", "ClientAddress" }) if (t.Contains(w, StringComparison.OrdinalIgnoreCase)) bad.Add("still contains " + w);
        if (!t.Contains("Statements of Account")) bad.Add("lost the plain part: " + t);
        return string.Join("; ", bad);
    }

    [Check]
    public static string FriendlyErrors_NormalTextUnchanged()
    {
        const string s = "Please choose a client first.";
        string t = Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.MessageBox.FriendlyText(s, out bool technical);
        return technical || t != s ? "changed: " + t : "";
    }

    [Check]
    public static string FriendlyErrors_OldDatabaseIsUpgraded()
    {
        string? real = RealDb ?? (File.Exists(@"C:\TDMS\mj_billones.db") ? @"C:\TDMS\mj_billones.db" : null);
        if (real == null) return "";
        RealDb = real;
        if (FromCopy() == null) return "";
        MJdatabase.InitializeDatabase();
        try { MJdatabase.GetStatementsOfAccount(); return ""; }
        catch (Exception ex) { return "still failing after upgrade: " + ex.Message; }
    }
}
