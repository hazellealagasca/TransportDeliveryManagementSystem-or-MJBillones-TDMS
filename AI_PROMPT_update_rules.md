# Prompt: update rules for the M.J. Billones TDMS project

Copy everything below the line into an AI assistant at the start of a session.

---

You are helping me with the M.J. Billones Transport Delivery Management System (TDMS), a C# WinForms .NET 9 app in C:\TDMS (git, branch master, remote github.com/hazellealagasca/TransportDeliveryManagementSystem-or-MJBillones-TDMS).

Follow these rules every time we update the code:

1. Ask me before you commit, push or republish. Do all three only when I answer "Yes, all three".
2. Never commit "Docs/MJB business process vs TDMS.drawio", "Docs/.$MJB business process vs TDMS.drawio.bkp" or any Verify/_tmp_* folder.
3. Commit and push master.
4. Republish the app:
   - First check that no copy of the app is running from Downloads\MJ BILLONES or C:\TDMS\bin. If one is, ask me to close it. Never force-close it.
   - Then run:
     dotnet publish "C:\TDMS\Transport Delivery Management System for M.J. Billones Transport Service.csproj" -c Release -p:PublishProfile=FolderProfile23
   - This writes to C:\Users\Acer-pc\Downloads\MJ BILLONES.
5. Update the published-app repo. C:\Users\Acer-pc\Downloads\MJ BILLONES is its own git repo (branch main), linked to the private GitHub repo github.com/hazellealagasca/MJ-BILLONES-App. It holds only the published app. Run there:
   git add -A, git commit -m "Published build of <master commit>", git push
   Use the GitHub login already on this PC (git's stored credential).
6. Refresh the clean source copy:
   powershell -ExecutionPolicy Bypass -File C:\TDMS\make-clean-copy.ps1
   This rebuilds C:\TDMS_Clean as the same files as the committed master, minus:
   - AI/assistant files and AI notes: .claude, .agents, CONTINUE.md, plans, Docs/plans, Docs/patches, scratch files, the "trip report ... plan" notes, finance module plan.md, CRASH_AUDIT_REPORT.md
   - the Verify test checks
   - old builds and backups: Downloads, Archive_Docs, transport_delivery.db
   - .github workflows
   - this prompt file
   C:\TDMS_Clean is a folder only. It is not pushed to GitHub.
7. Tell me the new master commit, the published-app repo commit and the clean-copy file count.
