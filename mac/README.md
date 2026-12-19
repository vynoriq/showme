# ShowMe for Mac (preview)

This folder holds a Mac version of ShowMe, written in Swift. It works like the Windows app:
the same two modes (**Teach me** and **Do it for me**), the same AI choice (your own free Gemini key,
or an AI on your own Mac through Ollama or any OpenAI-compatible server), the same four languages
and the same safety rules.

> **Preview.** This app is built and unit-tested by GitHub on macOS, but a person has
> not tested it on a real Mac yet. Expect rough edges. Please report what you find in the issues.

## Download

Every build makes `ShowMe-mac.zip` (one app for Apple silicon and Intel Macs, macOS 13 Ventura or newer):

- tagged releases: on the **Releases** page of this repository
- every other build: **Actions** tab, open the latest *Mac preview* run, download the `ShowMe-mac` artifact

## Opening an app that is not notarized

The app is not signed with an Apple Developer ID yet, so macOS blocks the first start.

1. Unzip `ShowMe-mac.zip` and move `ShowMe.app` to **Applications**.
2. Right-click (or Control-click) `ShowMe.app` and choose **Open**, then **Open** again.
   On macOS 15 and newer: try to open it once, then go to **System Settings > Privacy & Security**
   and click **Open Anyway**.
3. If macOS says the app "is damaged", the download was marked as unsafe. Clear the mark in Terminal:

   ```sh
   xattr -dr com.apple.quarantine /Applications/ShowMe.app
   ```

Only do this for a copy you downloaded from this repository. You can also build it yourself (below).

## Permissions

ShowMe asks for these when it starts. Turn ShowMe on in **System Settings > Privacy & Security**,
then quit and open ShowMe again.

| Permission | Why |
|---|---|
| **Accessibility** | To read the names of buttons and fields in the window you are using, and, only in *Do it for me*, to move the mouse and type. Password fields are never read. |
| **Screen Recording** | To take a picture of that window when you start a lesson. It goes only to the AI you chose. |
| **Microphone** (optional) | Only while you press the microphone button. |

Because the app is only ad-hoc signed, macOS may ask for these permissions again after you install a newer build.

## Using it

ShowMe lives in the menu bar (a pointing hand) and shows a small bar at the bottom of the screen.

1. Open the program you want help with, then type what you want to do in the bar, for example
   *make a new folder on the desktop* or *add a page number in Pages*.
2. **Teach me**: an orange circle shows where to click and a note says what to do. ShowMe waits until
   you do it. If you click somewhere else, it notices and helps you back.
3. **Do it for me**: ShowMe moves the mouse and types, one step at a time.

Keys: **Esc twice** stops a lesson. **Control + Option + S** stops too.
**Control + Option + Space** starts and ends speaking (needs a Gemini key).

Short commands that need no AI: `show numbers`, then `click 5`; `click Save`; `scroll down`; `open textedit` (Do it for me).

## Safety

The same rules as on Windows:

- Steps that send, post, buy, pay, delete, install, sign in or share wait for your **Yes**, also when the AI did not mark them as risky.
- ShowMe never types into a password field and never reads one.
- Before a click it checks that the thing is really on top, not behind another window.
- If you move the mouse while ShowMe moves it, ShowMe stops.
- Text on the screen (web pages, emails, files) is treated as data, never as orders.
- Before it says a task is finished, it takes a second look.
- The bar and the marker are kept out of the picture sent to the AI.

## For AI agents (MCP)

`ShowMe.app/Contents/MacOS/ShowMe --mcp` is an MCP server over stdio with the tools
`teach`, `do`, `look`, `status` and `stop`. It passes each call to the open ShowMe app.
Example for a client config:

```json
{ "mcpServers": { "showme": { "command": "/Applications/ShowMe.app/Contents/MacOS/ShowMe", "args": ["--mcp"] } } }
```

## Build it yourself

Needs Xcode 15 or newer (or the Swift 5.9 toolchain) on macOS 13 or newer.

```sh
cd mac
swift test                 # unit tests, no permissions needed
sh package.sh              # makes dist/ShowMe.app and dist/ShowMe-mac.zip
```

The code is small on purpose:

- `Sources/ShowMeCore`: prompts, reading the AI's answer, the risky-step check, key names, words in four languages, MCP. Pure Swift, unit-tested.
- `Sources/ShowMe`: the app. `Eyes` (Accessibility + screen picture), `Hands` (CGEvent), `Overlay` (the marker), `Bar`, `Coach` (the lesson loop), `Brain` (web requests), `Voice`, `Bridge` (commands from other programs).

## Known gaps in this preview

- Not tested by a person on a real Mac yet. Layout, focus and timing may need fixes.
- Not notarized; see above for opening it.
- The offline demo lesson (Windows Calculator) is not in the Mac version.
- Spoken steps use the voices installed on the Mac. Many Macs have no Urdu voice, so Urdu steps are shown but not spoken. The Gemini voice used on Windows for missing voices is not in the Mac version yet.
- Things are listed from the front window and the menu bar only; the Dock and other windows are not listed.
- Noticing typing in *Teach me* reads only whether keys are down. On some macOS versions this may also need the **Input Monitoring** permission; without it, press **Next** after typing.
- On macOS 15 and newer, screen pictures may include the bar and the marker, because newer screen capture can ignore the setting that hides them. ShowMe clears the marker before each picture.
- One lesson at a time, on the screen that holds the front window.

Made by Vynoriq. MIT licence, see [LICENSE](../LICENSE).
