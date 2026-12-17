# ShowMe

**A free, open-source Skydive alternative for Windows that can also teach you.**

Say or type what you want to do. ShowMe looks at your window and then either

- **Teach me**: circles the next button, tells you what to do, and waits until *you* do it. If you click the wrong thing, it notices and helps you back.
- **Do it for me**: moves the mouse and types for you, one step at a time.

English, اردو, हिन्दी and العربية. One small `.exe`, no installer.

![ShowMe teaching a sum in Calculator](media/demo.gif)

*A real lesson with Gemini. The waiting time between steps is cut out.*

![The ShowMe bar in four languages](media/languages.png)

> **Early version (0.1.1).** Tested on Windows 11 with a real free Gemini key and with a model on the PC, in Calculator and on a test window with trap text. All four languages were tested for steps, speaking and listening to recorded speech. Live microphone use and longer tasks in big programs are not tested yet. If something fails, please [open an issue](https://github.com/vynoriq/showme/issues).

## Start

1. Download `ShowMe.zip` from Releases, unzip it and open `ShowMe.exe`. Made for Windows 10 and 11.
2. Press **Try the demo**. It needs no key and no internet.
3. For your own tasks, open Settings and paste a free [Gemini key](https://aistudio.google.com/apikey), or choose an AI on your own PC.

The app is not code signed yet, so Windows may say "unknown publisher". The SHA-256 of every release is on its page, and you can build it yourself in one command.

| Key | What it does |
| --- | --- |
| Ctrl + Alt + Space | Speak. Press again to finish |
| Ctrl + Alt + S, or Esc twice | Stop at once |

## Works without any AI

`show numbers`, then `click 5`. Also `click Save`, `scroll down`, `open paint` in *Do it for me*.

## Safety

- Sending, paying, deleting, installing and similar steps wait for your **Yes**.
- It never types passwords, and it does not read what is inside password boxes.
- Before each click it checks that the button is really on top. If another window covers it, it stops.
- It will not type over selected text, or when the cursor is not in a text box.
- Before a lesson ends, a second look checks that the goal was really reached.
- Move the mouse while it works and it stops.
- Text on the screen is treated as data, never as orders. In our tests a trap text did fool a small model, and the Yes question stopped it.

An AI can still make mistakes. Stay at the PC when you use *Do it for me*.

## Privacy

There is no account, no tracking and no server of ours. While a lesson runs, a picture of the window you are using and the names of its buttons go to the AI you chose, and nowhere else. Nothing is sent before you ask. Close private windows first. With an AI on your own PC, nothing leaves it.

Your key is locked with your Windows account (DPAPI) in `%APPDATA%\ShowMe`.

## AI on your own PC

Any OpenAI-compatible service with a model that sees pictures works, for example Ollama:

```
set OLLAMA_CONTEXT_LENGTH=16384
ollama serve
```

Then choose *AI on this PC* in Settings, with the address `http://127.0.0.1:11434/v1` and a model such as `qwen3.5:9b`. Small models do simple tasks well, but they lose their way more often in long ones.

## For AI agents (MCP)

Keep ShowMe open and add this to your agent:

```json
{ "mcpServers": { "showme": { "command": "C:\\path\\to\\ShowMe.exe", "args": ["--mcp"] } } }
```

Tools: `teach`, `do`, `look`, `status`, `stop`. Risky steps still wait for your Yes in the app. Programs of the same Windows user can also send one JSON line to the local pipe `vynoriq-showme`.

## Add a lesson

Lessons that need no AI are small JSON files in [`lessons/`](lessons). Copy `first-sum.lesson.json`, change the steps and send a pull request. New languages are welcome too: the words are in [`src/Config.cs`](src/Config.cs).

## Build

```
cd src
dotnet build -c Release -o ../build
```

C# and WPF on .NET Framework 4.8, which is already in Windows. No other packages.

## Not affiliated

ShowMe is an independent project by [Vynoriq](https://vynoriq.com). It is not made, endorsed or sponsored by OpenAI. Skydive and ChatGPT are names of OpenAI.

[MIT licence](LICENSE)
