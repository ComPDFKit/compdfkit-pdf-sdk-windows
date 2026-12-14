using ComPDFKit.DigitalSign;
using ComPDFKit.NativeMethod;
using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;

namespace SignatureSamples
{
    // Shared by the advanced signature samples only. It does not change SDK defaults.
    public sealed class SignatureSample : IDisposable
    {
        private readonly Dictionary<string, string> arguments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private SignatureIdentity identity;
        public string InputPath { get; private set; }
        public string OutputDirectory { get; private set; }
        public string DocumentPassword { get { return Get("password", Environment.GetEnvironmentVariable("COMPDFKIT_PDF_PASSWORD")); } }

        private SignatureSample(string name, string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (!arg.StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException("Expected --name value, got: " + arg);
                string key = arg.Substring(2), value = "true";
                int equal = key.IndexOf('=');
                if (equal >= 0) { value = key.Substring(equal + 1); key = key.Substring(0, equal); }
                else if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) value = args[++i];
                if (arguments.ContainsKey(key)) throw new ArgumentException("Repeated argument: --" + key);
                arguments.Add(key, value);
            }
            string baseDir = AppContext.BaseDirectory;
            InputPath = Path.GetFullPath(Get("pdf", Path.Combine(baseDir, "CommonFivePage.pdf")));
            OutputDirectory = Path.GetFullPath(Get("out", Path.Combine(Environment.CurrentDirectory, "Output", name)));
        }

        public string Get(string key, string defaultValue = null)
        {
            string value;
            return arguments.TryGetValue(key, out value) ? value : defaultValue;
        }
        public bool Has(string key) { return arguments.ContainsKey(key); }
        public bool Flag(string key) { return Has(key) && !string.Equals(Get(key), "false", StringComparison.OrdinalIgnoreCase); }
        public string Require(string key)
        {
            string value = Get(key);
            if (string.IsNullOrWhiteSpace(value) || value == "true") throw new ArgumentException("--" + key + " is required.");
            return value;
        }
        public void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        public string OutputPath(string name) { return Path.Combine(OutputDirectory, name); }

        public CPDFDocument OpenDocument(string path = null, string password = null)
        {
            CPDFDocument document = CPDFDocument.InitWithFilePath(path ?? InputPath);
            if (document == null) throw new IOException("Could not open the PDF.");
            try
            {
                if (document.IsLocked && !document.UnlockWithPassword(password ?? DocumentPassword))
                    throw new InvalidOperationException("The PDF open password is incorrect or missing.");
                Check(document.IsValid(), "The document is not valid.");
                return document;
            }
            catch { document.Release(); throw; }
        }

        public SignatureIdentity Identity
        {
            get
            {
                if (identity != null) return identity;
                bool demo = !Has("p12");
                string path = demo ? OutputPath("demo-signer.p12") : Path.GetFullPath(Require("p12"));
                string password = demo ? "sample-only" : Get("p12-password", Environment.GetEnvironmentVariable("COMPDFKIT_P12_PASSWORD"));
                if (demo)
                {
                    // Never silently overwrite an existing identity from an earlier run.
                    if (!File.Exists(path)) Check(CPDFPKCS12CertHelper.GeneratePKCS12Cert(
                        "/C=US/O=ComPDFKit Samples/CN=DEMO ONLY", password, path, CPDFCertUsage.CPDFCertUsageDigsig, true),
                        "Could not create the demo PKCS#12 identity.");
                    Console.WriteLine("DEMO ONLY: a local self-signed identity is used, not a CA-validated identity.");
                }
                Check(File.Exists(path) && CPDFPKCS12CertHelper.CheckPKCS12Password(path, password), "The PKCS#12 identity or password is invalid.");
                identity = new SignatureIdentity(path, password);
                if (demo)
                {
                    identity.TrustPath = OutputPath("demo-trust.pem");
                    File.WriteAllText(identity.TrustPath, "-----BEGIN CERTIFICATE-----\n" +
                        Convert.ToBase64String(identity.Certificate.RawData, Base64FormattingOptions.InsertLineBreaks) +
                        "\n-----END CERTIFICATE-----\n");
                }
                else identity.TrustPath = Get("trust", string.Empty);
                return identity;
            }
        }

        public CPDFSignatureValidationOptions ValidationOptions(bool revocation = false)
        {
            // An externally supplied identity is not automatically trusted.
            return new CPDFSignatureValidationOptions
            {
                TrustedCertificatePath = Get("trust", identity == null ? string.Empty : identity.TrustPath),
                CheckRevocation = revocation
            };
        }

        public bool PrintValidation(CPDFSignatureValidationResult result, string expectedField = null)
        {
            if (result == null) { Console.WriteLine("No validation result was returned."); return false; }
            foreach (string error in result.Errors) Console.WriteLine("ERROR: " + error);
            foreach (string warning in result.Warnings) Console.WriteLine("WARNING: " + warning);
            bool sound = result.Errors.Count == 0 && result.Reports.Count > 0;
            if (expectedField != null && !result.Reports.Any(r => r.FieldName == expectedField)) sound = false;
            foreach (CPDFSignatureValidationReport report in result.Reports)
            {
                Console.WriteLine("Field=" + report.FieldName + "; overall=" + report.OverallStatus + "; SubFilter=" + report.SubFilter);
                foreach (CPDFValidationReportItem item in report.Items)
                    Console.WriteLine("  " + item.Status + " " + item.Category + " " + item.Code + ": " + item.Message);
                // A document timestamp (/DocTimeStamp, ETSI.RFC3161) reports the integrity of its
                // token under the Timestamp category rather than SignatureIntegrity.
                bool integrity = report.Items.Any(i => i.Category == CPDFValidationReportCategory.SignatureIntegrity && i.Status == CPDFValidationStatus.Valid)
                    || (report.SubFilter == "ETSI.RFC3161" && report.HasItem("timestamp.document.signature.valid")
                        && report.GetItem("timestamp.document.signature.valid").Status == CPDFValidationStatus.Valid
                        && report.Items.Any(i => i.Category == CPDFValidationReportCategory.ByteRangeCoverage && i.Status == CPDFValidationStatus.Valid));
                bool chain = report.Items.Any(i => i.Category == CPDFValidationReportCategory.CertificateChain && i.Status == CPDFValidationStatus.Valid);
                sound &= integrity && !report.Items.Any(i => i.Status == CPDFValidationStatus.Invalid);
                if (!chain)
                {
                    Console.WriteLine("WARNING: certificate-chain trust has NOT been established; overall Valid alone is insufficient.");
                    if (!string.IsNullOrEmpty(ValidationOptions().TrustedCertificatePath)) sound = false;
                }
            }
            return sound;
        }

        public static int Run(string name, string[] args, string usage, Func<SignatureSample, int> action)
        {
            try
            {
                using (SignatureSample sample = new SignatureSample(name, args))
                {
                    if (sample.Flag("help")) { Console.WriteLine(usage); return 0; }
                    Directory.CreateDirectory(sample.OutputDirectory);
                    CheckLicense(sample);
                    Console.WriteLine(name + ": " + (IntPtr.Size * 8) + "-bit; outputs: " + sample.OutputDirectory);
                    return action(sample);
                }
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("FAILED: " + error.Message);
                Console.Error.WriteLine("Use --help for configuration; use matching managed and native SDK builds.");
                return 1;
            }
        }

        private static void CheckLicense(SignatureSample sample)
        {
            if (!CPDFSDKVerifier.LoadNativeLibrary()) throw new InvalidOperationException("The native library is missing beside ComPDFKit.NET.dll.");
            string license = sample.Get("license", Environment.GetEnvironmentVariable("COMPDFKIT_LICENSE_FILE"));
            if (string.IsNullOrEmpty(license)) license = Path.Combine(AppContext.BaseDirectory, "license_key_windows.xml");
            if (!File.Exists(license)) throw new InvalidOperationException("License file not found: " + license);
            // The XML path overload handles online and offline licenses (<type> in the file); online
            // verification needs access to the license server.
            LicenseErrorCode result = CPDFSDKVerifier.LicenseVerify(Path.GetFullPath(license));
            if (result != LicenseErrorCode.E_LICENSE_SUCCESS) throw new InvalidOperationException("License initialization failed: " + result);
        }

        public void Dispose() { if (identity != null) identity.Dispose(); }
    }

    public sealed class SignatureIdentity : IDisposable
    {
        public string P12Path { get; private set; }
        public string Password { get; private set; }
        public string TrustPath { get; set; }
        public X509Certificate2 Certificate { get; private set; }
        public RSA PrivateKey { get; private set; }
        public SignatureIdentity(string path, string password)
        {
            P12Path = path; Password = password;
            Certificate = new X509Certificate2(path, password, X509KeyStorageFlags.Exportable);
            PrivateKey = Certificate.GetRSAPrivateKey();
            if (PrivateKey == null) { Certificate.Dispose(); throw new InvalidOperationException("The demo signer requires an RSA identity."); }
        }
        // Test-only CMS without signed attributes. A production service supplies its own container.
        public byte[] BuildContainer(byte[] digest)
        {
            if (digest == null || digest.Length != 32) throw new ArgumentException("The local CMS demo requires a SHA-256 digest.");
            byte[] hashAlg = Der(0x30, Oid("2.16.840.1.101.3.4.2.1"), new byte[] { 5, 0 });
            byte[] rsaAlg = Der(0x30, Oid("1.2.840.113549.1.1.1"), new byte[] { 5, 0 });
            byte[] serial = Certificate.GetSerialNumber().Reverse().ToArray();
            int skip = 0;
            while (skip < serial.Length - 1 && serial[skip] == 0 && (serial[skip + 1] & 128) == 0) skip++;
            serial = serial.Skip(skip).ToArray();
            if ((serial[0] & 128) != 0) serial = new byte[] { 0 }.Concat(serial).ToArray();
            byte[] signer = Der(0x30, Der(2, new byte[] { 1 }), Der(0x30, Certificate.IssuerName.RawData, Der(2, serial)),
                hashAlg, rsaAlg, Der(4, PrivateKey.SignHash(digest, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
            byte[] signed = Der(0x30, Der(2, new byte[] { 1 }), Der(0x31, hashAlg),
                Der(0x30, Oid("1.2.840.113549.1.7.1")), Der(0xa0, Certificate.RawData), Der(0x31, signer));
            return Der(0x30, Oid("1.2.840.113549.1.7.2"), Der(0xa0, signed));
        }
        private static byte[] Der(byte tag, params byte[][] parts)
        {
            byte[] value = parts.SelectMany(p => p).ToArray();
            List<byte> result = new List<byte> { tag };
            if (value.Length < 128) result.Add((byte)value.Length);
            else
            {
                List<byte> length = new List<byte>();
                for (int n = value.Length; n > 0; n >>= 8) length.Insert(0, (byte)n);
                result.Add((byte)(128 | length.Count)); result.AddRange(length);
            }
            result.AddRange(value); return result.ToArray();
        }
        private static byte[] Oid(string text)
        {
            int[] arcs = text.Split('.').Select(int.Parse).ToArray();
            List<byte> bytes = new List<byte> { (byte)(arcs[0] * 40 + arcs[1]) };
            foreach (int arc in arcs.Skip(2))
            {
                int n = arc; List<byte> part = new List<byte> { (byte)(n & 127) };
                while ((n >>= 7) > 0) part.Insert(0, (byte)(128 | (n & 127)));
                bytes.AddRange(part);
            }
            return Der(6, bytes.ToArray());
        }
        public void Dispose() { PrivateKey.Dispose(); Certificate.Dispose(); }
    }
}
