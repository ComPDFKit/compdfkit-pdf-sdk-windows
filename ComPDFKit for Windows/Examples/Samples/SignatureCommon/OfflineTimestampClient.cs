using ComPDFKit.DigitalSign;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace SignatureSamples
{
    // Offline timestamp exchange used by the samples. The SDK only produces the request JSON and
    // consumes the response JSON; this class plays the part of your TSA gateway.
    public static class OfflineTimestampClient
    {
        // Runs one request/response exchange and returns the token to give back to the SDK.
        // Both JSON documents are saved next to the sample output for inspection.
        public static byte[] GetToken(SignatureSample s, string tsaUrl, CPDFOfflineTimestampRequest request, string label)
        {
            s.Check(request != null, "The " + label + " timestamp request could not be created.");
            string requestJson = request.ToJson();
            File.WriteAllText(s.OutputPath(label + "-timestamp.request.json"), requestJson);
            Console.WriteLine("  {0} timestamp request {1}: imprint {2}", label, request.RequestId, request.MessageImprintHex);

            string responseJson = Exchange(tsaUrl, requestJson);
            File.WriteAllText(s.OutputPath(label + "-timestamp.response.json"), responseJson);

            CPDFOfflineTimestampResponse response = CPDFOfflineTimestampResponse.FromJson(responseJson);
            string error = response.CheckAgainst(request);
            s.Check(error == null, "Timestamp response rejected: " + error + " " + response.ErrorMessage);
            Console.WriteLine("  {0} timestamp token: {1} bytes", label, response.TimestampToken.Length);
            return response.TimestampToken;
        }

        // Gateway side: turns the request JSON into an RFC 3161 TimeStampReq, sends it over HTTP and
        // wraps the TimeStampResp in a response JSON. Replace Send for a TSA with its own protocol
        // (JSON envelope, account signature ...); the request/response JSON stay the same.
        public static string Exchange(string tsaUrl, string requestJson)
        {
            CPDFOfflineTimestampRequest request = CPDFOfflineTimestampRequest.FromJson(requestJson);
            try
            {
                byte[] timeStampResp = Send(tsaUrl, BuildTimeStampReq(request));
                return CPDFOfflineTimestampResponse.CreateGranted(request, timeStampResp).ToJson();
            }
            catch (Exception ex)
            {
                return CPDFOfflineTimestampResponse.CreateFailed(request, ex.Message).ToJson();
            }
        }

        private static byte[] Send(string tsaUrl, byte[] timeStampReq)
        {
            using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
            using (ByteArrayContent content = new ByteArrayContent(timeStampReq))
            {
                content.Headers.ContentType = new MediaTypeHeaderValue("application/timestamp-query");
                HttpResponseMessage response = client.PostAsync(tsaUrl, content).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            }
        }

        // RFC 3161 TimeStampReq (DER). The message imprint is used as is: it is already a digest.
        public static byte[] BuildTimeStampReq(CPDFOfflineTimestampRequest request)
        {
            string oid;
            switch ((request.HashAlgorithm ?? "SHA256").ToUpperInvariant())
            {
                case "SHA384": oid = "2.16.840.1.101.3.4.2.2"; break;
                case "SHA512": oid = "2.16.840.1.101.3.4.2.3"; break;
                default: oid = "2.16.840.1.101.3.4.2.1"; break;
            }
            byte[] nonce = new byte[8];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(nonce);
            nonce[0] &= 0x7F;
            if (nonce[0] == 0) nonce[0] = 1;
            byte[] algorithm = Der(0x30, Der(0x06, EncodeOid(oid)), new byte[] { 0x05, 0x00 });
            byte[] imprint = Der(0x30, algorithm, Der(0x04, request.MessageImprint));
            return Der(0x30, Der(0x02, new byte[] { 1 }), imprint, Der(0x02, nonce), Der(0x01, new byte[] { 0xFF }));
        }

        private static byte[] Der(byte tag, params byte[][] parts)
        {
            byte[] body = parts.SelectMany(p => p).ToArray();
            List<byte> output = new List<byte> { tag };
            if (body.Length < 0x80) output.Add((byte)body.Length);
            else
            {
                byte[] length = BitConverter.GetBytes(body.Length).Reverse().SkipWhile(b => b == 0).ToArray();
                output.Add((byte)(0x80 | length.Length));
                output.AddRange(length);
            }
            output.AddRange(body);
            return output.ToArray();
        }

        private static byte[] EncodeOid(string oid)
        {
            int[] arcs = oid.Split('.').Select(int.Parse).ToArray();
            List<byte> output = new List<byte> { (byte)(arcs[0] * 40 + arcs[1]) };
            foreach (int arc in arcs.Skip(2))
            {
                Stack<byte> stack = new Stack<byte>();
                int value = arc;
                stack.Push((byte)(value & 0x7F));
                while ((value >>= 7) > 0) stack.Push((byte)(0x80 | (value & 0x7F)));
                output.AddRange(stack);
            }
            return output.ToArray();
        }
    }
}
