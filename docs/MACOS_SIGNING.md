# macOS Signing & Notarization (GitHub Releases)

Time-Tracker-for-Redmine-Downloads von GitHub brauchen **Developer ID Application** + Notarisierung (nicht App-Store-`Apple Distribution`).

CI: `.github/workflows/package.yml` (von `release.yml` aufgerufen) baut auf `macos-15` ein **Universal Binary** (`osx-arm64` + `osx-x64` via `lipo`), packt **`Time Tracker for Redmine.app`**, signiert mit Developer ID, notarized und **stapelt** das Ticket (`scripts/macos-sign-notarize.sh`). Danach baut `scripts/macos-create-dmg.sh` ein Disk-Image mit der App und einem Symlink auf `/Applications`. `dmgbuild` 2.0 schreibt die Finder-Ansicht (App links, Programme rechts) ohne Finder-Automation. Das DMG wird mit derselben Developer ID signiert, notarized und gestapelt. So akzeptiert Gatekeeper den Download ohne den „Papierkorb“-Dialog.

Download: **`TimeTrackerForRedmine-*-osx-universal.dmg`**. DMG öffnen, App nach Programme ziehen, Image auswerfen, App aus Programme starten.

Schreibbare Daten liegen unter `~/Library/Application Support/EasyRedmineTool/` — nicht im App-Bundle.

## Secrets (Repo → Settings → Secrets and variables → Actions)

Am Mac (einmalig), analog TrainArena — dieselben Zertifikat-/API-Key-Werte können wiederverwendet werden:

```bash
# .p12 → Base64 in die Zwischenablage
base64 -i DeveloperID.p12 | pbcopy

# App Store Connect API Key .p8
base64 -i ~/.appstoreconnect/private_keys/AuthKey_XXXXXXXXXX.p8 | pbcopy

# Identity-String
security find-identity -v -p codesigning
```

| Secret | Inhalt |
|--------|--------|
| `APPLE_CERTIFICATE_BASE64` | Base64 der `.p12` (Developer ID Application) |
| `APPLE_CERTIFICATE_PASSWORD` | Passwort der `.p12` |
| `APPLE_SIGNING_IDENTITY` | z. B. `Developer ID Application: Thomas Menzl (TEAMID)` |
| `APPLE_API_KEY_BASE64` | Base64 der `.p8` |
| `APPLE_API_KEY_ID` | Key-ID |
| `APPLE_API_ISSUER_ID` | Issuer-UUID aus App Store Connect |

API-Key-Rechte: Zugang für Notary (`notarytool`). Dieselben Secrets signieren und notarisieren die `.app` und das DMG.

## Test

1. Secrets im Repo setzen (kopieren von TrainArena möglich)
2. Tag `v*` pushen → Release-Asset `TimeTrackerForRedmine-*-osx-universal.dmg`
3. Auf dem Mac das DMG öffnen und `Time Tracker for Redmine.app` nach Programme ziehen (ohne `xattr`-Workaround)

Manuelle Prerelease-Pakete bleiben unsignierte ZIPs ohne `.app`-Bundle.

## Lokal

Lokal signieren ist optional; die Pipeline nutzt einen temporären Keychain. Den DMG-Hintergrund neu erzeugen: `python3 scripts/make-macos-packaging-art.py` (Pillow). Das DMG selbst entsteht nur auf macOS.
