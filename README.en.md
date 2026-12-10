# PocketKey

[Português](README.md) | **English**

Use your Android keyboard to type on Windows over your local network. The two devices pair with a QR code, the connection is encrypted with TLS, and nothing goes through outside servers.

![PocketKey on Windows and Android](docs/design/pocketkey-telas.png)

**Download the latest version:** [Windows (MSI)](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Windows.msi) · [Android (APK)](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Android.apk) · [All versions](https://github.com/wasdtech/PocketKey/releases)

## Features

- **Live typing.** What you write on the phone shows up in the active field on the PC, with the Android keyboard's corrections and suggestions.
- **Review before sending.** Write, paste or dictate a whole text and send it at once.
- **PC keys.** Arrows, Home, End, Tab, Esc, Delete, and shortcuts for copy, paste, cut, undo and redo.
- **Secure pairing.** A QR code that lasts five minutes and a four-digit code checked on both devices. Without a camera, you can paste the code instead.
- **One-tap reconnect.** The phone remembers the paired PC.
- **Signed updates.** Both apps check the signature of the packages published here before installing.
- **Eleven languages.** Portuguese (Brazil), English, Spanish, French, German, Simplified Chinese, Traditional Chinese, Hindi, Arabic (right to left), Russian and Japanese. Each app follows the system language and can be switched in **Language**.

## Requirements

| Windows | Android |
| --- | --- |
| Windows 10 or 11 with .NET Framework 4.8 | Android 6 or later, with a camera to read the QR code (optional) |

Both devices must be on the same local network.

## Getting started

1. Install the MSI on Windows and the APK on Android.
2. On Windows, click **Generate QR code**. On Android, tap **Scan QR code**.
3. Check that the four-digit code matches on both devices and click **Confirm code** on the PC.
4. Click the field where you want to write on Windows and type from the phone.

The [full guide](GUIDE.md) covers installation, pairing without a camera, updates and removal.

> **Windows warning during install.** The installer does not have an Authenticode signature yet, so SmartScreen may show *"Windows protected your PC"*. Check the file hash in `SHA256SUMS.txt` on the release page, then choose **More info → Run anyway**.

## Security and privacy

- Text goes straight from the phone to the PC over TLS, authenticated by the PC certificate carried in the QR code.
- Nothing is stored or sent to the internet. The app only contacts GitHub when you ask it to check for updates.
- The PC can pause receiving, remove the authorized phone at any time, and blocks typing while Windows is locked.

The controls are described in the [threat model](docs/modelo-ameacas.md) (Portuguese). To report a vulnerability, follow the [security policy](SECURITY.en.md) and do not open a public issue.

## Documentation

- [User guide](GUIDE.md)
- Technical documents, in Portuguese: [screens and navigation](docs/design/pocketkey.md) · [architecture](docs/arquitetura.md) · [protocol](docs/protocolo.md) · [updates and package building](docs/atualizacoes.md)

## Building

The build runs on Windows with .NET 8, JDK 21, Android SDK Platform 35 and Build Tools 36.0.0:

```powershell
.\build.ps1 -AndroidSdk "$env:LOCALAPPDATA\Android\Sdk"
```

For a test APK without the release key, use `-Target Android -SigningMode Development`. The details are in the [Building section of the guide](GUIDE.md#building).

## License

PocketKey is released under the [MIT license](LICENSE). Third-party components keep their own licenses: [QRCoder](https://github.com/codebude/QRCoder) (MIT) on Windows and [ZXing](https://github.com/zxing/zxing) (Apache 2.0) on Android. In the app, the license texts are under **About and licenses**.

Only use PocketKey on computers you are allowed to control.

## Privacy

PocketKey does not collect personal data and has no servers of its own. Text goes straight from the phone to the PC over the local network, encrypted. See the [privacy policy](PRIVACY.md).
