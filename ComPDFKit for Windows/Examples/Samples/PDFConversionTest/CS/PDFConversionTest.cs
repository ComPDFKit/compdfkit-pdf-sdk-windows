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

            #region Convert to PDF/A-1a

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

            #region Convert to PDF/A-1b

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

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

            #region Validate against PDF/UA-1

            // Check the original file and the file converted above against the same profile.
            ValidatePDFUA1("CommonFivePage.pdf");
            ValidatePDFUA1(Path.Combine(outputPath, "ConvertToPDFUA1Test.pdf"));
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Save PDF as PDF/A-1a (PDF/A standard, part 1)
        /// </summary>
        /// <param name="document">Regular document</param>
        static public bool ConvertToPDFA1a(CPDFDocument document)
        {
            string convertPath = Path.Combine(outputPath, "ConvertToPDFA1aTest.pdf");
            CPDFStandardType standardType = new CPDFStandardType
            {
                Format = CPDFStandardFormat.StandardPDFA,
                TypeNum = 1,
                Type = CPDFPartType.PDF_a
            };
            if (!document.WriteStandardPDFToFilePath(standardType, string.Empty, convertPath, new CPDFUAConfig()))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + convertPath);
            return true;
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

        /// <summary>
        /// Check a PDF against PDF/UA-1 without changing it, and print the findings.
        /// The report is complete only when no rule was skipped and the check was not stopped early.
        /// </summary>
        /// <param name="filePath">PDF file to check</param>
        static public void ValidatePDFUA1(string filePath)
        {
            CPDFDocument document = CPDFDocument.InitWithFilePath(filePath);
            if (document == null)
            {
                Console.WriteLine("Cannot open " + filePath);
                return;
            }

            CPDFValidationReport report = document.Validate(CPDFStandardProfile.PdfUA1,
                new CPDFValidationOptions { IncludeAdvisory = true });
            document.Release();

            Console.WriteLine("Validate {0} against {1}:", Path.GetFileName(filePath),
                CPDFStandardProfileInfo.GetDisplayName(CPDFStandardProfile.PdfUA1));
            if (report.Termination != null)
            {
                Console.WriteLine("Validation stopped: " + report.Termination);
                return;
            }
            Console.WriteLine("Conformance: {0}, complete: {1}, findings: {2}",
                report.Conformance, report.Complete, report.Findings.Count);

            // Print the first few findings. PageIndex is -1 when a finding is not tied to a page.
            for (int i = 0; i < report.Findings.Count && i < 5; i++)
            {
                CPDFValidationFinding finding = report.Findings[i];
                Console.WriteLine("  [{0}] {1} {2} page {3}: {4}", finding.Level, finding.RuleId,
                    finding.Clause, finding.PageIndex, finding.MessageEn);
            }
        }
    }
}
