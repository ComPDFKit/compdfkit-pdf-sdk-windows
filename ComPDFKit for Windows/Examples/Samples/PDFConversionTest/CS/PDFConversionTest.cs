using ComPDFKit.PDFDocument;
using System;
using System.IO;

namespace PDFConversionTest
{
    internal class PDFConversionTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running PDF Conversion test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }
            #endregion

            #region Convert to PDF/A-1b

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ConvertToPDFA1b(document))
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

            #region Convert to PDF/X-4

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ConvertToPDFX4(document))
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

            #region Convert to PDF/E-1

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ConvertToPDFE1(document))
            {
                Console.WriteLine("Convert to PDF/E-1 done.");
            }
            else
            {
                Console.WriteLine("Convert to PDF/E-1 failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Convert to PDF/UA-1

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (ConvertToPDFUA1(document))
            {
                Console.WriteLine("Convert to PDF/UA-1 done.");
            }
            else
            {
                Console.WriteLine("Convert to PDF/UA-1 failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Save PDF as PDF/A-1b (PDF/A standard, part 1)
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool ConvertToPDFA1b(CPDFDocument document)
        {
            string convertPath = Path.Combine(outputPath, "ConvertToPDFA1bTest.pdf");
            CPDFStandardType standardType = new CPDFStandardType
            {
                Format = CPDFStandardFormat.StandardPDFA,
                TypeNum = 1,
                Type = CPDFPartType.PDF_b
            };
            if (!document.WriteStandardPDFToFilePath(standardType, string.Empty, convertPath, new CPDFUAConfig()))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + convertPath);
            return true;
        }

        /// <summary>
        /// Save PDF as PDF/X-4 (PDF/X standard, part 4)
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool ConvertToPDFX4(CPDFDocument document)
        {
            string convertPath = Path.Combine(outputPath, "ConvertToPDFX4Test.pdf");
            CPDFStandardType standardType = new CPDFStandardType
            {
                Format = CPDFStandardFormat.StandardPDFX,
                TypeNum = 4,
                Type = CPDFPartType.None
            };
            if (!document.WriteStandardPDFToFilePath(standardType, string.Empty, convertPath, new CPDFUAConfig()))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + convertPath);
            return true;
        }

        /// <summary>
        /// Save PDF as PDF/E-1 (PDF/E standard, part 1)
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool ConvertToPDFE1(CPDFDocument document)
        {
            string convertPath = Path.Combine(outputPath, "ConvertToPDFE1Test.pdf");
            CPDFStandardType standardType = new CPDFStandardType
            {
                Format = CPDFStandardFormat.StandardPDFE,
                TypeNum = 1,
                Type = CPDFPartType.None
            };
            if (!document.WriteStandardPDFToFilePath(standardType, string.Empty, convertPath, new CPDFUAConfig()))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + convertPath);
            return true;
        }

        /// <summary>
        /// Save PDF as PDF/UA-1 (PDF/UA standard, part 1)
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool ConvertToPDFUA1(CPDFDocument document)
        {
            string convertPath = Path.Combine(outputPath, "ConvertToPDFUA1Test.pdf");
            CPDFStandardType standardType = new CPDFStandardType
            {
                Format = CPDFStandardFormat.StandardPDFUA,
                TypeNum = 1,
                Type = CPDFPartType.None
            };
            CPDFUAConfig uaConfig = new CPDFUAConfig
            {
                Title = "PDF/UA-1 Conversion Test",
                Language = CPDFUALanguage.en_US
            };
            if (!document.WriteStandardPDFToFilePath(standardType, string.Empty, convertPath, uaConfig))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + convertPath);
            return true;
        }
    }
}
