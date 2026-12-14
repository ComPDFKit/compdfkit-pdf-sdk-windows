using ComPDFKit.DigitalSign;
using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.Serialization.Json;

namespace SignatureSamples
{
    // Public certificate material and transaction metadata only. Never store a PDF password or private key here.
    public sealed class SigningTransaction
    {
        public string FieldName { get; set; }
        public string DigestAlgorithm { get; set; }
        public string HashMode { get; set; }
        public string PreparedSha256 { get; set; }
        public long ContentsOffset { get; set; }
        public int ContentsSize { get; set; }
        public List<string> ChainBase64 { get; set; } = new List<string>();
    }

    public static class SessionWorkflow
    {
        // DataContractJsonSerializer is available on both .NET Framework and .NET.
        private static void WriteTransaction(string path, SigningTransaction transaction)
        {
            using (FileStream stream = File.Create(path))
                new DataContractJsonSerializer(typeof(SigningTransaction)).WriteObject(stream, transaction);
        }

        private static SigningTransaction ReadTransaction(string path)
        {
            using (FileStream stream = File.OpenRead(path))
                return (SigningTransaction)new DataContractJsonSerializer(typeof(SigningTransaction)).ReadObject(stream);
        }

        public static SigningTransaction Prepare(SignatureSample s, string input, string password, string fieldName)
        {
            string mode = s.Get("hash-mode", "attributes").ToLowerInvariant();
            s.Check(mode == "attributes" || mode == "document", "--hash-mode must be attributes or document.");
            CPDFSignatureDigest algorithm;
            s.Check(Enum.TryParse(s.Get("digest", "SHA256"), true, out algorithm) && algorithm != CPDFSignatureDigest.SM3,
                "Use --digest SHA256, SHA384 or SHA512.");
            byte[] signer = s.Has("signer-cert") ? File.ReadAllBytes(s.Require("signer-cert")) : s.Identity.Certificate.RawData;
            SigningTransaction transaction = new SigningTransaction { FieldName = fieldName, HashMode = mode };
            CPDFExternalSignPrepareOptions options = new CPDFExternalSignPrepareOptions
            {
                FieldName = fieldName, PageIndex = 0,
                HashMode = mode == "attributes" ? CPDFExternalSignHashMode.SignedAttributes : CPDFExternalSignHashMode.DocumentDigest,
                DigestAlgorithm = algorithm, EstimatedContentsSize = 65536, SignerCertificateDer = signer,
                SigningTime = DateTime.UtcNow
            };
            foreach (string file in (s.Get("chain", "")).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                byte[] der = File.ReadAllBytes(file);
                options.CertificateChainDer.Add(der); transaction.ChainBase64.Add(Convert.ToBase64String(der));
            }
            CPDFDocument document = s.OpenDocument(input, password);
            CPDFExternalSignPrepareResult result;
            try
            {
                result = s.Flag("memory")
                    ? CPDFExternalSignSession.Prepare(document, File.ReadAllBytes(input), options)
                    : CPDFExternalSignSession.Prepare(document, input, s.OutputPath("prepared.pdf"), options);
            }
            finally { document.Release(); }
            s.Check(result.Success, result.ErrorCode + ": " + result.ErrorMessage);
            if (s.Flag("memory")) File.WriteAllBytes(s.OutputPath("prepared.pdf"), result.PreparedData);
            s.Check(CPDFExternalSignSession.SaveSession(s.OutputPath("session.txt"), result.Session), "Saving the session failed.");
            File.WriteAllBytes(s.OutputPath("hash-to-sign.bin"), result.HashToSign);
            File.WriteAllBytes(s.OutputPath("document-digest.bin"), result.DocumentDigest);
            File.WriteAllBytes(s.OutputPath("signed-attributes.der"), result.SignedAttributesDer);
            File.WriteAllBytes(s.OutputPath("signer.der"), signer);
            transaction.DigestAlgorithm = result.DigestAlgorithm;
            transaction.ContentsOffset = result.ContentsOffset; transaction.ContentsSize = result.ContentsSize;
            transaction.PreparedSha256 = HashFile(s.OutputPath("prepared.pdf"));
            WriteTransaction(s.OutputPath("transaction.json"), transaction);
            Console.WriteLine("PREPARED: " + result.FieldName + "; hash=" + result.DigestAlgorithm + "; mode=" + mode);
            Console.WriteLine("Send hash-to-sign.bin to the raw signer; do not hash it again or modify prepared.pdf.");
            return transaction;
        }

        public static SigningTransaction Load(SignatureSample s)
        {
            SigningTransaction value = ReadTransaction(s.OutputPath("transaction.json"));
            s.Check(value != null && value.PreparedSha256 == HashFile(s.OutputPath("prepared.pdf")), "Prepared bytes changed or the transaction files do not match.");
            return value;
        }

        public static CPDFExternalSignFillResult Fill(SignatureSample s, SigningTransaction transaction, string password)
        {
            string session = CPDFExternalSignSession.LoadSession(s.OutputPath("session.txt"));
            s.Check(!string.IsNullOrEmpty(session), "The signing session could not be loaded.");
            CPDFExternalSignFillOptions options = new CPDFExternalSignFillOptions
            {
                SignerCertificateDer = File.ReadAllBytes(s.OutputPath("signer.der")),
                DocumentPassword = password, VerifyMessageDigest = true
            };
            foreach (string der in transaction.ChainBase64) options.CertificateChainDer.Add(Convert.FromBase64String(der));
            bool container = s.Get("fill", "value").Equals("container", StringComparison.OrdinalIgnoreCase);
            byte[] payload;
            if (container)
            {
                s.Check(transaction.HashMode == "document", "Complete CMS filling requires --hash-mode document at Prepare.");
                s.Check(transaction.DigestAlgorithm == "SHA256" || s.Has("container"), "The local CMS demo only supports SHA256; provide --container for another algorithm.");
                payload = s.Has("container") ? File.ReadAllBytes(s.Require("container")) : s.Identity.BuildContainer(File.ReadAllBytes(s.OutputPath("document-digest.bin")));
            }
            else
            {
                if (s.Has("signature")) payload = File.ReadAllBytes(s.Require("signature"));
                else
                {
                    HashAlgorithmName hash = new HashAlgorithmName(transaction.DigestAlgorithm);
                    payload = s.Identity.PrivateKey.SignHash(File.ReadAllBytes(s.OutputPath("hash-to-sign.bin")), hash, RSASignaturePadding.Pkcs1);
                    Console.WriteLine("DEMO ONLY: local RSA.SignHash stands in for the external service.");
                }
            }
            if (s.Has("tsa"))
            {
                // Optional embedded signature timestamp (PAdES-B-T), obtained through the offline
                // request/response JSON exchange. The SDK itself never contacts the TSA.
                string tsaUrl = s.Require("tsa");
                if (container)
                {
                    // Complete CMS container: timestamp the signature value of its first SignerInfo,
                    // then let the SDK add the token as unsigned attribute signatureTimeStampToken.
                    byte[] imprint = CPDFExternalSignSession.GetContainerTimestampImprint(payload, CPDFSignatureDigest.SHA256);
                    CPDFOfflineTimestampRequest request = CPDFOfflineTimestampRequest.ForContainer(payload, CPDFSignatureDigest.SHA256);
                    s.Check(imprint != null && request != null && imprint.SequenceEqual(request.MessageImprint),
                        "The container timestamp imprint could not be computed.");
                    byte[] token = OfflineTimestampClient.GetToken(s, tsaUrl, request, "signature");
                    string attachError;
                    byte[] timestamped = CPDFExternalSignSession.AttachSignatureTimestamp(payload, token, out attachError);
                    s.Check(timestamped != null, "Attaching the signature timestamp failed: " + attachError);
                    Console.WriteLine("  Container with timestamp: {0} -> {1} bytes", payload.Length, timestamped.Length);
                    payload = timestamped;
                }
                else
                {
                    // Raw signature value: the imprint is the digest of that value (RFC 3161 appendix A).
                    byte[] imprint = CPDFExternalSignSession.GetSignatureTimestampImprint(payload, CPDFSignatureDigest.SHA256);
                    s.Check(imprint != null, "The signature timestamp imprint could not be computed.");
                    CPDFOfflineTimestampRequest request = CPDFOfflineTimestampRequest.Create(
                        CPDFOfflineTimestampType.SignatureTimestamp, imprint, CPDFSignatureDigest.SHA256);
                    options.SignatureTimestampToken = OfflineTimestampClient.GetToken(s, tsaUrl, request, "signature");
                }
            }
            File.WriteAllBytes(s.OutputPath("signature-payload.bin"), payload);
            options.ValidationOptions = s.ValidationOptions(s.Flag("revocation"));
            CPDFExternalSignFillResult result;
            if (s.Flag("memory"))
            {
                byte[] prepared = File.ReadAllBytes(s.OutputPath("prepared.pdf"));
                result = container ? CPDFExternalSignSession.FillWithContainer(session, prepared, payload, options)
                    : CPDFExternalSignSession.FillWithSignatureValue(session, prepared, payload, options);
                if (result.Success) File.WriteAllBytes(s.OutputPath("signed.pdf"), result.OutputData);
            }
            else result = container
                ? CPDFExternalSignSession.FillWithContainer(session, s.OutputPath("prepared.pdf"), s.OutputPath("signed.pdf"), payload, options)
                : CPDFExternalSignSession.FillWithSignatureValue(session, s.OutputPath("prepared.pdf"), s.OutputPath("signed.pdf"), payload, options);
            s.Check(result.Success, result.ErrorCode + ": " + result.ErrorMessage);
            s.Check(s.PrintValidation(result.ValidationResult, transaction.FieldName), "The filled signature did not pass the requested checks.");
            return result;
        }

        public static byte[] ReadSignatureContents(string path, SigningTransaction transaction)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int start = checked((int)transaction.ContentsOffset);
            Func<int, byte> at = i => Convert.ToByte(System.Text.Encoding.ASCII.GetString(bytes, checked(start + 2 * i), 2), 16);
            if (at(0) != 0x30) throw new InvalidDataException("The filled /Contents is not a DER container.");
            int head = 2, size = at(1);
            if ((size & 128) != 0)
            {
                int count = size & 127; size = 0;
                if (count == 0 || count > 4) throw new InvalidDataException("Invalid DER length.");
                for (int i = 0; i < count; i++) size = checked((size << 8) | at(2 + i));
                head += count;
            }
            int total = checked(head + size);
            if (total > transaction.ContentsSize) throw new InvalidDataException("The container exceeds the reserved capacity.");
            return Enumerable.Range(0, total).Select(at).ToArray();
        }
        private static string HashFile(string path)
        {
            using (SHA256 sha = SHA256.Create()) using (FileStream file = File.OpenRead(path))
                return Convert.ToBase64String(sha.ComputeHash(file));
        }
    }
}
