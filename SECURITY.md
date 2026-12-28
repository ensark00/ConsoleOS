# Security Policy

## Reporting a Vulnerability

If you discover a security issue in ConsoleOS (such as unsafe shortcut/command handling, privilege escalation, or local profile PIN handling issues), please **do not** open a public GitHub issue with exploit details.

Instead, report it privately through GitHub Security Advisories ("Report a vulnerability" in the Security tab) with:
- Steps to reproduce
- Affected version and Windows OS version
- Potential impact

## Security Boundaries of ConsoleOS

- ConsoleOS runs strictly at standard user privilege (`asInvoker`) and does not replace the Windows shell or alter UAC / Secure Desktop protections.
- Optional Profile PINs use PBKDF2-HMAC-SHA256 with per-profile random 16-byte salts to guard ConsoleOS profile switching; they do **not** replace Windows account authentication or BitLocker/OS security.
