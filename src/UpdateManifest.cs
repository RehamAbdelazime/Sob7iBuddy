using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Sob7iBuddy
{
    internal sealed class UpdateTrust
    {
        public string Repository { get; private set; }
        public string PublicKey { get; private set; }
        public bool Enabled { get { return !string.IsNullOrEmpty(Repository) && !string.IsNullOrEmpty(PublicKey); } }

        public UpdateTrust(string repository, string publicKey)
        {
            if (!Regex.IsMatch(repository ?? "", @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")) return;
            Repository = repository;
            if (string.IsNullOrWhiteSpace(publicKey)) return;
            try
            {
                using (var rsa = NewRsa())
                {
                    rsa.FromXmlString(publicKey);
                    if (rsa.KeySize < 2048) return;
                    PublicKey = rsa.ToXmlString(false);
                }
            }
            catch (CryptographicException) { }
            catch (System.Xml.XmlException) { }
            catch (System.Security.SecurityException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
        }

        public static RSACryptoServiceProvider NewRsa()
        {
            // This is a public-key verifier, not a signing app. Use an
            // ephemeral key container from the start: no profile key files.
            var settings = new CspParameters(24) { Flags = CspProviderFlags.CreateEphemeralKey };
            return new RSACryptoServiceProvider(settings) { PersistKeyInCsp = false };
        }

        public static UpdateTrust Embedded()
        {
            string repository = null, key = null;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sob7iBuddy.Assets.update-config.txt"))
            {
                if (stream == null) return new UpdateTrust(null, null);
                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.StartsWith("repository=", StringComparison.Ordinal)) repository = line.Substring(11);
                        if (line.StartsWith("publicKey=", StringComparison.Ordinal)) key = line.Substring(10);
                    }
                }
            }
            return new UpdateTrust(repository, key);
        }

        public bool Verify(byte[] bytes, byte[] signature)
        {
            if (!Enabled) return false;
            using (var rsa = NewRsa())
            {
                rsa.FromXmlString(PublicKey);
                return rsa.VerifyData(bytes, CryptoConfig.MapNameToOID("SHA256"), signature);
            }
        }
    }

    // One atomic public feed file combines the signed manifest and signature.
    // No technical updater files need to appear in the release downloads.
    internal sealed class UpdateEnvelope
    {
        public byte[] ManifestBytes { get; private set; }
        public byte[] SignatureText { get; private set; }
        public UpdateManifest Manifest { get; private set; }

        public static UpdateEnvelope Parse(byte[] input, UpdateTrust trust)
        {
            if (input.Length > 24576) throw new InvalidDataException("Oversized update feed.");
            var text = new UTF8Encoding(false, true).GetString(input);
            string[] lines = text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            if (lines.Length != 2 || !lines[0].StartsWith("manifest=", StringComparison.Ordinal)
                || !lines[1].StartsWith("signature=", StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected update feed format.");
            byte[] manifest = Convert.FromBase64String(lines[0].Substring(9));
            byte[] signature = Encoding.ASCII.GetBytes(lines[1].Substring(10));
            return new UpdateEnvelope
            {
                ManifestBytes = manifest,
                SignatureText = signature,
                Manifest = UpdateManifest.ParseVerified(manifest, signature, trust)
            };
        }
    }

    internal sealed class UpdateManifest
    {
        public const long MaximumPayload = 64L * 1024 * 1024;
        public Version Version { get; private set; }
        public string Tag { get { return "v" + Version.ToString(3); } }
        public string Hash { get; private set; }
        public long Size { get; private set; }

        public static UpdateManifest ParseVerified(byte[] bytes, byte[] signatureText, UpdateTrust trust)
        {
            if (bytes.Length > 8192 || signatureText.Length > 8192) throw new InvalidDataException("Oversized update metadata.");
            byte[] signature = Convert.FromBase64String(Encoding.ASCII.GetString(signatureText).Trim());
            if (!trust.Verify(bytes, signature)) throw new InvalidDataException("Update signature failed verification.");
            var lines = new UTF8Encoding(false, true).GetString(bytes).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            if (lines.Length != 3 || !lines[0].StartsWith("version=") || !lines[1].StartsWith("sha256=")
                || !lines[2].StartsWith("size=")) throw new InvalidDataException("Unexpected manifest format.");
            string textVersion = lines[0].Substring(8);
            Version v;
            long size;
            string hash = lines[1].Substring(7);
            if (!Regex.IsMatch(textVersion, @"^\d{1,5}\.\d{1,5}\.\d{1,5}$") ||
                !System.Version.TryParse(textVersion + ".0", out v) || v.Major > 65535 || v.Minor > 65535 || v.Build > 65535 ||
                !Regex.IsMatch(hash, @"^[A-Fa-f0-9]{64}$") ||
                !long.TryParse(lines[2].Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out size)
                || size <= 0 || size > MaximumPayload)
                throw new InvalidDataException("Invalid manifest values.");
            return new UpdateManifest { Version = v, Hash = hash.ToUpperInvariant(), Size = size };
        }

        public bool VerifyPayload(string file)
        {
            if (!File.Exists(file) || new FileInfo(file).Length != Size) return false;
            string hash;
            using (var sha = SHA256.Create())
            using (var input = File.OpenRead(file))
                hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
            return string.Equals(hash, Hash, StringComparison.OrdinalIgnoreCase)
                && AssemblyName.GetAssemblyName(file).Version.Equals(Version);
        }
    }
}
