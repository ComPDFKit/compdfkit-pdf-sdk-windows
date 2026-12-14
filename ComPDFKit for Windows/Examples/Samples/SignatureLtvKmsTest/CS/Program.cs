using ComPDFKit.DigitalSign;
using ComPDFKit.Import;
using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using SignatureSamples;

namespace SignatureLtvKmsTest
{
    internal static class Program
    {
        private const string Usage = @"SignatureLtvKmsTest
  --mode pades|prolong|inspect|kms|public-key|csr  (default: pades)
  --pdf <input.pdf> --password <PDF password> --out <directory>
  --p12 <signer.p12> --p12-password <password> (otherwise demo identity)
  --profile B|T|LT|LTA                         (default: B)
  --tsa <URL> --lta-tsa <URL> --trust <PEM bundle or hashed directory>
  --visible --revocation --revocation-timeout <seconds>
  --endpoint <HTTPS KMS endpoint> --region <AWS region> --key-id <KMS key>
  --signer-cert <DER certificate> --chain <DER path;DER path>
  --common-name <CSR subject CN>
  --help
T/LT/LTA require --tsa. Prolong/inspect require --pdf; --password opens an encrypted PDF.
KMS signing creates a PAdES signature; with --tsa it embeds the signature timestamp (PAdES-T).
KMS modes make real network requests only when explicitly selected.
KMS credentials come only from AWS_ACCESS_KEY_ID, AWS_SECRET_ACCESS_KEY,
and optional AWS_SESSION_TOKEN. No public trust is implied by this demo.";

        private static int Main(string[] args)
        {
            return SignatureSample.Run("SignatureLtvKmsTest", args, Usage, s =>
            {
                string mode = s.Get("mode", "pades").ToLowerInvariant();

                void PrintMessages(IEnumerable<string> errors, IEnumerable<string> warnings)
                {
                    foreach (string error in errors) Console.WriteLine("ERROR: " + error);
                    foreach (string warning in warnings) Console.WriteLine("WARNING: " + warning);
                }

                void PrintPades(CPDFPadesResult result, string expectedField = null, string requiredProfileItem = null)
                {
                    Console.WriteLine("PAdES success: " + result.Success);
                    Console.WriteLine("Signed stage: " + result.SignedPath);
                    Console.WriteLine("LT stage: " + result.LtvPath);
                    Console.WriteLine("LTA stage: " + result.LtaPath);
                    Console.WriteLine("FinalPath: " + result.FinalPath);
                    Console.WriteLine("Added certificates/OCSP/CRLs/VRI: {0}/{1}/{2}/{3}",
                        result.CertificatesAdded, result.OcspResponsesAdded,
                        result.CrlsAdded, result.VriEntriesAdded);
                    PrintMessages(result.Errors, result.Warnings);
                    bool validationPassed = false;
                    if (result.ValidationResult != null)
                    {
                        Console.WriteLine("Attached final-output validation:");
                        validationPassed = s.PrintValidation(result.ValidationResult, expectedField);
                        foreach (CPDFSignatureValidationReport report in result.ValidationResult.Reports)
                        {
                            // Convenience checks: IsLtvEnabled() means "pades.baseline_lt.valid" is Valid;
                            // HasEmbeddedTimestamp() reports presence only, not timestamp trust.
                            Console.WriteLine("{0}: LTV enabled={1}; embedded timestamp={2}",
                                report.FieldName, report.IsLtvEnabled(), report.HasEmbeddedTimestamp());
                        }
                    }
                    else
                    {
                        Console.WriteLine("WARNING: No attached validation result was returned.");
                    }
                    s.Check(result.Success, "The PAdES operation failed; inspect its errors and warnings.");
                    s.Check(!string.IsNullOrEmpty(result.FinalPath) && File.Exists(result.FinalPath),
                        "The final PAdES output was not produced.");
                    s.Check(validationPassed, "The final output did not pass the requested validation checks.");
                    if (requiredProfileItem != null)
                    {
                        bool profileValidated = result.ValidationResult != null && result.ValidationResult.Reports.Exists(report =>
                            (expectedField == null || report.FieldName == expectedField) &&
                            report.HasItem(requiredProfileItem) && report.GetItem(requiredProfileItem).Status == CPDFValidationStatus.Valid);
                        s.Check(profileValidated, "The requested PAdES profile was not validated: " + requiredProfileItem);
                    }
                }

                if (mode == "pades")
                {
                    CPDFPadesBaselineProfile profile;
                    switch (s.Get("profile", "B").ToUpperInvariant())
                    {
                        case "B": profile = CPDFPadesBaselineProfile.BaselineB; break;
                        case "T": profile = CPDFPadesBaselineProfile.BaselineT; break;
                        case "LT": profile = CPDFPadesBaselineProfile.BaselineLT; break;
                        case "LTA": profile = CPDFPadesBaselineProfile.BaselineLTA; break;
                        default: throw new ArgumentException("--profile must be B, T, LT or LTA.");
                    }
                    if (profile != CPDFPadesBaselineProfile.BaselineB) s.Require("tsa");
                    bool collectLtv = profile == CPDFPadesBaselineProfile.BaselineLT ||
                        profile == CPDFPadesBaselineProfile.BaselineLTA;
                    var identity = s.Identity;
                    if (!s.Has("p12"))
                        Console.WriteLine("The generated self-signed identity is for this demo only, not public trust.");
                    string signed = s.OutputPath("pades-signed.pdf");
                    string lt = s.OutputPath("pades-lt.pdf");
                    string lta = s.OutputPath("pades-lta.pdf");
                    EnsureDistinct(s.InputPath, signed, lt, lta);
                    CPDFPadesCreateOptions options = new CPDFPadesCreateOptions
                    {
                        Profile = profile,
                        FieldName = "PadesDemoSignature",
                        PKCS12Path = identity.P12Path,
                        Password = identity.Password,
                        Visible = s.Flag("visible"),
                        PageIndex = s.Flag("visible") ? 0 : -1,
                        Rect = s.Flag("visible") ? new CRect(36, 36, 300, 110) : new CRect(),
                        Reason = "PAdES API demonstration",
                        TSAUrl = s.Get("tsa", ""),
                        LtaTSAUrl = s.Get("lta-tsa", ""),
                        TrustedCertificatePath = s.Get("trust", identity.TrustPath),
                        AutoCollectLtvValidationInfo = collectLtv,
                        AutoCollectTimestampValidationInfo = collectLtv,
                        CompleteChainViaAia = collectLtv,
                        VerifyAfterSign = true,
                        ValidationOptions = s.ValidationOptions(collectLtv || s.Flag("revocation")),
                        Appearance = new CPDFSignatureAppearanceOptions
                        {
                            Type = CPDFSignatureAppearanceType.Text,
                            Text = "Demo signature - not a publicly trusted identity"
                        }
                    };
                    CPDFDocument document = s.OpenDocument();
                    try
                    {
                        CPDFPadesResult result = new CPDFPadesSigner().Create(document,
                            s.InputPath, signed, lt, lta, options);
                        PrintPades(result, options.FieldName, profile == CPDFPadesBaselineProfile.BaselineB ? "pades.baseline_b.valid"
                            : profile == CPDFPadesBaselineProfile.BaselineT ? "pades.baseline_t.valid"
                            : profile == CPDFPadesBaselineProfile.BaselineLT ? "pades.baseline_lt.valid" : "pades.baseline_lta.valid");
                    }
                    finally { document.Release(); }
                }
                else if (mode == "prolong")
                {
                    s.Require("pdf");
                    // An encrypted PDF is opened with --password; ProlongLtv gets the same password.
                    CPDFDocument document = s.OpenDocument();
                    try
                    {
                        s.Check(document.GetSignatureList().Count > 0, "--pdf must already contain a signature.");
                    }
                    finally { document.Release(); }
                    string lt = s.OutputPath("prolong-lt.pdf");
                    string lta = s.OutputPath("prolong-lta.pdf");
                    EnsureDistinct(s.InputPath, lt, lta);
                    CPDFPadesProlongOptions options = new CPDFPadesProlongOptions
                    {
                        AppendDocumentTimestamp = s.Has("tsa"),
                        TSAUrl = s.Has("tsa") ? s.Require("tsa") : "",
                        TrustedCertificatePath = s.Get("trust", ""),
                        AutoCollectLtvValidationInfo = true,
                        AutoCollectTimestampValidationInfo = true,
                        CompleteChainViaAia = true,
                        // Open password of an encrypted input; the output keeps the encryption.
                        Password = s.DocumentPassword ?? "",
                        // Per-request timeout of the OCSP / CRL collection; 0 keeps the default (20 s).
                        RevocationNetwork = new CPDFRevocationNetworkOptions
                        {
                            TimeoutSeconds = int.Parse(s.Get("revocation-timeout", "0"))
                        },
                        ValidationOptions = s.ValidationOptions(true)
                    };
                    Console.WriteLine("Prolongation may collect certificate/OCSP/CRL material over the network.");
                    PrintPades(new CPDFPadesSigner().ProlongLtv(s.InputPath, lt, lta, options), null,
                        options.AppendDocumentTimestamp ? "pades.baseline_lta.valid" : "pades.baseline_lt.valid");
                }
                else if (mode == "inspect")
                {
                    s.Require("pdf");
                    CPDFDocument document = s.OpenDocument();
                    try
                    {
                        CPDFLtvService service = new CPDFLtvService();
                        CPDFLtvDssInfo dss = service.InspectDss(document);
                        Console.WriteLine("DSS present: {0}; certificates/OCSP/CRLs/VRI: {1}/{2}/{3}/{4}",
                            dss.HasDss, dss.CertificatesCount, dss.OcspResponsesCount,
                            dss.CrlsCount, dss.VriEntriesCount);
                        PrintMessages(dss.Errors, dss.Warnings);
                        CPDFLtvReadinessResult readiness = service.AssessReadiness(document);
                        Console.WriteLine("LTV ready: {0}; profile hint: {1}; revocation material: {2}",
                            readiness.LtvReady, readiness.ProfileHint, readiness.HasRevocation);
                        foreach (string missing in readiness.MissingMaterials)
                            Console.WriteLine("Missing material: " + missing);
                        PrintMessages(readiness.Errors, readiness.Warnings);
                        bool allVriInspectionsPassed = true;
                        foreach (string key in dss.VriKeys)
                        {
                            CPDFLtvVriInfo vri = service.InspectVri(document, key);
                            Console.WriteLine("VRI {0}: entry={1}, certificates/OCSP/CRLs={2}/{3}/{4}",
                                key, vri.HasVriEntry, vri.CertificatesCount,
                                vri.OcspResponsesCount, vri.CrlsCount);
                            PrintMessages(vri.Errors, vri.Warnings);
                            allVriInspectionsPassed &= vri.Success;
                        }
                        // Map each signature to its VRI entry. GetVriKey reads the complete /Contents from
                        // the file the document was opened from.
                        foreach (CPDFSignature signature in document.GetSignatureList())
                        {
                            string key = signature.GetVriKey(s.InputPath);
                            Console.WriteLine("Signature {0}: VRI key {1}; has VRI entry={2}", signature.FieldName,
                                string.IsNullOrEmpty(key) ? "(unreadable)" : key,
                                !string.IsNullOrEmpty(key) && dss.VriKeys.Contains(key));
                        }
                        Console.WriteLine("DSS/VRI presence and readiness do not establish certificate trust.");
                        s.Check(dss.Success && readiness.Success && allVriInspectionsPassed,
                            "An LTV inspection operation failed.");
                    }
                    finally { document.Release(); }
                }
                else if (mode == "kms" || mode == "public-key" || mode == "csr")
                {
                    string endpoint = s.Require("endpoint");
                    Uri endpointUri;
                    s.Check(Uri.TryCreate(endpoint, UriKind.Absolute, out endpointUri) &&
                        endpointUri.Scheme == Uri.UriSchemeHttps,
                        "--endpoint must be an absolute HTTPS KMS endpoint.");
                    CPDFAwsKmsConfig config = new CPDFAwsKmsConfig
                    {
                        Endpoint = endpoint,
                        Region = s.Require("region"),
                        KeyId = s.Require("key-id"),
                        AccessKeyId = RequiredEnvironment("AWS_ACCESS_KEY_ID"),
                        SecretAccessKey = RequiredEnvironment("AWS_SECRET_ACCESS_KEY"),
                        SessionToken = Environment.GetEnvironmentVariable("AWS_SESSION_TOKEN") ?? "",
                        SigningAlgorithm = "RSASSA_PKCS1_V1_5_SHA_256",
                        MessageType = "DIGEST",
                        DigestAlgorithm = CPDFSignatureDigest.SHA256,
                        CommonName = s.Get("common-name", "KMS Sample Signer"),
                        AllowSelfSignedCertificateFallback = false
                    };
                    if (mode == "kms")
                    {
                        config.SignerCertificateDer = ReadDerCertificate(s.Require("signer-cert"));
                        if (s.Has("chain"))
                        {
                            foreach (string path in s.Require("chain").Split(';'))
                                config.CertificateChainDer.Add(ReadDerCertificate(path.Trim()));
                        }
                    }
                    CPDFAwsKmsSigner signer = new CPDFAwsKmsSigner(config);
                    Console.WriteLine("Explicit KMS mode selected; contacting your configured endpoint.");
                    if (mode == "public-key" || mode == "csr")
                    {
                        CPDFKmsDataResult result = mode == "public-key" ? signer.GetPublicKey() :
                            signer.GenerateCsr(config.CommonName);
                        Console.WriteLine("KMS success: {0}; error: {1}", result.Success, result.ErrorMessage);
                        s.Check(result.Success && result.Data != null && result.Data.Length > 0,
                            "KMS returned no DER output.");
                        string output = s.OutputPath(mode == "public-key" ? "kms-public-key.der" : "kms-request.der");
                        File.WriteAllBytes(output, result.Data);
                        Console.WriteLine("DER output: " + output);
                    }
                    else
                    {
                        string output = s.OutputPath("kms-signed.pdf");
                        EnsureDistinct(s.InputPath, output);
                        CPDFSignatureOptions options = new CPDFSignatureOptions
                        {
                            FieldName = "KmsDemoSignature",
                            DigestAlgorithm = CPDFSignatureDigest.SHA256,
                            Visible = s.Flag("visible"),
                            PageIndex = s.Flag("visible") ? 0 : -1,
                            Rect = s.Flag("visible") ? new CRect(36, 36, 300, 110) : new CRect(),
                            // PAdES: CAdES signed attributes, /SubFilter /ETSI.CAdES.detached.
                            PadesSubFilter = true,
                            // With a TSA the signature timestamp is embedded (PAdES-B-T).
                            TSAUrl = s.Get("tsa", ""),
                            // The built-in post-sign check has no trust anchor; the output is
                            // validated below with --trust instead.
                            VerifyAfterSign = false
                        };
                        CPDFDocument document = s.OpenDocument();
                        try
                        {
                            CPDFSignatureCreateResult result = signer.Sign(document, s.InputPath, output, options);
                            Console.WriteLine("KMS sign success: {0}; output: {1}; subfilter: {2}",
                                result.Success, result.OutputPath, result.SubFilter);
                            PrintMessages(result.Errors, result.Warnings);
                            s.Check(result.Success && File.Exists(output), "KMS PDF signing failed.");
                        }
                        finally { document.Release(); }
                        Console.WriteLine(s.Has("tsa")
                            ? "This creates a PAdES-B-T signature; use --mode prolong to add LTV material."
                            : "This creates a PAdES-B signature; pass --tsa for an embedded signature timestamp.");
                        Console.WriteLine("KMS key possession does not establish the certificate holder's identity or trust.");
                        s.Check(s.PrintValidation(CPDFSignatureValidator.Validate(output, s.DocumentPassword,
                            s.ValidationOptions(s.Flag("revocation"))), options.FieldName),
                            "The KMS output did not pass the requested validation checks.");
                    }
                }
                else
                {
                    throw new ArgumentException("Unknown --mode.\n" + Usage);
                }
                return 0;
            });
        }

        private static string RequiredEnvironment(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Set the " + name + " environment variable before using KMS.");
            return value;
        }

        private static byte[] ReadDerCertificate(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            using (X509Certificate2 certificate = new X509Certificate2(data))
            {
                if (data.Length != certificate.RawData.Length)
                    throw new ArgumentException("Expected one DER X.509 certificate: " + path);
                for (int i = 0; i < data.Length; i++)
                    if (data[i] != certificate.RawData[i])
                        throw new ArgumentException("Expected one DER X.509 certificate: " + path);
            }
            return data;
        }

        private static void EnsureDistinct(params string[] paths)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
                if (!seen.Add(Path.GetFullPath(path)))
                    throw new ArgumentException("Input and all output stages must use distinct paths.");
        }
    }
}
