using ComPDFKit.PDFDocument;
using System;
using System.IO;

namespace PDFATest
{
    internal class PDFATest
    {
        private static string outputPath =Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        {
            #region Perparation work

            Console.WriteLine("Running PDFA test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }
            #endregion

            #region PDF/A-1a

            // Re-save a tagged document that already conforms to PDF/A-1a.
            CPDFDocument document = CPDFDocument.InitWithFilePath("PDF-A-1a-Text.pdf");

            if (ConvertToPDFA1a(document))
            {
                Console.WriteLine("Convert to PDF/A-1a done.");
            }
            else
            {
                Console.WriteLine("Convert to PDF/A-1a failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            #region PDF/A-1b

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (CovertToPDFA1b(document))
            {
                Console.WriteLine("Convert to PDF/A-1b done.");
            }
            else
            {
                Console.WriteLine("Convert to PDF/A-1b failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            #region PDF/A-2b

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (CovertToPDFA2b(document))
            {
                Console.WriteLine("Convert to PDF/A-2b done.");
            }
            else
            {
                Console.WriteLine("Convert to PDF/A-2b failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            #region PDF/X-4

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (CovertToPDFX4(document))
            {
                Console.WriteLine("Convert to PDF/X-4 done.");
            }
            else
            {
                Console.WriteLine("Convert to PDF/X-4 failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            #region Get standard type

            GetStandardType(Path.Combine(outputPath, "ConvertToPDFA2bTest.pdf"));
            GetStandardType(Path.Combine(outputPath, "ConvertToPDFX4Test.pdf"));
            Console.WriteLine("--------------------");
            #endregion

            #region Validate

            if (ValidatePDFA2b(Path.Combine(outputPath, "ConvertToPDFA2bTest.pdf")))
            {
                Console.WriteLine("Validate PDF/A-2b passed.");
            }
            else
            {
                Console.WriteLine("Validate PDF/A-2b failed.");
            }
            Console.WriteLine("--------------------");

            if (ValidatePDFX4(Path.Combine(outputPath, "ConvertToPDFX4Test.pdf")))
            {
                Console.WriteLine("Validate PDF/X-4 passed.");
            }
            else
            {
                Console.WriteLine("Validate PDF/X-4 failed.");
            }
            Console.WriteLine("--------------------");
            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Save PDF as PDFA1a
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool ConvertToPDFA1a(CPDFDocument document)
        {
            string convertToPDFA1aPath = Path.Combine(outputPath, "ConvertToPDFA1aTest.pdf");
            if (!document.WritePDFAToFilePath(CPDFType.CPDFTypePDFA1a, convertToPDFA1aPath))
            {
                return false;
            }

            Console.WriteLine("Browse the changed file in " + convertToPDFA1aPath);
            return true;
        }

        /// <summary>
        /// Save PDF as PDFA1b
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool CovertToPDFA1b(CPDFDocument document)
        {
            string convertToPDFA1bPath = Path.Combine(outputPath, "ConvertToPDFA1bTest.pdf");
            if (!document.WritePDFAToFilePath(CPDFType.CPDFTypePDFA1b, convertToPDFA1bPath))
            {
                return false;
            }

            Console.WriteLine("Browse the changed file in " + convertToPDFA1bPath);
            return true;
        }

        /// <summary>
        /// Save PDF as PDFA2b
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool CovertToPDFA2b(CPDFDocument document)
        {
            string convertToPDFA2bPath = Path.Combine(outputPath, "ConvertToPDFA2bTest.pdf");
            if (!document.WritePDFAToFilePath(CPDFType.CPDFTypePDFA2b, convertToPDFA2bPath))
            {
                return false;
            }

            Console.WriteLine("Browse the changed file in " + convertToPDFA2bPath);
            return true;
        }

        /// <summary>
        /// Save PDF as PDF/X-4 with WriteStandardPDFToFilePath
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool CovertToPDFX4(CPDFDocument document)
        {
            string convertToPDFX4Path = Path.Combine(outputPath, "ConvertToPDFX4Test.pdf");

            CPDFStandardType standardType = new CPDFStandardType();
            standardType.Format = CPDFStandardFormat.StandardPDFX;
            // TypeNum is the PDF/X version number: 1 (PDF/X-1a), 3 or 4.
            standardType.TypeNum = 4;

            // An empty ICC path uses the CMYK profile shipped with the SDK (PDFA\CoatedFOGRA39.icc).
            if (!document.WriteStandardPDFToFilePath(standardType, string.Empty, convertToPDFX4Path))
            {
                Console.WriteLine("Failure reason: " + document.GetLastStandardConversionFailure());
                return false;
            }

            Console.WriteLine("Browse the changed file in " + convertToPDFX4Path);
            return true;
        }

        /// <summary>
        /// Read the standard declared by a document
        /// </summary>
        /// <param name="filePath">Document path</param>
        static public void GetStandardType(string filePath)
        {
            CPDFDocument document = CPDFDocument.InitWithFilePath(filePath);
            if (document == null)
            {
                Console.WriteLine("Open " + filePath + " failed.");
                return;
            }

            CPDFStandardType standardType = document.GetPDFStandardType();
            Console.WriteLine(Path.GetFileName(filePath) + ": " + standardType.Format
                + ", TypeNum = " + standardType.TypeNum + ", Part = " + standardType.Type);
            document.Release();
        }

        /// <summary>
        /// Check whether a document conforms to PDF/A-2b
        /// </summary>
        /// <param name="filePath">Document path</param>
        static public bool ValidatePDFA2b(string filePath)
        {
            CPDFDocument document = CPDFDocument.InitWithFilePath(filePath);
            if (document == null)
            {
                return false;
            }

            CPDFValidationResult result = document.ValidatePDFStandard(CPDFType.CPDFTypePDFA2b);
            Console.WriteLine("Detected type: " + result.DetectedPDFAType);
            PrintIssues(result);
            document.Release();
            return result.Passed;
        }

        /// <summary>
        /// Check whether a document conforms to PDF/X-4
        /// </summary>
        /// <param name="filePath">Document path</param>
        static public bool ValidatePDFX4(string filePath)
        {
            CPDFDocument document = CPDFDocument.InitWithFilePath(filePath);
            if (document == null)
            {
                return false;
            }

            CPDFValidationResult result = document.ValidatePDFX(CPDFPDFXType.PDFX4);
            PrintIssues(result);
            document.Release();
            return result.Passed;
        }

        static private void PrintIssues(CPDFValidationResult result)
        {
            Console.WriteLine("Issue count: " + result.IssueCount);
            if (result.Issues == null)
            {
                return;
            }

            // Print the first few issues only.
            int printCount = Math.Min(result.Issues.Count, 5);
            for (int i = 0; i < printCount; i++)
            {
                CPDFValidationIssue issue = result.Issues[i];
                Console.WriteLine("  [" + issue.Severity + "] page " + issue.Page + ", " + issue.RuleId + ": " + issue.Message);
            }
            if (result.Issues.Count > printCount)
            {
                Console.WriteLine("  ...");
            }
        }
    }
}
