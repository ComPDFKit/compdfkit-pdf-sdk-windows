using ComPDFKit.Import;
using ComPDFKit.PDFAnnotation;
using ComPDFKit.PDFDocument;
using ComPDFKit.PDFPage;
using ComPDFKit.PDFPage.Edit;
using System;
using System.Collections.Generic;
using System.IO; 
using System.Windows;

namespace TextSearchTest
{
    internal class TextSearch
    {
        private static string parentPath =
            Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Directory.GetCurrentDirectory())));
        private static string outputPath = Path.Combine(parentPath, "Output", "CS");
        static void Main(string[] args)
        {
            #region Perparation work
            Console.WriteLine("Running text search test sample…\r\n");
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }
            SDKLicenseHelper.LicenseVerify();

            #endregion

            #region Sample 1: Search text

            CPDFDocument document = CPDFDocument.InitWithFilePath("Text.pdf");

            SearchText(document);
            document.Release();
            Console.WriteLine("--------------------");

            #endregion
            
            #region Sample 2: Find and replace text in content editing

            document = CPDFDocument.InitWithFilePath("Text.pdf");

            if (FindAndReplaceText(document))
            {
                Console.WriteLine("Find and replace text done.");
            }
            else
            {
                Console.WriteLine("Find and replace text failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");

            #endregion
            
            Console.WriteLine("Done");
            Console.WriteLine("--------------------");
            Console.ReadLine();
        }

        /// <summary>
        /// Search for keywords in the current page and record the search results.
        /// </summary> 
        static private void SearchForPage(CPDFPage page, string searchKeywords, C_Search_Options option, ref List<CRect> rects, ref List<string> strings)
        {
            rects = new List<CRect>();
            strings = new List<string>();
            int findIndex = 0;

            CPDFTextPage textPage = page.GetTextPage();
            CPDFTextSearcher searcher = new CPDFTextSearcher();

            if (searcher.FindStart(textPage, searchKeywords, option, 0))
            {
                CRect textRect = new CRect();
                string textContent = "";
                List<CPoint> pointList = new List<CPoint>();
                while (searcher.FindNext(page, textPage, ref textRect, ref textContent, ref findIndex, ref pointList))
                {
                    strings.Add(textContent);
                    rects.Add(new CRect(textRect.left, textRect.bottom, textRect.right, textRect.top));
                }
            }
        }

        /// <summary>
        ///  Highlight the first result
        /// </summary> 
        static private bool HighlightTheFirstResult(CPDFPage page, CRect rect)
        {
            List<CRect> cRectList = new List<CRect>();
            cRectList.Add(new CRect(rect.left, rect.bottom, rect.right, rect.top));

            CPDFHighlightAnnotation annotation = page.CreateAnnot(C_ANNOTATION_TYPE.C_ANNOTATION_HIGHLIGHT) as CPDFHighlightAnnotation;
            byte[] color = { 0, 255, 0 };
            annotation.SetColor(color);
            annotation.SetTransparency(120);
            annotation.SetQuardRects(cRectList);
            annotation.UpdateAp();
            return true;
        }

        /// <summary>
        /// Search PDF keywords on the first page of the article, 
        /// after the search is completed, 
        /// highlight the first searched keyword and save it
        /// </summary>
        /// <param name="document">PDF with text</param> 
        static private bool SearchText(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            //rects: The collection of locales where keywords are located.
            List<CRect> rects = new List<CRect>();
            //strings: The full text of the keyword's area
            List<string> strings = new List<string>();

            //Search for single page
            SearchForPage(page, "PDF", C_Search_Options.Search_Case_Insensitive, ref rects, ref strings);

            Console.WriteLine("The pdf have {0} results", rects.Count);

            Console.WriteLine("Search finished, now highlight the first result. ");

            //Highlight the first result
            HighlightTheFirstResult(page, rects[0]);

            string path = Path.Combine(outputPath, "HighlightFirstTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }

        /// <summary>
        /// Find text on a page in content editing mode and replace it: first one result, then all the rest.
        /// The replacement changes the page content, not an annotation.
        /// </summary>
        /// <param name="document">PDF with text</param>
        static private bool FindAndReplaceText(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFEditPage editPage = page.GetEditPage();
            editPage.BeginEdit(CPDFEditType.EditText);

            if (!editPage.FindStartV2("Adobe", C_Search_Options.Search_Case_Sensitive))
            {
                editPage.EndEdit();
                return false;
            }

            List<CPDFEditSearchResult> results = editPage.GetFindResultsV2();
            Console.WriteLine("Found {0} results", results.Count);

            // Replace the first result.
            if (results.Count > 0 && results[0].Status == CPDFEditSearchResultStatus.Replaceable)
            {
                CPDFEditReplaceResponse response = editPage.ReplaceOneV2(results[0].Handle, "ADOBE");
                Console.WriteLine("Replace one: {0}, replaced {1}", response.Status, response.ReplacedCount);
            }

            // The page content has changed, so search again before replacing the remaining results.
            editPage.FindStartV2("Adobe", C_Search_Options.Search_Case_Sensitive);
            CPDFEditReplaceResponse allResponse = editPage.ReplaceAllV2("ADOBE");
            Console.WriteLine("Replace all: {0}, replaced {1}", allResponse.Status, allResponse.ReplacedCount);

            editPage.FindCloseV2();
            editPage.EndEdit();

            string path = Path.Combine(outputPath, "FindAndReplaceTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }
    }
}
