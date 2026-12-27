# 0.2.35 - Plan - Security guardrails (dev-time bad-security-choice detection)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` Phase 3 security-hardening guardrails.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Outcome

- Completed (2026-12-27). Dev-time bad-security-choice guardrails integrated into `tools/dev.ps1 check-security` (DevSkim primary + Semgrep/Opengrep primary SAST; audit/gitleaks/osv secondary). Reviewed DevSkim false positives suppressed inline; gitleaks config added for known false positives. Build/tests/check-security PASS.
