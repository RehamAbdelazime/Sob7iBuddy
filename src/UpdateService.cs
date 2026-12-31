using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;

namespace Sob7iBuddy
{
    internal sealed class UpdateService
    {
        private readonly string root;
        private readonly string stage;
        private readonly UpdateTrust trust;
        private readonly Version current;
        private const string ExecutableName = "Sob7iBuddy.exe";
        private const string HelperName = "Sob7iBuddy.Apply.exe";
        private string Target { get { return Path.Combine(root, ExecutableName); } }
        private string Payload { get { return Path.Combine(stage, "pending.exe"); } }
        private string ManifestFile { get { return Path.Combine(stage, "update-manifest.txt"); } }
        private string SignatureFile { get { return Path.Combine(stage, "update-manifest.sig"); } }
        private string Backup { get { return Path.Combine(stage, "previous.exe"); } }

        public UpdateService(string directory)
        {
            root = directory;
            stage = Path.Combine(root, ".sob7i-update");
            // The mascot must still start if Windows cannot initialize its
            // optional updater (for example, a broken crypto/user profile).
            try { trust = UpdateTrust.Embedded(); }
            catch (Exception ex)
            {
                PortablePaths.Log(root, "Update trust unavailable: " + ex.Message);
                trust = new UpdateTrust(null, null);
            }
            current = Assembly.GetExecutingAssembly().GetName().Version;
        }

        public bool Configured { get { return trust.Enabled; } }
        public string CurrentVersion { get { return current.ToString(3); } }
        private string ReleaseRoot { get { return "https://github.com/" + trust.Repository + "/releases/"; } }

        // Pending data is considered ready only if the signed manifest,
        // payload length, SHA256 and embedded application version all match.
        public UpdateManifest Pending()
        {
            if (!Configured || !File.Exists(ManifestFile) || !File.Exists(SignatureFile) || !File.Exists(Payload)) return null;
            try
            {
                if (new FileInfo(ManifestFile).Length > 8192 || new FileInfo(SignatureFile).Length > 8192) return null;
                var manifest = UpdateManifest.ParseVerified(File.ReadAllBytes(ManifestFile), File.ReadAllBytes(SignatureFile), trust);
                return manifest.Version > current && manifest.VerifyPayload(Payload) ? manifest : null;
            }
            catch (Exception ex)
            {
                PortablePaths.Log(root, "Pending update rejected: " + ex.Message);
                return null;
            }
        }

        // Called on a worker thread, never the desktop animation dispatcher.
        public UpdateManifest CheckAndStage()
        {
            if (!Configured) return null;
            var pending = Pending();
            if (pending != null) return pending;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var envelope = UpdateEnvelope.Parse(FetchSmall("https://raw.githubusercontent.com/"
                + trust.Repository + "/update-feed/latest.txt"), trust);
            byte[] bytes = envelope.ManifestBytes;
            byte[] signature = envelope.SignatureText;
            var manifest = envelope.Manifest;
            if (manifest.Version <= current) return null;

            Directory.CreateDirectory(stage);
            string temporary = Path.Combine(stage, "download.partial");
            try
            {
                using (var output = File.Create(temporary))
                    Fetch(ReleaseRoot + "download/" + manifest.Tag + "/" + ExecutableName, output, manifest.Size);
                if (!manifest.VerifyPayload(temporary)) throw new InvalidDataException("Downloaded executable failed integrity checks.");
                // Manifest is written last; incomplete downloads are never ready.
                File.Delete(ManifestFile);
                File.Delete(Payload);
                File.Move(temporary, Payload);
                File.WriteAllBytes(SignatureFile, signature);
                File.WriteAllBytes(ManifestFile, bytes);
                return manifest;
            }
            finally { try { File.Delete(temporary); } catch { } }
        }

        private static byte[] FetchSmall(string url)
        {
            using (var output = new MemoryStream())
            {
                Fetch(url, output, 24576);
                return output.ToArray();
            }
        }

        private static bool Allowed(Uri uri)
        {
            string host = uri.Host.ToLowerInvariant();
            return uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
                && (host == "github.com" || host == "raw.githubusercontent.com" || host == "release-assets.githubusercontent.com"
                || host == "objects.githubusercontent.com" || host == "github-releases.githubusercontent.com");
        }

        private static void Fetch(string url, Stream output, long limit)
        {
            Uri uri = new Uri(url);
            for (int redirect = 0; redirect < 8; redirect++)
            {
                if (!Allowed(uri)) throw new InvalidDataException("Untrusted update redirect.");
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.AllowAutoRedirect = false;
                request.Timeout = 15000;
                request.ReadWriteTimeout = 15000;
                request.UserAgent = "Sob7iBuddy-Update";
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    if (status >= 300 && status < 400)
                    {
                        string location = response.Headers["Location"];
                        if (string.IsNullOrEmpty(location)) throw new InvalidDataException("Missing update redirect.");
                        uri = new Uri(uri, location);
                        continue;
                    }
                    if (status != 200 || response.ContentLength > limit)
                        throw new InvalidDataException("Unexpected download response or size.");
                    using (var input = response.GetResponseStream())
                    {
                        if (input == null) throw new IOException("Empty response.");
                        var buffer = new byte[32768];
                        long total = 0;
                        int count;
                        while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            total += count;
                            if (total > limit) throw new InvalidDataException("Download exceeded size limit.");
                            output.Write(buffer, 0, count);
                        }
                    }
                    return;
                }
            }
            throw new InvalidDataException("Too many update redirects.");
        }

        public bool LaunchInstaller(bool restart)
        {
            if (Pending() == null) return false;
            string self = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(Path.GetFullPath(self), Target, StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                Directory.CreateDirectory(stage);
                string helper = Path.Combine(stage, HelperName);
                File.Copy(self, helper, true);
                using (var process = Process.Start(new ProcessStartInfo(helper,
                    "--apply-update " + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) + (restart ? " restart" : " exit"))
                    { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true }))
                    return process != null;
            }
            catch (Exception ex)
            {
                PortablePaths.Log(root, "Could not launch update: " + ex.Message);
                return false;
            }
        }

        // A copy of the running signed application acts as its own updater.
        // It verifies again, waits for the original PID to exit, replaces only
        // Sob7iBuddy.exe in its parent folder, and keeps the previous executable.
        public static void RunHelper(string[] args)
        {
            int pid;
            string helperDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (!string.Equals(Path.GetFileName(helperDir), ".sob7i-update", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetFileName(Assembly.GetExecutingAssembly().Location), HelperName, StringComparison.OrdinalIgnoreCase)
                || args.Length != 3 || !int.TryParse(args[1], out pid)
                || (args[2] != "restart" && args[2] != "exit")) return;
            string root = Path.GetDirectoryName(helperDir);
            var service = new UpdateService(root);
            bool restart = args[2] == "restart";
            try
            {
                try
                {
                    using (var parent = Process.GetProcessById(pid))
                        if (!parent.WaitForExit(30000)) throw new IOException("Original application did not exit.");
                }
                catch (ArgumentException) { } // already exited
                using (var mutex = new System.Threading.Mutex(false, @"Local\Sob7iBuddy.ApplyUpdate"))
                {
                    bool acquired;
                    try { acquired = mutex.WaitOne(15000); }
                    catch (System.Threading.AbandonedMutexException) { acquired = true; }
                    if (!acquired) throw new IOException("Another installer is active.");
                    try { service.Apply(restart); }
                    finally { mutex.ReleaseMutex(); }
                }
            }
            catch (Exception ex)
            {
                PortablePaths.Log(root, "Update failed: " + ex.Message);
                if (restart && File.Exists(service.Target))
                {
                    try { StartApp(service.Target, "--skip-update-once"); }
                    catch (Exception startError) { PortablePaths.Log(root, startError.Message); }
                }
            }
        }

        private static void StartApp(string file, string args)
        {
            using (var process = Process.Start(new ProcessStartInfo(file, args)
                { WorkingDirectory = Path.GetDirectoryName(file), UseShellExecute = false, CreateNoWindow = true }))
                if (process == null) throw new IOException("Application restart failed.");
        }

        private void Apply(bool restart)
        {
            var pending = Pending();
            if (pending == null) throw new InvalidDataException("No verified pending update.");
            if (!File.Exists(Target) || AssemblyName.GetAssemblyName(Target).Version != current)
                throw new InvalidDataException("Installed executable changed or disappeared.");
            File.Delete(Backup);
            try
            {
                // Atomic exchange on a supported filesystem, with old EXE as backup.
                File.Replace(Payload, Target, Backup, true);
            }
            catch (IOException)
            {
                // Portable drives may use a filesystem without File.Replace.
                if (!File.Exists(Target) || !File.Exists(Payload) || File.Exists(Backup)) throw;
                File.Move(Target, Backup);
                try { File.Move(Payload, Target); }
                catch { File.Move(Backup, Target); throw; }
            }
            try
            {
                if (!pending.VerifyPayload(Target)) throw new InvalidDataException("Installed update failed integrity verification.");
                if (restart) StartApp(Target, "--skip-update-once");
            }
            catch
            {
                string failed = Path.Combine(stage, "failed.exe");
                File.Delete(failed);
                File.Move(Target, failed);
                File.Move(Backup, Target);
                throw;
            }
            try { File.Delete(ManifestFile); File.Delete(SignatureFile); } catch { }
            PortablePaths.Log(root, "Installed version " + pending.Version.ToString(3) + ".");
        }
    }
}
