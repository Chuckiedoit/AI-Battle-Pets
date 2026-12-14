# Weekly usage · 每周订阅用量

在 **设置 → 显示模式 → 每周订阅用量 → 来源** 中为两侧分别选择。血量表示剩余比例。右键 **刷新用量** 立即重读，**查看血量详情** 显示来源、已用、剩余和重置时间（如果有）。Codex 每 3 分钟自动同步，隐藏时也会同步。查询失败或读数超过 5 分钟会标记为已过期，周重置后不再显示。其他自动来源超过 5 分钟后显示不可用。不同服务的用量不会相加。

Select a source per pet under **Settings → Mode → Weekly subscription usage → Source**, then **Save both**. A 28% used reading gives 72% remaining HP. The bar rounds remaining percentages up to whole numbers. Right-click **Refresh usage** to check again and **Health details** for the breakdown. Missing or invalid data show as unavailable. Codex can display the last successful reading marked stale until the weekly reset.

## Muse on this PC · 本机 Muse

1. 选择 **Muse · local remaining %**。默认读取 Windows 下载目录下的 `PetDesk\muse_hp.txt`。文件在别处时点 **Browse** 选择同名文件。
2. 保持原有的 Muse 周用量同步运行。新版不安装旧版扩展，不读取 Cookie，也不请求 Muse 网页。仅在确认文件来源可信且记录的是每周剩余比例时使用。
3. 单击保存。文件只含 0–100 的整数剩余比例，程序不再反转血量。详情里的已用比例为 100 减去剩余比例。文件没有重置时间，程序会标明未知。
4. 如显示 N/A，请确认文件最近五分钟内有更新。右键刷新仅重新读取文件，不能让外部同步工具强制更新。没有旧版同步时可使用手动记录。

Muse depends on an existing local sync. This is a local reading, with no independent verification against a Muse billing service. It cannot report a reset date. Only trust a file you control. Local files are rechecked at startup, on save, on explicit refresh and every 30 seconds while the overlay is active. Network drives and linked files are blocked. Freshness uses the file modification time, so do not manually touch old files.

## Local CLI sources · 命令行客户端

- **Codex**. Checks run at startup, after saving and every three minutes, even when hidden. Failed checks retain the last value marked stale until reset. Right-click Refresh usage to call the [signed-in Codex client](https://developers.openai.com/codex/app-server/). Only a 10,080-minute window in the Codex bucket qualifies. Both pets share the signed-in account. No local export needed.
- **Claude Code**. The [status line interface](https://code.claude.com/docs/en/statusline) can supply `rate_limits.seven_day.used_percentage` and `resets_at` after a request on eligible accounts. The five-hour window is ignored.
- **Google Antigravity**. The [CLI status line](https://antigravity.google/docs/cli/statusline/) can supply a `quota` object. Enter the exact bucket ID ending in `-weekly`, such as `gemini-weekly`. It must include an enabled remaining fraction and an ISO reset timestamp with time zone. Count-only or five-hour limits are excluded.

Claude 和 Antigravity 需要各自客户端提供状态栏数据。可通过 **Browse** 选择仅含相应用量字段的本地 JSON。也可以让客户端的状态栏命令调用随附程序，自动过滤和保存。首次设置请先保留已有状态栏配置，下面是命令示例，路径需换成实际解压位置。状态栏会把 JSON 通过标准输入交给命令，直接双击程序不会生成导出。

The following are optional command examples for the respective client's status line settings. Use an absolute path to a trusted copy. Pick the matching command and preserve any existing custom status line. These commands expect the client's JSON on standard input. They never start a chat session.

```text
"C:\Apps\AI-Battle-Pets\AI-Battle-Pets.exe" --weekly-claude
"C:\Apps\AI-Battle-Pets\AI-Battle-Pets.exe" --weekly-agy
```

The filters write only weekly fields under `%LOCALAPPDATA%\AI-Battle-Pets` as `weekly-claude.json` or `weekly-agy.json`. The desktop app selects these paths automatically. It does not edit the CLI's settings. Active client updates are required to keep files fresh. Use only trusted clients. Raw status line payloads may contain private paths, so do not publish them.

## OpenRouter · API 密钥周上限

Choose the OpenRouter provider, its official base URL and a key with [weekly reset](https://openrouter.ai/docs/api/api-reference/api-keys/create-keys). On refresh the [current key API](https://openrouter.ai/docs/api/api-reference/api-keys/get-current-key) must explicitly report `limit_reset=weekly`, a positive cap and valid remaining amount. The reset is Monday 00:00 UTC. This reading measures the selected key's own weekly spending cap. It does not measure a consumer subscription or account credits.

仅限绑定 OpenRouter 官方地址和周限额密钥的角色。未设上限、日限额、月限额或自定义地址均不启用。无需管理密钥。

## Other services · 其他服务

If an authorized exporter can provide a weekly reading, select **Other · weekly JSON** and browse to a local JSON file. Use the following shape, replacing the example timestamp with the real next reset in Unix seconds. The supplied time must be in the next seven days. The app never executes commands from an imported file.

```json
{"windowDurationMins":10080,"usedPercent":28,"resetsAt":1800000000}
```

其他服务可接入符合上述格式的本地导出。时间使用实际的下次重置时刻，单位为 Unix 秒。没有可靠接口或授权导出时，选择手动记录，按订阅页填写已用比例并勾选重置时间。日限额、月限额、API 余额和本地 Token 统计都不能换算为真实订阅周用量。
