# PocketKey privacy policy

[Português](PRIVACIDADE.md)

Last updated: December 2026.

PocketKey is a free, open source app that lets your Android keyboard type on Windows over your local network. This page explains what data it uses, where that data stays and what leaves your device.

## Summary

- PocketKey does not collect personal data. It has no account, no ads and no servers of its own.
- What you type goes straight from the phone to the PC, over your local network, with TLS. Nobody else receives it.
- The internet is only used when you ask to check for or download an update. In that case the app contacts GitHub.

## What stays on your phone

- **The paired PC:** name, local network address, the fingerprint of the PC certificate and the access credential, encrypted with an Android Keystore key.
- **Your preferences:** the chosen language.
- **The Review draft,** so it is not lost if Android closes the app in the background. In password mode, nothing you type is stored.

## What stays on your PC

- **The PC identity:** certificate and key, protected by Windows DPAPI under your user account.
- **The authorized phone:** only a verifier of its credential, not the credential itself.
- **The last network address used and the chosen language.**

PocketKey does not store the text you type for the PC on either device.

## What leaves the device

- **To the PC, on your local network:** the text and keys you send, over TLS, and only after the pairing is confirmed on the PC.
- **To GitHub, only when you ask:** when you tap **Check for updates**, the app downloads the published version number and, if you confirm, the update package. Like any website, GitHub receives the IP address and the app's "PocketKey" identification. See the [GitHub General Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

PocketKey does not use analytics, trackers, automatic crash reports or third-party SDKs that send data.

## Android permissions

- **Camera:** only to read the pairing QR code. Images are analyzed on the phone and are never stored or sent.
- **Internet and network state:** to talk to the PC on the local network, to tell you why a connection failed (for example, not on Wi-Fi) and, when you ask, to check for updates.
- **Install apps:** only when you confirm an update that was downloaded or imported.

## Your rights

Since PocketKey does not collect or send personal data to the project, the project holds no data about you to access, correct or delete. To delete what stays on the devices:
- **On the phone:** use **Forget PC**, clear the app data in Android settings, or uninstall the app.
- **On the PC:** use **Phone → Remove phone**, or uninstall PocketKey and delete the `%LOCALAPPDATA%\TecladoWiFi` folder.

## Contact

Privacy questions: open a [GitHub issue](https://github.com/wasdtech/PocketKey/issues). For security problems, follow the [security policy](SECURITY.en.md).

Changes to this policy appear in this file, with the version that introduced them.
