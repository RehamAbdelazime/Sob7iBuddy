using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Sob7iBuddy
{
    internal static class UpdateManifestTests
    {
        private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        private static void Reject(Action action, string message)
        {
            bool failed = false;
            try { action(); } catch (InvalidDataException) { failed = true; }
            Assert(failed, message);
        }

        public static int Main()
        {
            try
            {
                using (var signer = new RSACryptoServiceProvider(2048, new CspParameters(24)) { PersistKeyInCsp = false })
                {
                    var trust = new UpdateTrust("example/sob7ibuddy", signer.ToXmlString(false));
                    byte[] bytes = Encoding.UTF8.GetBytes("version=0.3.1\nsha256=" + new string('A', 64) + "\nsize=1024\n");
                    byte[] signature = Encoding.ASCII.GetBytes(Convert.ToBase64String(
                        signer.SignData(bytes, CryptoConfig.MapNameToOID("SHA256"))));
                    var parsed = UpdateManifest.ParseVerified(bytes, signature, trust);
                    Assert(parsed.Version == new Version(0, 3, 1, 0), "Version parsed");
                    Assert(parsed.Tag == "v0.3.1" && parsed.Size == 1024, "Tag and size parsed");
                    Assert(parsed.Version > new Version(0, 3, 0, 0), "Newer release comparison");
                    var bundle = Encoding.UTF8.GetBytes("manifest=" + Convert.ToBase64String(bytes)
                        + "\nsignature=" + Encoding.ASCII.GetString(signature) + "\n");
                    var envelope = UpdateEnvelope.Parse(bundle, trust);
                    Assert(envelope.Manifest.Version == parsed.Version, "Single-file feed parsed and authenticated");
                    Reject(() => UpdateEnvelope.Parse(Encoding.UTF8.GetBytes("status=not-published"), trust),
                        "Uninitialized feed cannot trigger an update");
                    byte[] altered = (byte[])bytes.Clone();
                    altered[8] = (byte)'9';
                    Reject(() => UpdateManifest.ParseVerified(altered, signature, trust), "Modified manifest rejected");
                    Reject(() => UpdateEnvelope.Parse(Encoding.UTF8.GetBytes("manifest="
                        + Convert.ToBase64String(altered) + "\nsignature=" + Encoding.ASCII.GetString(signature)
                        + "\n"), trust), "Modified bundled manifest rejected");
                    Reject(() => UpdateManifest.ParseVerified(bytes, signature, new UpdateTrust("owner/repo", "")), "Unsigned trust rejected");
                    using (var other = new RSACryptoServiceProvider(2048, new CspParameters(24)) { PersistKeyInCsp = false })
                        Reject(() => UpdateManifest.ParseVerified(bytes, signature,
                            new UpdateTrust("owner/repo", other.ToXmlString(false))), "Wrong signer rejected");
                    string file = Path.GetTempFileName();
                    try
                    {
                        File.WriteAllBytes(file, new byte[1024]);
                        Assert(!parsed.VerifyPayload(file), "Wrong hash rejected");
                    }
                    finally { File.Delete(file); }
                }
                Console.WriteLine("Update manifest tests passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
    }
}
