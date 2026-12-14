# Privacy and safety · 安全与隐私

## Network behavior

Default settings work offline. Selecting Codex weekly usage enables automatic checks through the signed client. There is no application analytics, update check, chat archive, browser extension or developer-operated relay.

| Action | Recipient | Payload |
| --- | --- | --- |
| Click a pet linked to a supported weekly service | Codex Windows app or default browser (Muse, Claude, OpenRouter) | Fixed app ID or URL only. No prompts, keys or usage data. The browser may use its existing session. |
| Send a question | The selected API endpoint | Authentication if configured, model, current text, optional system instruction and generation parameters |
| Confirm a connection test | The address displayed in the confirmation | Authentication if configured, model and a fixed test message |
| Refresh supported balances or finish a successful question in balance mode | The matching official DeepSeek or OpenRouter API | Authenticated read request without local meter values or prior messages |

An API key must reach the chosen provider to authenticate a remote request. No credentials, conversations or balance records go to this project's authors. Answers are displayed as plain text. Remote services may retain submitted data, bill canceled requests or route messages onward. Only use endpoints you trust. HTTPS is required outside supported loopback addresses. Locally installed servers can relay traffic independently of the desktop program. See [provider behavior](PROVIDERS.md).

## Weekly subscription mode

Optional local sources read only the selected file. Muse reads the remaining percentage written by an existing sync tool. The app does not install that tool, inspect browser sessions or contact Muse. The status line helpers receive JSON over standard input and store only filtered weekly fields locally in weekly-claude.json or weekly-agy.json. Custom file paths are part of local settings. Never commit usage files. OpenRouter weekly key caps use the same authenticated official key endpoint as the balance view. See [source details](WEEKLY.md).

Manual entries persist locally in plain settings as a percentage and reset time. When selected, Codex checks run on startup, after saving, every three minutes (including in the tray) and on manual refresh. Each check starts the signed client under %LOCALAPPDATA%\OpenAI\Codex\bin with analytics disabled for that invocation. It issues initialize and account/rateLimits/read over standard I/O. The client manages its own login and contacts its service. The app never reads credential files or passes pet keys to the CLI. Two pets using this source share the same Codex account. Live readings expire in memory.

手动记录的已用比例和重置时间保存在本机配置中。选择 Codex 周用量后，启动、保存、手动刷新及每 3 分钟（包括隐藏到托盘时）会调用本机签名客户端，由其使用自己的登录状态查询周用量。不会读取登录文件或传递角色密钥。实时读数仅在内存中保留。

## Storage and removal

- The application uses [Windows Credential Manager](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credwritew) generic credentials under `AI-Battle-Pets/`, scoped to the Windows user and local machine. Targets include the pet slot, a random identifier and a hash of the provider and exact base URL. Keys are transient strings in process memory. The vault does not isolate secrets from malicious code already running as that Windows user.
- `%LOCALAPPDATA%\AI-Battle-Pets\settings.json` stores the editable fields, including prompts and server addresses, plus credential references. **Never paste keys, sensitive conversations or credentials into any field except API Key.** Names and prompts are plain local text. No plaintext fallback key store is provided.
- `usage-*.json` stores only aggregate counts and availability flags for a slot, endpoint, model and credential reference. Saving with the reset checkbox resets the selected profile's counts. Other profiles can retain separate files. No raw API response is written there.
- `packs\` contains imported media. `plugins\` contains restricted provider definitions. Imports are local and immediate. Keep your own proof of authorization. Only use trusted files. File structure checks do not establish rights or guarantee that a media decoder is free of bugs.
- Close the app from the tray before uninstalling. Remove the extracted program folder. If you also want to erase local data, remove its specific local application data folder and only the matching `AI-Battle-Pets/` entries in Windows Credential Manager. Deleting local files cannot revoke a key at its provider. A crash while changing credentials can leave unused targets.
- If a key might have escaped, revoke or rotate it at the original service. Do not attach local configuration files, private prompts, credentials, user artwork or screenshots of balances to public issues.

## 中文说明

默认本机运行，不做应用遥测、浏览器抓取或开发者中转。发送问题时，**用户选定的服务**会收到认证所需的密钥、本次问题、提示词和模型参数。测试连接会确认目的地址并发送固定测试文本。仅在手动刷新或额度模式成功提问后，向受支持的官方接口查询余额。本机统计、历史对话和个人额度不会作为模型上下文发送。

Windows 凭据管理器按当前用户和本机存储 API 密钥。程序会在内存中短暂持有明文。请保护 Windows 登录账户。角色名、地址和提示词保存在本机明文配置中，切勿把密钥粘贴到这些字段。云端保留和计费策略由服务商决定，本地服务也可能自行联网。

从托盘退出后可删除解压目录。如需彻底移除数据，另行删除 `%LOCALAPPDATA%\AI-Battle-Pets` 和 Windows 凭据管理器中以 `AI-Battle-Pets/` 开头的对应条目。应用异常退出或无效配置被替换可能留下未引用的凭据。若怀疑泄露，请在服务商端撤销或轮换相应密钥。请勿把旧安装包、私人配置、用量截图或凭证提交到公开仓库。
