# Security policy

[Português](SECURITY.md) | **English**

PocketKey sends keystrokes to the active Windows window. A flaw in it could let someone type on another person's PC, so security reports are handled with priority.

## Supported versions

| Version | Receives fixes |
| --- | --- |
| 0.8.x | Yes |
| Earlier than 0.8 | No. Update from the **Updates** menu |

## How to report

Do not open a public issue. Use GitHub's [private vulnerability reporting](https://github.com/wasdtech/PocketKey/security/advisories/new), which only the maintainers can see.

If possible, include:

- the PocketKey versions on Windows and on Android;
- the steps to reproduce and what an attacker can do;
- whether the attacker needs to be on the same network, see the QR code, or have physical access to one of the devices.

Reports get a reply as soon as possible. After the fix, the new version is published in [Releases](https://github.com/wasdtech/PocketKey/releases) and the security advisory is disclosed, crediting the reporter if they wish.

## What matters most

- Typing on the PC without completing pairing, or after the phone was removed.
- Reading or changing text in transit on the local network.
- Reusing an expired, cancelled or already used QR code.
- Making the app install an update package that was not signed by the project.

## Known limitations

These points are documented in the [threat model](docs/modelo-ameacas.md) (Portuguese) and do not need to be reported:

- The Windows installer has no Authenticode signature. The `.twupdate` packages are signed and verified by the app.
- Text goes to whichever window is active on the PC when it is sent.
- Anyone who sees the QR code on screen can start a pairing, which still depends on confirming the code on the PC.
