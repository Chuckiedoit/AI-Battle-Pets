using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BattlePets
{
    internal static class ProviderTests
    {
        sealed class FakeService : HttpMessageHandler
        {
            public string Json, Url, Body, Headers;
            public HttpMethod Method;
            public int Calls;
            public HttpStatusCode Code = HttpStatusCode.OK;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                Calls++;
                Url = request.RequestUri.AbsoluteUri;
                Method = request.Method;
                Headers = request.Headers.ToString();
                Body = request.Content == null ? "" : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                return new HttpResponseMessage(Code) { Content = new StringContent(Json, Encoding.UTF8, "application/json") };
            }
        }

        const string Chat = @"{""choices"":[{""message"":{""content"":""hello""}}],""usage"":{""prompt_tokens"":8,""completion_tokens"":5}}";
        const string Responses = @"{""output"":[{""type"":""reasoning""},{""type"":""message"",""role"":""assistant"",""content"":[{""type"":""output_text"",""text"":""hello""}]}],""usage"":{""input_tokens"":8,""output_tokens"":5}}";
        const string Messages = @"{""content"":[{""type"":""thinking"",""text"":""skip""},{""type"":""text"",""text"":""hello""}],""usage"":{""input_tokens"":5,""cache_read_input_tokens"":3,""output_tokens"":5}}";
        const string Generate = @"{""candidates"":[{""content"":{""parts"":[{""thought"":true,""text"":""skip""},{""text"":""hello""}]}}],""usageMetadata"":{""promptTokenCount"":8,""candidatesTokenCount"":3,""thoughtsTokenCount"":2}}";
        const string Local = @"{""message"":{""content"":""hello""},""prompt_eval_count"":8,""eval_count"":5}";
        const string Plugin = @"{""id"":""plugin-example"",""protocol"":""chat"",""endpoint"":""https://example.invalid/v1"",""model"":""fixture-model""}";

        static void Require(bool result, string label)
        {
            if (!result) throw new Exception("Provider check failed: " + label);
        }

        static void Reject(Action test, string label, string privateValue = null)
        {
            try { test(); }
            catch (ProviderException error)
            {
                Require(error.InnerException == null && (privateValue == null || !error.ToString().Contains(privateValue)), "sanitized " + label);
                return;
            }
            throw new Exception("Provider validation accepted " + label);
        }

        static PetConfig Pet(ProviderRegistry registry, string id)
        {
            return new PetConfig {
                Provider = id, Model = registry.DefaultModel(id), Endpoint = registry.DefaultEndpoint(id),
                Prompt = "system-instruction", Name = "do-not-transmit"
            };
        }

        static void Protocols(ProviderRegistry registry, FakeService service, string key)
        {
            Require(registry.Ids.Length == 8, "built-in providers");
            foreach (string id in registry.Ids)
            {
                var pet = Pet(registry, id);
                string route, header = "Authorization: Bearer ";
                switch (id)
                {
                    case "openai":
                    case "xai": route = "/responses"; service.Json = Responses; break;
                    case "anthropic": route = "/messages"; header = "x-api-key: "; service.Json = Messages; break;
                    case "gemini": route = "/models/" + pet.Model + ":generateContent"; header = "x-goog-api-key: "; service.Json = Generate; break;
                    case "ollama": route = "/api/chat"; header = null; service.Json = Local; break;
                    default: route = "/chat/completions"; service.Json = Chat; break;
                }
                var reply = registry.AskAsync(pet, key, "question", CancellationToken.None).GetAwaiter().GetResult();
                Require(service.Url == pet.Endpoint + route && service.Method == HttpMethod.Post, id + " route");
                Require(service.Body.Contains(pet.Prompt) && service.Body.Contains("question") &&
                    !service.Body.Contains(pet.Name) && !service.Body.Contains(key), id + " data minimization");
                Require(header == null ? !service.Headers.Contains(key) : service.Headers.Contains(header + key), id + " auth");
                if (route == "/responses") Require(service.Body.Contains("\"store\":false"), "responses storage disabled");
                if (id == "anthropic") Require(service.Headers.Contains("2023-06-01"), "API version");
                Require(reply.Text == "hello" && reply.InputTokens == 8 && reply.OutputTokens == 5, id + " result");
                Require(registry.HasQuota(pet) == (id == "deepseek" || id == "openrouter"), id + " quota capability");
            }

            var local = Pet(registry, "compatible");
            service.Json = @"{""choices"":[{""message"":{""content"":""ok""}}]}";
            var noUsage = registry.AskAsync(local, null, "hello", CancellationToken.None).GetAwaiter().GetResult();
            Require(noUsage.InputTokens == null && noUsage.OutputTokens == null && !service.Headers.Contains("Authorization"), "missing usage and optional key");
            Require(!service.Headers.Contains(key), "no auth carryover");
            service.Json = Chat.Replace("\"prompt_tokens\":8", "\"prompt_tokens\":-1");
            Require(registry.AskAsync(local, null, "test", CancellationToken.None).GetAwaiter().GetResult().InputTokens == null, "negative usage");
        }

        static void Quotas(ProviderRegistry registry, FakeService service, string key)
        {
            var pet = Pet(registry, "deepseek");
            Func<Balance> get = () => registry.QuotaAsync(pet, key, CancellationToken.None).GetAwaiter().GetResult();
            service.Json = @"{""is_available"":false,""balance_infos"":[{""currency"":""CNY"",""total_balance"":""0.00""}]}";
            var zero = get();
            Require(zero.Remaining == 0 && zero.Currency == "CNY" && service.Method == HttpMethod.Get && service.Body == "" &&
                service.Url == "https://api.deepseek.com/user/balance", "confirmed zero balance");
            service.Json = @"{""is_available"":true,""balance_infos"":[{""currency"":""USD"",""total_balance"":""1.2345""}]}";
            Require(get().Remaining == 1.2345m, "fractional balance");
            service.Json = service.Json.Replace("1.2345", "1,2345");
            Reject(() => get(), "malformed amount");
            service.Json = @"{""is_available"":true,""balance_infos"":[{""currency"":""USD"",""total_balance"":""1""},{""currency"":""CNY"",""total_balance"":""2""}]}";
            Reject(() => get(), "ambiguous account");

            pet = Pet(registry, "openrouter");
            service.Json = @"{""data"":{""limit"":20,""limit_remaining"":10.25}}";
            var capped = get();
            Require(capped.Currency == "USD" && capped.Remaining == 10.25m &&
                service.Url == "https://openrouter.ai/api/v1/key", "per-key credit cap");
            foreach (var fields in new[] { "{}", @"{""limit"":null,""limit_remaining"":null}", @"{""limit"":5,""limit_remaining"":6}",
                @"{""limit"":5,""limit_remaining"":-1}", @"{""limit_remaining"":1}", @"{""limit"":5,""limit_remaining"":""4.6""}" })
            {
                service.Json = "{\"data\":" + fields + "}";
                Reject(() => get(), "unreliable remaining cap");
            }
            int sent = service.Calls;
            pet.Endpoint = "https://openrouter.ai.example.invalid/api/v1";
            Reject(() => get(), "non-official quota endpoint");
            pet = Pet(registry, "openai");
            Reject(() => get(), "unsupported quota request");
            Require(sent == service.Calls, "no unsupported quota traffic");
        }

        static void Safety(ProviderRegistry registry, FakeService service, string key)
        {
            var pet = Pet(registry, "compatible");
            int sent = service.Calls;
            Func<Reply> ask = () => registry.AskAsync(pet, key, "hello", CancellationToken.None).GetAwaiter().GetResult();
            foreach (var address in new[] { "http://untrusted.invalid", "http://127.0.0.1.invalid", "http://localhost:9000" + "@untrusted.invalid",
                "https://untrusted.invalid/?q=sensitive", "https://untrusted.invalid/#fragment", "file:///data",
                "https://host.invalid/%2e%2e", "https://host.invalid/../", "https://host.invalid\\foo" })
            {
                pet.Endpoint = address;
                Reject(() => ask(), "unsafe URL");
            }
            pet = Pet(registry, "ollama");
            pet.Model = "example:cloud";
            Reject(() => ask(), "cloud tag");
            pet.Endpoint = "https://elsewhere.invalid";
            pet.Model = "example";
            Reject(() => ask(), "remote Ollama");
            pet = Pet(registry, "gemini");
            pet.Model = "../evil/route";
            Reject(() => ask(), "model route escape");
            pet = Pet(registry, "openai");
            var cancelled = registry.AskAsync(pet, key, "test", new CancellationToken(true));
            Require(cancelled.IsCanceled, "cooperative cancellation");
            Reject(() => registry.AskAsync(pet, null, "test", CancellationToken.None).GetAwaiter().GetResult(), "no key");
            Reject(() => registry.AskAsync(pet, key + "\r\n", "test", CancellationToken.None).GetAwaiter().GetResult(), "invalid header", key);
            Reject(() => registry.AskAsync(pet, key, new string('x', 4097), CancellationToken.None).GetAwaiter().GetResult(), "question cap");
            pet.Prompt = new string('x', 2049);
            Reject(() => ask(), "prompt cap");
            Require(sent == service.Calls, "validation before transport");
            pet = Pet(registry, "deepseek");
            service.Json = key;
            service.Code = HttpStatusCode.Unauthorized;
            Reject(() => ask(), "HTTP 401", key);
            service.Code = HttpStatusCode.Redirect;
            Reject(() => ask(), "redirect", key);
            service.Code = HttpStatusCode.OK;
            Reject(() => ask(), "malformed response", key);
            service.Json = Chat.Replace("hello", key);
            Reject(() => ask(), "credential echo", key);
            service.Json = new string(' ', 1024 * 1024) + Chat;
            Reject(() => ask(), "response size cap");
        }

        static void Plugins(string folder, ProviderRegistry registry, FakeService service, string key, HttpClient client)
        {
            var input = Path.Combine(folder, "input.json");
            var plugins = Path.Combine(folder, "plugins");
            string target = Path.Combine(plugins, "plugin-example.json");
            try
            {
                Directory.CreateDirectory(folder);
                foreach (var malformed in new[] { Plugin.Replace("plugin-example", "openai"), Plugin.Replace("https:", "http:"),
                    Plugin.Replace("plugin-example", "../escape"), Plugin.Replace("chat", "command"), Plugin.Replace("v1", "v1?q=x"),
                    Plugin.Replace("{", "{\"script\":\"run\","), Plugin.Replace("{", "{\"id\":\"plugin-other\","), new string(' ', 4097) })
                {
                    File.WriteAllText(input, malformed);
                    Reject(() => registry.Import(input), "invalid plugin");
                }
                Require(registry.Ids.Length == 8, "invalid plugin isolation");
                File.WriteAllText(input, Plugin);
                registry.Import(input);
                Reject(() => registry.Import(input), "duplicate plugin");
                var reloaded = new ProviderRegistry(plugins, client);
                var pet = Pet(reloaded, "plugin-example");
                Require(reloaded.Warnings.Length == 0 && reloaded.Ids.Length == 9 && !reloaded.HasQuota(pet), "plugin reload");
                pet.Endpoint = "https://chosen.invalid/v1";
                service.Json = Chat;
                reloaded.AskAsync(pet, key, "test", CancellationToken.None).GetAwaiter().GetResult();
                Require(service.Url == "https://chosen.invalid/v1/chat/completions", "explicit endpoint takes precedence");
                File.WriteAllText(target, "{}");
                var tampered = new ProviderRegistry(plugins, client);
                Require(tampered.Warnings.Length == 1 && tampered.Ids.Length == 8, "reject broken plugin on restart");
            }
            finally
            {
                File.Delete(input);
                File.Delete(target);
                if (Directory.Exists(plugins)) Directory.Delete(plugins);
                if (Directory.Exists(folder)) Directory.Delete(folder);
            }
        }

        public static void Run()
        {
            var folder = Path.Combine(Path.GetTempPath(), "battle-pets-providers-" + Guid.NewGuid().ToString("N"));
            var service = new FakeService();
            string key = Guid.NewGuid().ToString("N");
            using (var client = ProviderRegistry.CreateClient(service))
            {
                var registry = new ProviderRegistry(Path.Combine(folder, "plugins"), client);
                Protocols(registry, service, key);
                Quotas(registry, service, key);
                Safety(registry, service, key);
                Plugins(folder, registry, service, key, client);
            }
        }
    }
}
