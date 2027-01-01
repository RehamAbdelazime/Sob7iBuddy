using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Sob7iBuddy
{
    internal sealed class ObsSession : IDisposable
    {
        private const int TimeoutMs = 4500;
        private const int MaxMessage = 64 * 1024;
        private readonly ClientWebSocket socket = new ClientWebSocket();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = MaxMessage, RecursionLimit = 32 };
        private int requestNumber;

        private static Dictionary<string, object> Object(object obj)
        {
            var result = obj as Dictionary<string, object>;
            if (result == null) throw new InvalidDataException("Unexpected OBS message.");
            return result;
        }

        private static object Field(Dictionary<string, object> obj, string name)
        {
            object value;
            return obj.TryGetValue(name, out value) ? value : null;
        }

        private static bool IsTrue(Dictionary<string, object> obj, string name)
        {
            object v = Field(obj, name);
            return v is bool && (bool)v;
        }

        public static string Authentication(string password, string salt, string challenge)
        {
            using (SHA256 sha = SHA256.Create())
            {
                string secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt)));
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + challenge)));
            }
        }

        public async Task ConnectAsync(ObsOptions options, CancellationToken token)
        {
            if (!options.Valid || !options.Enabled) throw new InvalidOperationException("OBS settings incomplete.");
            socket.Options.Proxy = new WebProxy();
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            using (var timeout = Deadline(token))
                await socket.ConnectAsync(options.Endpoint, timeout.Token).ConfigureAwait(false);
            var hello = await Receive(token).ConfigureAwait(false);
            if (Convert.ToInt32(Field(hello, "op")) != 0) throw new InvalidDataException("OBS WebSocket 5.x required.");
            var data = Object(Field(hello, "d"));
            var auth = Object(Field(data, "authentication")); // Require a password-protected OBS server.
            string salt = Field(auth, "salt") as string, challenge = Field(auth, "challenge") as string;
            if (string.IsNullOrEmpty(salt) || string.IsNullOrEmpty(challenge))
                throw new InvalidDataException("OBS authentication required.");
            await Send(new { op = 1, d = new { rpcVersion = 1, authentication = Authentication(options.Password, salt, challenge), eventSubscriptions = 0 } }, token).ConfigureAwait(false);
            var identified = await Receive(token).ConfigureAwait(false);
            if (Convert.ToInt32(Field(identified, "op")) != 2) throw new InvalidDataException("OBS rejected identification.");
        }

        private static CancellationTokenSource Deadline(CancellationToken token)
        {
            var source = CancellationTokenSource.CreateLinkedTokenSource(token);
            source.CancelAfter(TimeoutMs);
            return source;
        }

        private async Task Send(object value, CancellationToken token)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(value));
            using (var timeout = Deadline(token))
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, timeout.Token).ConfigureAwait(false);
        }

        private async Task<Dictionary<string, object>> Receive(CancellationToken token)
        {
            byte[] buffer = new byte[4096];
            using (var timeout = Deadline(token))
            using (var message = new MemoryStream())
            {
                WebSocketReceiveResult received;
                do
                {
                    received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token).ConfigureAwait(false);
                    if (received.MessageType != WebSocketMessageType.Text || message.Length + received.Count > MaxMessage)
                        throw new IOException("OBS disconnected or returned an invalid message.");
                    message.Write(buffer, 0, received.Count);
                } while (!received.EndOfMessage);
                return Object(json.DeserializeObject(Encoding.UTF8.GetString(message.ToArray())));
            }
        }

        // This observer ONLY issues these two read-only OBS requests. No
        // streaming, scene-changing, recording, or source-control commands.
        private async Task<Dictionary<string, object>> Request(string type, CancellationToken token)
        {
            string id = (++requestNumber).ToString(System.Globalization.CultureInfo.InvariantCulture);
            await Send(new { op = 6, d = new { requestType = type, requestId = id } }, token).ConfigureAwait(false);
            var envelope = await Receive(token).ConfigureAwait(false);
            if (Convert.ToInt32(Field(envelope, "op")) != 7) throw new InvalidDataException("Unexpected OBS reply.");
            var response = Object(Field(envelope, "d"));
            if (!string.Equals(Field(response, "requestId") as string, id, StringComparison.Ordinal) ||
                !string.Equals(Field(response, "requestType") as string, type, StringComparison.Ordinal) ||
                !IsTrue(Object(Field(response, "requestStatus")), "result"))
                throw new InvalidDataException("OBS query failed.");
            return Object(Field(response, "responseData"));
        }

        public async Task<ObsState> Poll(ObsOptions options, CancellationToken token)
        {
            var stream = await Request("GetStreamStatus", token).ConfigureAwait(false);
            if (!(Field(stream, "outputActive") is bool)) throw new InvalidDataException("Unknown OBS stream state.");
            bool live = IsTrue(stream, "outputActive");
            string scene = null;
            if (live && options.BreakScene.Length > 0)
            {
                var reply = await Request("GetCurrentProgramScene", token).ConfigureAwait(false);
                scene = Field(reply, "currentProgramSceneName") as string;
            }
            return ObsOptions.Classify(live, scene, options.BreakScene);
        }

        public void Dispose() { socket.Dispose(); }
    }

    internal sealed class ObsMonitor : IDisposable
    {
        private readonly object gate = new object();
        private CancellationTokenSource running;
        private int generation;
        private volatile ObsState state = ObsState.Disabled;
        public ObsState State { get { return state; } }

        public void Configure(ObsOptions options)
        {
            lock (gate)
            {
                generation++;
                if (running != null) { running.Cancel(); running = null; }
                state = ObsState.Disabled;
                if (!options.Enabled || !options.Valid) return;
                state = ObsState.Connecting;
                int id = generation;
                var source = new CancellationTokenSource();
                running = source;
                Task.Run(() => Run(options, id, source));
            }
        }

        private void SetState(int id, ObsState value)
        {
            lock (gate) { if (generation == id) state = value; }
        }

        private async Task Run(ObsOptions options, int id, CancellationTokenSource source)
        {
            CancellationToken token = source.Token;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        using (var session = new ObsSession())
                        {
                            SetState(id, ObsState.Connecting);
                            await session.ConnectAsync(options, token).ConfigureAwait(false);
                            while (!token.IsCancellationRequested)
                            {
                                SetState(id, await session.Poll(options, token).ConfigureAwait(false));
                                await Task.Delay(2000, token).ConfigureAwait(false);
                            }
                        }
                    }
                    catch (Exception)
                    {
                        if (token.IsCancellationRequested) break;
                        SetState(id, ObsState.Unavailable);
                    }
                    // Framework compiler is C# 5; await cannot be inside catch.
                    if (!token.IsCancellationRequested)
                        await Task.Delay(8000, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                lock (gate)
                {
                    if (running == source) running = null;
                    source.Dispose();
                }
            }
        }

        public void Dispose() { Configure(ObsOptions.Default); }
    }
}
