using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Web.Script.Serialization;
using JsonObject = System.Collections.Generic.Dictionary<string, object>;

namespace BattlePets
{
    internal sealed class ProviderException : Exception
    {
        internal ProviderException(string safeMessage) : base(safeMessage) { }
    }

    internal sealed class Reply
    {
        public string Text { get; set; }
        public long? InputTokens { get; set; }
        public long? OutputTokens { get; set; }
    }

    internal sealed class Balance
    {
        public decimal Remaining { get; set; }
        public string Currency { get; set; }
    }

    // Parsing helpers intentionally leave absent usage fields unknown.
    internal static class ProviderJson
    {
        public static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { RecursionLimit = 32, MaxJsonLength = 1024 * 1024 };
        }

        public static object Field(this JsonObject o, string name)
        {
            object value;
            return o != null && o.TryGetValue(name, out value) ? value : null;
        }

        public static JsonObject Child(this JsonObject o, string name)
        {
            return o.Field(name) as JsonObject;
        }

        public static object[] Items(this JsonObject o, string name)
        {
            return o.Field(name) as object[] ?? new object[0];
        }

        public static string Str(this JsonObject o, string name)
        {
            return o.Field(name) as string;
        }

        public static long? CountOf(this JsonObject o, string name)
        {
            object value = o.Field(name);
            if (!(value is int || value is long)) return null;
            long n = Convert.ToInt64(value);
            return n >= 0 && n <= Int32.MaxValue ? n : (long?)null;
        }

        public static long? OptionalCount(this JsonObject o, string name)
        {
            return o == null || !o.ContainsKey(name) ? 0L : o.CountOf(name);
        }

        public static string Parts(this JsonObject o, string field, string type)
        {
            var text = new StringBuilder();
            foreach (var block in o.Items(field).OfType<JsonObject>())
            {
                if (type != null && block.Str("type") != type) continue;
                if (Object.Equals(block.Field("thought"), true)) continue;
                text.Append(block.Str("text"));
            }
            return text.ToString();
        }
    }

    // Protocol adapters produce a fixed relative route and a single-turn request.
    // The transport owns endpoint validation, HTTP policy and error handling.
    internal abstract class ProviderAdapter
    {
        protected const int OutputLimit = 2048;
        public abstract string Route(string model);
        public abstract object Body(string model, string prompt, string text);
        public abstract Reply Read(JsonObject root);

        public virtual void Authenticate(HttpRequestMessage request, string key)
        {
            if (!String.IsNullOrEmpty(key)) request.Headers.Add("Authorization", "Bearer " + key);
        }

        protected static object[] Messages(string prompt, string text)
        {
            var messages = new List<object>();
            if (!String.IsNullOrWhiteSpace(prompt)) messages.Add(new { role = "system", content = prompt });
            messages.Add(new { role = "user", content = text });
            return messages.ToArray();
        }
    }

    internal sealed class ResponsesAdapter : ProviderAdapter
    {
        public override string Route(string model) { return "/responses"; }

        public override object Body(string model, string prompt, string text)
        {
            return new { model, input = Messages(prompt, text), max_output_tokens = OutputLimit, store = false };
        }

        public override Reply Read(JsonObject root)
        {
            var usage = root.Child("usage");
            var parts = root.Items("output").OfType<JsonObject>()
                .Where(item => item.Str("type") == "message" && item.Str("role") == "assistant")
                .Select(item => item.Parts("content", "output_text"));
            return new Reply {
                Text = String.Join("\n", parts),
                InputTokens = usage.CountOf("input_tokens"),
                OutputTokens = usage.CountOf("output_tokens")
            };
        }
    }

    internal sealed class ChatAdapter : ProviderAdapter
    {
        public override string Route(string model) { return "/chat/completions"; }

        public override object Body(string model, string prompt, string text)
        {
            return new { model, messages = Messages(prompt, text), stream = false, max_tokens = OutputLimit };
        }

        public override Reply Read(JsonObject root)
        {
            var usage = root.Child("usage");
            var choice = root.Items("choices").FirstOrDefault() as JsonObject;
            return new Reply {
                Text = choice.Child("message").Str("content"),
                InputTokens = usage.CountOf("prompt_tokens"),
                OutputTokens = usage.CountOf("completion_tokens")
            };
        }
    }

    internal sealed class MessagesAdapter : ProviderAdapter
    {
        public override string Route(string model) { return "/messages"; }

        public override void Authenticate(HttpRequestMessage request, string key)
        {
            request.Headers.Add("x-api-key", key);
            request.Headers.Add("anthropic-version", "2023-06-01");
        }

        public override object Body(string model, string prompt, string text)
        {
            var body = new JsonObject {
                { "model", model }, { "messages", Messages(null, text) }, { "max_tokens", OutputLimit }
            };
            if (!String.IsNullOrWhiteSpace(prompt)) body.Add("system", prompt);
            return body;
        }

        public override Reply Read(JsonObject root)
        {
            var usage = root.Child("usage");
            return new Reply {
                Text = root.Parts("content", "text"),
                InputTokens = usage.CountOf("input_tokens") + usage.OptionalCount("cache_creation_input_tokens")
                    + usage.OptionalCount("cache_read_input_tokens"),
                OutputTokens = usage.CountOf("output_tokens")
            };
        }
    }

    internal sealed class GeminiAdapter : ProviderAdapter
    {
        public override string Route(string model) { return "/models/" + Uri.EscapeDataString(model) + ":generateContent"; }

        public override void Authenticate(HttpRequestMessage request, string key)
        {
            request.Headers.Add("x-goog-api-key", key);
        }

        public override object Body(string model, string prompt, string text)
        {
            var body = new JsonObject {
                { "contents", new[] { new { role = "user", parts = new[] { new { text } } } } },
                { "generationConfig", new { maxOutputTokens = OutputLimit } }
            };
            if (!String.IsNullOrWhiteSpace(prompt))
                body.Add("systemInstruction", new { parts = new[] { new { text = prompt } } });
            return body;
        }

        public override Reply Read(JsonObject root)
        {
            var usage = root.Child("usageMetadata");
            var candidate = root.Items("candidates").FirstOrDefault() as JsonObject;
            return new Reply {
                Text = candidate.Child("content").Parts("parts", null),
                InputTokens = usage.CountOf("promptTokenCount"),
                OutputTokens = usage.CountOf("candidatesTokenCount") + usage.OptionalCount("thoughtsTokenCount")
            };
        }
    }

    internal sealed class OllamaAdapter : ProviderAdapter
    {
        public override string Route(string model) { return "/api/chat"; }

        public override object Body(string model, string prompt, string text)
        {
            return new { model, messages = Messages(prompt, text), stream = false, options = new { num_predict = OutputLimit } };
        }

        public override Reply Read(JsonObject root)
        {
            return new Reply {
                Text = root.Child("message").Str("content"),
                InputTokens = root.CountOf("prompt_eval_count"),
                OutputTokens = root.CountOf("eval_count")
            };
        }
    }
}
