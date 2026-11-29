# 0.1.11 Plan - SFTP + port forwarding + ProxyJump

Source spec: `docs/project-prompts/0.1.11-add-sftp-forwarding-proxyjump.md`.
Pragmatic scope: architecture exclusion amendment + CLI spec parsing (-L/-R/-D/-g/-J/-o ProxyJump) +
forward-spec parser. Full SFTP panel UI, forwarding execution, and nested ProxyJump transport
deferred (SSH.NET has no native ProxyJump; transport forking out of scope) -> documented gaps.

## Tasks
- T1 Architecture docs amendment.
- T2 CLI forward/proxyjump parsing + tests.
- T3 Forward-spec parser.
- T4 Verification.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.