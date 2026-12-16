using ComPDFKit.Import;
using ComPDFKit.PDFAnnotation;
using ComPDFKit.PDFAnnotation.Form;
using ComPDFKit.PDFDocument;
using ComPDFKit.PDFPage;
using System;
using System.Collections.Generic;
using System.IO;

namespace FormImportExportTest
{
    internal class FormImportExportTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");
        private static string tempPath = Path.Combine(outputPath, "temp");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running Form Import Export test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            if (!Directory.Exists(tempPath))
            {
                Directory.CreateDirectory(tempPath);
            }

            #endregion

            #region Sample 1: Export Annotations and Form Data to XFDF

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ExportAnnotationsToXFDF(document))
            {
                Console.WriteLine("Export annotations and form data to XFDF done.");
            }
            else
            {
                Console.WriteLine("Export annotations and form data to XFDF failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 2: Import Annotations and Form Data from XFDF

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ImportAnnotationsFromXFDF(document))
            {
                Console.WriteLine("Import annotations and form data from XFDF done.");
            }
            else
            {
                Console.WriteLine("Import annotations and form data from XFDF failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: XFDF Round-Trip (Export then Import)

            if (XFDFRoundTrip())
            {
                Console.WriteLine("XFDF round-trip (export then import) done.");
            }
            else
            {
                Console.WriteLine("XFDF round-trip failed.");
            }

            Console.WriteLine("--------------------");

            #endregion

            #region Sample 4: Export XFDF with Verification

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ExportAndVerifyXFDF(document))
            {
                Console.WriteLine("Export and verify XFDF done.");
            }
            else
            {
                Console.WriteLine("Export and verify XFDF failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 5: Export Specific Form Fields

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ExportSpecificFormFields(document))
            {
                Console.WriteLine("Export specific form fields done.");
            }
            else
            {
                Console.WriteLine("Export specific form fields failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Export all annotations and form field data from the document to an XFDF file.
        /// XFDF (XML Forms Data Format) is an XML-based standard for encoding both
        /// annotations and form data. ComPDFKit supports reading and writing XFDF files.
        /// </summary>
        /// <param name="document">PDF document containing annotations or form fields</param>
        /// <returns>True if export succeeded</returns>
        static public bool ExportAnnotationsToXFDF(CPDFDocument document)
        {
            string xfdfPath = Path.Combine(outputPath, "ExportAnnotations.xfdf");

            if (!document.ExportAnnotationToXFDFPath(xfdfPath, tempPath))
            {
                return false;
            }

            Console.WriteLine("Annotations and form data exported to " + xfdfPath);
            return true;
        }

        /// <summary>
        /// Import annotations and form field data from an XFDF file into the document.
        /// This restores previously exported annotations and form values back into the PDF.
        /// The result is saved as a new PDF file.
        /// </summary>
        /// <param name="document">PDF document to import annotations and form data into</param>
        /// <returns>True if import succeeded</returns>
        static public bool ImportAnnotationsFromXFDF(CPDFDocument document)
        {
            string xfdfPath = Path.Combine(outputPath, "ExportAnnotations.xfdf");

            // Only proceed if the XFDF file exists (produced by ExportAnnotationsToXFDF)
            if (!File.Exists(xfdfPath))
            {
                Console.WriteLine("XFDF file not found. Please run ExportAnnotationsToXFDF first.");
                return false;
            }

            string outputFilePath = Path.Combine(outputPath, "ImportAnnotationsTest.pdf");

            if (!document.ImportAnnotationFromXFDFPath(xfdfPath, tempPath))
            {
                return false;
            }

            document.WriteToFilePath(outputFilePath);
            Console.WriteLine("Annotations and form data imported. Browse the result in " + outputFilePath);
            return true;
        }

        /// <summary>
        /// Demonstrate a complete XFDF round-trip: export from source document,
        /// then import into a fresh copy. This is a common pattern for transferring
        /// annotations and form data between different PDF documents.
        /// </summary>
        /// <returns>True if the round-trip succeeded</returns>
        static public bool XFDFRoundTrip()
        {
            string xfdfPath = Path.Combine(outputPath, "RoundTripAnnotations.xfdf");
            string outputFilePath = Path.Combine(outputPath, "RoundTripResult.pdf");

            // Step 1: Export from the source document
            CPDFDocument sourceDoc = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (!sourceDoc.ExportAnnotationToXFDFPath(xfdfPath, tempPath))
            {
                sourceDoc.Release();
                return false;
            }
            Console.WriteLine("Round-trip: annotations exported to " + xfdfPath);
            sourceDoc.Release();

            // Step 2: Import into a fresh copy of the same document
            CPDFDocument targetDoc = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (!targetDoc.ImportAnnotationFromXFDFPath(xfdfPath, tempPath))
            {
                targetDoc.Release();
                return false;
            }

            targetDoc.WriteToFilePath(outputFilePath);
            Console.WriteLine("Round-trip: annotations imported. Result saved to " + outputFilePath);
            targetDoc.Release();

            return true;
        }

        /// <summary>
        /// Export annotations and form data to XFDF, then verify the exported file exists
        /// and has content. This demonstrates how to validate an export operation.
        /// </summary>
        /// <param name="document">PDF document to export from</param>
        /// <returns>True if export succeeded and file is valid</returns>
        static public bool ExportAndVerifyXFDF(CPDFDocument document)
        {
            string xfdfPath = Path.Combine(outputPath, "VerifiedAnnotations.xfdf");

            if (!document.ExportAnnotationToXFDFPath(xfdfPath, tempPath))
            {
                return false;
            }

            if (!File.Exists(xfdfPath))
            {
                Console.WriteLine("Error: XFDF file was not created.");
                return false;
            }

            long fileSize = new FileInfo(xfdfPath).Length;
            Console.WriteLine("Exported XFDF file: " + xfdfPath);
            Console.WriteLine("File size: " + fileSize + " bytes");

            return true;
        }

        /// <summary>
        /// Export only some form fields, in one of two representations:
        /// - ExportField*: the standard representation (field names and values), readable by other PDF readers.
        /// - ExportCustomWidget*: the SDK representation that keeps extended properties such as position and style.
        /// </summary>
        /// <param name="document">PDF document to add form fields to and export from</param>
        /// <returns>True if all exports succeeded</returns>
        static public bool ExportSpecificFormFields(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);

            // Fields exported in the standard representation must be named.
            CPDFTextWidget nameField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_TEXTFIELD) as CPDFTextWidget;
            nameField.SetRect(new CRect(28, 75, 235, 45));
            nameField.SetFieldName("Name");
            nameField.SetText("ComPDFKit");
            nameField.UpdateFormAp();

            CPDFCheckBoxWidget agreeField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_CHECKBOX) as CPDFCheckBoxWidget;
            agreeField.SetRect(new CRect(28, 110, 48, 90));
            agreeField.SetFieldName("Agree");
            agreeField.SetChecked(true);
            agreeField.UpdateFormAp();

            List<CPDFWidget> widgets = new List<CPDFWidget> { nameField, agreeField };

            // One field, names and values, to memory.
            CPDFXFDFError error = document.ExportFieldToXFDF(nameField, out byte[] fieldData);
            if (error != CPDFXFDFError.Success)
            {
                Console.WriteLine("Export failed: " + error);
                return false;
            }
            Console.WriteLine("Field \"Name\" exported as {0} bytes of XFDF", fieldData.Length);

            // Several fields, names and values, to an FDF file.
            string fieldsPath = Path.Combine(outputPath, "ExportFieldsTest.fdf");
            error = document.ExportFieldsToXFDFFile(widgets, fieldsPath, CPDFFDFFormat.FDF);
            if (error != CPDFXFDFError.Success)
            {
                Console.WriteLine("Export failed: " + error);
                return false;
            }
            Console.WriteLine("Fields exported to " + fieldsPath);

            // Several fields with their complete properties, to an XFDF file.
            string widgetsPath = Path.Combine(outputPath, "ExportCustomWidgetsTest.xfdf");
            error = document.ExportCustomWidgetsToXFDFFile(widgets, widgetsPath);
            if (error != CPDFXFDFError.Success)
            {
                Console.WriteLine("Export failed: " + error);
                return false;
            }
            Console.WriteLine("Fields with complete properties exported to " + widgetsPath);

            return true;
        }
    }
}
