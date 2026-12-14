using System;

namespace BattlePets
{
    // Only local totals are serialized. A live balance is never written to disk.
    internal sealed class Usage
    {
        public long Requests { get; set; }
        public long Input { get; set; }
        public long Output { get; set; }
        public bool Missing { get; set; }
        public bool Unreadable { get; set; }

        public void Add(Reply reply)
        {
            if (reply.InputTokens == null || reply.OutputTokens == null) { Missing = true; return; }
            checked { Input += reply.InputTokens.Value; Output += reply.OutputTokens.Value; }
        }
    }

    internal sealed class Health
    {
        public readonly PetConfig Pet;
        public Usage Counters;
        public int Simulation = 100;
        public Balance Live;
        public DateTime Fetched;
        public string Status;
        public bool Querying;
        public WeeklyReading Weekly;
        public string WeeklyError;
        public WeeklyReading Snapshot
        {
            get
            {
                bool automatic = Pet.WeeklyKind != WeeklySource.Manual;
                var w = automatic ? Weekly : Pet.WeekUsed.HasValue
                    ? new WeeklyReading { Used = Pet.WeekUsed.Value, Reset = Pet.ResetUnix } : null;
                if (w == null || !w.Valid || (automatic && Stale) || (UsesCodex && WeeklyError != null)) return null;
                return w;
            }
        }
        internal bool UsesCodex { get { return Pet.Mode == HpMode.Weekly && Pet.WeeklyKind == WeeklySource.Codex; } }
        internal bool Historical
        {
            get { return UsesCodex && Weekly != null && Weekly.Valid && (Stale || WeeklyError != null); }
        }

        // A previous reading may be drawn, but cannot decide a live battle.
        internal int? DisplayPercent { get { return Historical ? 100 - Weekly.Used : Percent; } }

        internal void FinishCodex(WeeklyReading reading, DateTime now)
        {
            Querying = false;
            if (reading != null && reading.Valid)
            {
                Weekly = reading;
                Fetched = now;
                WeeklyError = null;
            }
            else
            {
                if (Weekly != null && !Weekly.Valid) Weekly = null;
                WeeklyError = L.T("未取得有效周读数，请检查官方客户端、登录状态和网络。",
                    "No valid weekly reading. Check the signed client, login and network.");
            }
        }

        public bool WriteFailed;

        public Health(PetConfig p, Usage counts)
        {
            Pet = p;
            Counters = counts;
            Status = L.T("尚未同步。右键选择刷新用量。", "No reading. Right-click to refresh usage.");
        }

        public decimal Cost
        {
            get { return (Counters.Input * Pet.InputRate + Counters.Output * Pet.OutputRate) / 1000000m; }
        }

        static int Remaining(decimal consumed, decimal limit)
        {
            if (consumed >= limit) return 0;
            if (consumed <= 0) return 100;
            return (int)Math.Ceiling((limit - consumed) * 100 / limit);
        }
        public int? Percent
        {
            get
            {
                switch (Pet.Mode)
                {
                    case HpMode.Quota:
                        if (Live == null || Live.Currency != Pet.Currency || Stale) return null;
                        return Remaining(Pet.QuotaScale - Live.Remaining, Pet.QuotaScale);
                    case HpMode.Tokens:
                        if (Counters.Missing) return null;
                        return Remaining((decimal)Counters.Input + Counters.Output, Pet.TokenLimit);
                    case HpMode.Budget:
                        if (Counters.Missing) return null;
                        return Remaining(Cost, Pet.Budget);
                    case HpMode.Requests:
                        if (Counters.Unreadable) return null;
                        return Remaining(Counters.Requests, Pet.RequestLimit);
                    case HpMode.Manual: return Pet.Manual;
                    case HpMode.Weekly:
                        var w = Snapshot;
                        return w == null ? (int?)null : 100 - w.Used;
                    default: return Simulation;
                }
            }
        }

        bool Stale { get { return DateTime.UtcNow - Fetched > TimeSpan.FromMinutes(5); } }
        static string Count(decimal n, bool compact)
        {
            if (!compact || n < 100000) return n.ToString("0");
            int scale = 0;
            while (n >= 1000 && scale < 6) { n /= 1000; scale++; }
            return (Math.Floor(n * 10) / 10).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                + " KMBTPE"[scale];
        }

        internal string Activity(bool compact)
        {
            if (Pet.Mode == HpMode.Weekly) return "";
            string tokens = Counters.Unreadable || Counters.Missing ? "N/A" :
                Count((decimal)Counters.Input + Counters.Output, compact);
            string calls = Counters.Unreadable ? "N/A" : Count(Counters.Requests, compact);
            return compact ? "Token " + tokens + "   ·   API " + calls :
                L.T("本机累计 Token ", "Local tokens ") + tokens + L.T("  ·  API 提问次数 ", "  ·  API attempts ") + calls;
        }
        public string Label
        {
            get
            {
                if (Historical) return L.T("已过期 ", "Stale ") + (100 - Weekly.Used) + "%";
                int? n = Percent;
                string mode = new[] { L.T("模拟", "Sim"), L.T("额度", "API"), "Token", L.T("请求", "Calls"), L.T("预算", "Cost"), L.T("手动", "HP"), L.T("周余", "Week") }[(int)Pet.Mode];
                if (Pet.Mode == HpMode.Weekly)
                {
                    switch (Pet.WeeklyKind)
                    {
                        case WeeklySource.Muse: mode = "Muse"; break;
                        case WeeklySource.Codex: mode = "Codex"; break;
                        case WeeklySource.Claude: mode = "Claude"; break;
                        case WeeklySource.Antigravity: mode = "AGY"; break;
                        case WeeklySource.OpenRouter: mode = "OR"; break;
                    }
                }
                if (!n.HasValue) return mode + (Querying ? " …" : L.T("不可用", " N/A"));
                return mode + " " + n + "%";
            }
        }

        public string Detail
        {
            get
            {
                string prefix = WriteFailed ? L.T("本地计数保存失败。 ", "Local save failed. ") : "";
                if (Pet.Mode == HpMode.Weekly)
                {
                    var w = Snapshot;
                    string source = WeeklyFiles.Names()[(int)Pet.WeeklyKind] + "\n";
                    if (Historical)
                        return source + Label + L.T(" · 上次同步 ", " · Last sync ") +
                            Fetched.ToLocalTime().ToString("MM-dd HH:mm") + "\n" +
                            (Querying ? L.T("正在查询…", "Checking…") : WeeklyError ?? L.T("等待刷新。", "Waiting for refresh."));
                    if (Querying) return source + L.T("正在查询…", "Checking…");
                    if (w == null) return source + (Pet.WeeklyKind != WeeklySource.Manual
                        ? WeeklyError ?? L.T("周用量不可用，请刷新用量。", "Weekly usage unavailable. Refresh usage.")
                        : L.T("请在设置中填写本周用量并勾选未来 7 天内的重置时间。", "Enter usage and check a reset within the next 7 days."));
                    return source + L.T("已用 ", "Used ") + w.Used + "% · " + L.T("剩余 ", "Left ") + (100-w.Used) +
                        "% · " + (w.NoReset ? L.T("重置时间未知", "Reset unknown") :
                        L.T("重置 ", "Reset ") + DateTimeOffset.FromUnixTimeSeconds(w.Reset).LocalDateTime.ToString("MM-dd HH:mm")) +
                        (w.FileTime == default(DateTime) ? "" : "\n" + L.T("本地文件更新 ", "File updated ") + w.FileTime.ToLocalTime().ToString("HH:mm:ss"));
                }
                if (Pet.Mode == HpMode.Quota)
                {
                    if (Live == null) return Status;
                    if (Stale) return L.T("数据已过期，请刷新额度。", "Reading expired. Refresh usage.");
                    string kind = Pet.Provider == "openrouter" ? L.T("密钥限额余额 ", "Key balance ") : L.T("API 账户余额 ", "API balance ");
                    return kind + Live.Remaining.ToString("0.########") + " " + Live.Currency
                        + (Live.Currency == Pet.Currency ? L.T(" · 满格 ", " · full ") + Pet.QuotaScale : L.T(" · 请匹配满格币种", " · check currency"))
                        + " · " + Fetched.ToLocalTime().ToString("HH:mm:ss");
                }
                if (Pet.Mode == HpMode.Requests) return Counters.Unreadable ? L.T("计数不可用，请重置本地计数。", "Counters unavailable. Reset in Settings.") :
                    prefix + L.T("本机提问尝试 ", "Local attempts ") + Counters.Requests + " / " + Pet.RequestLimit;
                if (Pet.Mode == HpMode.Manual) return L.T("手动设定 ", "Manual HP ") + Pet.Manual + "%";
                if (Pet.Mode == HpMode.Simulation) return L.T("模拟对战 · 与 API 用量无关", "Simulated battle · no API usage");
                if (Counters.Missing) return prefix + L.T("有回复缺少用量。请重置本地计数后重新统计。", "Missing usage data. Reset local counters to start over.");
                if (Pet.Mode == HpMode.Budget)
                    return prefix + L.T("估算 ", "Estimate ") + Cost.ToString("0.######") + " / " + Pet.Budget + " " + Pet.Currency;
                return prefix + L.T("本地 Token · 输入 ", "Tokens in ") + Counters.Input + L.T(" + 输出 ", " + out ") + Counters.Output + " / " + Pet.TokenLimit;
            }
        }
    }
}
