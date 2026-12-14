using ComPDFKit.DigitalSign;
using ComPDFKit.Import;
using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SignatureSamples;

namespace SignatureTimestampTest
{
    internal static class Program
    {
        private const string Usage = @"SignatureTimestampTest
  --tsa <RFC 3161 URL>                        (required to make a request)
  --mode data|digest|document|embedded         (default: data)
  --pdf <input.pdf> --password <PDF password> --out <directory>
  --trust <PEM bundle or hashed directory> --revocation
  --timeout <seconds> --retries <count> --proxy <URL>
  --policy <OID> --nonce true|false --request-cert true|false
  --max-response <bytes>                     (default: 10485760)
  --p12 <signer.p12> --p12-password <password> (embedded mode; otherwise demo identity)
  --help
All modes use SHA-256. Data/digest use --pdf bytes, or a small UTF-8 example.
Policy/nonce/request-cert/max-response apply ONLY to data/digest modes.
No --tsa means SKIPPED (exit 0), not a successful timestamp or network test.";

        private static int Main(string[] args)
        {
            // An unconfigured sample must not require a native library or license just to skip.
            if (Array.Exists(args, a => string.Equals(a, "--help", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "--help=true", StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (!Array.Exists(args, a => string.Equals(a, "--tsa", StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith("--tsa=", StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine("SKIPPED: no --tsa was supplied. No TSA request was made and no timestamp was created.");
                Console.WriteLine(Usage);
                return 0;
            }

            return SignatureSample.Run("SignatureTimestampTest", args, Usage, s =>
            {
                string mode = s.Get("mode", "data").ToLowerInvariant();
                s.Check(mode == "data" || mode == "digest" || mode == "document" || mode == "embedded",
                    "--mode must be data, digest, document or embedded.");
                CPDFTimestampOptions options = new CPDFTimestampOptions
                {
                    TSAUrl = s.Require("tsa"),
                    DigestAlgorithm = CPDFSignatureDigest.SHA256,
                    TimeoutSeconds = ReadInteger(s.Get("timeout", "20"), "timeout", 1),
                    RetryCount = ReadInteger(s.Get("retries", "0"), "retries", 0),
                    ProxyUrl = s.Get("proxy", ""),
                    PolicyOid = s.Get("policy", ""),
                    IncludeNonce = ReadBoolean(s.Get("nonce", "true"), "nonce"),
                    RequestCertificates = ReadBoolean(s.Get("request-cert", "true"), "request-cert"),
                    MaxResponseBytes = ReadInteger(s.Get("max-response", "10485760"), "max-response", 1)
                };
                if (mode == "data" || mode == "digest")
                {
                    byte[] data = s.Has("pdf") ? File.ReadAllBytes(s.InputPath) :
                        Encoding.UTF8.GetBytes("ComPDFKit RFC 3161 timestamp sample - demonstration data.");
                    s.Check(data.Length > 0, "The input to timestamp must not be empty.");
                    CPDFTimestampResult result;
                    if (mode == "digest")
                    {
                        // Hash the original bytes once; TimestampDigest must not hash them a second time.
                        byte[] digest;
                        using (SHA256 sha256 = SHA256.Create()) digest = sha256.ComputeHash(data);
                        result = CPDFTimestampService.TimestampDigest(digest, options);
                    }
                    else result = CPDFTimestampService.TimestampData(data, options);
                    Console.WriteLine("Timestamp success: {0}; genTime: {1}", result.Success, result.GenTime);
                    Console.WriteLine("ErrorCode: {0}; ErrorMessage: {1}", result.ErrorCode, result.ErrorMessage);
                    s.Check(result.Success && result.TokenDer != null && result.TokenDer.Length > 0,
                        "The TSA request did not return a timestamp token.");
                    string output = s.OutputPath(mode == "digest" ? "digest-token.der" : "data-token.der");
                    File.WriteAllBytes(output, result.TokenDer);
                    Console.WriteLine("DER TimeStampToken: " + output);
                    Console.WriteLine("This is not a PDF signature or the complete HTTP response body.");
                    Console.WriteLine("Token receipt alone does not establish TSA certificate-chain trust.");
                }
                else
                {
                    s.Check(!s.Has("policy") && !s.Has("nonce") && !s.Has("request-cert") && !s.Has("max-response"),
                        "Policy/nonce/request-cert/max-response overrides are supported only by data/digest modes.");
                    Console.WriteLine("PDF timestamp workflows use SHA-256 and native policy/nonce/certificate/response-limit defaults.");
                    string field = mode == "document" ? "DocumentTimestampDemo" : "EmbeddedTimestampDemo";
                    string output = s.OutputPath(mode == "document" ? "document-timestamp.pdf" : "embedded-timestamp.pdf");
                    s.Check(!string.Equals(Path.GetFullPath(s.InputPath), Path.GetFullPath(output),
                        StringComparison.OrdinalIgnoreCase), "Input and timestamp output must be different files.");
                    CPDFSignatureValidationResult validation = null;
                    CPDFDocument document = s.OpenDocument();
                    try
                    {
                        if (mode == "document")
                        {
                            CPDFSignatureCreateResult result = CPDFTimestampService.AddDocumentTimestamp(document,
                                s.InputPath, output, options, new CPDFSignatureOptions
                                {
                                    FieldName = field,
                                    Visible = false,
                                    DigestAlgorithm = CPDFSignatureDigest.SHA256,
                                    EstimatedContentsSize = 65536,
                                    VerifyAfterSign = true
                                });
                            Console.WriteLine("Document timestamp success: {0}; output: {1}; subfilter: {2}",
                                result.Success, result.OutputPath, result.SubFilter);
                            PrintMessages(result.Errors, result.Warnings);
                            s.Check(result.Success && File.Exists(output), "The document timestamp could not be created.");
                        }
                        else
                        {
                            var identity = s.Identity;
                            CPDFPadesResult result = new CPDFPadesSigner().Create(document, s.InputPath,
                                output, s.OutputPath("embedded-unused-lt.pdf"), s.OutputPath("embedded-unused-lta.pdf"),
                                new CPDFPadesCreateOptions
                                {
                                    Profile = CPDFPadesBaselineProfile.BaselineT,
                                    FieldName = field,
                                    Visible = false,
                                    PKCS12Path = identity.P12Path,
                                    Password = identity.Password,
                                    TSAUrl = options.TSAUrl,
                                    TSATimeoutSeconds = options.TimeoutSeconds,
                                    TSARetryCount = options.RetryCount,
                                    TSAProxyUrl = options.ProxyUrl,
                                    TrustedCertificatePath = s.Get("trust", identity.TrustPath),
                                    AutoCollectLtvValidationInfo = false,
                                    AutoCollectTimestampValidationInfo = false,
                                    CompleteChainViaAia = false,
                                    VerifyAfterSign = true,
                                    ValidationOptions = s.ValidationOptions(s.Flag("revocation"))
                                });
                            Console.WriteLine("Baseline T success: {0}; FinalPath: {1}", result.Success, result.FinalPath);
                            PrintMessages(result.Errors, result.Warnings);
                            validation = result.ValidationResult;
                            s.Check(result.Success && File.Exists(output), "The embedded signature timestamp could not be created.");
                        }
                    }
                    finally { document.Release(); }

                    CPDFDocument reopened = s.OpenDocument(output);
                    try
                    {
                        bool found = false;
                        foreach (CPDFSignature signature in reopened.GetSignatureList())
                        {
                            if (signature.FieldName != field) continue;
                            CPDFSignatureTimestampSource source = signature.GetTimestampSource();
                            Console.WriteLine("Field: {0}; timestamp source: {1}", signature.FieldName, source);
                            s.Check(source == (mode == "document" ? CPDFSignatureTimestampSource.Document :
                                CPDFSignatureTimestampSource.Embedded), "The expected timestamp source was not reported.");
                            found = true;
                        }
                        s.Check(found, "The output does not contain the expected timestamped field.");
                        if (validation == null)
                            validation = CPDFSignatureValidator.Validate(reopened, s.ValidationOptions(s.Flag("revocation")));
                    }
                    finally { reopened.Release(); }
                    s.Check(s.PrintValidation(validation, field), "The timestamped PDF failed the requested validation checks.");
                    bool timestampVerified = false;
                    bool timestampTrusted = false;
                    string timestampPrefix = mode == "document" ? "timestamp.document." : "timestamp.embedded.";
                    foreach (CPDFSignatureValidationReport report in validation.Reports)
                    {
                        if (report.FieldName != field) continue;
                        Console.WriteLine("Embedded timestamp reported: " + report.HasEmbeddedTimestamp());
                        CPDFValidationReportItem imprint = report.GetItem(timestampPrefix + "imprint.valid");
                        CPDFValidationReportItem tokenSignature = report.GetItem(timestampPrefix + "signature.valid");
                        CPDFValidationReportItem tsaChain = report.GetItem(timestampPrefix + "trust_chain.valid");
                        timestampVerified = imprint != null && imprint.Status == CPDFValidationStatus.Valid &&
                            tokenSignature != null && tokenSignature.Status == CPDFValidationStatus.Valid;
                        timestampTrusted = tsaChain != null && tsaChain.Status == CPDFValidationStatus.Valid;
                    }
                    s.Check(timestampVerified, "Timestamp imprint and token signature did not both validate.");
                    if (!timestampTrusted)
                        Console.WriteLine("WARNING: TSA certificate-chain trust has NOT been established.");
                    if (!string.IsNullOrEmpty(s.ValidationOptions().TrustedCertificatePath))
                        s.Check(timestampTrusted, "The supplied trust anchors did not establish TSA chain trust.");
                    Console.WriteLine("A timestamp source or overall Valid is not, on its own, proof of TSA chain trust.");
                }
                return 0;
            });
        }

        private static int ReadInteger(string value, string name, int minimum)
        {
            int result;
            if (!int.TryParse(value, out result) || result < minimum)
                throw new ArgumentException("--" + name + " must be an integer >= " + minimum + ".");
            return result;
        }

        private static bool ReadBoolean(string value, string name)
        {
            bool result;
            if (!bool.TryParse(value, out result))
                throw new ArgumentException("--" + name + " must be true or false.");
            return result;
        }

        private static void PrintMessages(IEnumerable<string> errors, IEnumerable<string> warnings)
        {
            foreach (string error in errors) Console.WriteLine("ERROR: " + error);
            foreach (string warning in warnings) Console.WriteLine("WARNING: " + warning);
        }
    }
}
