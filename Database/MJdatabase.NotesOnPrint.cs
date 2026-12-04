using System;
using Microsoft.Data.Sqlite;
namespace Transport_Delivery_Management_System_for_M.J._Billones_Transport_Service.Database
{
    /// <summary>
    /// Dec 5: "Show notes / remarks on the print". The statement, the service invoice, the collection receipt and the trip report each
    /// keep a ShowNotesOnPrint flag (0 = off, the default). The statement and the invoice also keep their Notes text; the receipt keeps its
    /// Notes and the trip report its Remarks where they always were. A print shows the Notes / Remarks block only when the flag is on and
    /// the text is not empty.
    /// </summary>
    public static partial class MJdatabase
    {
        /// <summary>The columns this feature adds (called from EnsureSpecialTripColumns, so every screen and print finds them).</summary>
        private static void EnsureNotesOnPrintColumns(SqliteConnection conn)
        {
            AddColumnIfMissing(conn, "StatementsOfAccount", "Notes", "TEXT DEFAULT ''");
            AddColumnIfMissing(conn, "StatementsOfAccount", "ShowNotesOnPrint", "INTEGER DEFAULT 0");
            AddColumnIfMissing(conn, "Invoices", "Notes", "TEXT DEFAULT ''");
            AddColumnIfMissing(conn, "Invoices", "ShowNotesOnPrint", "INTEGER DEFAULT 0");
            AddColumnIfMissing(conn, "CollectionReceipts", "ShowNotesOnPrint", "INTEGER DEFAULT 0");
            AddColumnIfMissing(conn, "TripReports", "ShowNotesOnPrint", "INTEGER DEFAULT 0");
        }

        private static string NotesColumnOf(string table) => table == "TripReports" ? "Remarks" : "Notes";

        /// <summary>The saved notes / remarks text and the print flag of one record (table: StatementsOfAccount, Invoices, CollectionReceipts or TripReports).</summary>
        public static (string Notes, bool Show) GetNotesOnPrint(string table, int id)
        {
            if (id <= 0) return ("", false);
            try
            {
                EnsureSpecialTripColumns();
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                using var c = conn.CreateCommand();
                c.CommandText = $"SELECT COALESCE({NotesColumnOf(table)},''), COALESCE(ShowNotesOnPrint,0) FROM {table} WHERE Id = @id";
                c.Parameters.AddWithValue("@id", id);
                using var r = c.ExecuteReader();
                if (r.Read()) return (r.GetString(0), r.GetInt32(1) != 0);
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
            return ("", false);
        }

        /// <summary>Sets the print flag on every row of one receipt number (null = leave it).</summary>
        public static void SaveReceiptNotesOnPrint(string receiptNumber, bool? show)
        {
            if (!show.HasValue || string.IsNullOrWhiteSpace(receiptNumber)) return;
            try
            {
                EnsureSpecialTripColumns();
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                using var c = conn.CreateCommand();
                c.CommandText = "UPDATE CollectionReceipts SET ShowNotesOnPrint = @s WHERE TRIM(ReceiptNumber) = @no COLLATE NOCASE";
                c.Parameters.AddWithValue("@s", show.Value ? 1 : 0);
                c.Parameters.AddWithValue("@no", receiptNumber.Trim());
                c.ExecuteNonQuery();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }

        /// <summary>
        /// Saves the print flag (null = leave it) and, for a statement or an invoice, the notes text (null = leave it). A receipt's and a trip report's
        /// text is saved by their own save; for a receipt the flag is set on every row of its receipt number.
        /// </summary>
        public static void SaveNotesOnPrint(string table, int id, string? notes, bool? show)
        {
            if (id <= 0 || (notes == null && show == null)) return;
            try
            {
                EnsureSpecialTripColumns();
                using var conn = new SqliteConnection(connectionString);
                conn.Open();
                var sets = new System.Collections.Generic.List<string>();
                bool hasText = table == "StatementsOfAccount" || table == "Invoices";
                if (notes != null && hasText) sets.Add("Notes = @n");
                if (show.HasValue) sets.Add("ShowNotesOnPrint = @s");
                if (sets.Count == 0) return;
                using var c = conn.CreateCommand();
                c.CommandText = table == "CollectionReceipts"
                    ? $"UPDATE CollectionReceipts SET {string.Join(", ", sets)} WHERE TRIM(ReceiptNumber) = (SELECT TRIM(ReceiptNumber) FROM CollectionReceipts WHERE Id = @id) COLLATE NOCASE"
                    : $"UPDATE {table} SET {string.Join(", ", sets)} WHERE Id = @id";
                c.Parameters.AddWithValue("@id", id);
                if (notes != null && hasText) c.Parameters.AddWithValue("@n", (notes ?? "").Trim());
                if (show.HasValue) c.Parameters.AddWithValue("@s", show.Value ? 1 : 0);
                c.ExecuteNonQuery();
            }
            catch (Exception ex) { ErrLog.Swallowed(ex); }
        }
    }
}
