using ComPDFKit.DigitalSign;
using ComPDFKit.Import;
using ComPDFKit.PDFAnnotation.Form;
using ComPDFKit.PDFDocument;
using SignatureSamples;
using System;
using System.IO;
using System.Linq;

namespace SignatureInvisibleTest
{
    internal static class Program
    {
        private const string Usage = @"Invisible PDF signature (local, no TSA).
Options: --pdf file --out directory --p12 identity.p12 --p12-password password
         --trust roots.pem --license license.xml --mode field|pades (default field)
The default identity is generated for DEMO ONLY. It is trusted by this run, not by the OS or Acrobat.";
        private static int Main(string[] args)
        {
            return SignatureSample.Run("SignatureInvisibleTest", args, Usage, s =>
            {
                SignatureIdentity identity = s.Identity;
                s.Check(identity.Certificate.NotBefore.ToUniversalTime() <= DateTime.UtcNow &&
                    identity.Certificate.NotAfter.ToUniversalTime() >= DateTime.UtcNow, "The certificate is not currently valid.");
                string signed = s.OutputPath("invisible-signed.pdf");
                string fieldName = "InvisibleSignature";
                if (s.Get("mode", "field").Equals("pades", StringComparison.OrdinalIgnoreCase))
                {
                    CPDFDocument doc = s.OpenDocument();
                    try
                    {
                        CPDFPadesResult result = new CPDFPadesSigner().Create(doc, s.InputPath, signed, null, null,
                            new CPDFPadesCreateOptions
                            {
                                FieldName = fieldName, PageIndex = 0, Visible = false,
                                Profile = CPDFPadesBaselineProfile.BaselineB,
                                PKCS12Path = identity.P12Path, Password = identity.Password,
                                AutoCollectLtvValidationInfo = false, CompleteChainViaAia = false, VerifyAfterSign = false
                            });
                        s.Check(result.Success, string.Join("; ", result.Errors));
                    }
                    finally { doc.Release(); }
                }
                else
                {
                    s.Check(s.Get("mode", "field").Equals("field", StringComparison.OrdinalIgnoreCase), "Use --mode field or pades.");
                    string unsigned = s.OutputPath("unsigned-field.pdf");
                    CPDFDocument doc = s.OpenDocument();
                    try
                    {
                        s.Check(doc.GetSignatureList().Count == 0, "The field demo requires an unsigned input: its intermediate save is a full rewrite.");
                        CPDFSignatureWidget field = doc.PageAtIndex(0).CreateWidget(C_WIDGET_TYPE.WIDGET_SIGNATUREFIELDS) as CPDFSignatureWidget;
                        s.Check(field != null, "Creating the signature field failed.");
                        field.SetFieldName(fieldName); field.SetRect(new CRect(0, 0, 0, 0));
                        // No UpdateAp: a zero-size widget needs no page appearance.
                        s.Check(doc.WriteToFilePath(unsigned), "Saving the unsigned field failed.");
                    }
                    finally { doc.Release(); }
                    doc = s.OpenDocument(unsigned);
                    try
                    {
                        CPDFSignatureWidget field = doc.PageAtIndex(0).GetAnnotations().OfType<CPDFSignatureWidget>()
                            .First(f => f.GetFieldName() == fieldName);
                        s.Check(doc.WriteSignatureToFilePath(field, signed, identity.P12Path, identity.Password, "Taipei", "Invisible signature demo",
                            CPDFSignaturePermissions.CPDFSignaturePermissionsForbidChange), "Writing the signature failed.");
                    }
                    finally { doc.Release(); }
                }
                // Reopen the exact output for verification; operation success is not a trust decision.
                CPDFSignatureValidationResult validation = CPDFSignatureValidator.Validate(signed, s.DocumentPassword, s.ValidationOptions());
                s.Check(s.PrintValidation(validation, fieldName), "Signature validation failed.");
                CPDFDocument reopened = s.OpenDocument(signed);
                try
                {
                    CPDFSignature signature = reopened.GetSignatureList().Single(i => i.FieldName == fieldName);
                    Console.WriteLine("Timestamp source: " + signature.GetTimestampSource());
                }
                finally { reopened.Release(); }
                Console.WriteLine("Saved " + signed + "; visible in the signatures panel, not drawn on the page.");
                return 0;
            });
        }
    }
}
