using ComPDFKit.PDFDocument;
using ComPDFKit.PDFPage;
using System;
using System.IO;

namespace ScanDocumentTest
{
    internal class ScanDocumentTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running Scan Document test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            #endregion

            #region Sample 1: Detect Scanned Document

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (DetectScannedDocument(document))
            {
                Console.WriteLine("Detect scanned document done.");
            }
            else
            {
                Console.WriteLine("Detect scanned document failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 2: Detect Scanned Pages

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (DetectScannedPages(document))
            {
                Console.WriteLine("Detect scanned pages done.");
            }
            else
            {
                Console.WriteLine("Detect scanned pages failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: Analyze Document Scan Status

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            AnalyzeDocumentScanStatus(document);
            Console.WriteLine("Analyze document scan status done.");

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 4: Process Based on Scan Status

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ProcessBasedOnScanStatus(document))
            {
                Console.WriteLine("Process based on scan status done.");
            }
            else
            {
                Console.WriteLine("Process based on scan status failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Detect whether the entire document consists of scanned (image-only) pages.
        /// IsImageDoc() returns true when all pages are image-based with no searchable text.
        /// </summary>
        /// <param name="document">PDF document to check</param>
        /// <returns>True if the document is detected as a scanned document</returns>
        static public bool DetectScannedDocument(CPDFDocument document)
        {
            bool isScannedDoc = document.IsImageDoc();

            if (isScannedDoc)
            {
                Console.WriteLine("Document is a scanned (image-only) document.");
            }
            else
            {
                Console.WriteLine("Document contains searchable text (not fully scanned).");
            }

            return true;
        }

        /// <summary>
        /// Detect scanned pages individually within the document.
        /// IsImagePage() checks each page to determine if it is image-based.
        /// </summary>
        /// <param name="document">PDF document to check page by page</param>
        /// <returns>True if page detection completed successfully</returns>
        static public bool DetectScannedPages(CPDFDocument document)
        {
            int pageCount = document.PageCount;
            Console.WriteLine(string.Format("Checking {0} pages for scanned content:", pageCount));

            for (int i = 0; i < pageCount; i++)
            {
                CPDFPage page = document.PageAtIndex(i);
                if (page == null)
                {
                    continue;
                }

                bool isImagePage = page.IsImagePage();
                Console.WriteLine(string.Format("  Page {0}: {1}", i + 1, isImagePage ? "Scanned (image-only)" : "Contains text"));
            }

            return true;
        }

        /// <summary>
        /// Analyze and report the scan status of the entire document.
        /// Counts how many pages are scanned versus text-based.
        /// </summary>
        /// <param name="document">PDF document to analyze</param>
        static public void AnalyzeDocumentScanStatus(CPDFDocument document)
        {
            int pageCount = document.PageCount;
            int scannedPageCount = 0;
            int textPageCount = 0;

            for (int i = 0; i < pageCount; i++)
            {
                CPDFPage page = document.PageAtIndex(i);
                if (page == null)
                {
                    continue;
                }

                if (page.IsImagePage())
                {
                    scannedPageCount++;
                }
                else
                {
                    textPageCount++;
                }
            }

            Console.WriteLine(string.Format("Document scan analysis:"));
            Console.WriteLine(string.Format("  Total pages:   {0}", pageCount));
            Console.WriteLine(string.Format("  Scanned pages: {0}", scannedPageCount));
            Console.WriteLine(string.Format("  Text pages:    {0}", textPageCount));

            bool isFullyScanned = document.IsImageDoc();
            Console.WriteLine(string.Format("  IsImageDoc():  {0}", isFullyScanned ? "true (fully scanned)" : "false (has text)"));
        }

        /// <summary>
        /// Demonstrate conditional processing based on document scan status.
        /// This sample shows how to branch logic depending on whether the document is scanned.
        /// </summary>
        /// <param name="document">PDF document to process</param>
        /// <returns>True if processing completed</returns>
        static public bool ProcessBasedOnScanStatus(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "ProcessBasedOnScanStatusTest.pdf");

            bool isScanned = document.IsImageDoc();

            if (isScanned)
            {
                Console.WriteLine("Document is scanned. Saving a copy for OCR processing.");
                document.WriteToFilePath(outputFilePath);
                Console.WriteLine("Saved to " + outputFilePath);
            }
            else
            {
                Console.WriteLine("Document has searchable text. Saving a standard copy.");
                document.WriteToFilePath(outputFilePath);
                Console.WriteLine("Saved to " + outputFilePath);
            }

            return true;
        }
    }
}
