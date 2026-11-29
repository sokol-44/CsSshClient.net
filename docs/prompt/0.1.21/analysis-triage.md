# 0.1.21 Roslynator triage - Core/Ssh/Desktop

Source: `tools/analyze.ps1 -Mode Triage -Projects 'LightSshClient.Core,LightSshClient.Ssh,LightSshClient.Desktop'`
Command: `%USERPROFILE%\.dotnet\tools\roslynator.exe analyze LightSshClient.slnx --severity-level hidden --file-log tools/.analysis/analyze-20261124-204437-Triage.log --file-log-verbosity normal --verbosity minimal --projects LightSshClient.Core LightSshClient.Ssh LightSshClient.Desktop`
Severity level: hidden (triage also reports rules configured silent/none).
CLI reported 131 diagnostics: 96 RCS + 5 CA (pre-existing) + 8 CS hidden. Only RCS is in scope for this increment.
After the four FIX edits: rerun (`tools/.analysis/analyze-20261124-204815-Triage.log`) reports 127 diagnostics = 92 RCS + 5 CA + 8 CS. RCS1069/RCS1235/RCS1238 are at zero; the remaining 92 are all DEFER entries below.
T5 gate enablement also surfaced `RCS1074` (redundant parameterless constructor in `SshNetLoggerAdapter.cs`) - a rule disabled by default, hence absent from hidden triage. FIXED by removing the constructor; build then reports 0 warnings/errors.

| Rule | Count | Disposition |
|---|---:|---|
| RCS1043 | 1 | DEFER - App is partial because Avalonia XAML generates the other part; removing partial breaks compilation. |
| RCS1069 | 1 | FIX - drop redundant case label; default covers Reject, no behavior change. |
| RCS1140 | 14 | DEFER - doc-comment exception tags; 14 info-only firings, doc edits only. |
| RCS1141 | 61 | DEFER - doc-comment param tags; 61 info-only firings, doc edits only (0.1.12 naming-flood precedent). |
| RCS1142 | 4 | DEFER - doc-comment typeparam tags; 4 info-only firings, doc edits only. |
| RCS1161 | 2 | DEFER - explicit enum values not required; implicit values may be part of persisted/serialized contracts. |
| RCS1181 | 9 | DEFER - convert comments to XML docs; 9 info-only firings, doc edits only. |
| RCS1194 | 1 | DEFER - adding standard exception constructors changes public API surface. |
| RCS1235 | 1 | FIX - AddRange on the existing list; semantically identical to the loop. |
| RCS1238 | 2 | FIX - rewrite nested ternary as explicit branches; semantically identical. |

## Firing locations (all 96)

### RCS1043 - 1

- App.axaml.cs:18

### RCS1069 - 1

- KnownHostsVerifier.cs:110

### RCS1140 - 14

- Agent\AgentConnection.cs:113
- Agent\AgentConnection.cs:133
- Agent\AgentConnection.cs:156
- Agent\AgentConnection.cs:165
- Agent\AgentConnection.cs:184
- Agent\SshAgentClient.cs:111
- Agent\SshAgentClient.cs:117
- Agent\SshAgentClient.cs:186
- Agent\SshAgentClient.cs:190
- Agent\SshAgentClient.cs:288
- Agent\SshAgentClient.cs:303
- PromptPasswordAuthenticationMethod.cs:58
- SshNetSession.cs:267
- SshNetSession.cs:417

### RCS1141 - 61

- Agent\AgentConnection.cs:173
- Agent\AgentPrivateKeySource.cs:76
- Agent\AgentPrivateKeySource.cs:90
- Agent\SshAgentClient.cs:23
- Agent\SshAgentClient.cs:231
- Agent\SshAgentClient.cs:234
- Agent\SshAgentClient.cs:242
- Agent\SshAgentClient.cs:263
- Agent\SshAgentClient.cs:298
- CommandLine\CommandLineParser.cs:234
- CommandLine\CommandLineParser.cs:242
- CommandLine\CommandLineParser.cs:264
- KnownHostsVerifier.cs:9
- KnownHostsVerifier.cs:9
- KnownHostsVerifier.cs:116
- KnownHostsVerifier.cs:123
- KnownHostsVerifier.cs:145
- Services\DebugLog.cs:109
- Services\DiagnosticBundleService.cs:12
- Services\JsonSessionStorage.cs:99
- Services\JsonSessionStorage.cs:113
- Services\JsonSessionStorage.cs:140
- Services\JsonSessionStorage.cs:154
- Services\SessionExportService.cs:19
- Services\SessionExportService.cs:27
- SshNetLoggerAdapter.cs:33
- SshNetLoggerAdapter.cs:33
- SshNetLoggerAdapter.cs:79
- SshNetSession.cs:182
- SshNetSession.cs:318
- SshNetSession.cs:381
- SshNetSession.cs:422
- SshNetSession.cs:432
- SshNetSession.cs:439
- SshNetSession.cs:479
- SshNetSession.cs:525
- ViewModels\DiagnosticsViewModel.cs:80
- ViewModels\MainWindowViewModel.cs:90
- ViewModels\TerminalViewModel.cs:168
- ViewModels\TerminalViewModel.cs:201
- ViewModels\TerminalViewModel.cs:214
- ViewModels\TerminalViewModel.cs:288
- ViewModels\TerminalViewModel.cs:311
- ViewModels\TerminalViewModel.cs:323
- ViewModels\TerminalViewModel.cs:392
- Views\HostKeyDialog.axaml.cs:54
- Views\HostKeyDialog.axaml.cs:57
- Views\HostKeyDialog.axaml.cs:60
- Views\HostKeyDialog.axaml.cs:63
- Views\QuickConnectView.axaml.cs:25
- Views\QuickConnectView.axaml.cs:34
- Views\SecretPromptDialog.axaml.cs:43
- Views\SecretPromptDialog.axaml.cs:47
- Views\TerminalView.axaml.cs:38
- Views\TerminalView.axaml.cs:41
- Views\TerminalView.axaml.cs:44
- Views\TerminalView.axaml.cs:62
- Views\TerminalView.axaml.cs:91
- Views\TerminalView.axaml.cs:121
- Views\TerminalView.axaml.cs:191
- Views\TerminalView.axaml.cs:208

### RCS1142 - 4

- Services\JsonSessionStorage.cs:99
- Services\JsonSessionStorage.cs:113
- Services\JsonSessionStorage.cs:140
- Services\JsonSessionStorage.cs:154

### RCS1161 - 2

- Agent\AgentEndpoint.cs:4
- Models\HostKeyVerificationRequest.cs:28

### RCS1181 - 9

- Agent\SshAgentClient.cs:50
- Services\DebugLog.cs:18
- Services\JsonSessionStorage.cs:21
- Services\JsonSessionStorage.cs:30
- SshNetSession.cs:23
- SshNetSession.cs:24
- SshNetSession.cs:34
- SshNetSession.cs:36
- ViewModels\TerminalViewModel.cs:26

### RCS1194 - 1

- Agent\AgentConnection.cs:12

### RCS1235 - 1

- Services\SshConfigParser.cs:69

### RCS1238 - 2

- Models\SessionProfile.cs:51
- ViewModels\TerminalViewModel.cs:157

