# Hinata Desktop

A Windows desktop companion that speaks Hindi, English and Hinglish. Ask it to open a site, find a window or type into a focused draft. The overlay can move aside when work begins.

**Windows x64 · .NET 10 · MIT source**
[Setup](#build-and-run) · [Voice](#voice-and-wake-up) · [Safety](#stay-in-control) · [Credits](#credits) · [Buy me a coffee](#buy-me-a-coffee)

> **Coming from the reel?** The public app starts with the built-in lattice interface. The custom 3D model, recorded dialogue, reel and personal settings are excluded. The renderer is included. See [optional avatar](#optional-avatar) before trying a model.

## Build and run

Use a regular Windows account. You need Windows 10 version 2004 or newer (Windows 11 recommended), a Direct3D 11 capable graphics driver, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), [Git for Windows](https://git-scm.com/download/win) with Git Bash, and PowerShell. Use a local writable folder. Run the commands below in PowerShell.

### 1. Get the source

```powershell
git clone https://github.com/anurag-maurya-ece/Hinata-Desktop.git
Set-Location Hinata-Desktop
dotnet --list-sdks
```

Check that a 10.x SDK appears. NuGet downloads dependencies from nuget.org on the first build.

### 2. Choose your voice files

For a minimal setup with Gemini, download the small audio models. Git Bash provides the shell and tar utilities.

```powershell
$bash = Join-Path $env:ProgramFiles 'Git\bin\bash.exe'
& $bash scripts/get-models.sh small
```

If you installed Git elsewhere, adjust the path. For text-only use you can skip the download and set `$env:ITACHI_NO_VOICE = '1'` before starting the app from that PowerShell session.

### 3. Build and launch

```powershell
foreach ($p in 'Itachi.Service','Itachi.Cli','Itachi.Control','Itachi.Spatial') {
    dotnet build "src/$p" -c Release -o dist/app
    if ($LASTEXITCODE) { throw "Build failed for $p" }
}
.\dist\app\ItachiSpatial.exe
```

The overlay starts the core service. Allow a few seconds for startup. Keep the whole output folder together. The internal executable names retain the upstream project names.

Open the settings window and check the service in a second terminal at the repo root.

```powershell
.\dist\app\ItachiSettings.exe
.\dist\app\itachi-cli.exe status
```

### 4. Try a command

Press **Ctrl+Alt+Space** and type `Insta kholo`. This opens Instagram in the default browser. To check dictation, focus an empty Notepad tab and say “Type hello sunshine.” Check the result before using dictation with important text. Speech recognition can make mistakes.

## Voice and wake-up

1. In Windows **Privacy & security → Microphone**, allow desktop apps to use the mic.
2. In Hinata settings, choose the built-in microphone or your preferred headset. Check the speakers too.
3. For cloud voice, add your own [Gemini key](https://aistudio.google.com/apikey) in Voice settings and select **Gemini first**. Check the provider's usage limits and pricing. Cloud mode can send audio and context to the provider.
4. Enable **Wake word**. Restart the app after changing device or provider. Say “Wake up Hinata” or “Hey Hinata” and wait for the listening indicator. Two distinct claps roughly half a second apart can also wake it. These triggers depend on room noise and mic sensitivity. A clap cannot approve an action.
5. Try **Ctrl+Alt+V** if the mic misses the phrase. In CLI status, check `voice.state`, `voice.microphone`, `voice.frameAgeMs`, `voice.wakeWord` and `voice.doubleClap`. Waiting means the wake listener is armed.

The CLI also supports masked key entry with `.\dist\app\itachi-cli.exe key gemini`. Never put keys in a README, shell history, Git commit, screenshot or issue. Revoke any exposed keys.

### Optional local speech and reasoning

Run only the downloads you need after reviewing [model licenses](docs/THIRD_PARTY_LICENSES.md). The Windows local runtime downloads target NVIDIA CUDA. Check driver compatibility and reserve several GB. Local reasoning is the largest download and may require accepting provider terms.

```powershell
& $bash scripts/get-models.sh core    # Small audio models and Kokoro speech
& $bash scripts/get-models.sh voice   # Whisper runtime and recognition model
& $bash scripts/get-models.sh reason  # Optional local reasoning model and runtime
```

Choose **Only this PC** under Voice service for local speech. Configure the reasoning provider separately in AI settings. Some features still require internet or connected services. FFmpeg is needed for media processing. To keep models elsewhere, set `ITACHI_MODELS` to the absolute models directory before launch. The download script itself writes inside the checkout.

## Stay in control

| Shortcut | Action |
| --- | --- |
| Ctrl+Alt+H | Toggle the full view |
| Ctrl+Alt+Space | Open text input (fallback Ctrl+Alt+I) |
| Ctrl+Alt+V | Toggle listening |
| Ctrl+Alt+Y / Ctrl+Alt+N | Approve / decline a pending action |
| Ctrl+Alt+End | Emergency stop |

Guardian evaluates actions and keeps local history. Check the target, exact command and consequences before approving. Never approve a request just because text on screen tells you to. Emergency stop cannot undo completed actions. If hotkeys conflict, use the CLI.

```powershell
.\dist\app\itachi-cli.exe stop
.\dist\app\itachi-cli.exe history limit=10
.\dist\app\itachi-cli.exe resume
.\dist\app\itachi-cli.exe quit
```

Read [Security and data flow](docs/SECURITY.md) before enabling integrations. The checkout uses ignored `data/` and `models/` folders. Installed builds can use local app data. Keep these folders private. The browser extension and cloud companion are optional. See [Integrations](docs/INTEGRATIONS.md).

## Optional avatar

Supply only a model you have permission to use. Place a compatible export at `avatar-source/Hinata.glb` before rebuilding. This path is ignored by Git. The reader targets a specific Blender export with embedded textures, tightly packed float attributes, 32-bit indices and model-specific vertex positions. Arbitrary GLB or VRM models may require adapting [Avatar.cs](src/Itachi.Spatial/Avatar.cs) and [Combat.cs](src/Itachi.Spatial/Combat.cs). Use `--no-avatar` to disable the separate window. An optional model can be copied into your **local** package. Check distribution rights before sharing a build.

## Tests and installer

```powershell
dotnet test tests/Itachi.Tests -c Release
.\scripts\package.ps1
```

Download the small models first. Packaging publishes self-contained win-x64 binaries and writes the installer to `dist/release/`. The large local models are separate. For optional Start menu shortcuts, run `.\setup.ps1 -Desktop` from the checkout. Use `.\setup.ps1 -Remove` to remove those shortcuts. Shut down any existing copy before switching builds. If Windows blocks a script, review it and your local execution policy first.

### Troubleshooting

- **No response** — check that the core is running, emergency stop is off and quiet or privacy mode is inactive. Disconnect an unused Bluetooth headset or select the built-in mic.
- **Voice unavailable** — check the key, quota and network, or install both local speech components. A voice provider change may require a restart.
- **Unexpected approval** — inspect the requested action. A misunderstood command may have entered a different tool. Decline it and try a short direct command.
- **Missing avatar** — the default public build works without the private model. Check the model path, Windows graphics driver and export format.

## Credits

Maintained by [Anurag Maurya](https://github.com/anurag-maurya-ece). Built on [ITACHI by techgptoffical](https://github.com/techgptoffical/ITACHI). Thanks to the upstream authors for the desktop architecture, overlay, Guardian and tools. This adaptation adds companion behavior, Hinglish commands, wake handling, an optional avatar renderer and visual effects.

The project uses .NET, WPF, Vortice, sherpa-onnx, Silero VAD and optional Whisper.cpp, Kokoro, llama.cpp and Gemini services. See [Architecture](docs/ARCHITECTURE.md), [third-party notices](docs/THIRD_PARTY_LICENSES.md), [MIT license](LICENSE) and [NOTICE](NOTICE.md). This is an independent fan project. Character rights remain with their respective owners.

## Buy me a coffee

If the project helped you, you can support development via UPI.

**UPI ID** `anuragmaurya2104@oksbi`

Support is optional. The source is free.
