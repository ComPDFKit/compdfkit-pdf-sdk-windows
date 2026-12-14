using ComPDFKit.DigitalSign;
using ComPDFKit.PDFDocument;
using SignatureSamples;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SignatureEncryptedExternalTest
{
    internal static class Program
    {
        private const string Usage = @"Encrypted PDF external signature and DSS/VRI incremental update.
Default: create an AES-256 demo PDF, prepare/fill a signature, add the signer certificate to DSS,
verify that the password and original signed prefix are preserved. No TSA/revocation network calls.
--pdf existing-encrypted.pdf --password PDF-password --out directory
--p12 identity.p12 --p12-password password --trust roots.pem --memory
--crl response.crl --ocsp response.der (caller-supplied DER evidence)
--tsa URL explicitly tries an encrypted document timestamp. The native DocTimeStamp limitation may
make it unverifiable; in that case the sample reports it and exits 2, not a successful LTA claim.";
        private static int Main(string[] args)
        {
            return SignatureSample.Run("SignatureEncryptedExternalTest", args, Usage, s =>
            {
                string password = s.DocumentPassword, source = s.InputPath;
                if (!s.Has("pdf"))
                {
                    password = password ?? "sample-open-pw";
                    source = s.OutputPath("encrypted-source.pdf");
                    CPDFDocument plain = s.OpenDocument();
                    try
                    {
                        plain.Encrypt(password, "sample-owner-pw", new CPDFPermissionsInfo(), CPDFDocumentEncryptionLevel.CPDFDocumentEncryptionLevelAES256);
                        s.Check(plain.WriteToFilePath(source), "Creating the encrypted source failed.");
                    }
                    finally { plain.Release(); }
                }
                CPDFDocument input = CPDFDocument.InitWithFilePath(source);
                s.Check(input != null, "Could not open the encrypted source.");
                try { s.Check(input.IsEncrypted && input.IsLocked, "Use an encrypted PDF that requires its open password."); }
                finally { input.Release(); }

                SigningTransaction transaction = SessionWorkflow.Prepare(s, source, password, "EncryptedExternalSignature");
                SessionWorkflow.Fill(s, transaction, password);
                string signedPath = s.OutputPath("signed.pdf");
                byte[] signedBytes = File.ReadAllBytes(signedPath);
                CPDFLtvValidationInfo info = new CPDFLtvValidationInfo
                {
                    SignatureContentsDer = SessionWorkflow.ReadSignatureContents(signedPath, transaction)
                };
                info.CertificatesDer.Add(File.ReadAllBytes(s.OutputPath("signer.der")));
                foreach (string der in transaction.ChainBase64) info.CertificatesDer.Add(Convert.FromBase64String(der));
                if (s.Has("crl")) info.CrlsDer.Add(File.ReadAllBytes(s.Require("crl")));
                if (s.Has("ocsp")) info.OcspResponsesDer.Add(File.ReadAllBytes(s.Require("ocsp")));
                string dssPath = s.OutputPath("with-dss.pdf");
                CPDFLtvService service = new CPDFLtvService();
                CPDFLtvAddResult added = service.AddDss(signedPath, password, dssPath, new List<CPDFLtvValidationInfo> { info });
                s.Check(added.Success, string.Join("; ", added.Errors));
                byte[] dssBytes = File.ReadAllBytes(dssPath);
                s.Check(dssBytes.Length > signedBytes.Length && dssBytes.Take(signedBytes.Length).SequenceEqual(signedBytes), "DSS must be an incremental update.");
                s.Check(signedBytes.SequenceEqual(File.ReadAllBytes(signedPath)), "The original signed file changed.");
                CPDFDocument check = CPDFDocument.InitWithFilePath(dssPath);
                s.Check(check != null, "Could not reopen the DSS output.");
                try
                {
                    s.Check(check.IsLocked && check.UnlockWithPassword(password), "The output did not preserve password encryption.");
                    CPDFLtvReadinessResult readiness = service.AssessReadiness(check);
                    Console.WriteLine("DSS/VRI readiness: " + readiness.LtvReady);
                    foreach (string missing in readiness.MissingMaterials) Console.WriteLine("Missing: " + missing);
                    Console.WriteLine("Presence alone is not an LT verdict; the default adds no OCSP/CRL.");
                }
                finally { check.Release(); }
                s.Check(s.PrintValidation(CPDFSignatureValidator.Validate(dssPath, password, s.ValidationOptions()), transaction.FieldName), "The signature after DSS update is not sound.");
                if (!s.Has("tsa")) { Console.WriteLine("SKIPPED document timestamp: no --tsa configured. No LTA claim is made."); return 0; }

                string timestampPath = s.OutputPath("timestamped.pdf");
                check = s.OpenDocument(dssPath, password);
                CPDFSignatureCreateResult timestamp;
                try
                {
                    timestamp = CPDFTimestampService.AddDocumentTimestamp(check, dssPath, timestampPath,
                        new CPDFTimestampOptions { TSAUrl = s.Require("tsa"), TimeoutSeconds = 20 },
                        new CPDFSignatureOptions { FieldName = "EncryptedDocumentTimestamp", Visible = false, PageIndex = 0, VerifyAfterSign = false, EstimatedContentsSize = 65536 });
                }
                finally { check.Release(); }
                s.Check(timestamp.Success, string.Join("; ", timestamp.Errors));
                CPDFSignatureValidationResult final = CPDFSignatureValidator.Validate(timestampPath, password, s.ValidationOptions());
                s.PrintValidation(final);
                CPDFSignatureValidationReport timestampReport = final.Reports.FirstOrDefault(r => r.FieldName == "EncryptedDocumentTimestamp");
                bool imprintValid = timestampReport != null && timestampReport.HasItem("timestamp.document.imprint.valid") &&
                    timestampReport.GetItem("timestamp.document.imprint.valid").Status == CPDFValidationStatus.Valid;
                if (!imprintValid)
                {
                    Console.WriteLine("INCONCLUSIVE: encrypted /DocTimeStamp /Contents may be incorrectly encrypted by this native build. Creation is not successful LTA validation.");
                    return 2;
                }
                Console.WriteLine("Document timestamp imprint passed; inspect all trust/revocation/profile items before claiming LTA.");
                return 0;
            });
        }
    }
}
