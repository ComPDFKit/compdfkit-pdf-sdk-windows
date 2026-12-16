using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DocumentInfoTest
{
    internal class DocumentInfoTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        { 
            Console.WriteLine("Running DocumentInfo test sample…\r\n");
            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            #region Sample 1: Print information
            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            PrintDocumentInfo(document); 
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            #region Sample 2: Edit metadata
            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (EditMetadata(document))
            {
                Console.WriteLine("Edit metadata done.");
            }
            else
            {
                Console.WriteLine("Edit metadata failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            #region Sample 3: Open settings and navigation
            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (EditOpenSettingsAndNavigation(document))
            {
                Console.WriteLine("Edit open settings and navigation done.");
            }
            else
            {
                Console.WriteLine("Edit open settings and navigation failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            #endregion

            Console.WriteLine("Done.");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Returns the file size based on the specified file path, with the smallest unit being bytes (B).
        /// </summary>
        /// <param name="filePath">The path to the file.</param>
        /// <returns>
        /// The calculated file size, with units in bytes (B), kilobytes (KB), megabytes (MB), or gigabytes (GB).
        /// </returns>
        public static string GetFileSize(string filePath)
        {
            FileInfo fileInfo = null;
            try
            {
                fileInfo = new FileInfo(filePath);
            }
            catch
            {
                return "0B";
            }
            if (fileInfo != null && fileInfo.Exists)
            {
                double fileSize = fileInfo.Length;
                if (fileSize > 1024)
                {
                    fileSize = Math.Round(fileSize / 1024, 2);
                    if (fileSize > 1024)
                    {
                        fileSize = Math.Round(fileSize / 1024, 2);
                        if (fileSize > 1024)
                        {
                            fileSize = Math.Round(fileSize / 1024, 2);
                            return fileSize + " GB";
                        }
                        else
                        {
                            return fileSize + " MB";
                        }
                    }
                    else
                    {
                        return fileSize + " KB";
                    }
                }
                else
                {
                    return fileSize + " B";
                }
            }
            return "0B";
        }

        /// <summary>
        /// Print all of the infomations
        /// </summary> 
        static private void PrintDocumentInfo(CPDFDocument document)
        {
            Console.WriteLine("File Name: {0}", document.FileName);
            Console.WriteLine("File Size: {0}", GetFileSize(document.FilePath));
            Console.WriteLine("Title: {0}", document.GetInfo().Title);
            Console.WriteLine("Author: {0}", document.GetInfo().Author);
            Console.WriteLine("Subject: {0}", document.GetInfo().Subject);
            Console.WriteLine("Keywords: {0}", document.GetInfo().Keywords);
            Console.WriteLine("Version: {0}", document.GetInfo().Version);
            Console.WriteLine("Page Count: {0}", document.PageCount);
            Console.WriteLine("Creator: {0}", document.GetInfo().Creator);
            Console.WriteLine("Creation Data: {0}",document.GetInfo().CreationDate);
            Console.WriteLine("Allows Printing: {0}", document.GetPermissionsInfo().AllowsPrinting);
            Console.WriteLine("Allows Copying: {0}", document.GetPermissionsInfo().AllowsCopying);
            Console.WriteLine("Allows Document Changes: {0}", document.GetPermissionsInfo().AllowsDocumentChanges);
            Console.WriteLine("Allows Document Assembly: {0}", document.GetPermissionsInfo().AllowsDocumentAssembly);
            Console.WriteLine("Allows Commenting: {0}", document.GetPermissionsInfo().AllowsCommenting);
            Console.WriteLine("Allows FormField Entry: {0}", document.GetPermissionsInfo().AllowsFormFieldEntry);
        }

        /// <summary>
        /// Read and write Info entries, dates and XMP metadata, and update metadata automatically on save.
        /// </summary>
        static private bool EditMetadata(CPDFDocument document)
        {
            // Standard and custom Info entries; the key has no leading slash.
            if (!document.SetInfoText("Title", "ComPDFKit Metadata Sample") ||
                !document.SetInfoText("Department", "Finance"))
            {
                return false;
            }

            // Dates are written in PDF date format.
            CPDFDate creationDate = new CPDFDate { Year = 2026, Month = 1, Day = 15, Hour = 9, TimezoneOffsetMinutes = 480 };
            document.SetInfoDate("CreationDate", creationDate);
            document.SetTrapped(CPDFTrappedState.False);

            Console.WriteLine("Info entries:");
            foreach (string key in document.GetInfoKeys())
            {
                Console.WriteLine("  {0}: {1}", key, document.GetInfoText(key));
            }
            CPDFDate readDate = document.GetInfoDate("CreationDate");
            if (readDate != null)
            {
                Console.WriteLine("CreationDate as XMP date: {0}", readDate.ToXmpString());
            }

            // Remove a custom entry, then copy the mapped Info entries into the XMP packet.
            document.RemoveInfo("Department");
            if (!document.SyncInfoToXMP())
            {
                return false;
            }
            string xmp = document.GetXMPMetadata();
            Console.WriteLine("XMP length: {0} characters", xmp == null ? 0 : xmp.Length);

            // From now on, every save updates ModDate, the Producer and the XMP packet.
            document.SetMetadataSaveOptions(new CPDFMetadataSaveOptions
            {
                UpdateModDate = true,
                SetCreationDateIfMissing = true,
                SyncXMP = true,
                Producer = "ComPDFKit Samples"
            });

            string path = Path.Combine(outputPath, "EditMetadataTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }

        /// <summary>
        /// Set the open mode, viewer preferences, open destination, named destinations, page labels and PDF version.
        /// </summary>
        static private bool EditOpenSettingsAndNavigation(CPDFDocument document)
        {
            // Show the bookmarks panel and two pages side by side when the document opens.
            document.SetPageMode(CPDFPageMode.UseOutlines);
            document.SetPageLayout(CPDFPageLayout.TwoPageLeft);

            CPDFViewerPreferences preferences = document.GetViewerPreferences();
            if (preferences == null)
            {
                return false;
            }
            preferences.DisplayDocTitle = true;
            preferences.FitWindow = true;
            preferences.NumCopies = 2;
            document.SetViewerPreferences(preferences);

            // Open on the second page, fitting the whole page in the window. Page indexes are zero-based.
            document.SetOpenDestination(new CPDFViewDestination { PageIndex = 1, Fit = CPDFDestinationFit.Fit });

            // Named destinations can be targeted by links and by other programs.
            document.AddNamedDestination("LastPage", new CPDFViewDestination
            {
                PageIndex = document.PageCount - 1,
                Fit = CPDFDestinationFit.FitH,
                Top = 792
            });
            foreach (string name in document.GetNamedDestinationNames())
            {
                CPDFViewDestination destination = document.GetNamedDestination(name);
                Console.WriteLine("Named destination {0} -> page index {1}", name, destination == null ? -1 : destination.PageIndex);
            }

            // Pages 1-2 are labeled i, ii; pages from 3 on are labeled P-1, P-2, ...
            if (!document.SetPageLabelRanges(new[]
                {
                    new CPDFPageLabelRange { StartPageIndex = 0, Style = CPDFPageLabelStyle.LowerRoman },
                    new CPDFPageLabelRange { StartPageIndex = 2, Style = CPDFPageLabelStyle.Decimal, Prefix = "P-", FirstNumber = 1 }
                }))
            {
                return false;
            }
            for (int i = 0; i < document.PageCount; i++)
            {
                Console.WriteLine("Page index {0} is labeled {1}", i, document.GetPageLabelText(i));
            }

            // Save as PDF 1.7.
            document.SetFileVersion(1, 7);

            string path = Path.Combine(outputPath, "OpenSettingsTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }
    }
}
