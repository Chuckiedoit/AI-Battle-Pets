using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BattlePets
{
    internal sealed class PetEditor : UserControl
    {
        readonly DesktopHost host;
        readonly int side;
        readonly PetConfig current;
        readonly TextBox nameBox, model, endpoint, key, prompt;
        readonly ComboBox provider, art;
        internal readonly ComboBox Mode;
        internal readonly ComboBox WeekSource;
        internal readonly TextBox filePath, group;
        readonly Button browse;
        internal readonly NumericUpDown WeekUsed;
        internal readonly DateTimePicker WeekReset;
        readonly Label usedLabel, resetLabel;
        readonly ComboBox currency;
        readonly CheckBox remove, reset;
        readonly NumericUpDown manual, tokens, requests, budget, rateIn, rateOut, scale;
        readonly Label serviceInfo, keyInfo, hpInfo, amountTitle, priceIn, priceOut, status;
        readonly Button probe;
        readonly PictureBox preview;
        bool updating;
        CancellationTokenSource pending;
        public event Action NameChangedByUser;
        internal bool Busy { get { return pending != null; } }
        internal string PetName { get { return nameBox.Text.Trim(); } }
        internal string Secret { get { return key.Enabled ? key.Text : ""; } }
        internal bool RemoveKey { get { return remove.Checked; } }
        internal bool Reset { get { return reset.Checked; } }

        internal PetEditor(DesktopHost owner, int index)
        {
            host = owner;
            side = index;
            current = host.Config.Pets[side];
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Pale;
            Size = new Size(856, 482);
            updating = true;
            var left = Ui.Put(this, new Panel { BackColor = Color.White }, 18, 16, 411, 466);
            var right = Ui.Put(this, new Panel { BackColor = Color.White }, 443, 16, 395, 466);
            Ui.Label(left, L.T("模型连接", "Connection"), 17, 12, 156, 30).Font = Ui.Heading;
            Ui.Button(left, L.T("导入插件", "Add plugin"), 293, 12, 99).Click += delegate { ImportPlugin(); };
            Ui.Label(left, L.T("服务商", "Provider"), 18, 55, 82);
            provider = Ui.List(left, L.T("服务商", "Provider"), 104, 54, 288);
            serviceInfo = Ui.Label(left, "", 18, 82, 374, 25, true);
            Ui.Label(left, L.T("模型 ID", "Model ID"), 18, 115, 82);
            model = Ui.Input(left, L.T("模型 ID", "Model ID"), 104, 114, 288, 160);
            Ui.Label(left, L.T("基础地址", "Base URL"), 18, 151, 82);
            endpoint = Ui.Input(left, "API Endpoint", 104, 150, 288, 512);
            Ui.Label(left, "API Key", 18, 187, 82);
            key = Ui.Input(left, "API Key", 104, 186, 288, 1024);
            key.UseSystemPasswordChar = true;
            keyInfo = Ui.Label(left, "", 18, 215, 267, 28, true);
            remove = Ui.Check(left, L.T("删除密钥", "Delete key"), 295, 216, 103, false);
            Ui.Label(left, L.T("角色提示词", "Instructions"), 18, 251, 250);
            prompt = Ui.Input(left, L.T("角色提示词", "Instructions"), 18, 280, 374, 2048);
            prompt.Multiline = true;
            prompt.ScrollBars = ScrollBars.Vertical;
            prompt.Height = 80;
            prompt.AcceptsReturn = true;
            Ui.Label(left, L.T("仅密钥存入 Windows 凭据管理器。提示词请勿包含机密。", "Keys use Windows Credential Manager. Keep prompts private."), 18, 365, 374, 26, true);
            probe = Ui.Button(left, L.T("测试连接", "Test API"), 18, 407, 104, 35);
            probe.BackColor = Ui.Teal;
            probe.ForeColor = Color.White;
            probe.Click += delegate { Test(); };
            status = Ui.Label(left, L.T("发送一条测试消息，可能产生 API 费用。", "A short test message may incur API charges."), 134, 394, 260, 62, true);

            Ui.Label(right, L.T("角色外观", "Appearance"), 17, 12, 150, 30).Font = Ui.Heading;
            preview = Ui.Put(right, new PictureBox { BackColor = Ui.Pale }, 18, 52, 86, 86);
            Ui.Label(right, L.T("名称", "Name"), 117, 53, 56);
            nameBox = Ui.Input(right, L.T("角色名称", "Pet name"), 175, 52, 201, 20);
            Ui.Label(right, L.T("素材包", "Pack"), 117, 91, 58);
            art = Ui.List(right, L.T("角色素材包", "Pet pack"), 175, 90, 201);
            Ui.Button(right, L.T("导入角色包", "Import pack"), 117, 128, 122).Click += delegate { ImportPack(false); };
            Ui.Button(right, L.T("用图片制作", "Create pack"), 250, 128, 126).Click += delegate { ImportPack(true); };
            Ui.Put(right, new Panel { BackColor = Ui.Pale }, 18, 176, 358, 2);
            Ui.Label(right, L.T("血量与计量", "Health meter"), 17, 192, 160, 28).Font = Ui.Heading;
            reset = Ui.Check(right, L.T("保存时重置计数", "Reset on save"), 228, 193, 155, false);
            Ui.Label(right, L.T("显示模式", "Mode"), 18, 233, 90);
            Mode = Ui.List(right, L.T("血量模式", "Health mode"), 112, 232, 264);
            Mode.Items.AddRange(new[] { L.T("模拟对战", "Simulated battle"), L.T("真实剩余额度", "API balance"), L.T("Token 消耗", "Token usage"), L.T("API 请求次数", "API requests"), L.T("自定义预算", "Custom budget"), L.T("手动血量", "Manual HP") });
            Mode.Items.Add(L.T("每周订阅用量", "Weekly subscription usage"));
            amountTitle = Ui.Label(right, "", 18, 270, 92);
            WeekSource = Ui.List(right, L.T("用量来源", "Usage source"), 112, 269, 264);
            WeekSource.Items.AddRange(WeeklyFiles.Names());
            WeekSource.SelectedIndex = (int)current.WeeklyKind;
            filePath = Ui.Input(right, "Weekly file", 18, 302, 254, 260);
            group = Ui.Input(right, "Quota bucket", 18, 333, 139, 55);
            group.Text = current.WeeklyBucket ?? "gemini-weekly";
            browse = Ui.Button(right, L.T("选择文件", "Browse"), 279, 300, 97);
            browse.Click += delegate {
                using (var open = new OpenFileDialog { Filter = WeekSource.SelectedIndex == (int)WeeklySource.Muse
                    ? "Muse|muse_hp.txt" : "JSON|*.json" })
                    if (open.ShowDialog(this) == DialogResult.OK) filePath.Text = open.FileName;
            };
            SetWeeklyPath();
            usedLabel = Ui.Label(right, L.T("已用 (%)", "Used (%)"), 18, 302, 90);
            WeekUsed = Ui.Number(right, "Used %", 112, 301, 264, 0, 100, current.WeekUsed ?? 0);
            resetLabel = Ui.Label(right, L.T("重置时间", "Resets at"), 18, 334, 90);
            WeekReset = Ui.Put(right, new DateTimePicker { Format = DateTimePickerFormat.Custom,
                CustomFormat = "yyyy-MM-dd HH:mm", ShowCheckBox = true, Font = Ui.Body,
                AccessibleName = "Reset (local time)" }, 112, 333, 264, 26);
            WeekReset.Value = current.ResetUnix > 0 ? DateTimeOffset.FromUnixTimeSeconds(current.ResetUnix).LocalDateTime :
                DateTime.Now.AddDays(7).AddMinutes(-1);
            WeekReset.Checked = current.WeekUsed.HasValue;
            currency = Ui.List(right, L.T("币种", "Currency"), 292, 269, 84);
            currency.Items.AddRange(new[] { "USD", "CNY" });
            currency.SelectedItem = current.Currency;
            manual = Ui.Number(right, L.T("手动血量", "Manual HP"), 112, 269, 264, 0, 100, current.Manual);
            tokens = Ui.Number(right, L.T("Token 上限", "Token cap"), 112, 269, 264, 1, Int32.MaxValue, current.TokenLimit);
            requests = Ui.Number(right, L.T("请求次数上限", "Request limit"), 112, 269, 264, 1, Int32.MaxValue, current.RequestLimit);
            budget = Ui.Number(right, L.T("预算上限", "Budget cap"), 112, 269, 170, .0001m, 100000000, current.Budget, 4);
            scale = Ui.Number(right, L.T("满格基准金额", "Full bar amount"), 112, 269, 170, .0001m, 100000000, current.QuotaScale, 4);
            priceIn = Ui.Label(right, L.T("输入价", "Input"), 18, 307, 60);
            priceOut = Ui.Label(right, L.T("输出价", "Output"), 204, 307, 60);
            rateIn = Ui.Number(right, L.T("每百万输入 Token 单价", "Input price per million tokens"), 80, 306, 108, 0, 1000000, current.InputRate, 5, .1m);
            rateOut = Ui.Number(right, L.T("每百万输出 Token 单价", "Output price per million tokens"), 268, 306, 108, 0, 1000000, current.OutputRate, 5, .1m);
            hpInfo = Ui.Label(right, "", 18, 339, 358, 62, true);
            Ui.Label(right, L.T("当前  ·  ", "Current  ·  ") + host.HpText(index), 18, 403, 356, 23).ForeColor = Ui.Teal;
            string detail = host.HpDetail(index);
            if (current.Mode == HpMode.Weekly && detail.Contains("\n"))
                detail = detail.Substring(detail.IndexOf('\n') + 1);
            Ui.Label(right, detail, 18, 425, 358, 38, true);

            UpdateLists();
            provider.SelectedItem = current.Provider;
            art.SelectedItem = current.ArtId;
            nameBox.Text = current.Name;
            model.Text = current.Model;
            endpoint.Text = current.Endpoint;
            prompt.Text = current.Prompt;
            Mode.SelectedIndex = (int)current.Mode;
            updating = false;
            provider.SelectedIndexChanged += delegate {
                if (updating || provider.SelectedIndex < 0) return;
                string id = provider.Text;
                model.Text = host.Providers.DefaultModel(id);
                endpoint.Text = host.Providers.DefaultEndpoint(id);
                key.Clear();
                remove.Checked = false;
                RefreshHints();
            };
            endpoint.TextChanged += delegate {
                remove.Checked = false;
                key.Clear();
                status.Text = L.T("地址已变更，请核实后重新测试。", "Address changed. Verify it and test again.");
                RefreshHints();
            };
            key.TextChanged += delegate { status.Text = L.T("密钥已变更，请重新测试。", "Key changed. Test again."); };
            model.TextChanged += delegate { if (!Busy) status.Text = L.T("模型已变更，请重新测试。", "Model changed. Test again."); };
            remove.CheckedChanged += delegate { key.Clear(); RefreshHints(); };
            Mode.SelectedIndexChanged += delegate { RefreshHints(); };
            WeekSource.SelectedIndexChanged += delegate { SetWeeklyPath(); RefreshHints(); };
            art.SelectedIndexChanged += delegate { if (!updating) Preview(); };
            nameBox.TextChanged += delegate { if (NameChangedByUser != null) NameChangedByUser(); };
            Preview();
            RefreshHints();
        }

        internal void UpdateLists()
        {
            bool prior = updating;
            updating = true;
            string saved = provider.Text, visual = art.Text;
            provider.Items.Clear();
            provider.Items.AddRange(host.Providers.Ids);
            provider.SelectedItem = saved;
            art.Items.Clear();
            art.Items.AddRange(host.Library.Ids);
            art.SelectedItem = visual;
            updating = prior;
        }

        internal PetConfig Draft()
        {
            var p = current.Copy();
            p.Name = PetName;
            p.ArtId = art.Text;
            p.Provider = provider.Text;
            p.Model = model.Text.Trim();
            p.Endpoint = endpoint.Text.Trim();
            p.Prompt = prompt.Text;
            p.Mode = (HpMode)Mode.SelectedIndex;
            p.Source = (WeeklySource)WeekSource.SelectedIndex;
            p.CodexWeekly = p.Source == WeeklySource.Codex;
            p.WeeklyFile = WeeklyFiles.Local(p.WeeklyKind) && filePath.Text.Trim() != WeeklyFiles.DefaultPath(p.WeeklyKind)
                ? filePath.Text.Trim() : null;
            p.WeeklyBucket = p.Source == WeeklySource.Antigravity ? group.Text.Trim() : null;
            p.WeekUsed = WeekReset.Checked && p.Source == WeeklySource.Manual ? (int?)WeekUsed.Value : null;
            p.ResetUnix = p.WeekUsed.HasValue ? new DateTimeOffset(WeekReset.Value).ToUnixTimeSeconds() : 0;
            p.Manual = (int)manual.Value;
            p.TokenLimit = (int)tokens.Value;
            p.RequestLimit = (int)requests.Value;
            p.Budget = budget.Value;
            p.QuotaScale = scale.Value;
            p.InputRate = rateIn.Value;
            p.OutputRate = rateOut.Value;
            p.Currency = currency.Text;
            return p;
        }

        void SetWeeklyPath()
        {
            var source = (WeeklySource)WeekSource.SelectedIndex;
            filePath.Text = source == current.WeeklyKind && !String.IsNullOrEmpty(current.WeeklyFile)
                ? current.WeeklyFile : WeeklyFiles.DefaultPath(source);
            filePath.SelectionStart = filePath.Text.Length;
            filePath.ScrollToCaret();
        }

        void RefreshHints()
        {
            if (updating) return;
            var p = Draft();
            bool official = p.Endpoint.TrimEnd('/') == host.Providers.DefaultEndpoint(p.Provider).TrimEnd('/');
            serviceInfo.Text = official ? host.Providers.Description(p.Provider) : L.T("自定义地址 · 请确认运营方、计费方式与隐私政策。", "Custom URL · Verify the operator, fees and privacy terms.");
            bool saved = current.CredentialId != null;
            remove.Enabled = saved && current.SameService(p);
            key.Enabled = !remove.Checked && p.Provider != "ollama";
            keyInfo.Text = p.Provider == "ollama" ? L.T("仅限回环地址，无需密钥。", "Loopback only. No key needed.") :
                remove.Checked ? L.T("保存后删除原密钥。", "Saving removes the previous key.") :
                !current.SameService(p) && saved ? L.T("地址已变更，保存后删除旧密钥。", "Saving drops the old endpoint key.") :
                saved ? L.T("留空保留原密钥，输入可替换。", "Leave blank to keep the saved key.") :
                host.Providers.NeedsKey(p) ? L.T("填入该服务专用密钥后才能提问。", "Enter a separate key for this service.") : L.T("本机兼容服务可不填密钥。", "Key optional for local compatible APIs.");
            HpMode m = p.Mode;
            manual.Visible = m == HpMode.Manual;
            tokens.Visible = m == HpMode.Tokens;
            requests.Visible = m == HpMode.Requests;
            scale.Visible = m == HpMode.Quota;
            budget.Visible = rateIn.Visible = rateOut.Visible = priceIn.Visible = priceOut.Visible = m == HpMode.Budget;
            currency.Visible = m == HpMode.Quota || m == HpMode.Budget;
            WeekSource.Visible = m == HpMode.Weekly;
            browse.Visible = filePath.Visible = m == HpMode.Weekly && WeeklyFiles.Local(p.WeeklyKind);
            group.Visible = m == HpMode.Weekly && p.WeeklyKind == WeeklySource.Antigravity;
            usedLabel.Visible = resetLabel.Visible = WeekReset.Visible = WeekUsed.Visible =
                m == HpMode.Weekly && p.WeeklyKind == WeeklySource.Manual;
            if (m == HpMode.Weekly)
            {
                amountTitle.Text = L.T("来源", "Source");
                hpInfo.Top = p.CodexWeekly || p.WeeklyKind == WeeklySource.OpenRouter ? 305 :
                    p.WeeklyKind == WeeklySource.Manual || p.WeeklyKind == WeeklySource.Antigravity ? 362 : 333;
                hpInfo.Height = 400 - hpInfo.Top;
                hpInfo.TextAlign = ContentAlignment.TopLeft;
                hpInfo.Text = p.CodexWeekly
                    ? L.T("保存后右键「刷新用量」，读取本机 Codex CLI 登录账号的 7 天窗口。与角色 API Key 无关。两侧选择此项会共用同一订阅读数。",
                        "Save, then right-click → Refresh usage. Both pets share the local Codex CLI account. The pet API key is separate. Only a 7-day window is accepted.")
                    : L.T("按订阅页填已用比例，勾选本地重置时间才启用。血条显示剩余比例，到期后需重新记录。",
                        "Check the local reset time to apply. HP shows the remaining share. Update after reset.");
                switch (p.WeeklyKind)
                {
                    case WeeklySource.Muse:
                        hpInfo.Text = L.T("自动定位下载目录中的 PetDesk。每 30 秒只读 muse_hp.txt 的剩余比例，依赖已有的 Muse 同步。文件超过 5 分钟失效。",
                            "Reads remaining % from PetDesk's muse_hp.txt every 30 seconds. Keep your existing Muse sync running. Files expire after 5 minutes.");
                        break;
                    case WeeklySource.Claude:
                        hpInfo.Text = L.T("读取 Claude Code 状态栏七天用量。需配置状态栏导出或选择本地 JSON，详见使用说明。",
                            "Reads seven_day from Claude Code status line JSON. Configure export or browse to a local snapshot. See README.");
                        break;
                    case WeeklySource.Antigravity:
                        hpInfo.Text = L.T("读取状态栏 JSON。填写周模型组 ID，详见使用说明。",
                            "Status line JSON. Enter the weekly bucket ID above. See README.");
                        break;
                    case WeeklySource.Export:
                        hpInfo.Text = L.T("选择可信来源导出的周用量 JSON。仅接受 7 天窗口和有效的重置时间。格式详见使用说明。",
                            "Choose a trusted weekly JSON export. Requires a 7-day window and a valid reset time. See README.");
                        break;
                    case WeeklySource.OpenRouter:
                        hpInfo.Text = L.T("仅适用于 OpenRouter 官方地址和按周重置的 API 密钥。保存后右键刷新用量。这是密钥上限，与订阅分开。",
                            "Requires the official OpenRouter URL and a weekly capped API key. Save and refresh usage. This measures a key cap, separate from subscriptions.");
                        break;
                }
                return;
            }
            amountTitle.Text = new[] { "", L.T("满格金额", "Full bar"), L.T("Token 上限", "Token cap"), L.T("次数上限", "Call limit"), L.T("总预算", "Budget"), L.T("血量 (%)", "HP (%)") }[(int)m];
            hpInfo.Top = m == HpMode.Simulation ? 272 : m == HpMode.Budget ? 335 : 300;
            hpInfo.Height = 400 - hpInfo.Top;
            hpInfo.TextAlign = ContentAlignment.TopLeft;
            hpInfo.Text = new[] {
                L.T("离线对战。命中时扣除模拟血量，击倒后下一场自动回满。\n\n单击提问，双击开战，连续点击加速。拖动血条或角色可移动。", "Offline battle. A hit reduces simulated HP. The next match after a knockout restores it.\n\nClick to ask. Double-click to battle. Tap repeatedly to speed up. Drag a pet or bar to move."),
                host.Providers.HasQuota(p)
                    ? (p.Provider == "openrouter" ? L.T("读取密钥的剩余限额（USD），未设上限时不可用。", "Shows remaining USD on a capped key only.") : L.T("读取官方 API 单币种余额，币种须与接口返回一致。", "Match the currency to the official API balance."))
                       + L.T("\n满格金额由你设定。保存后右键刷新，5 分钟后过期。", "\nSet the amount for a full bar. Refresh via the menu after saving. Expires after 5 minutes.")
                    : L.T("额度不可用。此服务或地址缺少已支持的官方查询接口。不会读取订阅用量，也不会估算余额。", "No supported balance API at this address. Subscription data and estimated balances are excluded."),
                L.T("统计本机成功回复的输入和输出 Token。缺失统计时显示不可用。切换模型或密钥会切换计数。", "Counts reported input and output tokens for successful replies. Each model and key has separate totals."),
                L.T("统计本机发出的提问尝试，包括失败和取消的请求。连接测试和查询余额单独处理。", "Counts local question attempts including failed and canceled calls. Excludes tests and balance requests."),
                L.T("单价单位为每百万 Token。按当前单价重算本地估算值，不含阶梯折扣。达到预算不会阻止继续调用。", "Prices per million tokens. Estimates use current rates. Reaching the budget does not block calls."),
                L.T("手动设置 0 至 100 的百分比。对战与提问均不会改变该数值。", "Set any value from 0 to 100. Battles and questions leave it unchanged.")
            }[(int)m];
        }

        void Preview()
        {
            var old = preview.Image;
            preview.Image = null;
            if (old != null) old.Dispose();
            try
            {
                using (var asset = host.Library.Load(art.Text))
                {
                    var bitmap = new Bitmap(86, 86);
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(asset.Frame("idle", 0), 3, 3, 80, 80);
                    }
                    if (side == 1) bitmap.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    preview.Image = bitmap;
                }
            }
            catch (Exception ex) { Ui.Error(this, ex); }
        }

        void ImportPack(bool build)
        {
            try
            {
                string id;
                if (build)
                {
                    using (var builder = new PackBuilder(host.Library))
                    {
                        if (builder.ShowDialog(this) != DialogResult.OK) return;
                        id = builder.ImportedId;
                    }
                }
                else
                {
                    using (var picker = new OpenFileDialog { Title = L.T("选择自有或已获授权的角色包", "Choose a pet pack you have permission to use"), Filter = L.T("角色清单|pet.json", "Pet manifest|pet.json") })
                    {
                        if (picker.ShowDialog(this) != DialogResult.OK) return;
                        id = host.Library.Import(picker.FileName);
                    }
                }
                UpdateLists();
                art.SelectedItem = id;
            }
            catch (Exception ex) { Ui.Error(this, ex); }
        }

        void ImportPlugin()
        {
            if (Busy) return;
            try
            {
                using (var picker = new OpenFileDialog { Filter = L.T("声明式插件|*.json", "Declarative plugin|*.json"), Title = L.T("导入服务商定义", "Import provider definition") })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    host.Providers.Import(picker.FileName);
                    UpdateLists();
                    provider.SelectedIndex = provider.Items.Count - 1;
                }
            }
            catch (Exception ex) { Ui.Error(this, ex); }
        }

        async void Test()
        {
            if (Busy) { pending.Cancel(); return; }
            try
            {
                var p = Draft();
                p.Prompt = "";
                host.Providers.Validate(p);
                string secret = host.KeyFor(side, p, Secret, RemoveKey);
                if (host.Providers.NeedsKey(p) && secret.Length == 0) throw new UserError(L.T("请先填写 API Key。", "Enter an API key first."));
                if (MessageBox.Show(this, L.T("向以下地址发送单条测试消息，可能计费。测试不计入本地血量。\n\n", "Send one test message to this address? Charges may apply. Tests do not affect local HP.\n\n") +
                    p.Endpoint + "\n" + p.Model + L.T("\n\n仅发送认证信息和测试文本，不发送角色提示词或对话历史。", "\n\nOnly authentication and test parameters are sent. No instructions or history."),
                    L.T("测试连接", "Test API"), MessageBoxButtons.OKCancel, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                pending = new CancellationTokenSource();
                provider.Enabled = endpoint.Enabled = model.Enabled = key.Enabled = remove.Enabled = false;
                probe.Text = L.T("取消测试", "Cancel test");
                status.Text = L.T("正在等待模型响应…", "Waiting for model…");
                await host.Providers.AskAsync(p, secret, "Reply with OK.", pending.Token);
                if (!IsDisposed) status.Text = L.T("连接成功  ·  ", "Connected  ·  ") + p.Model;
            }
            catch (Exception ex) { if (!IsDisposed) status.Text = UserError.Safe(ex); }
            finally
            {
                if (pending != null) pending.Dispose();
                pending = null;
                if (!IsDisposed)
                {
                    probe.Text = L.T("测试连接", "Test API");
                    provider.Enabled = endpoint.Enabled = model.Enabled = true;
                    RefreshHints();
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                if (pending != null) pending.Cancel();
                if (preview != null && preview.Image != null) preview.Image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
