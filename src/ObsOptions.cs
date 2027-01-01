using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Sob7iBuddy
{
    internal enum ObsState { Disabled, Connecting, Unavailable, Idle, Live, Break }

    internal sealed class ObsOptions
    {
        public readonly bool Enabled;
        public readonly string Host, Password, BreakScene;
        public readonly int Port;

        public ObsOptions(bool enabled, string host, int port, string password, string breakScene)
        {
            Enabled = enabled; Host = (host ?? "").Trim(); Port = port;
            Password = password ?? ""; BreakScene = (breakScene ?? "").Trim();
        }

        public static ObsOptions Default { get { return new ObsOptions(false, "127.0.0.1", 4455, "", "BRB"); } }
        public bool Valid { get { return LocalAddress(Host) && Port >= 1 && Port <= 65535 &&
            Password.Length <= 512 && BreakScene.Length <= 120 && (!Enabled || Password.Length > 0); } }

        public static bool LocalAddress(string host)
        {
            IPAddress address;
            if (!IPAddress.TryParse(host, out address) || address.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = address.GetAddressBytes();
            return b[0] == 127 || b[0] == 10 || (b[0] == 192 && b[1] == 168) ||
                (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 169 && b[1] == 254);
        }

        public Uri Endpoint { get { return new UriBuilder("ws", IPAddress.Parse(Host).ToString(), Port).Uri; } }

        public static ObsState Classify(bool live, string scene, string breakScene)
        {
            if (!live) return ObsState.Idle;
            return !string.IsNullOrWhiteSpace(breakScene) && string.Equals(scene, breakScene, StringComparison.OrdinalIgnoreCase)
                ? ObsState.Break : ObsState.Live;
        }

        public static bool IsLive(ObsState state) { return state == ObsState.Live || state == ObsState.Break; }

        // Protect the OBS password with Windows DPAPI, tied to the current
        // Windows account. Never store it as plaintext or log it.
        public string Serialize()
        {
            string secret = "";
            if (Password.Length > 0)
            {
                try { secret = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Password), null, DataProtectionScope.CurrentUser)); }
                catch (CryptographicException) { }
                catch (System.Security.SecurityException) { }
                catch (PlatformNotSupportedException) { }
            }
            return (Enabled ? "1" : "0") + "|" + Host + "|" + Port.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" +
                Convert.ToBase64String(Encoding.UTF8.GetBytes(BreakScene)) + "|" + secret;
        }

        public static ObsOptions Deserialize(string data)
        {
            try
            {
                string[] p = (data ?? "").Split('|');
                int port;
                if (p.Length != 5 || !int.TryParse(p[2], out port)) return Default;
                string scene = Encoding.UTF8.GetString(Convert.FromBase64String(p[3]));
                string password = "";
                if (p[4].Length > 0)
                {
                    try { password = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(p[4]), null, DataProtectionScope.CurrentUser)); }
                    catch (CryptographicException) { }
                    catch (System.Security.SecurityException) { }
                    catch (PlatformNotSupportedException) { }
                }
                // A copied settings file may not decrypt on a different PC.
                var result = new ObsOptions(p[0] == "1" && password.Length > 0, p[1], port, password, scene);
                return result.Valid ? result : Default;
            }
            catch (FormatException) { return Default; }
        }
    }
}
