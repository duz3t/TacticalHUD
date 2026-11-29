# Tactical HUD — Android-only build workflow

This is a simulated floating radar demo. It does not connect to Standoff 2,
read game memory, reveal real player locations, or interact with anti-cheat.

## Build from an Android phone

### 1. Install Termux
Install Termux from its official F-Droid or GitHub release source:
https://github.com/termux/termux-app

Do not mix Termux APKs from different signing sources when updating.

### 2. Prepare Termux
Run:

```sh
pkg update && pkg upgrade -y
pkg install git unzip -y
termux-setup-storage
```

Download and extract this project ZIP into a folder accessible from Termux.
For example, if it is in Downloads:

```sh
cd ~/storage/downloads
unzip TacticalHUD-Android-CSharp.zip -d TacticalHUD
cd TacticalHUD
```

If the ZIP extracts into a nested folder, `cd` into the folder containing
`TacticalHUD.csproj`.

### 3. Create a GitHub repository
In your browser, sign in to https://github.com and create a new **public or
private** repository named `TacticalHUD`. Do not initialize it with a README,
license, or .gitignore.

### 4. Push the project
Replace YOUR_GITHUB_USERNAME with your GitHub username:

```sh
git init
git branch -M main
git add .
git commit -m "Initial Tactical HUD Android project"
git remote add origin https://github.com/YOUR_GITHUB_USERNAME/TacticalHUD.git
git push -u origin main
```

GitHub may ask you to authenticate. Use GitHub's browser/device authentication
or a credential method supported by Git; do not paste passwords or tokens into
public chats.

### 5. Download the APK
On GitHub, open the repository → Actions → Build Tactical HUD APK.
Wait for the workflow to finish successfully. Open the completed run and
download the `TacticalHUD-debug-apk` artifact. Extract the artifact ZIP and
install the APK on your Android phone.

If GitHub asks you to enable Actions, enable them for the repository.

## Updating the app
After changing source files in Termux:

```sh
git add .
git commit -m "Update Tactical HUD"
git push
```

A new APK build starts automatically.

## Notes
- This workflow builds on GitHub-hosted Ubuntu runners; Termux is used for
  source management, not for compiling .NET Android locally.
- The first cloud build can take several minutes while workloads and SDK
  components are installed.
- Debug APKs are for personal testing. A production release should use a
  properly managed signing key.
- Overlay permission must be granted manually in Android Settings.
- HyperOS may restrict background activity; allow the app's background
  operation if you want the overlay to remain available.
