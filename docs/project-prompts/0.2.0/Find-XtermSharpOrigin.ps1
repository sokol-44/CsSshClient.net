[CmdletBinding()]
param(
    [string]$LocalCommit = '14f33d3',
    [string]$LocalSubdir = 'src/LightSshClient.Terminal/XtermEngine',
    [string]$UpstreamUrl = 'https://github.com/migueldeicaza/XtermSharp.git',
    [string]$UpstreamSubdir = 'XtermSharp',
    [string]$ClaimedPin = '1bed529cd20748ef9da43753e8dd553f65fc5582',
    [string]$MirrorDir = (Join-Path ([System.IO.Path]::GetTempPath()) 'xtermsharp-upstream-mirror.git'),
    [switch]$ReuseMirror
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# --- Low-level Git & Byte Helpers (immune to PowerShell pipeline encoding/CRLF) ---

function Invoke-GitBytes {
    param(
        [Parameter(Mandatory)][string[]]$Arguments,
        [string]$WorkingDirectory = (Get-Location).Path,
        [switch]$AllowFailure
    )

    $psi = [System.Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = 'git'
    $psi.WorkingDirectory = $WorkingDirectory
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true

    # Escape arguments safely for ProcessStartInfo.Arguments
    $escaped = foreach ($arg in $Arguments) {
        if ($arg -match '[\s"`]' -or $arg -eq '') {
            '"' + ($arg -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
        } else {
            $arg
        }
    }
    $psi.Arguments = $escaped -join ' '

    $proc = [System.Diagnostics.Process]::new()
    $proc.StartInfo = $psi
    [void]$proc.Start()

    $stdoutMs = [System.IO.MemoryStream]::new()
    $stderrTask = $proc.StandardError.ReadToEndAsync()
    $proc.StandardOutput.BaseStream.CopyTo($stdoutMs)
    $proc.WaitForExit()
    $stderrText = $stderrTask.GetAwaiter().GetResult()

    if (-not $AllowFailure -and $proc.ExitCode -ne 0) {
        throw "git $($psi.Arguments) failed (exit $($proc.ExitCode)): $stderrText"
    }

    return [pscustomobject]@{
        ExitCode = $proc.ExitCode
        Bytes    = $stdoutMs.ToArray()
        Stderr   = $stderrText
    }
}

function Invoke-GitText {
    param(
        [Parameter(Mandatory)][string[]]$Arguments,
        [string]$WorkingDirectory = (Get-Location).Path,
        [switch]$AllowFailure
    )
    $res = Invoke-GitBytes -Arguments $Arguments -WorkingDirectory $WorkingDirectory -AllowFailure:$AllowFailure
    $text = [System.Text.Encoding]::UTF8.GetString($res.Bytes)
    return [pscustomobject]@{
        ExitCode = $res.ExitCode
        Text     = $text
        Stderr   = $res.Stderr
    }
}

function Get-NormalizedLfBytes {
    param([byte[]]$Bytes)

    $start = 0
    # Strip UTF-8 BOM (EF BB BF) if present
    if ($Bytes.Length -ge 3 -and $Bytes[0] -eq 0xEF -and $Bytes[1] -eq 0xBB -and $Bytes[2] -eq 0xBF) {
        $start = 3
    }

    $out = [System.IO.MemoryStream]::new($Bytes.Length)
    for ($i = $start; $i -lt $Bytes.Length; $i++) {
        $b = $Bytes[$i]
        if ($b -eq 0x0D -and ($i + 1) -lt $Bytes.Length -and $Bytes[$i + 1] -eq 0x0A) {
            continue
        }
        $out.WriteByte($b)
    }
    return $out.ToArray()
}

function Get-GitBlobSha1 {
    param([byte[]]$Bytes)

    $header = [System.Text.Encoding]::ASCII.GetBytes("blob $($Bytes.Length)`0")
    $sha1 = [System.Security.Cryptography.SHA1]::Create()
    try {
        [void]$sha1.TransformBlock($header, 0, $header.Length, $null, 0)
        [void]$sha1.TransformFinalBlock($Bytes, 0, $Bytes.Length)
        return ([System.BitConverter]::ToString($sha1.Hash) -replace '-', '').ToLowerInvariant()
    } finally {
        $sha1.Dispose()
    }
}

function Parse-LsTreeZero {
    param(
        [byte[]]$RawBytes,
        [string]$StripPrefix
    )

    $entries = [System.Collections.Generic.List[object]]::new()
    if ($RawBytes.Length -eq 0) { return $entries }

    $text = [System.Text.Encoding]::UTF8.GetString($RawBytes)
    $records = $text -split "`0"
    $prefixWithSlash = if ($StripPrefix) { $StripPrefix.TrimEnd('/') + '/' } else { '' }

    foreach ($rec in $records) {
        if ([string]::IsNullOrEmpty($rec)) { continue }
        $tabIdx = $rec.IndexOf("`t")
        if ($tabIdx -lt 0) { continue }

        $metaParts = $rec.Substring(0, $tabIdx).Split(' ')
        $fullPath = $rec.Substring($tabIdx + 1)
        $relPath = if ($prefixWithSlash -and $fullPath.StartsWith($prefixWithSlash)) {
            $fullPath.Substring($prefixWithSlash.Length)
        } else {
            $fullPath
        }

        $entries.Add([pscustomobject]@{
            Mode     = $metaParts[0]
            Type     = $metaParts[1]
            BlobSha  = $metaParts[2]
            FullPath = $fullPath
            RelPath  = $relPath
            FileName = [System.IO.Path]::GetFileName($relPath)
        })
    }
    return $entries
}

# --- Step 1: Extract Local Vendored Blobs & Compute Normalized Hashes ---

Write-Host "[1/4] Extracting vendored blobs at local commit $LocalCommit ($LocalSubdir/)..." -ForegroundColor Cyan

$localCheck = Invoke-GitText -Arguments @('rev-parse', '--verify', "$LocalCommit^{commit}") -AllowFailure
if ($localCheck.ExitCode -ne 0) {
    throw "Local commit '$LocalCommit' not found in current repository: $(Get-Location)"
}
$resolvedLocalCommit = $localCheck.Text.Trim()

$localTreeRes = Invoke-GitBytes -Arguments @('ls-tree', '-r', '-z', $resolvedLocalCommit, '--', "$($LocalSubdir.TrimEnd('/'))/")
$localEntries = Parse-LsTreeZero -RawBytes $localTreeRes.Bytes -StripPrefix $LocalSubdir

if ($localEntries.Count -eq 0) {
    throw "No files found at '$LocalSubdir/' in commit $resolvedLocalCommit."
}

$localFiles = [System.Collections.Generic.List[object]]::new()
foreach ($entry in ($localEntries | Sort-Object RelPath)) {
    $blobRes = Invoke-GitBytes -Arguments @('cat-file', 'blob', $entry.BlobSha)
    $rawBytes = $blobRes.Bytes
    $normBytes = Get-NormalizedLfBytes -Bytes $rawBytes
    $normSha = Get-GitBlobSha1 -Bytes $normBytes

    $hasBom = ($rawBytes.Length -ge 3 -and $rawBytes[0] -eq 0xEF -and $rawBytes[1] -eq 0xBB -and $rawBytes[2] -eq 0xBF)
    $hasCrlf = ($normBytes.Length -ne ($rawBytes.Length - $(if ($hasBom) { 3 } else { 0 })))

    $localFiles.Add([pscustomobject]@{
        RelPath  = $entry.RelPath
        FileName = $entry.FileName
        RawSha   = $entry.BlobSha
        NormSha  = $normSha
        HasBom   = $hasBom
        HasCrlf  = $hasCrlf
    })
}

Write-Host "      Found $($localFiles.Count) local files ($(($localFiles | Where-Object { $_.HasCrlf -or $_.HasBom }).Count) with CRLF/BOM)."

# --- Step 2: Clone / Update Full Upstream Mirror (Branches + Tags + PRs) ---

Write-Host "[2/4] Preparing upstream mirror at $MirrorDir..." -ForegroundColor Cyan

if ((Test-Path $MirrorDir) -and -not $ReuseMirror) {
    Remove-Item -Recurse -Force $MirrorDir
}

if (-not (Test-Path $MirrorDir)) {
    [void](Invoke-GitText -Arguments @('clone', '--mirror', '--quiet', $UpstreamUrl, $MirrorDir))
} else {
    [void](Invoke-GitText -Arguments @('remote', 'update', '--prune') -WorkingDirectory $MirrorDir)
}

# Fetch all GitHub PR head refs so unmerged PR commits are included in the DAG scan
[void](Invoke-GitText -Arguments @('fetch', '--quiet', 'origin', '+refs/pull/*/head:refs/remotes/origin/pr/*') -WorkingDirectory $MirrorDir -AllowFailure)

# Build commit -> ref names map for readable reporting
$refMap = @{}
$forEachRef = Invoke-GitText -Arguments @('for-each-ref', '--format=%(objectname)%09%(refname:short)') -WorkingDirectory $MirrorDir
foreach ($line in ($forEachRef.Text -split "`r?`n")) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $parts = $line -split "`t", 2
    if ($parts.Count -eq 2) {
        if (-not $refMap.ContainsKey($parts[0])) {
            $refMap[$parts[0]] = [System.Collections.Generic.List[string]]::new()
        }
        $refMap[$parts[0]].Add($parts[1])
    }
}

# --- Step 3: Reverse-Lookup Every Local Blob (Raw & Normalized) in Upstream ---

Write-Host "[3/4] Reverse-checking all raw and normalized blob SHAs across upstream history..." -ForegroundColor Cyan

$blobOriginCommits = @{}
foreach ($lf in $localFiles) {
    foreach ($candidateSha in @($lf.RawSha, $lf.NormSha) | Select-Object -Unique) {
        if ($blobOriginCommits.ContainsKey($candidateSha)) { continue }

        $existsRes = Invoke-GitText -Arguments @('cat-file', '-t', $candidateSha) -WorkingDirectory $MirrorDir -AllowFailure
        if ($existsRes.ExitCode -eq 0 -and $existsRes.Text.Trim() -eq 'blob') {
            $logRes = Invoke-GitText -Arguments @('log', '--all', '--format=%H|%ci|%s', "--find-object=$candidateSha") -WorkingDirectory $MirrorDir
            $commitsList = [System.Collections.Generic.List[string]]::new()
            foreach ($l in ($logRes.Text -split "`r?`n")) {
                if (-not [string]::IsNullOrWhiteSpace($l)) { $commitsList.Add($l.Trim()) }
            }
            $blobOriginCommits[$candidateSha] = $commitsList
        } else {
            $blobOriginCommits[$candidateSha] = $null
        }
    }
}

# --- Step 4: Score All Relevant Upstream Commits ---

Write-Host "[4/4] Scoring upstream commits touching $UpstreamSubdir/..." -ForegroundColor Cyan

$revListRes = Invoke-GitText -Arguments @('rev-list', '--all', '--', "$($UpstreamSubdir.TrimEnd('/'))/") -WorkingDirectory $MirrorDir
$candidateCommits = [System.Collections.Generic.HashSet[string]]::new()
foreach ($c in ($revListRes.Text -split "`r?`n")) {
    if (-not [string]::IsNullOrWhiteSpace($c)) { [void]$candidateCommits.Add($c.Trim()) }
}

$pinExists = $false
if ($ClaimedPin) {
    $pinCheck = Invoke-GitText -Arguments @('rev-parse', '--verify', "$ClaimedPin^{commit}") -WorkingDirectory $MirrorDir -AllowFailure
    if ($pinCheck.ExitCode -eq 0) {
        $ClaimedPin = $pinCheck.Text.Trim()
        [void]$candidateCommits.Add($ClaimedPin)
        $pinExists = $true
    }
}

$scoredCommits = [System.Collections.Generic.List[object]]::new()
$pinReport = $null

foreach ($commit in $candidateCommits) {
    $upTreeRes = Invoke-GitBytes -Arguments @('ls-tree', '-r', '-z', $commit, '--', "$($UpstreamSubdir.TrimEnd('/'))/") -WorkingDirectory $MirrorDir
    $upEntries = Parse-LsTreeZero -RawBytes $upTreeRes.Bytes -StripPrefix $UpstreamSubdir

    $byRelPath = @{}
    $byFileName = @{}
    foreach ($ue in $upEntries) {
        $byRelPath[$ue.RelPath] = $ue
        if (-not $byFileName.ContainsKey($ue.FileName)) {
            $byFileName[$ue.FileName] = [System.Collections.Generic.List[object]]::new()
        }
        $byFileName[$ue.FileName].Add($ue)
    }

    $exactRaw = 0
    $exactNorm = 0
    $anyPathRaw = 0
    $anyPathNorm = 0
    $fileDetails = [System.Collections.Generic.List[object]]::new()

    foreach ($lf in $localFiles) {
        $status = 'DIFF'
        $matchedUpPath = '-'
        $matchedUpSha = '-'

        if ($byRelPath.ContainsKey($lf.RelPath)) {
            $ue = $byRelPath[$lf.RelPath]
            $matchedUpPath = $ue.RelPath
            $matchedUpSha = $ue.BlobSha

            if ($ue.BlobSha -eq $lf.RawSha) {
                $exactRaw++; $exactNorm++; $anyPathRaw++; $anyPathNorm++
                $status = 'EXACT'
            } elseif ($ue.BlobSha -eq $lf.NormSha) {
                $exactNorm++; $anyPathNorm++
                $status = 'NORM_LF_BOM'
            }
        } elseif ($byFileName.ContainsKey($lf.FileName)) {
            $candidates = $byFileName[$lf.FileName]
            $rawHit = $candidates | Where-Object { $_.BlobSha -eq $lf.RawSha } | Select-Object -First 1
            $normHit = $candidates | Where-Object { $_.BlobSha -eq $lf.NormSha } | Select-Object -First 1

            if ($rawHit) {
                $anyPathRaw++; $anyPathNorm++
                $matchedUpPath = $rawHit.RelPath
                $matchedUpSha = $rawHit.BlobSha
                $status = 'MOVED_EXACT'
            } elseif ($normHit) {
                $anyPathNorm++
                $matchedUpPath = $normHit.RelPath
                $matchedUpSha = $normHit.BlobSha
                $status = 'MOVED_NORM'
            } else {
                $matchedUpPath = $candidates[0].RelPath
                $matchedUpSha = $candidates[0].BlobSha
                $status = 'MOVED_DIFF'
            }
        } else {
            $status = 'MISSING'
        }

        $fileDetails.Add([pscustomobject]@{
            LocalRelPath  = $lf.RelPath
            LocalRawSha   = $lf.RawSha
            LocalNormSha  = $lf.NormSha
            HasBomOrCrlf  = ($lf.HasBom -or $lf.HasCrlf)
            UpstreamPath  = $matchedUpPath
            UpstreamSha   = $matchedUpSha
            Status        = $status
        })
    }

    $metaRes = Invoke-GitText -Arguments @('show', '-s', '--format=%ct%x09%ci%x09%s', $commit) -WorkingDirectory $MirrorDir
    $metaParts = $metaRes.Text.Trim() -split "`t", 3
    $refs = if ($refMap.ContainsKey($commit)) { ($refMap[$commit] -join ', ') } else { '' }

    $record = [pscustomobject]@{
        Commit       = $commit
        Timestamp    = [long]$metaParts[0]
        Date         = $metaParts[1]
        Subject      = $metaParts[2]
        Refs         = $refs
        ExactRaw     = $exactRaw
        ExactNorm    = $exactNorm
        AnyPathRaw   = $anyPathRaw
        AnyPathNorm  = $anyPathNorm
        TotalFiles   = $localFiles.Count
        FileDetails  = $fileDetails
    }

    if ($pinExists -and $commit -eq $ClaimedPin) {
        $pinReport = $record
    }
    $scoredCommits.Add($record)
}

$ranked = $scoredCommits | Sort-Object `
    @{ Expression = 'AnyPathNorm'; Descending = $true }, `
    @{ Expression = 'ExactNorm';   Descending = $true }, `
    @{ Expression = 'AnyPathRaw';  Descending = $true }, `
    @{ Expression = 'ExactRaw';    Descending = $true }, `
    @{ Expression = 'Timestamp';   Descending = $false }

$best = $ranked | Select-Object -First 1

# --- Print Exact Match Report ---

Write-Host "`n================================================================================" -ForegroundColor Green
Write-Host " XTERMSHARP VENDORING PROVENANCE REPORT" -ForegroundColor Green
Write-Host "================================================================================" -ForegroundColor Green
Write-Host "Local Commit : $resolvedLocalCommit ($LocalSubdir/)"
Write-Host "Total Files  : $($localFiles.Count)"
Write-Host "Scanned DAG  : $($candidateCommits.Count) commits touching $UpstreamSubdir/ across branches, tags & PRs"

if ($pinReport) {
    Write-Host "`n--- Claimed Upstream Pin ($ClaimedPin) ---" -ForegroundColor Yellow
    Write-Host ("Date/Subject : {0} | {1}" -f $pinReport.Date, $pinReport.Subject)
    Write-Host ("Exact Path   : {0}/{1} raw | {2}/{1} normalized (LF/no-BOM)" -f $pinReport.ExactRaw, $pinReport.TotalFiles, $pinReport.ExactNorm)
    Write-Host ("Any Subpath  : {0}/{1} raw | {2}/{1} normalized (LF/no-BOM)" -f $pinReport.AnyPathRaw, $pinReport.TotalFiles, $pinReport.AnyPathNorm)
}

Write-Host "`n--- Top 10 Candidate Upstream Commits ---" -ForegroundColor Yellow
$ranked | Select-Object -First 10 | ForEach-Object {
    $refTag = if ($_.Refs) { " [$($_.Refs)]" } else { '' }
    Write-Host ("{0}  ExactRaw={1,2}/{5}  ExactNorm={2,2}/{5}  AnyPathNorm={3,2}/{5}  {4}{6}" -f `
        $_.Commit.Substring(0, 12), $_.ExactRaw, $_.ExactNorm, $_.AnyPathNorm, $_.Date.Substring(0, 10), $_.TotalFiles, $refTag)
    Write-Host ("              {0}" -f $_.Subject)
}

Write-Host "`n--- Per-File Forensic Breakdown (Best Match: $($best.Commit.Substring(0, 12))) ---" -ForegroundColor Yellow
foreach ($fd in $best.FileDetails) {
    $eolFlag = if ($fd.HasBomOrCrlf) { ' [CRLF/BOM]' } else { '' }
    $color = switch ($fd.Status) {
        'EXACT'       { 'Gray' }
        'NORM_LF_BOM' { 'Cyan' }
        'MOVED_EXACT' { 'Cyan' }
        'MOVED_NORM'  { 'Cyan' }
        default       { 'Red' }
    }

    Write-Host ("[{0,-11}] {1}{2}" -f $fd.Status, $fd.LocalRelPath, $eolFlag) -ForegroundColor $color
    if ($fd.Status -ne 'EXACT') {
        Write-Host ("    Local Raw : {0} | Local Norm(LF): {1}" -f $fd.LocalRawSha, $fd.LocalNormSha)
        Write-Host ("    Best Tree : {0} ({1})" -f $fd.UpstreamSha, $fd.UpstreamPath)

        # Check if raw or normalized blob exists anywhere else in upstream history
        $rawHits = $blobOriginCommits[$fd.LocalRawSha]
        $normHits = $blobOriginCommits[$fd.LocalNormSha]
        if ($rawHits) {
            Write-Host ("    Upstream Raw Blob Seen In : {0}" -f ($rawHits[0])) -ForegroundColor Magenta
        } elseif ($normHits) {
            Write-Host ("    Upstream Norm Blob Seen In: {0}" -f ($normHits[0])) -ForegroundColor Magenta
        } else {
            Write-Host "    Upstream Object Lookup    : NOT FOUND in any upstream branch, tag, or PR (local edit or external fork)" -ForegroundColor DarkYellow
        }
    }
}

Write-Host "`n--- Provenance Verdict ---" -ForegroundColor Green
if ($best.ExactRaw -eq $best.TotalFiles) {
    Write-Host "EXACT 100% MATCH: $($best.Commit) matches all $($best.TotalFiles) blobs byte-for-byte."
} elseif ($best.ExactNorm -eq $best.TotalFiles) {
    Write-Host "EXACT NORMALIZED MATCH: $($best.Commit) matches all $($best.TotalFiles) files after LF/BOM normalization."
} elseif ($best.AnyPathNorm -eq $best.TotalFiles) {
    Write-Host "EXACT CONTENT MATCH WITH SUBDIRECTORY DIFFERENCES: $($best.Commit) matches all $($best.TotalFiles) files (check [MOVED_*] paths above for --path-rename)."
} else {
    $unmatched = ($best.FileDetails | Where-Object { $_.Status -in @('DIFF', 'MOVED_DIFF', 'MISSING') }).Count
    Write-Host "PARTIAL MATCH ($($best.AnyPathNorm)/$($best.TotalFiles) at $($best.Commit.Substring(0, 12))): $unmatched file(s) diverge."
    Write-Host "Review the 'Upstream Object Lookup' lines above to see whether those $unmatched file(s) came from another upstream commit/PR (mixed vendoring) or was edited locally in $LocalCommit."
}
