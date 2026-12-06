# Makes C:\TDMS_Clean: the same files as the committed master branch of C:\TDMS,
# minus AI/assistant files, test checks, old builds/backups and GitHub workflows.
# Run:  powershell -ExecutionPolicy Bypass -File C:\TDMS\make-clean-copy.ps1
$ErrorActionPreference = 'Stop'
$repo  = 'C:\TDMS'
$dest  = 'C:\TDMS_Clean'
$stage = Join-Path $env:TEMP ('tdms_clean_' + [guid]::NewGuid().ToString('N'))

# Left out (paths relative to the repo root; folders end with \)
$leaveOut = @(
  # AI / assistant files and notes written for the AI
  '.claude\', '.agents\', 'CONTINUE.md', 'plans\', 'Docs\plans\', 'Docs\patches\', 'scratch\',
  'scratch_tdms_overview.txt', 'scratch_final_draft.txt', 'CRASH_AUDIT_REPORT.md', 'finance module plan.md',
  'trip report fix instructions for sonnet 5.5.md', 'trip report form analysis.md', 'trip report master plan.md',
  'trip report visual fix plan (detailed).md', 'trip report visual fix plan.md',
  # test checks
  'Verify\',
  # old builds and backups
  'Downloads\', 'Archive_Docs\', 'transport_delivery.db',
  # GitHub workflows
  '.github\',
  # this script and the AI prompt
  'make-clean-copy.ps1', 'AI_PROMPT_update_rules.md'
)

New-Item -ItemType Directory -Force $stage | Out-Null
try {
  # Exactly the files committed on master (no uncommitted edits, no ignored or temp files)
  $tar = Join-Path $stage 'master.tar'
  git -C $repo archive --format=tar -o $tar master
  if ($LASTEXITCODE -ne 0) { throw 'git archive failed' }
  $tree = Join-Path $stage 'tree'
  New-Item -ItemType Directory -Force $tree | Out-Null
  tar -xf $tar -C $tree
  if ($LASTEXITCODE -ne 0) { throw 'tar extract failed' }

  foreach ($p in $leaveOut) {
    $full = Join-Path $tree $p.TrimEnd('\')
    if (Test-Path -LiteralPath $full) { Remove-Item -LiteralPath $full -Recurse -Force }
  }

  # Mirror the new copy into the clean folder (works even if a folder there is open in Explorer)
  New-Item -ItemType Directory -Force $dest | Out-Null
  robocopy $tree $dest /MIR /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE): close any file open from $dest and run again" }
  $n = (Get-ChildItem -LiteralPath $dest -Recurse -File).Count
  $sha = (git -C $repo rev-parse --short master).Trim()
  Write-Output "C:\TDMS_Clean updated from master $sha ($n files)"
}
finally {
  if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
