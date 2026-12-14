# Architecture · 模块化架构

The Windows executable is compiled from `src/` in a single pass with C# 5 and .NET Framework 4.8. The data and service boundaries are ordinary typed interfaces and classes. There is no reflection-based loading of legacy applications, third-party DLL discovery or browser bridge.

```text
Program → ArenaForm → Duel → Hit / NewRound
              ├── ArenaPainter → PetArt → verified PNG frames
              ├── QuestionBubble → DesktopHost.AskAsync → ProviderRegistry
              └── SettingsForm → PetEditor / PackBuilder → DesktopHost.Save
DesktopHost → Credentials → IVault → Windows Credential Manager
            → PetLibrary → bundled assets or the local library
            → Health → Usage (disk) + Balance (memory)
ProviderRegistry → protocol adapter → HttpClient → chosen API
```

| Source | Responsibility | Boundary |
| --- | --- | --- |
| `src/Program.cs` | One instance per Windows session, restore signal, application lifetime and smoke check | The old installation stays independent |
| `src/Desktop/` | Per-pixel transparent overlay, hit tests, combat, drafts, menus and tray | The duel consumes elapsed time, HP and callbacks. It cannot call an API |
| `src/Core/DesktopHost.cs` | Owns the two active profiles, in-flight queries and cached art | A request uses one profile and its bound credential |
| `src/Core/Configuration.cs` | Schema, defaults, validation, UTF-8 and same-directory file replacement | Configuration carries a random credential reference only |
| `src/Core/Credentials.cs` | Stages changes, saves both profiles, retires old credentials | A failed settings write rolls back new targets |
| `src/Core/Health.cs` | Per-profile counters, meter selection, currency and freshness checks | Simulation damage never changes another meter |
| `src/Core/PetLibrary.cs` | Validates, previews and stages local packs | Only referenced, validated PNG and PCM buffers are installed |
| `src/Providers/` | Registry, adapters, HTTP limits, quota capabilities, restricted JSON profiles | Protocols own routes and parsing. A plugin cannot inject code |
| `src/Settings/` | Edit both sides, test drafts, create and import packs | Dialog cancellation leaves explicit imports in the local library |
| `tests/` | In-memory transport and vault, window tests and opt-in Windows integration | No production credentials or desktop registration required |

## 关键流程

- **启动与恢复**。同一 Windows 会话再次启动时发送本地事件，原实例恢复显示。常规启动从当前用户配置目录加载两个槽位。无配置时，默认角色用模拟模式。旧版文件、浏览器和剪贴板不参与启动。
- **桌面对战**。窗口每约 33 ms 更新一次。状态机在待机、社交、交锋、击倒和平手间切换。自动对战间隔为 90–180 秒，基础速度为 0.5–3 倍，连击提供最长约 3 秒的临时倍率。每回合最多结算一次命中。一场最多五回合，未知血量不会触发击倒。
- **提问**。气泡捕获单条输入。服务层按当前角色读取密钥，发送当次文本、提示词和模型参数。关闭气泡会请求取消。成功回复先更新本地用量，额度模式再调用受支持的官方接口。不会自动重试收费请求。
- **角色外观**。界面只请求 `idle`、`attack`、`hurt` 和 `down` 四个动作。素材 ID 与服务 ID 独立。打包器只取固定清单中的内置文件，用户导入位置在程序目录之外。
- **保存**。先校验两个角色并解码素材，再为新密钥创建独立凭证。写入同目录临时文件并替换配置成功后删除旧凭证。目录写入失败时保留原配置，清理失败会给出提示。凭证存储和文件系统之间没有跨系统事务保证。

## Configuration v1

See [config.example.json](../examples/config.example.json). The sample omits credential references. Use the settings panel for everyday changes. A version mismatch or unreadable profile loads temporary defaults with a warning. Back up your settings before saving over an invalid file.

| Field | Meaning |
| --- | --- |
| `Version`, `Speed`, `AutoBattle`, `Sound` | Schema 1, speed 0.5–3, automatic combat and sound |
| `Pets[0]` and `Pets[1]` | Exactly two independent objects for left and right |
| `Name`, `ArtId`, `Prompt` | Up to 20 name characters, a local pack ID and up to 2,048 prompt characters |
| `Provider`, `Endpoint`, `Model` | Registry ID, base URL and model ID. See [provider guide](PROVIDERS.md) |
| `CredentialId` | Internal random identifier. Omit it when creating an example |
| `Mode` | 0 simulation, 1 balance, 2 tokens, 3 requests, 4 budget, 5 manual, 6 weekly subscription |
| `Manual`, `TokenLimit`, `RequestLimit` | Fixed HP 0–100, positive token allowance and positive question allowance |
| `Budget`, `InputRate`, `OutputRate` | Positive budget and independent nonnegative prices per million tokens. At least one rate must be positive in budget mode |
| `QuotaScale`, `Currency` | User-selected full bar amount and unit USD or CNY. Currency conversion is never performed |

For consumption meters, remaining percentage is the ceiling of `100 × (limit − used) / limit` clamped to 0–100. A supported balance uses `100 × remaining / QuotaScale` with the same rounding. The underlying amount appears in the details menu. A zero measurement is distinct from missing, expired, ambiguous or unsupported data.

### Optional settings in 0.2

The root English flag selects the UI language. Legacy profiles default to Chinese. A fresh installation follows Windows UI culture (Chinese or English). Changing languages reloads the overlay. Per pet, CodexWeekly selects the local Codex client, otherwise WeekUsed and ResetUnix store a manual percentage and UTC reset timestamp in seconds. Live readings are memory-only. The local CLI bridge is separate from HTTP provider adapters.

## Verification

In 0.3, Source is optional and overrides the legacy CodexWeekly switch. Values 0–6 correspond to manual, Codex, Muse, Claude, Antigravity, OpenRouter and JSON export. WeeklyFile overrides the default file location. WeeklyBucket names the Antigravity weekly group. The file adapter checks both write time and the explicit reset where present. The local status line filters retain no conversation fields. See [weekly sources](WEEKLY.md).

`build.ps1` compiles with warnings treated as errors, checks media hashes, runs tests against staged files and invokes `--check` before packaging. `tools/Audit.ps1` checks the index and reachable local commit trees, sensitive patterns and approved media blobs. When replacing approved artwork, review the old and new hashes explicitly. The index must match the current inventory. Old commits can also contain the three explicitly reviewed previous preview images, pinned by path and Git object ID. External CI pins checkout and artifact actions by commit and uses read-only repository access. Review both actions and pins before upgrades.
