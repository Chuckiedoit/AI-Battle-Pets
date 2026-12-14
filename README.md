# AI Battle Pets

[简体中文](README.zh-CN.md) · [Character packs](docs/ART.md) · [Provider development](docs/PROVIDERS.md) · [Privacy](docs/PRIVACY.md)

Tidebell and Kilnkin live on your Windows desktop. Let them spar offline, ask either one a question or turn the two health bars into independent usage meters. Choose English or 简体中文 in the top bar of Settings and click Save both. A language change reloads the overlay and clears temporary drafts. Names and prompts remain editable in either language.

![Tidebell and Kilnkin in a simulated duel](docs/images/battle.png)

## Start on Windows

1. Use 64-bit Windows 10 or 11 with .NET Framework 4.8 or newer. Extract the entire portable ZIP to a regular local folder and launch **AI-Battle-Pets.exe**. Leave the assets and EXE configuration beside it. This preview is unsigned. Check the archive hash against a trusted copy before running.
2. Both characters start in simulation mode. No network or API key is required for combat. The gear below **VS**, the right-click menu and the tray menu all open **设置** (Settings).
3. Select **左侧** (left) or **右侧** (right). Choose a provider, enter a model ID, verify the API base URL, and supply a key for that service if required. Set the name, prompt, artwork and health mode. **测试连接** sends a short, potentially billable message after confirmation. **保存两侧设置** saves both sides.
4. For local chat, run Ollama separately and choose an installed local model. For cloud services, use a developer API key. A consumer subscription does not supply an API balance. Each destination has its own terms.

![The two independent profile selectors and settings panel](docs/images/settings.png)

The default names are 汐铃 Tidebell and 陶栗 Kilnkin. The compact header shows the name and meter on one line. The row below shows local token totals and API question attempts. Weekly mode hides that row for the selected pet. Health details includes exact counts when large totals are abbreviated. In weekly mode the label beside the number identifies the source where supported. Find the model ID in Settings or Health details.

## Desktop controls

| Gesture | Effect |
| --- | --- |
| Hover or click a pet | Hover to preview the action. In weekly mode, click to open Codex for Windows or the Muse, Claude or OpenRouter website. Other sources and modes open the question bubble. Right-click → Ask uses the configured API |
| Enter / Esc | Send just this question / close the bubble |
| Double-click a pet or click the bar | Start a duel. Repeated taps give a short speed boost |
| Drag a pet or bar | Move the overlay between displays |
| Alt+Space | Ask the left pet when Windows lets the app register the shortcut |
| Right-click | Pause, resume, inspect health, refresh balances, recenter, hide or exit |
| Double-click the tray icon or relaunch | Bring back the overlay and an open draft |

![Comic-style question field](docs/images/bubble.png)

## Services and health

Choose OpenAI, Anthropic, Google Gemini, DeepSeek, xAI, OpenRouter, local Ollama, a custom OpenAI-compatible Chat Completions endpoint, or an imported [declarative plugin](examples/plugin-example.json). Changing the provider or base URL detaches the old key. Model availability depends on the service and account.

| Mode | What a full bar means |
| --- | --- |
| 模拟对战 · Simulation | 100 game HP. Only this mode takes damage. A new match after a knockout restores simulated HP |
| 真实剩余额度 · Balance | A user-selected full-scale amount in USD or CNY. Supported only for an official [DeepSeek balance](https://api-docs.deepseek.com/api/get-user-balance/) or a capped [OpenRouter key](https://openrouter.ai/docs/api/reference/limits) |
| Token 消耗 · Tokens | Local allowance for reported input and output tokens from successful replies |
| API 请求次数 · Requests | Local allowance for question attempts, including attempts that fail or are canceled after dispatch |
| 自定义预算 · Budget | Local estimate using your rates per million input and output tokens |
| 手动血量 · Manual | A fixed percentage from 0 to 100 |
| 每周订阅用量 · Weekly subscription usage | HP is the remaining percentage for the selected subscription week |

### Weekly subscription usage

See [weekly sources and setup](docs/WEEKLY.md). Select **Muse · local remaining %** to use an existing PetDesk sync file. Claude Code and Google Antigravity support local status line exports. OpenRouter reports a weekly API key cap separately. Other clients can provide a weekly JSON file. Local files refresh on save, on demand and every 30 seconds while the overlay is active.

Select **Mode → Weekly subscription usage** on either side. For a **Manual subscription reading**, enter the percentage already used, tick the reset time and set it to the actual local reset shown by the subscription service. A 31% reading leaves 69% HP. A reset outside the next seven days or an unchecked time gives N/A. No automatic refill or background polling.

For **Codex**, saving starts automatic checks every three minutes, including in the tray. Right-click **Refresh usage** for an immediate check. The app calls the signed Windows Codex client for its signed-in account and reads only the [official rate limit window](https://developers.openai.com/codex/app-server/). Both sides share that account when selected, independently of API credentials. Check **Health details** for used, remaining and reset time. A failed check or five minutes without success marks the last reading **Stale**. It remains visible only until the weekly reset and cannot affect battle results. This requires the supported desktop installation and an explicit seven-day window. Use manual readings for services without a supported export.

**不可用** means unavailable. A missing reading never substitutes a fictional balance. In balance mode, use **刷新用量 / Refresh usage** after saving. Successful replies also trigger a refresh. Readings expire after five minutes. **查看血量详情** shows the amount and time where available. Local meters are informational. They cannot block spending or track other clients. Tests and balance calls are outside the local counters.

**导入角色包** reads a local `pet.json`, or use **用图片制作** to build a pack with your own PNG frames and optional WAV sound. Import only media you have permission to use. Imported files remain local.

## Build from source

Use Windows PowerShell 5.1 on Windows x64. The scripts use the system C# compiler and .NET Framework assemblies. No package restore or cloud secrets are required.

```powershell
.\tools\Audit.ps1
.\build.ps1 -Test -Package
```

The second command runs the offline suite, runs the compiled app with `--check` and writes a ZIP and SHA-256 file under `dist\`. For additional local checks add `-VaultTest -LoopbackTest`. These briefly create a random test credential and a loopback listener. Build intermediates go to `build\`. The GitHub Actions workflow builds and retains a temporary artifact. It has no publishing step.

See [architecture and configuration](docs/ARCHITECTURE.md), [example settings](examples/config.example.json), [media inventory](ASSET_LICENSES.md) and [third-party notices](THIRD_PARTY_NOTICES.md). The code and artwork are pending rights review. No open-source license has been granted in this preview.
