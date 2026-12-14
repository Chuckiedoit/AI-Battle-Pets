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
        public bool WriteFailed;

        public Health(PetConfig p, Usage counts)
        {
            Pet = p;
            Counters = counts;
            Status = "尚未同步。右键选择刷新额度。";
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
                    default: return Simulation;
                }
            }
        }

        bool Stale { get { return DateTime.UtcNow - Fetched > TimeSpan.FromMinutes(5); } }
        public string Label
        {
            get
            {
                int? n = Percent;
                string mode = new[] { "模拟", "额度", "Token", "请求", "预算", "手动" }[(int)Pet.Mode];
                if (!n.HasValue) return mode + (Querying ? "查询中" : "不可用");
                return mode + " " + n + "%";
            }
        }

        public string Detail
        {
            get
            {
                string prefix = WriteFailed ? "本地计数保存失败。 " : "";
                if (Pet.Mode == HpMode.Quota)
                {
                    if (Live == null) return Status;
                    if (Stale) return "数据已过期，请刷新额度。";
                    string kind = Pet.Provider == "openrouter" ? "密钥限额余额 " : "API 账户余额 ";
                    return kind + Live.Remaining.ToString("0.########") + " " + Live.Currency
                        + (Live.Currency == Pet.Currency ? " · 满格 " + Pet.QuotaScale : " · 请匹配满格币种")
                        + " · " + Fetched.ToLocalTime().ToString("HH:mm:ss");
                }
                if (Pet.Mode == HpMode.Requests) return Counters.Unreadable ? "计数不可用，请重置本地计数。" :
                    prefix + "本机提问尝试 " + Counters.Requests + " / " + Pet.RequestLimit;
                if (Pet.Mode == HpMode.Manual) return "手动设定 " + Pet.Manual + "%";
                if (Pet.Mode == HpMode.Simulation) return "模拟对战 · 与 API 用量无关";
                if (Counters.Missing) return prefix + "有回复缺少用量。请重置本地计数后重新统计。";
                if (Pet.Mode == HpMode.Budget)
                    return prefix + "估算 " + Cost.ToString("0.######") + " / " + Pet.Budget + " " + Pet.Currency;
                return prefix + "本地 Token · 输入 " + Counters.Input + " + 输出 " + Counters.Output + " / " + Pet.TokenLimit;
            }
        }
    }
}
