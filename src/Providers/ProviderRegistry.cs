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
            new Profile("openai", "https://api.openai.com/v1", "gpt-5.4-mini", "OpenAI API · 与 ChatGPT 订阅分开计费", new ResponsesAdapter()),
            new Profile("anthropic", "https://api.anthropic.com/v1", "claude-haiku-4-5", "Anthropic API · 与 Claude 订阅分开计费", new MessagesAdapter()),
            new Profile("gemini", "https://generativelanguage.googleapis.com/v1beta", "gemini-3.8-flash", "Google Gemini API · 使用开发者密钥", new GeminiAdapter()),
            new Profile("deepseek", "https://api.deepseek.com", "deepseek-flash", "DeepSeek API · 官方地址支持查询账户余额", new ChatAdapter()),
            new Profile("xai", "https://api.x.ai/v1", "grok-4.7", "xAI API · 与 Grok 订阅分开计费", new ResponsesAdapter()),
            new Profile("openrouter", "https://openrouter.ai/api/v1", "openai/gpt-5.4-mini", "OpenRouter 路由 · 可查已设限的密钥剩余额度", new ChatAdapter()),
            new Profile("ollama", "http://127.0.0.1:11434", "gemma4", "Ollama 本机服务 · 请选择已安装的本地模型", new OllamaAdapter()),
            new Profile("compatible", "http://127.0.0.1:8080/v1", "local-model", "自定义 Chat Completions · 请核实服务地址", new ChatAdapter())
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
            if (match == null) throw new ProviderException("找不到服务商，请检查插件或重新选择。");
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
                throw new ProviderException("请填写 API 基础地址，不能含账号、查询参数或片段。");

            if (localOnly && !IsLocal(endpoint))
                throw new ProviderException("Ollama 仅允许本机回环地址。");
            if (uri.Scheme != Uri.UriSchemeHttps && !(localAllowed && IsLocal(endpoint)))
                throw new ProviderException("请使用 HTTPS，只有本机兼容接口和 Ollama 可以使用 HTTP。");
        }

        static void CheckModel(string model, ProviderAdapter adapter)
        {
            if (String.IsNullOrWhiteSpace(model) || model.Length > 160 ||
                !Regex.IsMatch(model, @"\A[A-Za-z0-9_~][A-Za-z0-9_./:~@+-]*\z") ||
                (adapter is GeminiAdapter && !Regex.IsMatch(model, @"\A[A-Za-z0-9_.-]+\z")))
                throw new ProviderException("请填写有效的模型 ID。Gemini 只填模型名，无需 models/ 前缀。");
            if (adapter is OllamaAdapter && Regex.IsMatch(model, @"[:-]cloud(?:[:\-]|\z)", RegexOptions.IgnoreCase))
                throw new ProviderException("请改用本地模型，Ollama 桌宠不支持云端标记。");
        }

        public void Validate(PetConfig p)
        {
            if (p == null) throw new ProviderException("请配置服务商。");
            var profile = Find(p.Provider);
            CheckEndpoint(p.Endpoint, p.Provider == "compatible" || p.Provider == "ollama", p.Provider == "ollama");
            CheckModel(p.Model, profile.Adapter);
            if (p.Prompt != null && p.Prompt.Length > 2048) throw new ProviderException("角色提示词最多 2048 个字符。");
        }

        public async Task<Reply> AskAsync(PetConfig p, string key, string text, CancellationToken ct)
        {
            Validate(p);
            if (String.IsNullOrWhiteSpace(text) || text.Length > 4096)
                throw new ProviderException("问题不能为空，且不能超过 4096 个字符。");
            var adapter = Find(p.Provider).Adapter;
            var body = adapter.Body(p.Model, p.Prompt, text);
            var data = await SendAsync(p, key, adapter.Route(p.Model), body, ct).ConfigureAwait(false);
            Reply result = adapter.Read(data);
            if (String.IsNullOrWhiteSpace(result.Text))
                throw new ProviderException("模型没有返回可显示的文本，请检查模型及接口。");
            if (!String.IsNullOrEmpty(key) && key.Length >= 8 && result.Text.Contains(key))
                throw new ProviderException("回复可能含有凭证，已隐藏。");
            if (result.Text.Length > 32768) throw new ProviderException("回复过长，请缩短问题后重试。");
            return result;
        }

        public async Task<Balance> QuotaAsync(PetConfig p, string key, CancellationToken ct)
        {
            Validate(p);
            if (!HasQuota(p)) throw new ProviderException("额度不可用。仅支持指定服务商的官方 API 地址。");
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
            throw new ProviderException("额度不可用。缺少有效余额、存在多币种或未设置密钥上限。");
        }

        static bool Amount(object raw, out decimal value)
        {
            value = 0;
            if (!(raw is int || raw is long || raw is decimal || raw is double)) return false;
            var number = Convert.ToString(raw, CultureInfo.InvariantCulture);
            return Decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;
        }

        async Task<JsonObject> SendAsync(PetConfig p, string key, string route, object body, CancellationToken ct)
        {
            if (NeedsKey(p) && String.IsNullOrWhiteSpace(key)) throw new ProviderException("请先在设置中填写 API Key。");
            if (!String.IsNullOrEmpty(key) && (key.Length > 2048 || key.Any(c => c < '!' || c > '~')))
                throw new ProviderException("API Key 格式无效，请检查空格及换行。");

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
                            throw new ProviderException("请求失败 (HTTP " + (int)response.StatusCode + ")，请检查地址、权限与模型。");
                        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        var data = serializer.DeserializeObject(new UTF8Encoding(false, true).GetString(bytes)) as JsonObject;
                        if (data == null || data.Field("error") != null)
                            throw new ProviderException("服务返回了错误或不兼容的数据。");
                        return data;
                    }
                }
            }
            catch (ProviderException) { throw; }
            catch (OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                throw new ProviderException("请求超时，请稍后重试。");
            }
            catch (Exception)
            {
                // Exceptions from HTTP and JSON may include portions of private responses.
                throw new ProviderException("连接或响应解析失败，请检查网络、证书和 API 地址。");
            }
        }
    }
}
