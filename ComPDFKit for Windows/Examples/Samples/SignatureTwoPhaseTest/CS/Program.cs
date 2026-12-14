using ComPDFKit.DigitalSign;
using ComPDFKit.PDFDocument;
using SignatureSamples;
using System;
using System.IO;
using System.Linq;

namespace SignatureTwoPhaseTest
{
    internal static class Program
    {
        private const string FieldName = "TwoPhaseSignature";
        private const string Usage = @"Two-phase signing: Prepare -> external signer -> Fill.
--mode roundtrip|prepare|fill (default roundtrip)
--hash-mode attributes|document (default attributes) --digest SHA256|SHA384|SHA512
--fill value|container (default value) --memory
--pdf input.pdf --password PDF-password --out transaction-directory --trust roots.pem
--p12 demo-or-signing.p12 --p12-password password
--signer-cert signer.der --chain issuer.der;root.der
--signature raw-signature.bin or --container complete-cms.der for externally produced payloads.
--tsa URL: embed a signature timestamp and add a two-phase document timestamp. The timestamps are
  exchanged as offline request/response JSON (saved in --out); only this sample's gateway code
  calls the RFC 3161 URL, never the SDK.
Keep transaction.json, session.txt, prepared.pdf and the returned digests together and unchanged.
Without --tsa no TSA is contacted. Default roundtrip uses a local demo RSA key, not a production external signer.";
        private static int Main(string[] args)
        {
            return SignatureSample.Run("SignatureTwoPhaseTest", args, Usage, s =>
            {
                string mode = s.Get("mode", "roundtrip").ToLowerInvariant();
                s.Check(mode == "roundtrip" || mode == "prepare" || mode == "fill", "Use --mode roundtrip, prepare or fill.");
                s.Check(s.Get("fill", "value") == "value" || s.Get("fill", "value") == "container", "Use --fill value or container.");
                SigningTransaction transaction = mode == "fill" ? SessionWorkflow.Load(s)
                    : SessionWorkflow.Prepare(s, s.InputPath, s.DocumentPassword, FieldName);
                if (mode == "prepare")
                {
                    Console.WriteLine("Prepare complete; invoke --mode fill with the same --out directory when signing finishes.");
                    return 0;
                }
                SessionWorkflow.Fill(s, transaction, s.DocumentPassword);
                string signedPath = s.OutputPath("signed.pdf");
                Console.WriteLine("Signed output: " + signedPath);

                PrintVriKey(s, signedPath, transaction.FieldName);

                if (s.Has("tsa"))
                {
                    string finalPath = AddDocumentTimestamp(s, signedPath, s.Require("tsa"));
                    CPDFSignatureValidationResult validation = CPDFSignatureValidator.Validate(
                        finalPath, s.DocumentPassword, s.ValidationOptions(s.Flag("revocation")));
                    s.Check(s.PrintValidation(validation), "The timestamped output did not pass the requested checks.");
                    CPDFSignatureValidationReport report = validation.Reports.FirstOrDefault(r => r.FieldName == transaction.FieldName);
                    Console.WriteLine("Embedded signature timestamp reported: " + (report != null && report.HasEmbeddedTimestamp()));
                    Console.WriteLine("Timestamped output: " + finalPath);
                }
                return 0;
            });
        }

        // Reads the complete /Contents of the new signature and derives its DSS/VRI key. With --memory
        // the document is opened from bytes, so the byte[] overload is used.
        private static void PrintVriKey(SignatureSample s, string signedPath, string fieldName)
        {
            bool memory = s.Flag("memory");
            byte[] pdfData = memory ? File.ReadAllBytes(signedPath) : null;
            CPDFDocument document = memory ? CPDFDocument.InitWithBytes(pdfData) : CPDFDocument.InitWithFilePath(signedPath);
            s.Check(document != null, "The signed PDF could not be reopened.");
            try
            {
                if (document.IsLocked)
                    s.Check(document.UnlockWithPassword(s.DocumentPassword), "The PDF password is wrong.");
                CPDFSignature signature = document.GetSignatureList().FirstOrDefault(item => item.FieldName == fieldName);
                s.Check(signature != null, "The signed field was not found.");
                string vriKey;
                if (memory)
                {
                    byte[] contents = signature.GetContents(pdfData);
                    s.Check(contents != null, "The signature /Contents could not be read.");
                    vriKey = CPDFLtvService.ComputeVriKey(contents);
                    Console.WriteLine("Signature /Contents: {0} bytes (read from memory)", contents.Length);
                }
                else
                {
                    vriKey = signature.GetVriKey(signedPath);
                }
                s.Check(!string.IsNullOrEmpty(vriKey), "The VRI key could not be computed.");
                Console.WriteLine("DSS/VRI key: " + vriKey);
            }
            finally { document.Release(); }
        }

        // Two-phase document timestamp (PAdES-B-LTA style): Prepare a /DocTimeStamp placeholder,
        // exchange the request/response JSON, then write the token. --memory uses the byte[] overloads.
        private static string AddDocumentTimestamp(SignatureSample s, string inputPath, string tsaUrl)
        {
            bool memory = s.Flag("memory");
            string preparedPath = s.OutputPath("timestamp-prepared.pdf");
            string outputPath = s.OutputPath("timestamped.pdf");
            CPDFExternalSignPrepareOptions options = new CPDFExternalSignPrepareOptions
            {
                FieldName = FieldName + "_DocTimeStamp",
                Kind = CPDFExternalSignKind.DocumentTimestamp
            };
            CPDFExternalSignPrepareResult prepared;
            CPDFDocument document = s.OpenDocument(inputPath, s.DocumentPassword);
            try
            {
                prepared = memory
                    ? CPDFExternalSignSession.Prepare(document, File.ReadAllBytes(inputPath), options)
                    : CPDFExternalSignSession.Prepare(document, inputPath, preparedPath, options);
            }
            finally { document.Release(); }
            s.Check(prepared.Success, "Document timestamp prepare failed: " + prepared.ErrorCode + " " + prepared.ErrorMessage);

            CPDFOfflineTimestampRequest request = CPDFOfflineTimestampRequest.ForDocumentTimestamp(prepared);
            byte[] token = OfflineTimestampClient.GetToken(s, tsaUrl, request, "document");

            CPDFExternalSignFillResult filled;
            if (memory)
            {
                filled = CPDFExternalSignSession.FillWithTimestampToken(prepared.Session, prepared.PreparedData, token);
                if (filled.Success) File.WriteAllBytes(outputPath, filled.OutputData);
            }
            else
            {
                filled = CPDFExternalSignSession.FillWithTimestampToken(prepared.Session, preparedPath, outputPath, token);
            }
            s.Check(filled.Success, "Document timestamp fill failed: " + filled.ErrorCode + " " + filled.ErrorMessage);
            return outputPath;
        }
    }
}
