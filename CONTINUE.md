# TDMS: continue here

A hand-off note so any Claude account on this computer (including Hazel Lea Lagasca's) can pick up the work where it stopped, and so Hazel can follow the progress of the patches.

**Claude: read this file first, then `git log --oneline -20` for anything newer. Add a line to the Patch log after every commit you make.**

Last updated: Nov 26, 2026 (last app commit: top row of the Patch log).

> **Note:** Smart App Control was turned off on this PC (Nov 24) because it blocked every new build, including F5 and the Verify checks. If builds are blocked again, that's the cause; don't try to bypass it.

---

## The project

| What | Where |
|---|---|
| App | M.J. Billones Transport Delivery Management System (TDMS): C# WinForms, .NET 9, SQLite |
| Main folder (work here) | `C:\TDMS` |
| Project file | `C:\TDMS\Transport Delivery Management System for M.J. Billones Transport Service.csproj` |
| GitHub | `github.com/hazellealagasca/TransportDeliveryManagementSystem-or-MJBillones-TDMS`, branch `master` |
| Published copy (what users run) | `C:\Users\Acer-pc\Downloads\MJ BILLONES` |
| Live data | `C:\ProgramData\MJ Billones Transport\TDMS\mj_billones.db` |
| Spare files (old plans, saved changes) | `C:\Users\Acer-pc\Documents\TDMS extra files` |

Opening the solution in Visual Studio 2022 and pressing F5 runs the latest code. Click **Reload All** if it asks. Do **not** open the partial `.cs` files (for example `MainForm.CloseGuard.cs`, `DispatchManagementView.Wizard.cs`) in the designer: Visual Studio then creates a broken `.resx` file.

## How we work

- **Every finished change is checked, then committed, pushed and republished, but only after the user says so** (usually "Yes, all three"). Never commit, push or publish without that answer. One yes covers only the change it was given for.
- **Coding is done by a Sonnet 5.5 subagent at medium effort.** Claude writes the brief, then reviews the diff, builds and runs the checks itself.
- The user is often short on time. Keep tasks small and checks short.

## Commands

Git (Git for Windows is not on PATH, use GitHub Desktop's):

```powershell
& "C:\Users\Acer-pc\AppData\Local\GitHubDesktop\app-3.6.11\resources\app\git\cmd\git.exe" -C C:\TDMS status
```

Build check (warnings are errors; build into a temporary folder so Visual Studio's output isn't touched):

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\amd64\MSBuild.exe" "C:\TDMS\Transport Delivery Management System for M.J. Billones Transport Service.csproj" /p:Configuration=Release /p:OutDir="$env:TEMP\tdms_build\\" /v:m
```

Automatic checks (the `Verify` project):

- Build `C:\TDMS\Verify\TDMS.Verify.csproj` with `/p:OutDir=C:\TDMS\Verify\_tmp_run\`. The folder must be inside `C:\TDMS\Verify`, because some checks read the source code. Delete it afterwards.
- Run `TDMS.Verify.exe <name filter>`, for example `Dispatch`, `Soa` or `DispatchWizard`. Use `Start-Process -PassThru`, wait with a time limit, and kill it if it hangs.
- Screen checks need the real database path as a second argument. The checks work on a copy, so the real data is never changed.

Republish (first make sure nobody is running the app from `Downloads\MJ BILLONES`; if someone is, ask them to close it):

```powershell
dotnet publish "C:\TDMS\Transport Delivery Management System for M.J. Billones Transport Service.csproj" -c Release -p:PublishProfile=FolderProfile23
```

**Checks that were already failing before recent work (ignore them):**

- `PaidSoa_Opens_ReadOnly_WithHistory`, `CancelStatement_GivesItsInvoicesBackTheirFullAmount`, `CollectionForm_ListsEveryStatementAndInvoiceWaitingForPayment`, `SettledRecords_ListsPaidOnly`
- `EndToEnd_SeveralTripReports_ToInvoice_AndBack`, `TripReportDropdown_*`, `TripReportSeveral_*`, `TripReportWaiting_*`, `UiZoom_RoundTrip_*`
- Any check that says "no real database given" or "source folder not found".
- `ValidationSetup_Client_Email` sometimes hangs (a timing issue).

The harmless "failed to delete .git/worktrees/..." messages after a commit are expected.

## Feature switches

These live in Settings → Features & Pop-ups (code in `Functions\Features.cs`):

- **Delivery routes:** off by default. When off, routes are hidden everywhere, including dispatch.
- **Special trips** and **Incidents:** hidden for good. `Features.On` always returns false for them.
- **Trip incidents:** controls step 3 of the trip report.
- **Crew pay:** controls crew pay.

## Patch log (newest first)

| Date | Commit | Change |
|---|---|---|
| Dec 3 | (this commit) | Order History details panel, "Completed trip" section: the old "Trip report" (open) button is removed and "Print trip report" is renamed "📝  Trip Report" (same print action); Print dossier and Incidents stay, right-click menu unchanged. Check: OrderHistory_CompletedPanel_NoTripReportButton. |
| Dec 3 | (this commit) | Every button reads at 12 pt (was 8.5 to 11): one constant UITheme.ButtonFontSize = 12 with UITheme.ButtonFont(family, style) and AsButtonFont, used by the theme (primary / secondary, Close, search clear x, hub tabs, step Back / Next, login) and by every view, form and dialog that sets a button font; family and weight are kept per button (Semibold stays Semibold, Bold stays Bold). The filter chips and the profile tab strips (custom drawn) use the same size. A button that gets another size from any code is put back to 12 pt x display size (UIThemeHelper.EnforceButtonFont); UiZoom starts every button from the 12 pt base so A- / A+ scale it once (12 x factor) and the text-shrink fallback no longer touches buttons. Bigger text must not clip: buttons are at least text height + padding tall (DPI scaled), a docked top / bottom bar or flow that holds a button grows by the missing height (UIThemeHelper.GrowBarFor), and the four hub tab strips grow / wrap (GrowToButtons) instead of cutting the tabs. Check: ButtonFont12_ (every visible button is 12 x zoom and its text fits, at 100 and 150 percent, main window and screens). |
| Dec 3 | (this commit) | Statement row buttons (Add row, Edit selected rows, Remove selected, Edit table, Open dispatch, Recalculate) are now hidden on every statement (new, edit, view-only); code kept, totals still recalculate on cell edits, add / remove rows, trip import and save. New app-wide Secondary button style in UIThemeHelper (StyleSecondary / RefreshSecondary / PaletteFor): Back variant (grey #EFECEB fill, any "<-" / "Back" button) and Utility variant (white fill: Print, Cancel, Close, Export, Preview, Save draft, every old "secondary"). 2 px #1A1A1A border, bold ink text; hover and keyboard focus turn solid ink with white text (icons tinted), pressed #000000; dark mode near-white border (#F5F5F4) and fill on hover; disabled muted; refreshed on ThemeChanged. Primary, danger, tabs, chips, top bar and grid buttons unchanged. Checks: SecondaryButtons_, SoaRowButtons_; SoaTotalsRight_RowButtonsHidden_ViewOnlyAndEdit replaces the old "edit shows them" check. |
| Dec 3 | (this commit) | Statement screen, view-only: the row buttons (Add row, Edit selected rows, Remove selected, Edit table, Open dispatch, Recalculate) are hidden, not just disabled, and come back in edit/new mode. Totals: the Less: VAT / Amount: Net of VAT pair sits wholly inside the label column in thick tall brackets, [ labels : values ], ending just left of the column divider; the value column is empty beside it. Checks: SoaTotalsRight_*. |
| Dec 3 | (this commit) | Statement of Account screen totals restyled (screen only, the print is unchanged): the totals table sits on the right under the trips grid, only as wide as its text needs (about 450 at 100%, grows with large print), the VAT and Net of VAT lines are a smaller sub-group between big [ ] brackets with a colon column, and the maroon TOTAL AMOUNT DUE block is a compact right-aligned card (darker left strip) about as wide as the table. Old-rule statements keep the old full-width table. Verify: SoaTotalsRight_. |
| Dec 3 | (this commit) | Trip report: a "Received by" cell holding digits (or a non-number in a crate-count cell) no longer traps the focus in the grid (cancelled CellValidating): the sign-off boxes could not be clicked or typed into after a failed Next/Save. The bad value is put back on leaving the cell. Check: TripSignOffTyping. |
| Dec 3 | (this commit) | Amount-only boxes: the statement trips table (Amount, Fuel surcharge), the bulk "Change selected rows" value box and the truck maintenance cost box take digits, commas and one decimal point (2 decimals) only. A blocked key shows the bubble "Enter digit amount only, e.g. 1000." under the box (never the Check this field pop-up; new ValidationBubble.ShowAt anchors to a rectangle); a paste keeps its number only ("₱8,500.50abc" becomes 8500.50, nothing numeric keeps the old text); a committed non-number is put back and nothing is cancelled (no trapped focus). InputGuards.MoneyColumns / MoneyBox. Check: AmountOnly. |
| Dec 3 | (this commit) | Bottom action bar pinned to the very bottom, no empty strip: a wrapping button row is first measured before the screen has its real width (a new flow is 200 px wide, so Back / Print SOA / Sign-off & save "wrapped" to three lines) and UIThemeHelper.GrowBarFor grew the docked bar (pnlFormActionsBar) to 250 px and never shrank it, leaving ~190 px of white under the buttons. GrowBarFor now remembers the bar's designed height and the flow's width hook shrinks it back (to the designed height or what the buttons need). Totals table text 12 pt (main rows, TOTAL AMOUNT DUE bold) and 10 pt (bracketed VAT pair), rows / columns grow so nothing clips; the maroon card takes the table's left edge and width (TapeCard.SlabAlignScreen). Printed SOA unchanged. Checks: SoaBottomBar_ (statement view-only / new / edit and Billing / Collection receipt at 1920x1080), SoaTotalsRight_. |
| Dec 3 | (this commit) | Four forms lose Clear form / Reset form (Trip report, Statement of Account, Service invoice, Collection receipt): the buttons are taken off their bars (FormWizard.Retire; the internal clear methods stay for after-save use). Every wizard (statement, invoice, collection receipt, trip report, dispatch) shows "Next →" on each non-final step (FormWizard.NextTextFor; view-only invoice too); the last step keeps its save label and the view-only "Collection receipt →" jump buttons are unchanged. After a service invoice is issued on a statement the app asks "Invoice issued. Make the collection receipt now?" (Yes / Later, ChoiceDialog; test hook ChoiceDialog.AutoAnswer); Yes opens Collection Receipts with that invoice alone picked (FinanceHubView.StartReceiptForInvoice, CollectionView.StartNewReceiptForInvoice adds a lone-invoice row to the dropdown when the statement holds more invoices). Checks: NoClearForm_, WizardNext_, InvoiceIssued_; old Clear / step-name asserts updated. |
| Dec 3 | (this commit) | Sidebar hover menus (Operations, Resources, Payments, Master Data) now wear the sidebar's own colours instead of white: panel and items use AppTheme.Sidebar, item text SidebarText, title SidebarTextMuted, hover / keyboard focus SidebarHover (same rounded fill as a hovered sidebar item), pressed SidebarActive, 1 px border SidebarDivider (a lighter mix of the sidebar colour); colours are read each time the menu opens so Charcoal / Light / Accent and dark mode follow. "Completed trips (in Order History)" removed from the Operations menu (the Completed filter in Order History stays). Export buttons and menu items are disabled (tooltip "Nothing to export yet") while their table has no rows: DataExportHelper.BindExportEnabled / HasExportRows (RowsAdded, RowsRemoved, DataSourceChanged, menu Opening), applied at every export call site; ExportToCsv / ExportToExcelXml on an empty table now just return false with no pop-up. A button switched from secondary to primary / strong / danger is released from the secondary look (UIThemeHelper.ReleaseSecondary) so hover / focus keep its Accent fill and no 2 px border (Finance history tabs). Checks: NavFlyout_, Export_, SecondaryButtons_SwitchToPrimary_HoverKeepsPrimary. |
| Dec 2 | (this commit) | Missing / wrong inputs show a small bubble under the field (no OK pop-up); email '@', contact number and TIN format checked the same way. |
| Dec 1 | (this commit) | View-only Statement of Account that is For Collection: 'Collection receipt →' button right of Print SOA (last step) opens a new receipt for it. |
| Dec 1 | (this commit) | View-only For Collection invoice: no red 'to fix' check, no save button; step 1 → next step, step 2 → Collection receipt →. |
| Dec 1 | (this commit) | Service Invoices: a For Collection invoice stays in the list and opens view-only (no updating) with a Collect payment → button that opens a new Collection Receipt for its statement (or the invoice). |
| Dec 1 | (this commit) | Total bar (Statement of Account and other tape cards): TOTAL AMOUNT DUE caption right-aligned, directly above the amount. |
| Dec 1 | (this commit) | Delivery type (REF/DRY) moved to the New Dispatch Order (step 1, after Temp Type; saved on the delivery); removed from the Statement of Account — trip reports default to it and the statement takes its type from its lines. |
| Dec 1 | (this commit) | Collection receipt step 1: the breakdown and the TOTAL AMOUNT DUE label + amount sit together in a right-hand column (invoice style). |
| Dec 1 | (this commit) | Technical errors (SQLite etc.) are never shown: the message box shows a plain message, logs the details and repairs a missing column once; screenshot tool upgrades its database copy first. |
| Dec 1 | (this commit) | Statement of Account trips table: the summary line under it (rows · trips · Total Sales + Fuel = …) is hidden; only the "⚠ N trip(s) without an amount" warning remains (label hidden when all trips are priced). The sheet totals block no longer shows the fuel total beside the first line (fuel is already inside "Total Sales + Fuel surcharge (VAT Inclusive)"); no toast when special trips are added either. |
| Nov 28 | (this commit) | Payments → Service Invoices tab is two pages. List (default): title "For collection (N)", toolbar (search, dates, sort, Actions) with a primary "＋ New Service Invoice" button, then the invoice grid. Creation page ("← Back to service invoices" at the top left, "Creation of Service Invoice" header with a short description, the waiting statements filling the page with their "Invoice ▸" button and a last Status column "For Service Invoice" drawn as the indigo pill; Esc = Back). `billPage` + `ApplyBillPage()` in BillingView.cs set every visibility; a kept draft resumes straight from the button; an invoice form opened from anywhere (Dispatch list, Statement of Account, Order History) closes to the list page (check `InvoiceTwoPages_*`). |
| Nov 28 | (this commit) | Payments, Collection Receipts tab is two pages: the list (title "Completed Collection receipts (N)", toolbar with a primary "＋ New Collection Receipt" button, completed receipts grid) and a creation page ("← Back to collection receipts" top left, "For Collection Receipt (N)" with a short description, the waiting list filling the page; Esc = Back). `collPage` + `ApplyCollPage()` (Views/CollectionView.Pages.cs) set every visibility; a receipt form opened from anywhere (PrefillForSoa / Invoice / SpecialTrip, Record payment) closes to the list page. The waiting list Status is the shared "For Collection" pill and the due info moved into the Due date column (check `CollectionTwoPages_*`). |
| Nov 28 | (this commit) | Statement of Account tab is two pages: the list (title, toolbar with a primary "＋ New Statement" button, grid, bottom bar with Print official SOA) and a creation page ("← Back to statements" at the top left, the Creation of Statement of Account header and the waiting trip reports filling the page; Esc = Back). `soaPage` + `ApplySoaPage()` set every visibility; a statement form opened from anywhere closes to the list page (check `SoaTwoPages_*`, `Payments_NewStatementButton_IsInTheToolbar_PrintStaysInBottomBar`). |
| Nov 28 | (this commit) | Service Invoices tab list title is now "Service Invoice (N)" (was "For collection (N)"; the For Collection status pills are unchanged). Every page / list / card / dialog title is bold and 1 pt bigger: `UITheme.CardHeaderFont` is Segoe UI 13.5 bold (was 12.5 semibold), and the title labels that set their own font (dialog headings, dashboard / settings card titles, Delivery routes, SOA Guide form header) now use it; themed `lblFormHeader` is 12 bold. Print/PDF forms and the 16 pt window title are untouched (check `InvoiceTwoPages_*`). |
| Nov 28 | (earlier) | Dispatch list Sort picker has Client (A–Z) / Client (Z–A) (case-insensitive by client name, newest order first within one client); clicking the Client column header uses the same sort and the picker follows it (check `DispatchClientSort_*`). |
| Nov 28 | (this commit) | Adding dispatches to a Statement of Account no longer shows the "Added N dispatch(es) to the statement; N have no service invoice amount yet" toast (the row's "On this statement" column already shows it was added); the "already on this statement" info toast stays. |
| Nov 28 | (earlier) | Clients have Accountant 1 and Accountant 2 (Company details card, optional, same name rule as Contact person; `Clients.Accountant1/2`). A new Statement of Account fills Received by 1 / 2 from them only into empty boxes (or ones auto-filled from the previous client; typed text and saved statements are never overwritten) and Prepared by with the signed-in user's name when it passes the name rule, also after Reset (check `ClientAccountants_*`). |
| Nov 28 | (earlier) | Order History shows the dispatch stage (same words and colours as the Dispatch list, shared `DispatchStage.PillColors`), active orders first (Active (N), then Completed & cancelled (N)), a new Active tab after All, and Completed = paid only (`TxRecord.Stage` / `IsActive`; check `OrderHistoryStage_*`). |
| Nov 28 | (earlier) | Dispatch list Status column shows the order's whole life: Scheduled, Current, For trip report, For Statement of Account, For Service Invoice, For Collection, Completed (paid). Rules in one pure method `DispatchStage.For` (Functions\DispatchStage.cs; a Draft trip report still reads For trip report, a cancelled statement does not count, an invoice of any kind reads For Collection); one stage map per list load (`DispatchStage.BuildMap`, `MJdatabase.GetLiveSoaIdsByDelivery`); stored Delivery.Status unchanged. `IsFinished` is now cancelled or paid, so a completed unpaid order stays in the active list (Show finished, counts, muted rows, sort, summary bar and the Status filter follow; the filter has the four For stages, "Completed (paid)"). The four For pills are clickable (hand cursor, tooltip, first item of the right-click menu): trip report opens Trip Reports for that dispatch, Statement of Account opens a new statement for the client with just that trip ticked (`StatementOfAccountView.StartSoaForTrip`), Service Invoice opens the invoice for its statement, Collection opens the receipt for its statement (or the invoice when it is on no statement); all through `MainForm.OpenNextStepForDispatch` with the Payments permission checks. Checks: `DispatchStage_*` (the finishing-report check in `AutoComplete_*` now expects a completed unpaid order to stay listed) |
| Nov 28 | (earlier) | Typed store codes are at most 10 characters (letters, numbers, hyphens): the check is `MJdatabase.StoreCodeProblem` (rule text `StoreCodeRuleText`, limit `TypedStoreCodeMaxLength`), used by `CheckNewStore`, `CheckCompanyStore` (so Register store dialog, Stores panel, pending stores, New Dispatch Order registration), `SaveClientStore` (edits) and the paste list (`StorePasteModel`); boxes limited to 10: Register store dialog, Stores panel code box, Category route stop box (the dispatch entry box and grid also look up saved codes so they allow 20 and are checked on save). Codes the system made and codes already saved (even longer ones) are not affected. Check: `StoreCodeMax10_*` |
| Nov 26 | (earlier) | Trip report fits one screen at 100%: plant gate fields on one row (two rows of four when too narrow, e.g. 150%), no QA / store remarks box, dispatch banner beside the "New Trip Report" title (moves above the steps when it does not fit), one-line card headers, tighter padding, stores table as tall as its rows, attachments area 170. Card titles and the shared step header follow the display size. Dispatch list: "+ Add order" is first, left of the search box. Payments titles: "Creation of Statement of Account" and "Statement of Account (N)" (SOA tab, no View linked invoice button), "Creation of Service Invoice (N)" (no + New service invoice button), "For Collection Receipt (N)" (waiting count) and "Completed Collection receipts (N)" (no issued-receipts line). Every page and list title is one size: `UITheme.CardHeaderFont` (Segoe UI Semibold 12.5), used by PageKit headers too. Known flaky: `CompletedPayments_IssuedReceipt_ListedReadOnly_NotEditable` failed once (details window timing), passed on re-run. |
| Nov 26 | (earlier) | Display size is one app-wide control: A− / 100% / A+ in the main top bar beside Settings (Ctrl + / Ctrl − / Ctrl 0 work on every screen, handled in `MainForm.ProcessCmdKey`; code in `MainForm.Zoom.cs`). Every screen follows it (shown screens and the tabs inside a hub are scaled when they appear: `UiZoom.Apply` / `UiZoom.ApplyChild`), and windows opened later are scaled by `DarkModeKit` (`UiZoom.Apply(form)` also resizes the window and moves absolutely placed controls). The top bar and sidebar stay at their normal size. The Payments-only control (`FinanceHubView.Zoom.cs`) is removed. Centred form columns follow the size (`UiZoom.OnApplied`), a caption or button a little too wide for its box gets a slightly smaller font (`UiZoom.FitText`), the trip report filter bar wraps, the dispatch store entry captions have room. New Verify checks `ZoomNoClipping_*_150` and `_100` (Dashboard, Operations, Payments, Resources, Settings, Forms) in `VerifyChecks.ZoomNoClipping.cs`. |
| Nov 26 | (earlier) | Trip report form is 2 steps: 1 Plant gate & sign-off, then Stores, DRs & times; 2 Incident / Damage Report, then Attachments, and Save (incident switch off: step 2 is Attachments & save). The missing-crates incident rule is now on step 2. Verify trip report wizard checks rewritten for 2 steps. |
| Nov 25 | (earlier) | Missing input: the box that is missing (or wrong) is tinted light red with a red outline, the form goes to its step, scrolls to it, and focuses it after OK; the tint clears as soon as a proper value is entered (text typed, item chosen, number above 0, date changed, a row added) and on Clear form. One call does it all: `MissingInput.Show(field, message, owner, goTo)` in `Functions\MissingInput.cs` (also `Mark`, `Clear`, `ClearAll`, `IsMarked`); every "Missing input" box and the wrong-format ones use it (`SoaWarn` too). `ValidationHelper` uses it and no longer sets Tag. Verify checks `MissingInput_MarksAndClearsOnInput` and `MissingInput_SoaNextWithoutDeliveryType_MarksIt`. New files `Functions\MissingInput.cs`, `Verify\Checks.MissingInput.cs` |
| Nov 25 | (earlier) | Message titles: a box for missing input is titled "Missing input" (never "Validation Error"); a box for input filled in wrong (too long, wrong format, too short, not found) is titled "Check the input"; the SOA end-before-start date box is "Check the dates". Real failures (load / save) keep their error titles. Statement of Account: no "No ready service invoices found for ... in that period" pop-up when a new statement opens with nothing to fill, and no "Filled from ... service invoice" pop-up either (`StartSoaFor`). Service invoice form: no "worked out on the statement" under the total; an empty Service Invoice No. is a "Missing input" box ("Type the Service Invoice No.", no "(it is not made by the system)"). Collection Receipts form header: "New collection receipt". |
| Nov 25 | (earlier) | Collection Receipts tab: the bottom list shows the completed (issued) receipts, read-only, no inline preview: double-click a receipt (or Enter, or right-click > Open details) opens the Collection Receipt details window (`Forms\CollectionReceiptDetailsDialog.cs`): Client beside Statement (same height), then one full-width Collection Receipt box (receipt and payment details, the breakdown by service invoice, total paid); the window opens just tall enough for its content (scrolls only on a small screen); Previous / Next, Print Official Receipt; read-only. Client column; Client, Method and Date chips; Sort chip (Newest first default, Oldest, Highest / Lowest amount, Client, Receipt #, Invoice #) and click-a-column-heading sort. Selecting a row never loads the entry form; no Void / delete in the row menu. Verify check renamed `CompletedPayments_IssuedReceipt_ListedReadOnly_NotEditable`. Supersedes the Nov 24 "issued receipts are not listed here" rule. New file `Forms\CollectionReceiptDetailsDialog.cs` |
| Nov 25 | (earlier) | Settings: Print layouts tab hidden (saved layouts still apply); print window hint no longer mentions it |
| Nov 25 | `3aecf06` | Service Invoices tab: "For collection · N invoices" heading above the list |
| Nov 25 | `36e2487` | Statement of Account step 1: the trips card shows its "2 · Trips of this client" title again (no subtitle) |
| Nov 25 | `a13e015` | Statement of Account step 1: trip search box, + Add trip and the card heading removed; the trips list sits under the client card |
| Nov 25 | `44c2e30` | Step forms parts 3-5 (plan complete): Service Invoice 2 steps; Statement of Account 3 steps (step 1 "Client & trips", read-only trips list, new statements open on step 1); Trip Report on the shared wizard (3 steps, 2 when incidents are off). Two-pane workbench layouts gone |
| Nov 25 | `1814e21` | Step forms part 2 + payments: Collection Receipt in 2 steps (details card with VAT/withholding breakdown, big "I checked the overall amount" box required by Next); reference # and Service Invoice No. only validated (no search); Completed Delivery Trip hidden; Paid invoices / issued receipts read-only and off their tabs; Finance History = Completed (newest first) + Voided, admin Void receipt / Cancel invoice / Cancel statement there; locked Billed Client readable. Next: part 3 Service Invoice steps |
| Nov 24 | `76e09c4` | Login: Enter moves to the next empty box (username, then password); logs in once both are filled |
| Nov 24 | `d751302` | Print window shows print options only (copy label, watermark, paper, orientation, size, margins, style); title, header, labels, columns, signatures, notes and footer are edited in Settings → Print layouts (admin) |
| Nov 24 | `8c37a47` | Step forms, part 1 of 5: shared step component `Functions\FormWizard.cs`; New Dispatch Order uses it (no visible change). Next: Collection Receipt, Service Invoice, Statement of Account, Trip Report. Plan: `Documents\TDMS extra files\PLAN - Step forms everywhere.md` |
| Nov 24 | `5da0f6a` | No "Mark complete": a departed dispatch shows Current and appears in the Trip Report tab; finishing its trip report completes it automatically (drafts don't count); truck and crew are free 24 h after departure. Plan: `Documents\TDMS extra files\PLAN - No Mark Complete.md` |
| Nov 19 | `87e361f` | Dispatch entry row: labels no longer cut off; + Add store lines up with the text boxes |
| Nov 19 | `ed7a842` | New Dispatch Order is a 3-step wizard (Client & stores → Crates, truck & crew → Schedule & status). Step 1 has a store entry row (code, name, G/E crates, Temp Type, + Add store); the store table is read-only and its Edit button is hidden |
| Nov 19 | `8677e2d` | The mouse wheel never changes drop-downs, number, date or text boxes; it scrolls the page instead |
| Nov 19 | `22f4b14` | Delivery routes: switch in Settings, off by default, hidden everywhere including dispatch |
| Nov 18 | `ab2b46e` | Trip report step 3 renamed "Incident / Damage Report"; required when crates are missing or damaged; picking a time in jumps to time out |
| Nov 18 | `d812ea5` | Crew pay easy to see: Trip pay tab in the crew profile; wage and meal columns plus "View trip pay" in Crew Management |
| Nov 18 | `7bdb7f8` | Dispatch tracker has a Statement of Account step before Invoiced; crew profiles show their Incidents tab again |
| Nov 18 | `d60f92c` | Security settings window can't be closed with X, Alt+F4 or Esc; Cancel is now "Do it later" |
| Nov 18 | `f326417` | Service invoice: Statement of Account and Billed Client are locked once a statement is shown |
| Nov 18 | `3484cd8` | Statement of Account: Zone column hidden on screen (data and print unchanged) |
| Nov 18 | `cde36fa` | Trip report: a store's time out can't be earlier than its time in |
| Nov 18 | `c69a635` | New trip report: no Dispatch order search or drop-down |
| Nov 18 | `3e238e3` | Incidents from trip report step 3 show everywhere; Resources → Incident log |
| Nov 18 | `94e1839` | Trip report step 3 follows the dispatch's current truck, driver and aides |
| Nov 18 | `8ec6fcf` | Truck form: "Vehicle & capacity" is one section |
| Nov 18 | `c39964e` | Statement of Account: "Date store received" is the dispatch date; trips sorted oldest first |
| Nov 17 | `7237ede` | Special trips hidden everywhere |

Earlier work (Nov 17 and before) is in `git log` and `CHANGELOG`.

## Open items and things not checked yet

- **New Dispatch Order wizard:**
  - A truck capacity or schedule-conflict warning at Save doesn't jump to a step (the message still shows).
  - The step header and layout were checked by eye on 1920×1080 only. Large-print mode and dark mode haven't been looked at.
- **Delivery routes off:**
  - The loading-order form hasn't been clicked through.
  - The "Stores & crates" title on the dispatch form only changes after a restart.
- **Mouse wheel:** inside a long multi-line text box the wheel no longer scrolls (as asked). Its scrollbar can still be dragged.
- **Rate Matrix:** still shows route fields. It has its own switch.
