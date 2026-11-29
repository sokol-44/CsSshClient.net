# PSScriptAnalyzer settings for first-party PowerShell tooling (0.1.30).
# Source spec: docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md
# Deliberately NO blind -Fix: findings are triaged, suppressed only with a
# documented reason, or fixed by hand with a why-comment at the changed site.
@{
    # ParseError is always fatal and is reported by the analyzer independently.
    Severity = @('Error', 'Warning')

    # Intentional patterns: suppress with reasons, never by rewriting the code.
    ExcludeRules = @(
        # dev.ps1 / dev-lib print plain PASS/FAIL and agent-facing text on
        # stdout/stderr by contract; Write-Output alone cannot target stderr.
        'PSAvoidUsingWriteHost'

        # .gitattributes enforces UTF-8 without BOM plus CRLF for first-party
        # text; a BOM would break byte-exact fixtures and hook normalization.
        'PSUseBOMForUnicodeEncodedFile'
    )

    # PSAvoidAssignmentToAutomaticVariable is NOT suppressed — reviewed per site.
    # 0.1.30 triage (each is a local child-process argv alias, never $args input):
    #   tools/dev-lib/analyze.ps1:24          $args = @('-Mode', ...)
    #   tools/dev-lib/format.ps1:8            $args = @('-Severity', ...)
    #   tools/dev-lib/fuzz.ps1:35             $args = @(...)
    #   tools/dev-lib/profile.ps1:23          $args = @(...)
    #   tools/dev-lib/publish.ps1:12-13       $args = @(...), $args += ...
    #   tools/dev-lib/test.ps1:137-138        $args = @('test', ...), $args += ...
    # Each site gets a why-comment during T3; the automatic variable is used only
    # as an argument vector for a child process, so assignment is by design.
}
