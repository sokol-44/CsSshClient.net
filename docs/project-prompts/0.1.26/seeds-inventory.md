# 0.1.26 - Fuzz Seed Inventory

T3 deliverable: refresh `tools/fuzz-seeds/` to current post-0.1.5 shapes, byte-exact
(UTF-8 no-BOM for text seeds; `-text` in `.gitattributes` keeps byte-exact).

## Per-target

- terminal (Corpus: `tools/fuzz-corpus/terminal`)
  - plain: text + CRLF lines (26 B)
  - sgr-cursor: SGR 1;31m / ESC[0m / ESC[2J / ESC[H / CUP 10;20H / ESC[6n (35 B)
  - osc-dcs: OSC 0 title + DECRQM answerback + DECSTR CSI ?1;2c (57 B)
  - utf8-wide: wide chars + emoji + combining accent + CRLF (39 B)
  - osc-new: OSC 8 set/close, OSC 4/104 palette, OSC 10/11/12 fg/bg, SGR 38;2 + 48;5, RIS ESC c, DECSTR ESC[!p (161 B)

- cli (Corpus: `tools/fuzz-corpus/cli`)
  - basic: `-luser -p22 host.example` (26 B)
  - edge: `---l-ikey.ppk -oPort=65535 u@h` (34 B)
  - options: `-oIdentityAgent=none -oCiphers=aes256-ctr -vv user@host` (57 B)
  - options-keepalive: `-oKeepAlive=30 -oConnectTimeout=5 -oAnswerback=ab -oProxyJump=bastion -oCompression=zlib -oForwardAgent=yes user@host` (123 B)
  - unsupported-probes: `-A -b -f -g -L -N -R -s -T -t host` (34 B)

- json (Corpus: `tools/fuzz-corpus/json`)
  - empty-obj: `[{},null]` (9 B)
  - knownhosts: known_hosts entry shape (129 B)
  - profiles: sessions.json profile record (139 B)
  - profile-new-fields: post-0.1.5 SessionProfile fields incl. keepAliveInterval/connectTimeout/
    autoReconnect/allowOsc52Write/allowOsc52Read/answerback/proxyJump/compression/linkHandling (316 B)

- agent (Corpus: `tools/fuzz-corpus/agent`)
  - list-empty / list-one / sign-ok / sign-fail (binary wire-framed replies, 10/77/93/6 B)

- sshconfig (Corpus: `tools/fuzz-corpus/sshconfig`) - NEW in 0.1.26
  - host-block: `Host bastion*` + HostName/Port/User/IdentityFile/IdentityAgent/ForwardAgent
    (LF endings) (149 B)
  - crlf: same block, CRLF endings (156 B)
  - malformed-utf8: `Host bad\r\n` + invalid UTF-8 continuation (15 B)

## Inventory rules

- Seeds are libFuzzer `-seed_inputs=@FILE` corpus; each file = one input.
- New seeds since 0.1.26: options-keepalive, unsupported-probes, profile-new-fields,
  osc-new, sshconfig/{host-block,crlf,malformed-utf8}.
- Byte-exactness verified via hex dumps (BOM absent, LF-only text seeds, CRLF only for
  `sshconfig/crlf`, no trailing NUL for CLI argv-style seeds, trailing LF stripped for JSON).
- Corpus growth during campaigns lands in gitignored `tools/fuzz-corpus/<target>/`.
