using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BattlePets
{
    // Optional transport smoke tests. No installed daemon, network DNS or saved credentials.
    internal static class LoopbackTests
    {
        static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Loopback check failed: " + name);
        }

        static void Write(NetworkStream stream, string message)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message);
            stream.Write(bytes, 0, bytes.Length);
        }

        static string ReadHeaders(NetworkStream stream, CancellationToken ct)
        {
            int count = 0;
            var data = new byte[16384];
            while (count < data.Length)
            {
                ct.ThrowIfCancellationRequested();
                int next = stream.ReadByte();
                if (next < 0) throw new EndOfStreamException();
                data[count++] = (byte)next;
                if (count >= 4 && data[count - 4] == 13 && data[count - 3] == 10 &&
                    data[count - 2] == 13 && data[count - 1] == 10)
                    return Encoding.ASCII.GetString(data, 0, count);
            }
            throw new InvalidDataException("HTTP headers exceeded test fixture limit.");
        }

        static string ReadBody(NetworkStream stream, string headers, CancellationToken ct)
        {
            var match = Regex.Match(headers, @"\r\nContent-Length: *([0-9]{1,5})\r\n", RegexOptions.IgnoreCase);
            Check(match.Success, "content length");
            int size = Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            Check(size > 0 && size <= 16384, "bounded body");
            if (headers.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
            var bytes = new byte[size];
            for (int offset = 0; offset < size; )
            {
                ct.ThrowIfCancellationRequested();
                int n = stream.Read(bytes, offset, size - offset);
                if (n == 0) throw new EndOfStreamException();
                offset += n;
            }
            return new UTF8Encoding(false, true).GetString(bytes);
        }

        static void Exchange(bool ollama, bool redirect)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                try
                {
                    listener.Start(1);
                    var origin = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
                    var pet = new PetConfig {
                        Provider = ollama ? "ollama" : "compatible",
                        Endpoint = origin + (ollama ? "" : "/v1"),
                        Model = "fixture", Prompt = "local probe"
                    };
                    string marker = Guid.NewGuid().ToString("N");
                    var registry = new ProviderRegistry(null);
                    var reply = registry.AskAsync(pet, marker, "你好", timeout.Token);

                    Check(listener.Server.Poll(5000000, SelectMode.SelectRead), "local connection deadline");
                    using (var socket = listener.AcceptTcpClient())
                    using (var stream = socket.GetStream())
                    {
                        stream.ReadTimeout = stream.WriteTimeout = 2500;
                        string headers = ReadHeaders(stream, timeout.Token);
                        string path = ollama ? "/api/chat" : "/v1/chat/completions";
                        Check(headers.StartsWith("POST " + path + " HTTP/", StringComparison.Ordinal), "method and path");
                        Check(ollama ? !headers.Contains(marker) : headers.Contains("Authorization: Bearer " + marker), "authentication scope");
                        string body = ReadBody(stream, headers, timeout.Token);
                        Check(body.Contains("你好") && body.Contains(pet.Prompt) && body.Contains(pet.Model) &&
                            body.Contains("\"stream\":false") && !body.Contains(marker), "single-turn JSON");

                        string payload = ollama
                            ? @"{""message"":{""content"":""收到""},""prompt_eval_count"":4,""eval_count"":2}"
                            : @"{""choices"":[{""message"":{""content"":""收到""}}],""usage"":{""prompt_tokens"":4,""completion_tokens"":2}}";
                        string status = redirect ? "302 Found\r\nLocation: " + origin + "/blocked" : "200 OK";
                        Write(stream, "HTTP/1.1 " + status + "\r\nContent-Type: application/json\r\nContent-Length: " +
                            Encoding.UTF8.GetByteCount(payload).ToString(CultureInfo.InvariantCulture) +
                            "\r\nConnection: close\r\n\r\n" + payload);
                    }
                    Check(Task.WaitAny(new Task[] { reply }, 5000) == 0, "response deadline");
                    if (redirect)
                    {
                        try { reply.GetAwaiter().GetResult(); }
                        catch (ProviderException ex)
                        {
                            Check(ex.Message.Contains("HTTP 302") && !listener.Pending(), "no redirect follow-up");
                            return;
                        }
                        throw new InvalidOperationException("Unexpected redirect acceptance.");
                    }
                    var result = reply.GetAwaiter().GetResult();
                    Check(result.Text == "收到" && result.InputTokens == 4 && result.OutputTokens == 2, "UTF-8 reply and usage");
                }
                finally
                {
                    listener.Stop();
                    timeout.Cancel();
                }
            }
        }

        public static void Run()
        {
            Exchange(true, false);
            Exchange(false, false);
            Exchange(false, true);
        }
    }
}
