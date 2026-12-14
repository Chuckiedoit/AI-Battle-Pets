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
            Ui.Label(left, "模型连接", 17, 12, 156, 30).Font = Ui.Heading;
            Ui.Button(left, "导入插件", 293, 12, 99).Click += delegate { ImportPlugin(); };
            Ui.Label(left, "服务商", 18, 55, 82);
            provider = Ui.List(left, "服务商", 104, 54, 288);
            serviceInfo = Ui.Label(left, "", 18, 82, 374, 25, true);
            Ui.Label(left, "模型 ID", 18, 115, 82);
            model = Ui.Input(left, "模型 ID", 104, 114, 288, 160);
            Ui.Label(left, "基础地址", 18, 151, 82);
            endpoint = Ui.Input(left, "API Endpoint", 104, 150, 288, 512);
            Ui.Label(left, "API Key", 18, 187, 82);
            key = Ui.Input(left, "API Key", 104, 186, 288, 1024);
            key.UseSystemPasswordChar = true;
            keyInfo = Ui.Label(left, "", 18, 215, 267, 28, true);
            remove = Ui.Check(left, "删除密钥", 295, 216, 103, false);
            Ui.Label(left, "角色提示词", 18, 251, 250);
            prompt = Ui.Input(left, "角色提示词", 18, 280, 374, 2048);
            prompt.Multiline = true;
            prompt.ScrollBars = ScrollBars.Vertical;
            prompt.Height = 80;
            prompt.AcceptsReturn = true;
            Ui.Label(left, "仅密钥存入 Windows 凭据管理器。提示词请勿包含机密。", 18, 365, 374, 26, true);
            probe = Ui.Button(left, "测试连接", 18, 407, 104, 35);
            probe.BackColor = Ui.Teal;
            probe.ForeColor = Color.White;
            probe.Click += delegate { Test(); };
            status = Ui.Label(left, "发送一条测试消息，可能产生 API 费用。", 134, 394, 260, 62, true);

            Ui.Label(right, "角色外观", 17, 12, 150, 30).Font = Ui.Heading;
            preview = Ui.Put(right, new PictureBox { BackColor = Ui.Pale }, 18, 52, 86, 86);
            Ui.Label(right, "名称", 117, 53, 56);
            nameBox = Ui.Input(right, "角色名称", 175, 52, 201, 20);
            Ui.Label(right, "素材包", 117, 91, 58);
            art = Ui.List(right, "角色素材包", 175, 90, 201);
            Ui.Button(right, "导入角色包", 117, 128, 122).Click += delegate { ImportPack(false); };
            Ui.Button(right, "用图片制作", 250, 128, 126).Click += delegate { ImportPack(true); };
            Ui.Put(right, new Panel { BackColor = Ui.Pale }, 18, 176, 358, 2);
            Ui.Label(right, "血量与计量", 17, 192, 160, 28).Font = Ui.Heading;
            reset = Ui.Check(right, "保存时重置计数", 228, 193, 155, false);
            Ui.Label(right, "显示模式", 18, 233, 90);
            Mode = Ui.List(right, "血量模式", 112, 232, 264);
            Mode.Items.AddRange(new[] { "模拟对战", "真实剩余额度", "Token 消耗", "API 请求次数", "自定义预算", "手动血量" });
            amountTitle = Ui.Label(right, "", 18, 270, 92);
            currency = Ui.List(right, "币种", 292, 269, 84);
            currency.Items.AddRange(new[] { "USD", "CNY" });
            currency.SelectedItem = current.Currency;
            manual = Ui.Number(right, "手动血量", 112, 269, 264, 0, 100, current.Manual);
            tokens = Ui.Number(right, "Token 上限", 112, 269, 264, 1, Int32.MaxValue, current.TokenLimit);
            requests = Ui.Number(right, "请求次数上限", 112, 269, 264, 1, Int32.MaxValue, current.RequestLimit);
            budget = Ui.Number(right, "预算上限", 112, 269, 170, .0001m, 100000000, current.Budget, 4);
            scale = Ui.Number(right, "满格基准金额", 112, 269, 170, .0001m, 100000000, current.QuotaScale, 4);
            priceIn = Ui.Label(right, "输入价", 18, 307, 60);
            priceOut = Ui.Label(right, "输出价", 204, 307, 60);
            rateIn = Ui.Number(right, "每百万输入 Token 单价", 80, 306, 108, 0, 1000000, current.InputRate, 5, .1m);
            rateOut = Ui.Number(right, "每百万输出 Token 单价", 268, 306, 108, 0, 1000000, current.OutputRate, 5, .1m);
            hpInfo = Ui.Label(right, "", 18, 339, 358, 62, true);
            Ui.Label(right, "当前  ·  " + host.HpText(index), 18, 403, 356, 23).ForeColor = Ui.Teal;
            Ui.Label(right, host.HpDetail(index), 18, 426, 358, 30, true);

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
                status.Text = "地址已变更，请核实后重新测试。";
                RefreshHints();
            };
            key.TextChanged += delegate { status.Text = "密钥已变更，请重新测试。"; };
            model.TextChanged += delegate { if (!Busy) status.Text = "模型已变更，请重新测试。"; };
            remove.CheckedChanged += delegate { key.Clear(); RefreshHints(); };
            Mode.SelectedIndexChanged += delegate { RefreshHints(); };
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

        void RefreshHints()
        {
            if (updating) return;
            var p = Draft();
            bool official = p.Endpoint.TrimEnd('/') == host.Providers.DefaultEndpoint(p.Provider).TrimEnd('/');
            serviceInfo.Text = official ? host.Providers.Description(p.Provider) : "自定义地址 · 请确认运营方、计费方式与隐私政策。";
            bool saved = current.CredentialId != null;
            remove.Enabled = saved && current.SameService(p);
            key.Enabled = !remove.Checked && p.Provider != "ollama";
            keyInfo.Text = p.Provider == "ollama" ? "仅限回环地址，无需密钥。" :
                remove.Checked ? "保存后删除原密钥。" :
                !current.SameService(p) && saved ? "地址已变更，保存后删除旧密钥。" :
                saved ? "留空保留原密钥，输入可替换。" :
                host.Providers.NeedsKey(p) ? "填入该服务专用密钥后才能提问。" : "本机兼容服务可不填密钥。";
            HpMode m = p.Mode;
            manual.Visible = m == HpMode.Manual;
            tokens.Visible = m == HpMode.Tokens;
            requests.Visible = m == HpMode.Requests;
            scale.Visible = m == HpMode.Quota;
            budget.Visible = rateIn.Visible = rateOut.Visible = priceIn.Visible = priceOut.Visible = m == HpMode.Budget;
            currency.Visible = m == HpMode.Quota || m == HpMode.Budget;
            amountTitle.Text = new[] { "", "满格金额", "Token 上限", "次数上限", "总预算", "血量 (%)" }[(int)m];
            hpInfo.Top = m == HpMode.Simulation ? 272 : m == HpMode.Budget ? 335 : 300;
            hpInfo.Height = 400 - hpInfo.Top;
            hpInfo.TextAlign = ContentAlignment.TopLeft;
            hpInfo.Text = new[] {
                "离线对战。命中时扣除模拟血量，击倒后下一场自动回满。\n\n单击提问，双击开战，连续点击加速。拖动血条或角色可移动。",
                host.Providers.HasQuota(p)
                    ? (p.Provider == "openrouter" ? "读取密钥的剩余限额（USD），未设上限时不可用。" : "读取官方 API 单币种余额，币种须与接口返回一致。")
                       + "\n满格金额由你设定。保存后右键刷新，5 分钟后过期。"
                    : "额度不可用。此服务或地址缺少已支持的官方查询接口。不会读取订阅用量，也不会估算余额。",
                "统计本机成功回复的输入和输出 Token。缺失统计时显示不可用。切换模型或密钥会切换计数。",
                "统计本机发出的提问尝试，包括失败和取消的请求。连接测试和查询余额单独处理。",
                "单价单位为每百万 Token。按当前单价重算本地估算值，不含阶梯折扣。达到预算不会阻止继续调用。",
                "手动设置 0 至 100 的百分比。对战与提问均不会改变该数值。"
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
                    using (var picker = new OpenFileDialog { Title = "选择自有或已获授权的角色包", Filter = "角色清单|pet.json" })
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
                using (var picker = new OpenFileDialog { Filter = "声明式插件|*.json", Title = "导入服务商定义" })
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
                if (host.Providers.NeedsKey(p) && secret.Length == 0) throw new UserError("请先填写 API Key。");
                if (MessageBox.Show(this, "向以下地址发送单条测试消息，可能计费。测试不计入本地血量。\n\n" +
                    p.Endpoint + "\n" + p.Model + "\n\n仅发送认证信息和测试文本，不发送角色提示词或对话历史。",
                    "测试连接", MessageBoxButtons.OKCancel, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                pending = new CancellationTokenSource();
                provider.Enabled = endpoint.Enabled = model.Enabled = key.Enabled = remove.Enabled = false;
                probe.Text = "取消测试";
                status.Text = "正在等待模型响应…";
                await host.Providers.AskAsync(p, secret, "Reply with OK.", pending.Token);
                if (!IsDisposed) status.Text = "连接成功  ·  " + p.Model;
            }
            catch (Exception ex) { if (!IsDisposed) status.Text = UserError.Safe(ex); }
            finally
            {
                if (pending != null) pending.Dispose();
                pending = null;
                if (!IsDisposed)
                {
                    probe.Text = "测试连接";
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
