using ComPDFKit.DigitalSign;
using ComPDFKit.Import;
using ComPDFKit.PDFDocument;
using SignatureSamples;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;

namespace SignatureContainerTest
{
    internal static class Program
    {
        private const string FieldName = "ExternalContainerSignature";
        private const string Usage = @"Complete detached CMS container signature (SHA-256).
Options: --mode local|http (default local) --pdf file --out directory --visible
         --p12 identity.p12 --p12-password password --trust roots.pem --license license.xml
         --password pdf-password --endpoint https://your-service.example/cms
HTTP requires --mode http and an explicit --endpoint. Optional auth: SAMPLE_CONTAINER_BEARER_TOKEN.
Local mode creates a DEMO ONLY self-signed identity unless --p12 is supplied. No service is started.";

        private static int Main(string[] args)
        {
            return SignatureSample.Run("SignatureContainerTest", args, Usage, s =>
            {
                string mode = s.Get("mode", "local");
                bool http = string.Equals(mode, "http", StringComparison.OrdinalIgnoreCase);
                s.Check(http || string.Equals(mode, "local", StringComparison.OrdinalIgnoreCase),
                    "Use --mode local or http.");
                s.Check(http || !s.Has("endpoint"), "Use --mode http with --endpoint; local mode never contacts a service.");

                CPDFSignatureContainerProvider provider;
                if (http)
                {
                    // Do not initialize the demo identity or trust its root for an unrelated service.
                    provider = new HttpContainerProvider(s.Require("endpoint"),
                        Environment.GetEnvironmentVariable("SAMPLE_CONTAINER_BEARER_TOKEN"));
                }
                else
                {
                    // Identity initialization may call the SDK: do it before entering its callback.
                    SignatureIdentity identity = s.Identity;
                    provider = new LocalContainerProvider(identity);
                    Console.WriteLine("Local CMS callback: demonstration only, not a production HSM integration.");
                }

                CPDFSignatureValidationOptions validationOptions = s.ValidationOptions();
                validationOptions.CheckIntegrity = true;
                if (http && string.IsNullOrWhiteSpace(validationOptions.TrustedCertificatePath))
                    Console.WriteLine("WARNING: no --trust supplied. Integrity can be checked, but service certificate trust is NOT established.");

                bool visible = s.Flag("visible");
                CPDFSignatureOptions options = new CPDFSignatureOptions
                {
                    FieldName = FieldName,
                    Visible = visible,
                    PageIndex = visible ? 0 : -1,
                    Rect = visible ? new CRect(72, 72, 300, 144) : new CRect(0, 0, 0, 0),
                    DigestAlgorithm = CPDFSignatureDigest.SHA256,
                    EstimatedContentsSize = 65536,
                    VerifyAfterSign = false,
                    Appearance = new CPDFSignatureAppearanceOptions
                    {
                        Type = CPDFSignatureAppearanceType.Text,
                        Text = "External CMS container signature"
                    }
                };
                string output = s.OutputPath("signed.pdf");
                s.Check(!string.Equals(Path.GetFullPath(s.InputPath), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase),
                    "The input and output PDF paths must differ.");
                CPDFDocument document = s.OpenDocument(s.InputPath);
                try
                {
                    // The document is opened from this exact source path, not an intermediate PDF.
                    CPDFSignatureCreateResult result = CPDFExternalSignatureSigner.SignWithContainer(
                        document, s.InputPath, output, options, provider);
                    Console.WriteLine("Creation success=" + result.Success);
                    foreach (string error in result.Errors) Console.WriteLine("ERROR: " + error);
                    foreach (string warning in result.Warnings) Console.WriteLine("WARNING: " + warning);
                    s.Check(result.Success, "External container signing failed; inspect the errors above.");
                }
                finally { document.Release(); }

                // Independently reopen the published PDF; creation success is not integrity or trust.
                CPDFSignatureValidationResult validation = CPDFSignatureValidator.Validate(
                    output, s.DocumentPassword, validationOptions);
                bool valid = s.PrintValidation(validation, FieldName);
                bool integrity = validation != null && validation.Reports.Any(report =>
                    report.FieldName == FieldName && report.Items.Any(item =>
                        item.Code == "integrity.valid" && item.Status == CPDFValidationStatus.Valid));
                s.Check(valid && integrity, "Published signature validation or document integrity failed.");
                Console.WriteLine("Saved " + output);
                Console.WriteLine("Ordinary detached CMS/PKCS#7, not an LT/LTA signature. Integrity does not establish certificate trust.");
                return 0;
            });
        }

        private static bool IsSha256Request(CPDFSignatureContainerRequest request)
        {
            return request != null && request.DigestAlgorithm == CPDFSignatureDigest.SHA256 &&
                request.DocumentDigest != null && request.DocumentDigest.Length == 32;
        }

        private sealed class LocalContainerProvider : CPDFSignatureContainerProvider
        {
            private readonly SignatureIdentity identity;
            public LocalContainerProvider(SignatureIdentity identity) { this.identity = identity; }

            public override CPDFSignatureContainerResult SignContainer(CPDFSignatureContainerRequest request)
            {
                if (!IsSha256Request(request))
                    return CPDFSignatureContainerResult.FromError("container.digest.invalid", "Expected a 32-byte SHA-256 document digest.");
                try
                {
                    // No SDK calls here. BuildContainer signs the supplied digest without hashing it again
                    // and wraps the signature and certificate in a complete detached DER CMS container.
                    return CPDFSignatureContainerResult.FromContainer(identity.BuildContainer(request.DocumentDigest));
                }
                catch (Exception)
                {
                    return CPDFSignatureContainerResult.FromError("container.local.failed", "The local demonstration CMS builder failed.");
                }
            }
        }

        private sealed class HttpContainerProvider : CPDFSignatureContainerProvider
        {
            private const int MaxResponseBytes = 1024 * 1024;
            private readonly Uri endpoint;
            private readonly string bearerToken;

            public HttpContainerProvider(string endpoint, string bearerToken)
            {
                Uri uri;
                if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri) ||
                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                    !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
                    throw new ArgumentException("--endpoint must be an absolute HTTP(S) URL without user information or a fragment.");
                if (!string.IsNullOrEmpty(bearerToken) && uri.Scheme != Uri.UriSchemeHttps)
                    throw new ArgumentException("Bearer authentication requires an HTTPS endpoint.");
                this.endpoint = uri;
                this.bearerToken = bearerToken;
            }

            public override CPDFSignatureContainerResult SignContainer(CPDFSignatureContainerRequest request)
            {
                if (!IsSha256Request(request))
                    return CPDFSignatureContainerResult.FromError("container.digest.invalid", "Expected a 32-byte SHA-256 document digest.");
                try
                {
                    using (HttpClientHandler handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
                    using (HttpClient client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) })
                    using (CancellationTokenSource deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                    using (HttpRequestMessage message = new HttpRequestMessage(HttpMethod.Post, endpoint))
                    {
                        message.Content = new ByteArrayContent(request.DocumentDigest);
                        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/pkcs7-signature"));
                        message.Headers.Add("X-Signature-Digest-Algorithm", "SHA256");
                        if (!string.IsNullOrEmpty(bearerToken))
                            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

                        using (HttpResponseMessage response = client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token).GetAwaiter().GetResult())
                        {
                            if (response.StatusCode != HttpStatusCode.OK)
                                return CPDFSignatureContainerResult.FromError("service.http.failed", "Container service returned HTTP " + (int)response.StatusCode + ".");
                            if (response.Content.Headers.ContentLength > MaxResponseBytes)
                                return CPDFSignatureContainerResult.FromError("service.response.too_large", "Container response exceeded 1 MiB.");
                            using (Stream input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                            using (MemoryStream output = new MemoryStream())
                            {
                                byte[] buffer = new byte[4096];
                                int count;
                                // The same deadline covers headers AND the streaming response body.
                                while ((count = input.ReadAsync(buffer, 0, buffer.Length, deadline.Token).GetAwaiter().GetResult()) != 0)
                                {
                                    if (count > MaxResponseBytes - output.Length)
                                        return CPDFSignatureContainerResult.FromError("service.response.too_large", "Container response exceeded 1 MiB.");
                                    output.Write(buffer, 0, count);
                                }
                                byte[] container = output.ToArray();
                                if (container.Length == 0 || container[0] != 0x30)
                                    return CPDFSignatureContainerResult.FromError("service.response.invalid", "Expected binary DER CMS, not Base64, PEM or JSON.");
                                // The SDK's independent validator checks the actual CMS and PDF integrity.
                                return CPDFSignatureContainerResult.FromContainer(container);
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    return CPDFSignatureContainerResult.FromError("service.timeout", "Container request exceeded the 20-second deadline.");
                }
                catch (Exception)
                {
                    // Do not include exception details, URLs, credentials or response bodies in logs.
                    return CPDFSignatureContainerResult.FromError("service.request.failed", "Container HTTP request failed; check endpoint, authentication and TLS configuration.");
                }
            }
        }
    }
}
