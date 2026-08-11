[CmdletBinding()]
param(
  [string]$Root = (Get-Location).Path,
  [string]$FixedPoint = '267e8c13e5decafa9150d4141067700511139643',
  [string]$OutputDirectory = 'docs/tasks'
)

$ErrorActionPreference = 'Stop'

function Get-RelativePath {
  param([string]$BasePath, [string]$Path)

  return [System.IO.Path]::GetRelativePath((Resolve-Path -LiteralPath $BasePath).Path, (Resolve-Path -LiteralPath $Path).Path).Replace('\', '/')
}

function Get-FrontMatterRecord {
  param([string]$Path)

  $lines = Get-Content -LiteralPath $Path
  if ($lines.Count -lt 3 -or $lines[0].Trim() -ne '---') {
    return [pscustomobject]@{ Path = $Path; HasFrontMatter = $false; DuplicateKeys = @(); Fields = @{} }
  }

  $fields = [ordered]@{}
  $duplicateKeys = New-Object System.Collections.Generic.List[string]
  $closed = $false
  for ($index = 1; $index -lt $lines.Count; $index++) {
    $line = $lines[$index]
    if ($line.Trim() -eq '---') {
      $closed = $true
      break
    }

    if ($line -match '^(?<key>[A-Za-z0-9_-]+):\s*(?<value>.*)$') {
      $key = $Matches.key
      if ($fields.Contains($key)) {
        $duplicateKeys.Add($key)
      }
      $fields[$key] = $Matches.value.Trim()
    }
  }

  if (-not $closed) {
    return [pscustomobject]@{ Path = $Path; HasFrontMatter = $false; DuplicateKeys = @(); Fields = @{} }
  }

  return [pscustomobject]@{
    Path = $Path
    HasFrontMatter = $true
    DuplicateKeys = @($duplicateKeys | Select-Object -Unique)
    Fields = $fields
  }
}

function Get-TrackerRows {
  param([string]$Path)

  $rows = [System.Collections.Generic.List[object]]::new()
  foreach ($line in Get-Content -LiteralPath $Path) {
    if ($line -match '^\|\s*(?<id>[^|]+?)\s*\|\s*(?<status>[^|]+?)\s*\|\s*(?<title>[^|]+?)\s*\|') {
      $id = ([string]$Matches.id).Trim()
      $status = ([string]$Matches.status).Trim()
      $title = ([string]$Matches.title).Trim()
      if ($id -notmatch '^(ICW|AGT|REQ)-') {
        continue
      }

      $rows.Add([pscustomobject]@{
        Path = (Get-RelativePath -BasePath $Root -Path $Path)
        Id = $id
        Status = $status
        Title = $title
      })
    }
  }

  return $rows
}

function Get-GitLines {
  param([string[]]$Arguments)

  Push-Location $Root
  try {
    return @(git @Arguments)
  }
  finally {
    Pop-Location
  }
}

function Get-TrackedFilesAtRevision {
  param([string]$Revision)

  $paths = Get-GitLines -Arguments @('ls-tree', '-r', '--name-only', $Revision, '--', 'docs/audits', 'docs/tasks/tickets', 'docs/handoffs')
  return @($paths | Where-Object { $_ -match '\.md$' })
}

function Get-RecoveryInputs {
  $statusLines = Get-GitLines -Arguments @('status', '--porcelain=v1', '--untracked-files=all', '--', 'docs/audits', 'docs/handoffs')
  $inputs = New-Object System.Collections.Generic.List[object]
  foreach ($line in $statusLines) {
    if ($line.Length -lt 4) {
      continue
    }

    $status = $line.Substring(0, 2)
    $path = $line.Substring(3).Trim()
    if ($status -notmatch '^\?\?' -or $path -notmatch '\.md$') {
      continue
    }
    if ($path -match '(^|[\\/])documentation-corpus-inventory\.md$' -or $path -match '(^|[\\/])archive[\\/]README\.md$') {
      continue
    }

    $inputs.Add([pscustomobject]@{
      Path = $path.Replace('\', '/')
      SuppliedDate = if ($path -match '(20\d{2}-\d{2}-\d{2})') { $Matches[1] } else { '' }
      ReviewStatus = 'Unreviewed recovery input'
    })
  }

  return $inputs
}

function Get-CountLine {
  param([string]$Label, [int]$Count)

  return "- ${Label}: $Count"
}

$rootPath = (Resolve-Path -LiteralPath $Root).Path
$outputPath = Join-Path $rootPath $OutputDirectory
$ticketPath = Join-Path $rootPath 'docs/tasks/tickets'
$auditPath = Join-Path $rootPath 'docs/audits'
$handoffPath = Join-Path $rootPath 'docs/handoffs'
$activeTrackerPath = Join-Path $rootPath 'docs/tasks/active-tasks.md'
$taskTrackerPath = Join-Path $rootPath 'docs/tasks/task-tracker.md'

$ticketFiles = @(Get-ChildItem -LiteralPath $ticketPath -File -Filter '*.md' | Sort-Object FullName)
$auditFiles = @(Get-ChildItem -LiteralPath $auditPath -File -Filter '*.md' | Sort-Object FullName)
$handoffFiles = @(Get-ChildItem -LiteralPath $handoffPath -File -Filter '*.md' | Sort-Object FullName)
$ticketRecords = @($ticketFiles | ForEach-Object { Get-FrontMatterRecord -Path $_.FullName })
$allTrackers = @(
  (Get-TrackerRows -Path $activeTrackerPath)
  (Get-TrackerRows -Path $taskTrackerPath)
)
$trackedAtFixedPoint = @(Get-TrackedFilesAtRevision -Revision $FixedPoint)
$recoveryInputs = @(Get-RecoveryInputs)

$duplicateKeys = @($ticketRecords | Where-Object { $_.DuplicateKeys.Count -gt 0 } | ForEach-Object {
    [pscustomobject]@{ Path = Get-RelativePath -BasePath $rootPath -Path $_.Path; Keys = ($_.DuplicateKeys -join ', ') }
  })
$duplicateIds = @($ticketRecords | Where-Object { $_.Fields.Contains('id') } | Group-Object { $_.Fields['id'] } | Where-Object { $_.Count -gt 1 } | ForEach-Object {
    [pscustomobject]@{
      Id = $_.Name
      Files = @($_.Group | ForEach-Object { Get-RelativePath -BasePath $rootPath -Path $_.Path })
    }
  })
$trackerGroups = @($allTrackers | Group-Object { "$($_.Path)|$($_.Id)" })
$duplicateTrackerRows = @($trackerGroups | Where-Object { $_.Count -gt 1 } | ForEach-Object {
    [pscustomobject]@{ Id = $_.Name; Rows = @($_.Group | ForEach-Object { "$($_.Path): $($_.Status): $($_.Title)" }) }
  })

$ticketIds = @($ticketRecords | Where-Object { $_.Fields.Contains('id') } | ForEach-Object { $_.Fields['id'] } | Select-Object -Unique)
$activeIds = @($allTrackers | Where-Object { $_.Path -like 'docs/tasks/active-tasks.md' } | ForEach-Object { $_.Id } | Select-Object -Unique)
$taskTrackerIds = @($allTrackers | Where-Object { $_.Path -like 'docs/tasks/task-tracker.md' } | ForEach-Object { $_.Id } | Select-Object -Unique)
$ticketMissingFromActive = @($ticketIds | Where-Object { $_ -notin $activeIds })
$ticketMissingFromTaskTracker = @($ticketIds | Where-Object { $_ -notin $taskTrackerIds })
$activeMissingTicket = @($activeIds | Where-Object { $_ -notin $ticketIds })
$taskTrackerMissingTicket = @($taskTrackerIds | Where-Object { $_ -notin $ticketIds })

$statusMismatches = New-Object System.Collections.Generic.List[object]
foreach ($record in $ticketRecords) {
  if (-not $record.Fields.Contains('id') -or -not $record.Fields.Contains('status')) {
    continue
  }

  foreach ($tracker in @($allTrackers | Where-Object { $_.Id -eq $record.Fields['id'] })) {
    if ($tracker.Status -ne $record.Fields['status']) {
      $statusMismatches.Add([pscustomobject]@{
        Id = $record.Fields['id']
        Ticket = Get-RelativePath -BasePath $rootPath -Path $record.Path
        TicketStatus = $record.Fields['status']
        Tracker = $tracker.Path
        TrackerStatus = $tracker.Status
      })
    }
  }
}

$archivedReferences = @(
  Get-ChildItem -LiteralPath (Join-Path $rootPath 'docs') -Recurse -File -Filter '*.md' |
    Where-Object { $_.FullName -notmatch '[\\/]archive[\\/]' } |
    Where-Object { $_.Name -notin @('archive-manifest.md', 'documentation-corpus-inventory.md', '2026-08-10-icw-081-documentation-archive-handoff.md', 'ICW-081-audit-ticket-corpus-reconciliation.md', 'infinitecanvaswpf-icw-strategic-complexity-audit-26-08-10-23-26-34.md') } |
    Select-String -Pattern 'docs/(audits|tasks/tickets)/archive/' |
    ForEach-Object { "$((Get-RelativePath -BasePath $rootPath -Path $_.Path)): $($_.Line.Trim())" }
)

$manifest = [ordered]@{
  fixedPoint = $FixedPoint
  generatedUtc = [DateTime]::UtcNow.ToString('o')
  counts = [ordered]@{
    fixedPointMarkdown = $trackedAtFixedPoint.Count
    fixedPointAudits = @($trackedAtFixedPoint | Where-Object { $_ -like 'docs/audits/*.md' }).Count
    fixedPointTickets = @($trackedAtFixedPoint | Where-Object { $_ -like 'docs/tasks/tickets/*.md' }).Count
    fixedPointHandoffs = @($trackedAtFixedPoint | Where-Object { $_ -like 'docs/handoffs/*.md' }).Count
    currentAudits = $auditFiles.Count
    currentTickets = $ticketFiles.Count
    currentHandoffs = $handoffFiles.Count
    recoveryInputs = $recoveryInputs.Count
  }
  duplicateKeys = $duplicateKeys
  duplicateIds = $duplicateIds
  duplicateTrackerRows = $duplicateTrackerRows
  ticketMissingFromActive = $ticketMissingFromActive
  ticketMissingFromTaskTracker = $ticketMissingFromTaskTracker
  activeMissingTicket = $activeMissingTicket
  taskTrackerMissingTicket = $taskTrackerMissingTicket
  statusMismatches = $statusMismatches
  activeArchivedReferences = $archivedReferences
  recoveryInputs = $recoveryInputs
}

New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$jsonPath = Join-Path $outputPath 'documentation-corpus-inventory.json'
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $jsonPath -Encoding utf8

$markdown = New-Object System.Collections.Generic.List[string]
$markdown.Add('# ICW-081 Documentation Corpus Inventory')
$markdown.Add('')
$markdown.Add("Fixed point: $FixedPoint")
$markdown.Add("Generated UTC: $($manifest.generatedUtc)")
$markdown.Add('')
$markdown.Add('## Counts')
$markdown.Add('')
$markdown.Add((Get-CountLine -Label 'Fixed-point markdown files' -Count $manifest.counts.fixedPointMarkdown))
$markdown.Add((Get-CountLine -Label 'Fixed-point audit files' -Count $manifest.counts.fixedPointAudits))
$markdown.Add((Get-CountLine -Label 'Fixed-point ticket files' -Count $manifest.counts.fixedPointTickets))
$markdown.Add((Get-CountLine -Label 'Fixed-point handoff files' -Count $manifest.counts.fixedPointHandoffs))
$markdown.Add((Get-CountLine -Label 'Current audit files' -Count $manifest.counts.currentAudits))
$markdown.Add((Get-CountLine -Label 'Current ticket files' -Count $manifest.counts.currentTickets))
$markdown.Add((Get-CountLine -Label 'Current handoff files' -Count $manifest.counts.currentHandoffs))
$markdown.Add((Get-CountLine -Label 'Recovery inputs' -Count $manifest.counts.recoveryInputs))
$markdown.Add('')
$markdown.Add('## Findings')
$markdown.Add('')
$markdown.Add("- Duplicate frontmatter key files: $($duplicateKeys.Count)")
$markdown.Add("- Duplicate ticket identities: $($duplicateIds.Count)")
$markdown.Add("- Duplicate tracker identities: $($duplicateTrackerRows.Count)")
$markdown.Add("- Ticket IDs missing from active-tasks.md: $($ticketMissingFromActive.Count)")
$markdown.Add("- Ticket IDs missing from task-tracker.md: $($ticketMissingFromTaskTracker.Count)")
$markdown.Add("- Active tracker IDs without ticket files: $($activeMissingTicket.Count)")
$markdown.Add("- Task tracker IDs without ticket files: $($taskTrackerMissingTicket.Count)")
$markdown.Add("- Ticket and tracker status mismatches: $($statusMismatches.Count)")
$markdown.Add("- Active references to archived paths: $($archivedReferences.Count)")
$markdown.Add('')
$markdown.Add('## Recovery Inputs')
$markdown.Add('')
if ($recoveryInputs.Count -eq 0) {
  $markdown.Add('- None.')
}
else {
  foreach ($input in $recoveryInputs) {
    $markdown.Add("- $($input.Path), supplied date: $($input.SuppliedDate), status: $($input.ReviewStatus)")
  }
}
$markdown.Add('')
$markdown.Add('The JSON file contains the complete machine-readable inventory.')
$markdownPath = Join-Path $outputPath 'documentation-corpus-inventory.md'
$markdown | Set-Content -LiteralPath $markdownPath -Encoding utf8

Write-Host "Inventory written to $jsonPath and $markdownPath"
Write-Host "Fixed point: $FixedPoint"
Write-Host "Counts: fixed-point audits=$($manifest.counts.fixedPointAudits), tickets=$($manifest.counts.fixedPointTickets), handoffs=$($manifest.counts.fixedPointHandoffs); current audits=$($manifest.counts.currentAudits), tickets=$($manifest.counts.currentTickets), handoffs=$($manifest.counts.currentHandoffs); recovery inputs=$($manifest.counts.recoveryInputs)"
Write-Host "Findings: duplicate IDs=$($duplicateIds.Count), duplicate keys=$($duplicateKeys.Count), tracker duplicates=$($duplicateTrackerRows.Count), status mismatches=$($statusMismatches.Count), active archived references=$($archivedReferences.Count)"