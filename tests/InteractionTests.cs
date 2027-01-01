using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Sob7iBuddy
{
    internal static class InteractionTests
    {
        private static void A(bool ok, string name) { if (!ok) throw new Exception(name); }

        public static int Main()
        {
            try
            {
                var mouse = new PointerInteraction();
                A(mouse.Observe(0, -180, 0, 150, true) == PointerMood.LookLeft, "Look left");
                A(mouse.Observe(.2, 180, 0, 150, true) == PointerMood.LookRight, "Look right");
                A(mouse.Observe(.4, 0, -180, 150, true) == PointerMood.LookUp, "Look up");
                A(mouse.Observe(.5, 30, -40, 150, true) == PointerMood.Startled, "Fast radial approach");
                A(mouse.Observe(.8, 30, -40, 150, true) == PointerMood.Startled, "Hold surprise");
                A(mouse.Observe(1.5, 30, -40, 150, false) == PointerMood.None, "Suppress while gaming/paused");
                A(mouse.Observe(2, 50, 0, 150, true) == PointerMood.LookRight, "Resume without spurious surprise");
                A(mouse.Observe(3.15, 50, 0, 150, true) == PointerMood.Wave, "Dwell triggers wave");
                A(mouse.Observe(4, 50, 0, 150, true) == PointerMood.Wave, "Hold wave");
                A(mouse.Observe(8, 50, 0, 150, true) == PointerMood.LookRight, "No wave spam during same visit");
                mouse.Observe(8.2, 400, 0, 150, true);
                A(mouse.Observe(8.6, 50, 0, 150, true) == PointerMood.LookRight, "No fast trigger after sample gap");
                A(mouse.Observe(9.8, 50, 0, 150, true) == PointerMood.Wave, "Wave after leaving and returning");
                A(!ObsOptions.Default.Enabled, "OBS opt-in disabled");
                A(ObsOptions.LocalAddress("192.168.1.30") && ObsOptions.LocalAddress("10.0.0.4") &&
                    ObsOptions.LocalAddress("127.0.0.1") && !ObsOptions.LocalAddress("8.8.8.8") &&
                    !ObsOptions.LocalAddress("example.com"), "LAN only");
                var saved = new ObsOptions(true, "192.168.1.30", 4455, "password-not-plain", "استراحة");
                string encoded = saved.Serialize();
                A(!encoded.Contains(saved.Password), "Password never plaintext");
                ObsOptions restored = ObsOptions.Deserialize(encoded);
                A(restored.Enabled && restored.Password == saved.Password && restored.BreakScene == saved.BreakScene, "DPAPI roundtrip");
                A(!ObsOptions.Deserialize("1|192.168.1.30|4455||YmFk").Enabled, "Bad/foreign DPAPI disables connection");
                A(ObsOptions.Classify(false, "BRB", "BRB") == ObsState.Idle, "Not live despite BRB");
                A(ObsOptions.Classify(true, "brb", "BRB") == ObsState.Break, "Exact case-insensitive BRB scene");
                A(ObsOptions.Classify(true, "Gameplay", "BRB") == ObsState.Live, "Live scene");
                TestWebSocket();
                Console.WriteLine("Pointer interactions, local OBS options, protected settings, authenticated WebSocket and live/BRB/idle states passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }

        // Minimal local WebSocket test server: exercise the actual production
        // ClientWebSocket handshake/read-only protocol without OBS or Internet.
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private static void TestWebSocket()
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            int port = ((IPEndPoint)server.LocalEndpoint).Port;
            Exception serverError = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var peer = server.AcceptTcpClient())
                    using (var stream = peer.GetStream())
                    {
                        stream.ReadTimeout = stream.WriteTimeout = 9000;
                        var headers = new StringBuilder();
                        while (!headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                        {
                            int b = stream.ReadByte();
                            if (b < 0 || headers.Length > 12000) throw new IOException("Incomplete handshake");
                            headers.Append((char)b);
                        }
                        string key = null;
                        foreach (var line in headers.ToString().Split(new[]{"\r\n"}, StringSplitOptions.None))
                            if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)) key = line.Substring(18).Trim();
                        A(key != null, "Client WebSocket key");
                        string accept;
                        using (SHA1 sha = SHA1.Create())
                            accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                        byte[] reply = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
                        stream.Write(reply, 0, reply.Length);
                        SendFrame(stream, new { op = 0, d = new { rpcVersion = 1, obsWebSocketVersion = "5.5.0", authentication = new { salt = "salt", challenge = "challenge" } } });
                        var identify = Obj(ReceiveFrame(stream)["d"]);
                        A(Convert.ToInt32(identify["rpcVersion"]) == 1 &&
                            (string)identify["authentication"] == "3Z430HfPPGk0ZjvYPAB1t4EM70Y2vwxE4vJz3SBbx2I=" &&
                            Convert.ToInt32(identify["eventSubscriptions"]) == 0, "Correct authentication and subscriptions");
                        SendFrame(stream, new { op = 2, d = new { negotiatedRpcVersion = 1 } });
                        Answer(stream, "GetStreamStatus", new { outputActive = true });
                        Answer(stream, "GetCurrentProgramScene", new { currentProgramSceneName = "BRB" });
                        Answer(stream, "GetStreamStatus", new { outputActive = true });
                        Answer(stream, "GetCurrentProgramScene", new { currentProgramSceneName = "Game" });
                        Answer(stream, "GetStreamStatus", new { outputActive = false });
                    }
                }
                catch (Exception ex) { serverError = ex; }
            });
            thread.IsBackground = true;
            thread.Start();
            try
            {
                var opts = new ObsOptions(true, "127.0.0.1", port, "test-password", "BRB");
                using (var session = new ObsSession())
                {
                    session.ConnectAsync(opts, CancellationToken.None).GetAwaiter().GetResult();
                    A(session.Poll(opts, CancellationToken.None).GetAwaiter().GetResult() == ObsState.Break, "Actual socket BRB");
                    A(session.Poll(opts, CancellationToken.None).GetAwaiter().GetResult() == ObsState.Live, "Actual socket live");
                    A(session.Poll(opts, CancellationToken.None).GetAwaiter().GetResult() == ObsState.Idle, "Actual socket stream ended");
                }
                A(thread.Join(4000), "WebSocket server completed");
                if (serverError != null) throw serverError;
            }
            finally { server.Stop(); }
        }

        private static Dictionary<string, object> Obj(object obj) { return (Dictionary<string, object>)obj; }
        private static void Answer(NetworkStream stream, string expected, object data)
        {
            var request = ReceiveFrame(stream);
            var body = Obj(request["d"]);
            A(Convert.ToInt32(request["op"]) == 6 && (string)body["requestType"] == expected, "Only read-only request " + expected);
            SendFrame(stream, new { op = 7, d = new { requestType = expected, requestId = (string)body["requestId"],
                requestStatus = new { result = true, code = 100 }, responseData = data } });
        }

        private static void SendFrame(NetworkStream stream, object obj)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(obj));
            var header = new List<byte> { 0x81 };
            if (bytes.Length < 126) header.Add((byte)bytes.Length);
            else { header.Add(126); header.Add((byte)(bytes.Length >> 8)); header.Add((byte)bytes.Length); }
            byte[] h = header.ToArray();
            stream.Write(h, 0, h.Length); stream.Write(bytes, 0, bytes.Length);
        }

        private static byte[] Read(NetworkStream stream, int size)
        {
            byte[] bytes = new byte[size];
            for (int offset = 0; offset < size;)
            {
                int count = stream.Read(bytes, offset, size-offset);
                if (count <= 0) throw new IOException("Socket closed");
                offset += count;
            }
            return bytes;
        }

        private static Dictionary<string, object> ReceiveFrame(NetworkStream stream)
        {
            byte[] h = Read(stream, 2);
            A((h[0] & 0x0f) == 1 && (h[1] & 0x80) != 0, "Masked text frame");
            int size = h[1] & 0x7f;
            if (size == 126) { byte[] length = Read(stream, 2); size = length[0] * 256 + length[1]; }
            A(size < 4096, "Small request");
            byte[] mask = Read(stream, 4), data = Read(stream, size);
            for (int i = 0; i < data.Length; i++) data[i] ^= mask[i%4];
            return Obj(Json.DeserializeObject(Encoding.UTF8.GetString(data)));
        }
    }
}
