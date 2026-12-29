# ServiceMitra Android app

A thin Capacitor shell that opens the live website. New pages and modules appear in the app
as soon as the website is deployed. No new APK is needed.

## Needs
- Node.js 24 or later
- Android Studio 2026.1.4 or later
- The web app deployed at the address in `capacitor.config.json`

## Build (PowerShell)
```powershell
cd C:\CursorProjects\ServiceMitra\android-app
npm install
npm run sync      # copies config into the Android project
npm run open      # opens Android Studio
```
In Android Studio, wait for the Gradle sync, then:
- To try it: connect a phone with USB debugging on (or start an emulator) and press Run.
- To share an APK: Build > Generate Signed App Bundle or APK > APK.
- For Google Play: the same menu, choose Android App Bundle.

Keep the signing keystore and its password safe and out of git. You need them for every update.

## Changing settings
| What | Where |
|---|---|
| Website address | `server.url` in `capacitor.config.json`, and the Try again button in `www/offline.html` |
| App name | `android/app/src/main/res/values/strings.xml` and `capacitor.config.json` |
| App ID (`com.servicemitra.app`) | `android/app/build.gradle` and `capacitor.config.json`. Cannot change after publishing. |
| Icon and splash | Android Studio > New > Image Asset |

After changing any of these, run `npm run sync` and build a new APK.

## Check on a real phone before publishing
- [ ] Login, then close and reopen the app: still signed in
- [ ] Back button goes to the previous page
- [ ] Flight mode shows the "Can't reach ServiceMitra" page, and Try again recovers
- [ ] As Admin, the order PDF downloads and opens
- [ ] Nothing is hidden behind the status bar or the navigation bar
- [ ] Forms stay visible when the keyboard is open

## Server
Logins and shop WhatsApp tokens are protected by keys in `App_Data/keys`. On Railway, add a volume
and set `DataProtection__KeysPath` to a folder on it, for example `/data/keys`. Without this, each
deploy signs everyone out and saved WhatsApp tokens can no longer be read.
