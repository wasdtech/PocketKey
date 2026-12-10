# PocketKey

[Português](LEIA-ME.md) | **English**

Use your Android keyboard to type into the active Windows window over your local network.

**Version 0.9.2.** Both apps have an **About and licenses** screen with the privacy summary and the licenses of PocketKey and of the libraries it uses, and the privacy policy is in [PRIVACY.md](PRIVACY.md). Version 0.9.1 made connecting easier to understand and to resume: when the phone cannot reach the PC, it says why and offers **Try again**, reconnects on its own when you return to the app, and tells you when Windows is locked or the active window runs as administrator. The PC warns about Public networks and the Firewall, resumes when the network comes back and reopens after an update. The phone has a new **Password mode**, and both apps show the confirmation countdown. Version 0.9.0 brought the **Language** menu: both apps now have a **Language** menu with eleven languages, and follow the system language on first launch. This version also brings the audit fixes: focus returns to the previous window after pairing, the QR code only accepts local network addresses, and the phone keyboard does not learn what you type for the PC. Version 0.8.2 brought the Windows icon, and 0.8.1 refined the interface on both platforms: a viewfinder for reading the QR code, an invitation countdown on Windows, and a session kept for 30 seconds outside the app on Android. In **Updates → Check for updates**, PocketKey looks up the versions published on GitHub. Download and installation ask for confirmation. The **PC keys** panel groups the arrows and the editing actions. With both the phone and the PC up to date, you can also cut and redo in the app open on Windows. See the [Android keyboard](docs/design/android-teclado.png), the [shortcuts panel](docs/design/android-atalhos.png) and the [Windows connection window](docs/design/windows-conexao.png).

**For a new install:** [Windows](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Windows.msi) · [Android](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Android.apk)

## Installation

1. On Windows 10 or 11, close the previous version from the tray with **Exit**. Open the PocketKey MSI or EXE. Both use the same package and create a shortcut named **PocketKey** in the Start menu. Windows needs .NET Framework 4.8 or later.
2. Copy the PocketKey APK to an Android 6 or later device and open the file to install it. When Android asks, allow the app that opened the APK to install apps.
3. Connect both devices to the same local network. The PC can also use a cable to the same router. If Windows Firewall asks for permission, allow PocketKey on private networks.
4. On Windows, click **Generate QR code**. On Android, tap **Scan QR code**, allow camera access and point it at the code on the PC screen.
5. Android shows **Waiting for confirmation** and the four-digit code. Check that it matches the one on Windows and click **Confirm code**. Click where you want to write on the PC and type from the phone.
6. Next time, with PocketKey running on the PC and on the same network, open the Android app and tap **Connect to my PC**.

To install the updater for the first time, open the APK or MSI from this release over the previous install. On Android, confirm **Update**. If there is a signature conflict, keep the installed app and check that you opened the release APK. The version with `Development` in its name uses a test signature.

### Updating from a file

In **Updates → Import file**, choose the package for your system. Check the version and confirm in the installer. Users of the 0.6 or 0.6.1 updater can import the current version directly. The `PocketKey-Windows-<version>.twupdate` and `PocketKey-Android-<version>.twupdate` packages are on the [latest release page](https://github.com/wasdtech/PocketKey/releases/latest).

Users of 0.7, 0.7.1 or 0.7.2 can also import these packages directly. If **Cut** and **Redo** still do not appear, check the version in **Updates** on both devices and reconnect the phone.

If the PC shows more than one address, select the address of the network the phone is on, click **Resume** and generate a QR code. If the PC address changes, pair again so the phone remembers the new address.

### Pairing without the camera

Generate the QR code on Windows and click **Copy code**. Send the full code only to the Android device that will pair. On the phone, tap **Paste invitation code**, paste the content and tap **Connect with this code**. Compare and confirm the four digits on the PC as you would when pairing with the camera. The invitation also expires in five minutes when used this way.

### Changing the language

Both apps are available in Portuguese (Brazil), English, Spanish, French, German, Simplified Chinese, Traditional Chinese, Hindi, Arabic, Russian and Japanese. On first launch, each app follows the system language when it is on this list. Otherwise it opens in Portuguese. To switch, use **Language** on the Android home screen, or the **Updates** button and the tray menu on Windows. In other languages the item reads, for example, **Idioma (Language)**. The change applies right away and is saved on the device: on Android in the app preferences, and on Windows in `%LOCALAPPDATA%\TecladoWiFi\language.txt`. In Arabic, screens and menus read from right to left. The invitation and confirmation codes stay left to right.

### Removing on Windows

Exit PocketKey from the tray. Open **Settings → Apps → Installed apps** (or **Apps & features** on Windows 10), find **PocketKey** and select **Uninstall**. To revoke the phone before removing the app, use **Phone → Remove phone**. The pairing stays in your profile in case you reinstall.

## During a session

- Text is sent straight to the PC over a TLS connection authenticated by the QR code. The app does not store the text or send data to an outside server.
- Each QR code lasts five minutes and allows a single pairing. Approving another phone replaces the previous one.
- To cancel only the invitation, open **Phone → Cancel invitation**, use the **Cancel invitation** button next to the QR code on Windows, or press **Esc** with the PocketKey window in focus.
- **Pause** ends the current connection and cancels the QR code. **Resume** accepts your phone again. Locking Windows also pauses PocketKey and requires **Resume** after unlocking.
- **Phone → Remove phone** on Windows revokes the authorization. **My PC → Forget PC** on Android deletes that phone's credential.
- The phone screen follows what you write in the app. To correct words already sent to Windows, keep the cursor at the end of the text while typing from the phone.
- Typing works in ordinary text fields. Protected Windows screens and apps running as administrator may refuse the input.
- If the network drops while you write, check the field on Windows before typing the same passage again.
- This version is a prototype. The Windows installer has no Authenticode signature and the APK is signed with the project's own key.

## Reviewing a text or using shortcuts

- In **Review**, write, paste or dictate with the Android keyboard. Choose the field on Windows and tap **Send to PC**. The limit is 4,096 bytes of UTF‑8 per send. Use a multi-line field when the draft has line breaks. Windows may treat Enter and Tab as form actions.
- If the delivery confirmation is lost, Android keeps the draft in memory while the app is open. Check whether the text arrived before sending it again.
- In **PC keys**, use **Navigation** for Tab, Shift+Tab, Esc, arrows, Home and End, or **Editing** for Delete and Ctrl+A/C/V/Z. With both apps on 0.7.2, Cut sends Ctrl+X and Redo sends Ctrl+Y. **Ctrl+V** pastes the Windows clipboard.
- When you switch fields manually on the PC, tap **New field** in live mode. This resets the autocorrect reference on the phone and keeps the text already on Windows.

## Building

On Windows with .NET 8 or later, JDK 21, Android SDK Platform 35 and Android Build Tools 36.0.0:

```powershell
.\build.ps1 -AndroidSdk 'D:\dev\android-sdk'
```

The script checks dependencies against `dependencies.json`, uses WiX to package the MSI and writes the installers to `dist`. For future releases, keep the original key and password in protected storage with a secure backup. Set `TECLADOWIFI_RELEASE_KEYSTORE` and `TECLADOWIFI_RELEASE_PASSWORD_FILE` to the file paths. The local 0.1 copy in `.build` is still accepted in this environment. The release build fails if it cannot use and verify the original certificate. For a test APK, use `-Target Android -SigningMode Development`.

## Documentation

These technical documents are in Portuguese:

- [Architecture, protocol, tests and Graphify](docs/arquitetura.md)
- [Pairing protocol and compatibility](docs/protocolo.md)
- [Threat model and controls](docs/modelo-ameacas.md)
- [Offline updates and package building](docs/atualizacoes.md)
- [PocketKey design and navigation](docs/design/pocketkey.md)
