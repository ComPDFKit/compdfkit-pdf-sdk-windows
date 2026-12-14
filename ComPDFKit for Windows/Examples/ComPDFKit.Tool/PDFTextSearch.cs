using ComPDFKit.Import;
using ComPDFKit.NativeMethod;
using ComPDFKit.PDFDocument;
using ComPDFKit.PDFPage;
using ComPDFKit.Worker;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media;
using System.Windows;

namespace ComPDFKit.Tool
{
    /// <summary>
    /// This class is about search result object.
    /// </summary>
    public class TextSearchItem
    {
        /// <summary>
        /// Page index
        /// </summary>
        public int PageIndex;
        /// <summary>
        /// The bounds of the selection on the page(PDF 72DPI)
        /// </summary>
        public Rect TextRect;
        /// <summary>
        /// The text contains in the selection
        /// </summary>
        public string TextContent;
        /// <summary>
        /// Page rotation angle
        /// </summary>
        public int PageRotate;

        public void CreatePaintBrush(Color color)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                this.PaintBrush = new SolidColorBrush(color);
            });
        }

        public SolidColorBrush PaintBrush { get; private set; } = Brushes.Transparent;


        public void CreateBorderBrush(Color color)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                this.BorderBrush = new SolidColorBrush(color);
            });
        }
        public SolidColorBrush BorderBrush { get; private set; } = Brushes.Transparent;


        public int BorderThickness;
        public Thickness Padding;
    }

    /// <summary>
    /// Result of text search 
    /// </summary>
    public class TextSearchResult
    {
        /// <summary>
        /// Start page index
        /// </summary>
        public int StartPage;
        /// <summary>
        /// End page index
        /// </summary>
        public int EndPage;
        /// <summary>
        /// Percentage of search process
        /// </summary>
        public double Percent;
        /// <summary>
        /// Current page index
        /// </summary>
        public int CurrentPage;
        /// <summary>
        /// The number of search result
        /// </summary>
        public int TotalCount;
        /// <summary>
        /// The maximum value of search result
        /// </summary>
        public int PageMaxCount;
        /// <summary>
        /// Details of current search result
        /// </summary>
        public Dictionary<int, List<TextSearchItem>> Items = new Dictionary<int, List<TextSearchItem>>();
    }

    /// <summary>
    /// This class is about text search.
    /// </summary>
    public class PDFTextSearch
    {
        /// <summary>
        /// A notification that a find operation finished working on a page of a document.
        /// </summary>
        public event EventHandler<TextSearchResult> SearchPercentHandler;

        /// <summary>
        /// A notification that a find operation cancels.
        /// </summary>
        public event EventHandler<TextSearchResult> SearchCancelHandler;

        /// <summary>
        /// A notification that a find operation finished of a document.
        /// </summary>
        public event EventHandler<TextSearchResult> SearchCompletedHandler;

        /// <summary>
        /// Associates a CPDFDocument.
        /// </summary>
        public CPDFDocument TextSearchDocument;

        private CancellationTokenSource searchCancellation;
        private string searchKeywords;
        private string password;
        private C_Search_Options searchOption;
        private int startPage;
        private int endPage;

        /// <summary>
        /// Whether to allow to search.
        /// </summary>
        public bool CanDoSearch { get; private set; } = true;

        /// <summary>
        /// Constructor function.
        /// </summary>
        public PDFTextSearch()
        {

        }

        /// <summary>
        /// Searches the file of <see cref="TextSearchDocument"/> in a ComPDFKit.Worker process, so the
        /// memory the search takes is returned when it ends and a page that crashes native code does
        /// not take the application with it. Like before, the events are raised on a background
        /// thread: <see cref="SearchPercentHandler"/> once per searched page, then
        /// <see cref="SearchCompletedHandler"/> or <see cref="SearchCancelHandler"/>.
        /// </summary>
        private async void DoWork(string filePath, int pageCount, CancellationToken token)
        {
            endPage = endPage == -1 ? pageCount - 1 : Math.Min(pageCount - 1, endPage);
            TextSearchResult searchResult = new TextSearchResult();
            searchResult.StartPage = startPage;
            searchResult.EndPage = endPage;
            int pageMaxCount = 0;
            int recordCount = 0;
            bool canceled = false;
            // Counts the keyword in each match's text, as the old in-process search did; escaped so
            // a keyword such as "(" cannot make the pattern invalid.
            Regex keywordPattern = new Regex(Regex.Escape(searchKeywords), RegexOptions.IgnoreCase);

            // Called on the worker's reader thread, once per page and in page order.
            var pageResults = new PageReporter(page =>
            {
                List<TextSearchItem> textSearchItems = new List<TextSearchItem>();
                foreach (CPDFTextSearchHit hit in page.Hits)
                {
                    textSearchItems.Add(new TextSearchItem()
                    {
                        PageIndex = hit.PageIndex,
                        TextRect = new Rect(hit.Rect.left, hit.Rect.top, hit.Rect.width(), hit.Rect.height()),
                        TextContent = hit.Text,
                        PageRotate = page.Rotation
                    });
                    recordCount += keywordPattern.Matches(hit.Text).Count;
                }

                if (textSearchItems.Count > 0)
                {
                    searchResult.Items[page.PageIndex] = textSearchItems;
                }

                pageMaxCount = Math.Max(pageMaxCount, textSearchItems.Count);
                searchResult.TotalCount = recordCount;
                searchResult.PageMaxCount = pageMaxCount;
                if (SearchPercentHandler != null)
                {
                    searchResult.Percent = page.PagesSearched * 100 / Math.Max(1, page.PagesTotal);
                    searchResult.CurrentPage = page.PageIndex;
                    SearchPercentHandler.Invoke(this, searchResult);
                }
            });

            try
            {
                CPDFTextSearchOptions options = new CPDFTextSearchOptions
                {
                    Password = password,
                    Match = searchOption,
                    StartPage = startPage,
                    EndPage = endPage
                };
                await CPDFWorker.SearchTextAsync(filePath, searchKeywords, options, pageResults, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }
            catch (Exception ex) when (ex is CPDFWorkerException || ex is ArgumentException || ex is IOException)
            {
                // Wrong password, unreadable file, ...: report what was found, as the old search did.
                Trace.WriteLine("Text search failed: " + ex.Message);
            }

            if (SearchCompletedHandler != null && !canceled)
            {
                searchResult.Percent = 100;
                SearchCompletedHandler.Invoke(this, searchResult);
            }

            if (SearchCancelHandler != null && canceled)
            {
                SearchCancelHandler.Invoke(this, searchResult);
            }

            Interlocked.Exchange(ref searchCancellation, null)?.Dispose();
            CanDoSearch = true;
        }

        /// <summary>Reports on the calling thread; Progress&lt;T&gt; would post to the UI thread instead.</summary>
        private sealed class PageReporter : IProgress<CPDFTextSearchPageResult>
        {
            private readonly Action<CPDFTextSearchPageResult> report;

            public PageReporter(Action<CPDFTextSearchPageResult> report)
            {
                this.report = report;
            }

            public void Report(CPDFTextSearchPageResult value)
            {
                report(value);
            }
        }

        /// <summary>
        /// Searches the file of <see cref="TextSearchDocument"/> in this process, on the calling
        /// (background) thread, with its own document so the displayed one is not touched. Raises the
        /// same events as <see cref="DoWork"/>.
        /// </summary>
        private void DoWorkInProcess(string filePath, int pageCount, CancellationToken token)
        {
            endPage = endPage == -1 ? pageCount - 1 : Math.Min(pageCount - 1, endPage);
            TextSearchResult searchResult = new TextSearchResult();
            searchResult.StartPage = startPage;
            searchResult.EndPage = endPage;
            double searchPercent = 100;
            Regex keywordPattern = new Regex(Regex.Escape(searchKeywords), RegexOptions.IgnoreCase);

            CPDFDocument searchDocument = CPDFDocument.InitWithFilePath(filePath);
            if (searchDocument != null && searchDocument.IsLocked && !string.IsNullOrEmpty(password))
            {
                searchDocument.UnlockWithPassword(password);
            }

            if (searchDocument != null && !searchDocument.IsLocked)
            {
                int pageMaxCount = 0;
                int recordCount = 0;
                searchPercent = 0;
                for (int i = startPage; i <= endPage && !token.IsCancellationRequested; i++)
                {
                    CPDFPage pageCore = searchDocument.PageAtIndex(i);
                    if (pageCore == null)
                    {
                        continue;
                    }

                    CPDFTextSearcher textSearcher = new CPDFTextSearcher();
                    CPDFTextPage textPage = pageCore.GetTextPage();
                    int startIndex = 0;
                    List<TextSearchItem> textSearchItems = new List<TextSearchItem>();
                    if (textSearcher.FindStart(textPage, searchKeywords, searchOption, startIndex))
                    {
                        CRect textRect = new CRect();
                        string textContent = "";
                        List<CPoint> pointList = new List<CPoint>();
                        while (textSearcher.FindNext(pageCore, textPage, ref textRect, ref textContent, ref startIndex, ref pointList))
                        {
                            if (textContent == "")
                            {
                                textContent = searchKeywords;
                            }

                            textSearchItems.Add(new TextSearchItem()
                            {
                                PageIndex = i,
                                TextRect = new Rect(textRect.left, textRect.top, textRect.width(), textRect.height()),
                                TextContent = textContent,
                                PageRotate = pageCore.Rotation
                            });
                            recordCount += keywordPattern.Matches(textContent).Count;
                        }
                    }

                    textSearcher.FindClose();
                    if (textSearchItems.Count > 0)
                    {
                        searchResult.Items[i] = textSearchItems;
                    }

                    pageMaxCount = Math.Max(pageMaxCount, textSearchItems.Count);
                    searchResult.TotalCount = recordCount;
                    searchResult.PageMaxCount = pageMaxCount;
                    if (SearchPercentHandler != null)
                    {
                        searchPercent = (int)((i + 1 - startPage) * 100 / (endPage + 1 - startPage));
                        searchResult.Percent = searchPercent;
                        searchResult.CurrentPage = i;
                        SearchPercentHandler.Invoke(this, searchResult);
                    }

                    searchDocument.ReleasePages(i);
                }

                searchPercent = 100;
            }
            searchDocument?.Release();

            bool canceled = token.IsCancellationRequested;
            if (SearchCompletedHandler != null && !canceled)
            {
                searchResult.Percent = searchPercent;
                SearchCompletedHandler.Invoke(this, searchResult);
            }

            if (SearchCancelHandler != null && canceled)
            {
                SearchCancelHandler.Invoke(this, searchResult);
            }

            Interlocked.Exchange(ref searchCancellation, null)?.Dispose();
            CanDoSearch = true;
        }

        /// <summary>
        /// Cancles a search.
        /// </summary>

        public void CancleSearch()
        {
            try
            {
                searchCancellation?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The search has just ended.
            }
        }

        /// <summary>
        /// Searches the specified string in the document.
        /// </summary>
        /// <param name="search">Search the specified string</param>
        /// <param name="option">Search options</param>
        /// <param name="pwd">Document password</param>
        /// <param name="startPage">Start page index</param>
        /// <param name="endPage">End page index</param>
        /// <returns>Returns true on success, false on failure</returns>
        public bool SearchText(string search, C_Search_Options option, string pwd = "", int startPage = 0, int endPage = -1)
        {
            if (CPDFSDKVerifier.TextSearch == false)
            {
                Trace.WriteLine("Your license does not support this feature, please upgrade your license privilege.");
                return false;
            }

            if (CanDoSearch)
            {
                searchKeywords = search;
                password = pwd;
                searchOption = option;
                this.startPage = startPage;
                this.endPage = endPage;
                CanDoSearch = false;
                searchCancellation = new CancellationTokenSource();
                string filePath = TextSearchDocument.FilePath;
                int pageCount = TextSearchDocument.PageCount;
                CancellationToken token = searchCancellation.Token;
                if (DocumentWorkerSettings.UseWorkerProcess)
                {
                    DoWork(filePath, pageCount, token);
                }
                else
                {
                    new Thread(() => DoWorkInProcess(filePath, pageCount, token)) { IsBackground = true }.Start();
                }
                return true;
            }
            return false;
        }
    }
}
