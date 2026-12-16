using ComPDFKit.Compare;
using ComPDFKit.PDFDocument;
using System; 
using System.IO; 

namespace DocumentCompareTest
{
    internal class DocumentCompare
    {
        static private string outputPath = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) + "\\Output\\CS";

        static void Main(string[] args)
        {
            Console.WriteLine("Running PDFPage test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();
            

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            CPDFDocument document1 = CPDFDocument.InitWithFilePath("ElectricalDiagram.pdf");
            CPDFDocument document2 = CPDFDocument.InitWithFilePath("ElectricalDiagram_New.pdf");
            if (OverlayCompareDocument(document1, document2))
            {
                Console.WriteLine("Compare document done.");
            }
            else
            {
                Console.WriteLine("Compare document failed."); 
            }
            document1.Release();
            document2.Release();
            Console.WriteLine("--------------------");

            CPDFDocument document3 = CPDFDocument.InitWithFilePath("Text.pdf");
            CPDFDocument document4 = CPDFDocument.InitWithFilePath("TextChanged.pdf");
            if (ContentCompareDocument(document3, document4))
            {
                Console.WriteLine("Compare document done.");
            }
            else
            {
                Console.WriteLine("Compare document failed.");
            }
            document3.Release();
            document4.Release();
            Console.WriteLine("--------------------");

            // The comparison document contains the highlighted pages in old/new pairs.
            CPDFDocument document5 = CPDFDocument.InitWithFilePath("Text.pdf");
            CPDFDocument document6 = CPDFDocument.InitWithFilePath("TextChanged.pdf");
            if (BatchCompareDocument(document5, document6))
            {
                Console.WriteLine("Batch compare document done.");
            }
            else
            {
                Console.WriteLine("Batch compare document failed.");
            }
            document5.Release();
            document6.Release();
            Console.WriteLine("--------------------");

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");
            Console.ReadLine();
        }

        static private bool OverlayCompareDocument(CPDFDocument document1, CPDFDocument document2)
        {
            CPDFCompareOverlay compareOverlay = new CPDFCompareOverlay(document1, "1-5", document2, "1-5");
            compareOverlay.Compare();
            CPDFDocument comparisonDocument = compareOverlay.ComparisonDocument();
            string path = Path.Combine(outputPath, "CompareDocumentTest.pdf");
            if (!comparisonDocument.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }

        static private bool ContentCompareDocument(CPDFDocument document, CPDFDocument documentNew)
        {
            CPDFCompareContent compareContent = new CPDFCompareContent(document, documentNew);
            int pageCount = Math.Min(document.PageCount, documentNew.PageCount);
            for (int i = 0; i < pageCount; i++)
            {
                Console.WriteLine("Page: {0}", i);

                CPDFCompareResults compareResults = compareContent.Compare(i, i, CPDFCompareType.CPDFCompareTypeAll, true);
                Console.WriteLine("Replace count: {0}", compareResults.ReplaceCount);
                Console.WriteLine("TextResults count: {0}", compareResults.TextResults.Count);
                Console.WriteLine("Delete count: {0}", compareResults.DeleteCount);
                Console.WriteLine("Insert count: {0}", compareResults.InsertCount); 
            }
            return true;
        }

        /// <summary>
        /// Compare several page pairs in one call and highlight the differences with custom colors.
        /// </summary>
        static private bool BatchCompareDocument(CPDFDocument document, CPDFDocument documentNew)
        {
            // Pair the pages yourself; indexes are zero-based. A pair such as (-1, 1) marks a page
            // that exists only in the new document.
            int pageCount = Math.Min(document.PageCount, documentNew.PageCount);
            CPDFComparePagePair[] pairs = new CPDFComparePagePair[pageCount];
            for (int i = 0; i < pageCount; i++)
            {
                pairs[i] = new CPDFComparePagePair(i, i);
            }

            // Colors are R, G, B and alpha, each 0-255. Unset colors keep their defaults.
            CPDFComparePalette palette = new CPDFComparePalette
            {
                ReplaceColor = new CPDFCompareColor(128, 0, 128, 80),
                InsertColor = new CPDFCompareColor(0, 160, 0, 60),
                DeleteColor = new CPDFCompareColor(255, 64, 0, 60)
            };

            CPDFComparePageResult[] results = CPDFCompareContent.ComparePages(document, documentNew, pairs,
                CPDFCompareType.CPDFCompareTypeText | CPDFCompareType.CPDFCompareTypeImage, palette,
                out CPDFDocument comparisonDocument);
            if (results == null || comparisonDocument == null)
            {
                return false;
            }

            foreach (CPDFComparePageResult result in results)
            {
                CPDFCompareResults differences = result.Differences;
                Console.WriteLine("Page {0} -> {1}: replace {2}, insert {3}, delete {4}",
                    result.Pair.OldPageIndex, result.Pair.NewPageIndex,
                    differences.ReplaceCount, differences.InsertCount, differences.DeleteCount);
            }

            string path = Path.Combine(outputPath, "BatchCompareTest.pdf");
            bool saved = comparisonDocument.WriteToFilePath(path);
            comparisonDocument.Release();
            if (!saved)
            {
                return false;
            }
            Console.WriteLine("Browse the highlighted page pairs in " + path);
            return true;
        }
    }
}
