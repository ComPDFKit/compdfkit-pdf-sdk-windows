using ComPDFKit.PDFDocument;
using System;
using System.IO;

namespace StreamSaveTest
{
    internal class StreamSaveTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running Stream Save test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            #endregion

            #region Sample 1: Save to Memory Stream

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (SaveToMemoryStream(document))
            {
                Console.WriteLine("Save to memory stream done.");
            }
            else
            {
                Console.WriteLine("Save to memory stream failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 2: Save to Byte Array

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (SaveToByteArray(document))
            {
                Console.WriteLine("Save to byte array done.");
            }
            else
            {
                Console.WriteLine("Save to byte array failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: Save to File Stream

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (SaveToFileStream(document))
            {
                Console.WriteLine("Save to file stream done.");
            }
            else
            {
                Console.WriteLine("Save to file stream failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 4: Stream Round Trip

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (StreamRoundTrip(document))
            {
                Console.WriteLine("Stream round trip done.");
            }
            else
            {
                Console.WriteLine("Stream round trip failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 5: Incremental Save

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (IncrementalSave(document))
            {
                Console.WriteLine("Incremental save done.");
            }
            else
            {
                Console.WriteLine("Incremental save failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Save the PDF document to a MemoryStream.
        /// Useful when you need to process the PDF in memory without writing to disk.
        /// </summary>
        /// <param name="document">PDF document to save</param>
        /// <returns>True if save succeeded</returns>
        static public bool SaveToMemoryStream(CPDFDocument document)
        {
            using (MemoryStream memoryStream = new MemoryStream())
            {
                if (!document.WriteToStream(memoryStream))
                {
                    return false;
                }

                Console.WriteLine(string.Format("Document saved to MemoryStream. Size: {0} bytes", memoryStream.Length));
            }

            return true;
        }

        /// <summary>
        /// Save the PDF document as a byte array.
        /// Convenient for scenarios where you need the PDF data as raw bytes,
        /// such as uploading to a server or storing in a database.
        /// </summary>
        /// <param name="document">PDF document to save</param>
        /// <returns>True if save succeeded</returns>
        static public bool SaveToByteArray(CPDFDocument document)
        {
            byte[] pdfBytes = document.WriteToBytes();

            if (pdfBytes == null || pdfBytes.Length == 0)
            {
                return false;
            }

            Console.WriteLine(string.Format("Document saved to byte array. Size: {0} bytes", pdfBytes.Length));
            return true;
        }

        /// <summary>
        /// Save the PDF document to a FileStream.
        /// This demonstrates writing to a file using a stream handle,
        /// which allows fine-grained control over file access modes.
        /// </summary>
        /// <param name="document">PDF document to save</param>
        /// <returns>True if save succeeded</returns>
        static public bool SaveToFileStream(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "SaveToFileStreamTest.pdf");

            using (FileStream fileStream = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write))
            {
                if (!document.WriteToStream(fileStream))
                {
                    return false;
                }
            }

            Console.WriteLine("Document saved via FileStream to " + outputFilePath);
            return true;
        }

        /// <summary>
        /// Demonstrate a complete stream round trip: save to MemoryStream, then reload from it.
        /// This shows how to use in-memory streams as an intermediate format.
        /// </summary>
        /// <param name="document">Source PDF document</param>
        /// <returns>True if round trip succeeded</returns>
        static public bool StreamRoundTrip(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "StreamRoundTripTest.pdf");

            // Step 1: Save document to MemoryStream
            MemoryStream memoryStream = new MemoryStream();
            if (!document.WriteToStream(memoryStream))
            {
                memoryStream.Dispose();
                return false;
            }

            Console.WriteLine(string.Format("Step 1: Saved to MemoryStream ({0} bytes)", memoryStream.Length));

            // Step 2: Load document from MemoryStream
            memoryStream.Position = 0;
            CPDFDocument reloadedDocument = CPDFDocument.InitWithStream(memoryStream);

            if (reloadedDocument == null)
            {
                memoryStream.Dispose();
                return false;
            }

            Console.WriteLine(string.Format("Step 2: Reloaded from MemoryStream. Pages: {0}", reloadedDocument.PageCount));

            // Step 3: Save reloaded document to file
            reloadedDocument.WriteToFilePath(outputFilePath);
            Console.WriteLine("Step 3: Saved reloaded document to " + outputFilePath);

            reloadedDocument.Release();
            memoryStream.Dispose();
            return true;
        }

        /// <summary>
        /// Demonstrate incremental save using WriteToLoadedPath().
        /// Incremental save appends changes to the original file rather than rewriting it,
        /// which is faster for small modifications to large documents.
        /// Note: This sample copies the file first to avoid modifying the original test file.
        /// </summary>
        /// <param name="document">PDF document (will be copied first)</param>
        /// <returns>True if incremental save succeeded</returns>
        static public bool IncrementalSave(CPDFDocument document)
        {
            string tempFilePath = Path.Combine(outputPath, "IncrementalSaveTest.pdf");

            // First save a working copy using WriteToFilePath
            document.WriteToFilePath(tempFilePath);
            Console.WriteLine("Working copy created at " + tempFilePath);

            // Load from the working copy path (required for WriteToLoadedPath)
            CPDFDocument workingDocument = CPDFDocument.InitWithFilePath(tempFilePath);

            if (workingDocument == null)
            {
                return false;
            }

            // WriteToLoadedPath() performs an incremental save back to the loaded file path
            if (!workingDocument.WriteToLoadedPath())
            {
                workingDocument.Release();
                return false;
            }

            Console.WriteLine("Incremental save completed at " + tempFilePath);
            workingDocument.Release();
            return true;
        }
    }
}
