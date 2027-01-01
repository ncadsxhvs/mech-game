# Aimless Mech

A third-person mech battle prototype made with Unity 6000.7.0f1.
This page covers how to build the Web version and publish it to Unity Play, which is free.

## What you need

- Unity 6000.7.0f1, installed through Unity Hub.
- The **Web Build Support** module for that editor version.
  In Unity Hub open **Installs**, click the gear next to 6000.7.0f1, choose **Add modules** and tick **Web Build Support**.
- A Unity ID, which is free and is the account Unity Play publishes under.

## Step 1: Build the Web player

Unity Play only hosts Web builds, so the game has to be built for the Web platform.

### From the editor

1. Open the project in Unity.
2. In the menu bar choose **Mech > Build Web Player**.
3. Wait for the build to finish.
   The first build takes several minutes, because Unity re-imports the assets for the Web platform and compiles the game to WebAssembly.
4. Finder opens on the result, the folder `Builds/Web`.

The menu item builds the main menu, the lobby and all five battle maps, with Gzip compression and the decompression fallback switched on.
It empties `Builds/Web` first, so files from an earlier build never end up in the zip.
Those two settings make the build load on any host, whatever HTTP headers it sends.
The build script is `Assets/Mech/Editor/MechWebBuild.cs`.

### From the command line

Close the project in the Unity editor first, because two Unity processes cannot open the same project.

```sh
/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit \
  -projectPath /Users/ddctu/gundam \
  -buildTarget WebGL \
  -executeMethod Mech.EditorTools.MechWebBuild.BuildFromCommandLine \
  -webBuildPath Builds/Web \
  -logFile Builds/web-build.log
```

The build worked if the log ends with a line that starts with `Web build done`.

## Step 2: Test the build locally

A Web build does not run when `index.html` is opened straight from disk, it has to come from a web server.

```sh
cd Builds/Web
python3 -m http.server 8765
```

Then open http://localhost:8765 in a browser and check these:

- The hangar loads and a battle starts from the teams screen.
- A click in the battle captures the mouse, and Esc releases it.
- Sound plays after the first click.

Stop the server with Ctrl+C when you are done.

## Step 3: Zip the build

Unity Play takes one zip file with `index.html` at its top level.

```sh
cd Builds/Web
zip -rX ../AimlessMech-web.zip . -x "*.DS_Store"
```

Zip the contents of the folder, not the folder itself.
`index.html` has to sit at the top level of the zip, next to the `Build` and `TemplateData` folders.

## Step 4: Publish to Unity Play

1. Go to https://play.unity.com and sign in with your Unity ID.
2. Start a new upload and drop in `Builds/AimlessMech-web.zip`.
3. Wait for the upload and the processing to finish.
4. Fill in the title (Aimless Mech), a description and a thumbnail image.
5. Pick the visibility, see "Closed beta" below.
6. Publish.
   The game gets a page with a link you can share.

### Closed beta

Unity Play has three visibility levels, chosen in the publish step:

- **Public**: found through search and categories, open to everyone.
- **Unlisted**: hidden from search and categories, opens only through its link, and can carry a password.
- **Private**: only you can open it.

For a closed beta choose **Unlisted** and set a password.
Send the link and the password to the testers you invite, each in a separate message.
Unity Play has no per-person invitations, so anyone who holds both the link and the password can play.
To end the beta or to shut out a leaked password, change the password or switch the game to Private.

## Playing online

The game has private rooms on every map: up to five against five on every map.
The Web build on Unity Play joins the same rooms as a desktop build.
Online play goes through the same teams page as a game against bots.

1. On the main screen click **START GAME**, pick a character (and its weapons under **Loadout**), and click **TEAMS >**.
2. At the top of the teams page type a pilot name.
3. One player clicks **MAKE ROOM** and sends the six letter room code to the others.
4. The others type the code and click **JOIN**.
5. The player who made the room fills the empty seats with bots, picks the map and match length, and clicks **LAUNCH**.
   The others click a seat to move to it, and **SWITCH SIDE** moves anybody to the other team.
6. Every pilot is offered a fortune slip, as before a game against bots, and the fight starts once all of them have drawn or gone without.

Rooms run on Unity Gaming Services: anonymous sign-in with Unity Authentication, and Unity Relay to carry the traffic over WebSockets.
There is no game server to run; the game of the player who made the room hosts the match.

### Testing online play on one Windows PC

`Tools/test-online-windows.bat` opens two copies of the game side by side, so you can make a room in one and join it from the other.
Double-click it, or run it from a terminal to pass options.
The PC needs to be online, because rooms always go through Unity Relay.

It runs one of two builds:

- **The Windows build** (used when it exists): in the editor choose **Mech > Build Windows Player**, which writes `Builds/Windows/AimlessMech.exe`.
  This needs the Windows Build Support module, added in Unity Hub.
  The two copies open as windows named HOST and GUEST, and their logs go to `%TEMP%\AimlessMechTest`.
- **The Web build**: choose **Mech > Build Web Player**, which writes `Builds/Web`.
  The script serves it itself, so Python is not needed, and opens it in two Chrome or Edge windows on `http://localhost:8000` and `http://localhost:8001`.
  Each window has a profile of its own, so they keep separate settings and pilot names, and neither slows down when it is not in front.
  Close both windows, or press Ctrl+C in the terminal, to stop the server.

Then:

1. In the left window click **START GAME**, then **TEAMS >**, then **MAKE ROOM**, and note the six letter code.
2. In the right window click **START GAME**, then **TEAMS >**, type the code and click **JOIN**.
3. In the left window set up the room and click **LAUNCH**, then answer the fortune slip question in both windows.

The mouse is captured in battle; press **Esc** to free it before clicking the other window.

Options, for example `Tools\test-online-windows.bat -Mode web -Port 8100`:

| Option | What it does |
|---|---|
| `-Mode exe` or `-Mode web` | Picks the build instead of preferring the Windows one |
| `-Exe <path>` | A Windows build somewhere else |
| `-WebBuild <folder>` | A Web build somewhere else |
| `-Port <number>` | The first of the two ports of the web server, 8000 by default |
| `-Browser <path>` | Another Chromium browser |

A copy of the game also takes these on its own command line, as the script uses them:

- `-pilot NAME` gives it a pilot name for that run, without saving it.
- Unity's `-screen-fullscreen 0 -screen-width W -screen-height H` open it in a window of that size, whatever the settings screen says.

### Unity Gaming Services setup

The project is already linked to a Unity Cloud project, and Relay worked in testing.
If rooms fail with "Could not reach the online service", check these in the editor and on https://cloud.unity.com:

- **Edit > Project Settings > Services** shows the project as linked to your organization.
- The cloud project has **Relay** turned on.
- Anonymous sign-in is turned on under **Authentication**.

Relay and Authentication have free monthly allowances that a small closed beta should stay inside.
Check the current numbers on Unity's pricing page before inviting more players.

### Limits of this version

- The player who made the room hosts the match: when they leave, the room closes for everybody.
- Nobody can join a match that has started, and a dropped player cannot reconnect.
- Each player's game decides its own hits, so a modified game can cheat. Keep rooms to people you invite.

## Updating a published game

1. Build, test and zip again with steps 1 to 3.
2. On play.unity.com open your published game from your profile and edit it.
3. Upload the new zip as a new build and save.

The link stays the same.

## Running the tests

`Tools/run-tests.sh` runs the tests in batchmode and prints what failed and the slowest tests.
It works while the editor has the project open: it then copies the project to `~/Library/Caches/gundam-test-copy`, sending only what changed since the last copy, and runs the tests there.

| Command | What runs | About |
| --- | --- | --- |
| `Tools/run-tests.sh rules` | The EditMode rule tests, no scene | 10 s |
| `Tools/run-tests.sh smoke` | The rules, then one quick PlayMode check of each part of the game | 30 s |
| `Tools/run-tests.sh Combat` | The rules, then one area: `Combat`, `Maps`, `Menus` or `Online` | 30-60 s |
| `Tools/run-tests.sh -f Stagger` | The rules, then the PlayMode tests whose name matches | varies |
| `Tools/run-tests.sh` | Everything | 2 min |

Results and logs go to `Logs/tests`.

How the tests are laid out:

- `Assets/Mech/Tests/EditMode` holds rules that need no scene, such as room seating, loadout fitting and the type triangle.
  Put a new test here whenever it does not need a scene.
- `Assets/Mech/Tests/PlayMode` holds everything that plays the game.
  Every fixture carries the `[Category]` of its area, and a few quick tests also carry `Smoke`.
- `MechTestKit` has the shared helpers: `LoadScene`, `Until`, `UntilUnscaled`, `UnscaledSeconds` and `StillTheBots`.
- For the whole run every frame is 1/60 of a second of game time (`Time.captureFramerate`), so a wait such as `WaitForSeconds(0.5f)` takes 30 frames on every machine and passes faster than real time.
  Only `UntilUnscaled` and `UnscaledSeconds` wait in real time, so keep those for waits across the pause or result screens.
- PlayMode runs in two passes.
  The first pass runs without graphics, which is several times faster.
  The second runs the fixtures marked `[Category("Graphics")]` with graphics, because the menus, lobby and online screens draw into render textures.
  Give a new fixture that tag if it fails without graphics.
- With graphics the tests see a 1920x1080 screen, whatever the machine.
  This adds one "Mech tests" entry to the Game view's size list.
- A pass that runs longer than 15 minutes is taken to have hung and is stopped (`GUNDAM_TEST_LIMIT` changes this).
- The tutorial package that came with the project template stays out of batchmode runs (`MechBatchmodeQuiet`): its startup could hang a test run.

## Troubleshooting

- **The menu has no Mech entry**: the editor scripts did not compile, look at the Console window for errors.
- **The build fails right away with a missing platform error**: the Web Build Support module is not installed, see "What you need".
- **The page stays on the loading bar**: open the browser console.
  A message about `Content-Encoding` means the build was made without the decompression fallback, so rebuild with the menu item instead of the Build Profiles window.
- **The mouse does not get captured**: the browser only allows it after a click inside the game, and refuses for about a second after Esc.
  Click once more.
