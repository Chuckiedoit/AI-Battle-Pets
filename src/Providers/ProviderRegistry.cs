using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using JsonObject = System.Collections.Generic.Dictionary<string, object>;

namespace BattlePets
{
    internal sealed partial class ProviderRegistry
    {
        sealed class Profile
        {
            internal readonly string Id, Endpoint, Model, Description;
            internal readonly ProviderAdapter Adapter;

            internal Profile(string id, string endpoint, string model, string description, ProviderAdapter adapter)
            {
                Id = id;
                Endpoint = endpoint;
                Model = model;
                Description = description;
                Adapter = adapter;
            }
        }

        readonly List<Profile> profiles = new List<Profile> {
            new Profile("openai", "https://api.openai.com/v1", "gpt-5.4-mini", L.T("OpenAI API · 与 ChatGPT 订阅分开计费", "OpenAI API · Billed separately from ChatGPT"), new ResponsesAdapter()),
            new Profile("anthropic", "https://api.anthropic.com/v1", "claude-haiku-4-5", L.T("Anthropic API · 与 Claude 订阅分开计费", "Anthropic API · Separate from Claude subscriptions"), new MessagesAdapter()),
            new Profile("gemini", "https://generativelanguage.googleapis.com/v1beta", "gemini-3.8-flash", L.T("Google Gemini API · 使用开发者密钥", "Google Gemini API · Developer key required"), new GeminiAdapter()),
            new Profile("deepseek", "https://api.deepseek.com", "deepseek-flash", L.T("DeepSeek API · 官方地址支持查询账户余额", "DeepSeek API · Official account balance available"), new ChatAdapter()),
            new Profile("xai", "https://api.x.ai/v1", "grok-4.7", L.T("xAI API · 与 Grok 订阅分开计费", "xAI API · Separate from Grok subscriptions"), new ResponsesAdapter()),
            new Profile("openrouter", "https://openrouter.ai/api/v1", "openai/gpt-5.4-mini", L.T("OpenRouter 路由 · 可查已设限的密钥剩余额度", "OpenRouter · Remaining allowance for capped keys"), new ChatAdapter()),
            new Profile("ollama", "http://127.0.0.1:11434", "gemma4", L.T("Ollama 本机服务 · 请选择已安装的本地模型", "Ollama · Choose an installed local model"), new OllamaAdapter()),
            new Profile("compatible", "http://127.0.0.1:8080/v1", "local-model", L.T("自定义 Chat Completions · 请核实服务地址", "Custom Chat Completions · Verify the endpoint"), new ChatAdapter())
        };
        static readonly HttpClient SharedClient = CreateClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false, UseDefaultCredentials = false
        });
        readonly HttpClient client;

        internal static HttpClient CreateClient(HttpMessageHandler handler)
        {
            return new HttpClient(handler) {
                Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 1024 * 1024
            };
        }

        public ProviderRegistry(string pluginDirectory) : this(pluginDirectory, SharedClient) { }

        internal ProviderRegistry(string pluginDirectory, HttpClient http)
        {
            client = http;
            directory = pluginDirectory;
            LoadPlugins();
        }

        Profile Find(string id)
        {
            var match = profiles.Find(item => item.Id == id);
            if (match == null) throw new ProviderException(L.T("找不到服务商，请检查插件或重新选择。", "Provider missing. Check plugins or choose another."));
            return match;
        }

        public string[] Ids { get { return profiles.Select(item => item.Id).ToArray(); } }
        public string DefaultEndpoint(string id) { return Find(id).Endpoint; }
        public string DefaultModel(string id) { return Find(id).Model; }
        public string Description(string id) { return Find(id).Description; }

        public bool HasQuota(PetConfig p)
        {
            return p != null && (p.Provider == "deepseek" || p.Provider == "openrouter")
                && !String.IsNullOrEmpty(p.Endpoint) && p.Endpoint.TrimEnd('/') == DefaultEndpoint(p.Provider);
        }

        public bool NeedsKey(PetConfig p)
        {
            return p.Provider != "ollama" && !(p.Provider == "compatible" && IsLocal(p.Endpoint));
        }

        static bool IsLocal(string endpoint)
        {
            return Regex.IsMatch(endpoint ?? "", @"\Ahttps?://(?:127\.0\.0\.1|localhost|\[::1\])(?::[0-9]+)?(?:/|\z)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        static void CheckEndpoint(string endpoint, bool localAllowed, bool localOnly)
        {
            Uri uri;
            if (String.IsNullOrWhiteSpace(endpoint) || endpoint.Length > 512 ||
                !Regex.IsMatch(endpoint, @"\Ahttps?://(?:[a-zA-Z0-9.-]+|\[[a-fA-F0-9:]+\])(?::[0-9]{1,5})?(?:/[a-zA-Z0-9._~-]+)*/?\z") ||
                !Uri.TryCreate(endpoint, UriKind.Absolute, out uri) || uri.Port < 1 ||
                endpoint.Split('/').Any(s => s == "." || s == ".."))
                throw new ProviderException(L.T("请填写 API 基础地址，不能含账号、查询参数或片段。", "Enter a base URL without credentials, query or fragment."));

            if (localOnly && !IsLocal(endpoint))
                throw new ProviderException(L.T("Ollama 仅允许本机回环地址。", "Ollama requires a loopback URL."));
            if (uri.Scheme != Uri.UriSchemeHttps && !(localAllowed && IsLocal(endpoint)))
                throw new ProviderException(L.T("请使用 HTTPS，只有本机兼容接口和 Ollama 可以使用 HTTP。", "Use HTTPS except for local Ollama and compatible APIs."));
        }

        static void CheckModel(string model, ProviderAdapter adapter)
        {
            if (String.IsNullOrWhiteSpace(model) || model.Length > 160 ||
                !Regex.IsMatch(model, @"\A[A-Za-z0-9_~][A-Za-z0-9_./:~@+-]*\z") ||
                (adapter is GeminiAdapter && !Regex.IsMatch(model, @"\A[A-Za-z0-9_.-]+\z")))
                throw new ProviderException(L.T("请填写有效的模型 ID。Gemini 只填模型名，无需 models/ 前缀。", "Enter a valid model ID. Omit models/ for Gemini."));
            if (adapter is OllamaAdapter && Regex.IsMatch(model, @"[:-]cloud(?:[:\-]|\z)", RegexOptions.IgnoreCase))
                throw new ProviderException(L.T("请改用本地模型，Ollama 桌宠不支持云端标记。", "Use a local Ollama model without a cloud tag."));
        }

        public void Validate(PetConfig p)
        {
            if (p == null) throw new ProviderException(L.T("请配置服务商。", "Choose a provider."));
            var profile = Find(p.Provider);
            CheckEndpoint(p.Endpoint, p.Provider == "compatible" || p.Provider == "ollama", p.Provider == "ollama");
            CheckModel(p.Model, profile.Adapter);
            if (p.Prompt != null && p.Prompt.Length > 2048) throw new ProviderException(L.T("角色提示词最多 2048 个字符。", "Instructions are limited to 2,048 characters."));
        }

        public async Task<Reply> AskAsync(PetConfig p, string key, string text, CancellationToken ct)
        {
            Validate(p);
            if (String.IsNullOrWhiteSpace(text) || text.Length > 4096)
                throw new ProviderException(L.T("问题不能为空，且不能超过 4096 个字符。", "Enter a question of 1–4,096 characters."));
            var adapter = Find(p.Provider).Adapter;
            var body = adapter.Body(p.Model, p.Prompt, text);
            var data = await SendAsync(p, key, adapter.Route(p.Model), body, ct).ConfigureAwait(false);
            Reply result = adapter.Read(data);
            if (String.IsNullOrWhiteSpace(result.Text))
                throw new ProviderException(L.T("模型没有返回可显示的文本，请检查模型及接口。", "No displayable response. Check model and API."));
            if (!String.IsNullOrEmpty(key) && key.Length >= 8 && result.Text.Contains(key))
                throw new ProviderException(L.T("回复可能含有凭证，已隐藏。", "Reply hidden because it may contain a credential."));
            if (result.Text.Length > 32768) throw new ProviderException(L.T("回复过长，请缩短问题后重试。", "Reply too long. Try a shorter question."));
            return result;
        }

        public async Task<Balance> QuotaAsync(PetConfig p, string key, CancellationToken ct)
        {
            Validate(p);
            if (!HasQuota(p)) throw new ProviderException(L.T("额度不可用。仅支持指定服务商的官方 API 地址。", "Balance unavailable. Use a supported official API URL."));
            bool deepSeek = p.Provider == "deepseek";
            var data = await SendAsync(p, key, deepSeek ? "/user/balance" : "/key", null, ct).ConfigureAwait(false);
            decimal remaining;
            if (deepSeek)
            {
                // A mixed-currency account has no single value that we can display faithfully.
                var balances = data.Items("balance_infos");
                var record = balances.Length == 1 ? balances[0] as JsonObject : null;
                string currency = record.Str("currency");
                if (data.Field("is_available") is bool && (currency == "USD" || currency == "CNY") &&
                    Decimal.TryParse(record.Str("total_balance"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out remaining))
                    return new Balance { Remaining = remaining, Currency = currency };
            }
            else
            {
                // OpenRouter exposes the key's own cap to an ordinary inference key.
                // Never request a privileged management credential for account-wide data.
                var info = data.Child("data");
                decimal cap;
                if (Amount(info.Field("limit"), out cap) && Amount(info.Field("limit_remaining"), out remaining) &&
                    remaining <= cap)
                    return new Balance { Remaining = remaining, Currency = "USD" };
            }
            throw new ProviderException(L.T("额度不可用。缺少有效余额、存在多币种或未设置密钥上限。", "No reliable balance, multiple currencies or uncapped key."));
        }

        internal async Task<WeeklyReading> WeeklyCap(PetConfig p, string key, CancellationToken ct)
        {
            if (p.Provider != "openrouter" || !HasQuota(p))
                throw new ProviderException(L.T("需绑定 OpenRouter 官方地址及周限额密钥。", "Use the official OpenRouter URL and a weekly capped key."));
            var result = await SendAsync(p, key, "/key", null, ct).ConfigureAwait(false);
            return ParseCap(result.Child("data"), DateTimeOffset.UtcNow);
        }

        internal static WeeklyReading ParseCap(JsonObject data, DateTimeOffset utc)
        {
            decimal cap, left;
            if (data.Str("limit_reset") != "weekly" || !Amount(data.Field("limit"), out cap) ||
                cap <= 0 || !Amount(data.Field("limit_remaining"), out left) || left > cap) return null;
            var day = utc.UtcDateTime.Date;
            var monday = day.AddDays(7 - ((int)day.DayOfWeek + 6) % 7);
            return new WeeklyReading { Used = (int)Decimal.Floor((1 - left / cap) * 100),
                Reset = new DateTimeOffset(monday).ToUnixTimeSeconds() };
        }

        internal static bool Amount(object raw, out decimal value)
        {
            value = 0;
            if (!(raw is int || raw is long || raw is decimal || raw is double)) return false;
            var number = Convert.ToString(raw, CultureInfo.InvariantCulture);
            return Decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;
        }

        async Task<JsonObject> SendAsync(PetConfig p, string key, string route, object body, CancellationToken ct)
        {
            if (NeedsKey(p) && String.IsNullOrWhiteSpace(key)) throw new ProviderException(L.T("请先在设置中填写 API Key。", "Enter an API key in Settings."));
            if (!String.IsNullOrEmpty(key) && (key.Length > 2048 || key.Any(c => c < '!' || c > '~')))
                throw new ProviderException(L.T("API Key 格式无效，请检查空格及换行。", "Invalid API key. Check spaces and line breaks."));

            try
            {
                ct.ThrowIfCancellationRequested();
                var serializer = ProviderJson.Serializer();
                var method = body == null ? HttpMethod.Get : HttpMethod.Post;
                using (var request = new HttpRequestMessage(method, p.Endpoint.TrimEnd('/') + route))
                {
                    request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                    if (p.Provider != "ollama") Find(p.Provider).Adapter.Authenticate(request, key);
                    if (body != null) request.Content = new StringContent(serializer.Serialize(body), Encoding.UTF8, "application/json");
                    // Buffer under the client's byte cap and deadline, including chunked responses.
                    using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                            throw new ProviderException(L.T("请求失败 (HTTP ", "Request failed (HTTP ") + (int)response.StatusCode + L.T(")，请检查地址、权限与模型。", "). Check endpoint, access and model."));
                        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        var data = serializer.DeserializeObject(new UTF8Encoding(false, true).GetString(bytes)) as JsonObject;
                        if (data == null || data.Field("error") != null)
                            throw new ProviderException(L.T("服务返回了错误或不兼容的数据。", "Service error or incompatible response."));
                        return data;
                    }
                }
            }
            catch (ProviderException) { throw; }
            catch (OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                throw new ProviderException(L.T("请求超时，请稍后重试。", "Request timed out. Try again later."));
            }
            catch (Exception)
            {
                // Exceptions from HTTP and JSON may include portions of private responses.
                throw new ProviderException(L.T("连接或响应解析失败，请检查网络、证书和 API 地址。", "Check connectivity, certificates and API URL."));
            }
        }
    }
}
