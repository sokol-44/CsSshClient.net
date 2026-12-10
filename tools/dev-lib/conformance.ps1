# Dev command module 'conformance' (0.1.30). Wraps the local xterm-escape-sequence runner.
# 0.2.0: terminal engine moved to standalone XtermSharp.Net repo; conformance runs there.
. (Join-Path $PSScriptRoot '_common.ps1')

function Invoke-DevConformance {
    $rawLevel = Get-DevRawLevel
    if ($rawLevel -eq 'list') {
        # Read-only: do not build or execute the runner.
        $info = Get-DevRegisteredCommand 'conformance'
        $desc = ($info.description -split '\.')[0]
        Write-Output "CMD conformance $desc"
        Write-Output 'OPTION --list (switch) | show command info and fixture availability'
        Write-Output "NOTE terminal conformance moved to src/XtermSharp.Net (0.2.0); run there."
        exit 0
    }

    [Console]::Error.WriteLine("ERROR terminal conformance moved to src/XtermSharp.Net (0.2.0); run tools/dev.ps1 conformance in that repo.")
    [Console]::Error.WriteLine('Help: pwsh -NoProfile -File tools/dev.ps1 conformance help')
    exit 2
}
