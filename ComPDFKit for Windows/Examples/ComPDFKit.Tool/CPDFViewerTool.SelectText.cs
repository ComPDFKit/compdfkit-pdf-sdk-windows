using ComPDFKit.PDFDocument;
using ComPDFKit.Tool.DrawTool;
using ComPDFKitViewer;
using ComPDFKitViewer.Layer;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ComPDFKitViewer.Helper;
using ComPDFKit.Tool.Help;

namespace ComPDFKit.Tool
{
    public partial class CPDFViewerTool
    {
        int selectTextTag = -1;
        private void InsertSelectTextView()
        {
            SelectText createAnnotTool = new SelectText();
            int SelectTextindex = PDFViewer.GetMaxViewIndex();
            PDFViewer.InsertView(SelectTextindex, createAnnotTool);
            selectTextTag = createAnnotTool.GetResTag();
        }

        /// <summary>
        /// Whether there is text under the mouse pointer.
        /// </summary>
        /// <remarks>
        /// IsTextAtPos makes three SDK calls against the viewer's own document - PageAtIndex,
        /// GetTextPage, GetCharIndexAtPos. CPDFNative holds one lock per document, and a full-page
        /// render keeps it for the whole call: 1.7s at 200%, 3.9s at 300% on a heavy page. Asking
        /// this question from the UI thread mid-render puts the pointer, and everything queued
        /// behind it, in that wait.
        ///
        /// IsRendering does not cover a background content-edit commit - it is left false there on
        /// purpose - so IsMainDocumentBusy is checked too. Without it, moving the mouse over the
        /// page while leaving edit mode froze the window for the length of EndAllEditPages.
        ///
        /// The cost is that the pointer keeps its arrow shape while a render or a commit is in
        /// flight, and turns into the I-beam once it lands.
        /// </remarks>
        public bool IsText()
        {
            if (PDFViewer == null || PDFViewer.IsRendering || PDFViewer.IsMainDocumentBusy)
                return false;

            RenderFrame frame = PDFViewer.CurrentRenderFrame;
            CPDFDocument doc = PDFViewer.GetDocument();
            if (frame == null || doc == null)
                return false;
            PDFViewer.GetMousePointToPage(out int pageindex, out Point pagepoint);
            return PDFHelp.IsTextAtPos(doc, pageindex, new Point(DpiHelper.StandardNumToPDFNum(pagepoint.X / frame.ZoomFactor), DpiHelper.StandardNumToPDFNum(pagepoint.Y / frame.ZoomFactor)));
        }

        public void DrawStartSelectText()
        {
            RenderFrame frame = PDFViewer.CurrentRenderFrame;
            if (frame == null)
                return;
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            PDFViewer.GetMousePointToPage(out int pageindex, out Point pagepoint);
            (baseLayer as SelectText).StartDraw(new Point(DpiHelper.StandardNumToPDFNum(pagepoint.X / frame.ZoomFactor), DpiHelper.StandardNumToPDFNum(pagepoint.Y / frame.ZoomFactor)), pageindex);
        }

        public void DrawMoveSelectText(bool DoubleClick)
        {
            RenderFrame frame = PDFViewer.CurrentRenderFrame;
            if (frame == null)
                return;
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            PDFViewer.GetMousePointToPage(out int pageindex, out Point pagepoint);
            (baseLayer as SelectText).MoveDraw(new Point(DpiHelper.StandardNumToPDFNum(pagepoint.X / frame.ZoomFactor), DpiHelper.StandardNumToPDFNum(pagepoint.Y / frame.ZoomFactor)), pageindex, PDFViewer, new Point(10, 10), DoubleClick);
        }

        public void DrawEndSelectText()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            (baseLayer as SelectText).EndDraw();
        }

        public bool GetMousePointToTextSelectInfo()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            TextSelectInfo selectTextInfo = (baseLayer as SelectText).GetTextSelectInfo();
            PDFViewer.GetMousePointToPage(out int pageindex, out Point pagepoint);
            bool PressOnSelectedText = false;
            if (selectTextInfo.PageSelectTextRectList.Count <= 0)
            {
                PressOnSelectedText = false;
                return PressOnSelectedText;
            }
            if (selectTextInfo.PageSelectTextRectList.ContainsKey(pageindex))
            {
                foreach (TextDrawRect textRect in selectTextInfo.PageSelectTextRectList[pageindex])
                {
                    Rect RawPaintRect = new Rect(
                        DpiHelper.PDFNumToStandardNum(textRect.DrawRect.Left) * currentZoom,
                           DpiHelper.PDFNumToStandardNum(textRect.DrawRect.Top) * currentZoom,
                             DpiHelper.PDFNumToStandardNum(textRect.DrawRect.Width) * currentZoom,
                             DpiHelper.PDFNumToStandardNum(textRect.DrawRect.Height) * currentZoom);

                    if (RawPaintRect.Contains(pagepoint))
                    {
                        PressOnSelectedText = true;
                        break;
                    }
                }
            }
            return PressOnSelectedText;
        }

        public TextSelectInfo GetTextSelectInfo()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            return (baseLayer as SelectText).GetTextSelectInfo();
        }

        public void ReDrawSelectText()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            if ((baseLayer as SelectText).HasSelectTextInfo())
            {
                (baseLayer as SelectText).Draw(PDFViewer);
            }
            else
            {
                (baseLayer as SelectText).CleanDraw(PDFViewer);
            }
        }

        public void ReDrawSearchText()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            if ((baseLayer as SelectText).HasSearchInfo())
            {
                (baseLayer as SelectText).Draw(PDFViewer);
            }
            else
            {
                (baseLayer as SelectText).CleanDraw(PDFViewer);
            }
        }

        public void RemoveSelectTextData()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            if ((baseLayer as SelectText).HasSelectTextInfo())
            {
                (baseLayer as SelectText).RemoveSelectDataInfo();
                (baseLayer as SelectText).Draw(PDFViewer);
            }
        }

        /// <summary>
        /// Set all search results
        /// </summary>
        /// <param name="searchTexts"></param>
        public void SetPageSelectText(List<TextSearchItem> searchTexts)
        {
            if (searchTexts.Count > 0)
            {
                TextSelectInfo searchInfo = new TextSelectInfo();
                searchInfo.StartPage = searchTexts.Min(x => x.PageIndex);
                searchInfo.EndPage = searchTexts.Max(x => x.PageIndex);
                searchInfo.PageRotate = searchTexts[0].PageRotate;
                searchInfo.RotateRecord = true;
                List<int> pageIndexList = (from u in searchTexts select u.PageIndex).Distinct().ToList();
                foreach (int pageIndex in pageIndexList)
                {
                    List<TextSearchItem> pageTexts = searchTexts.Where(x => x.PageIndex == pageIndex).ToList();
                    foreach (TextSearchItem textItem in pageTexts)
                    {
                        if (!searchInfo.PageSelectTextRectList.ContainsKey(pageIndex))
                        {
                            searchInfo.PageSelectTextRectList[pageIndex] = new List<TextDrawRect>();
                        }

                        searchInfo.PageSelectTextRectList[pageIndex].Add(new TextDrawRect()
                        {
                            Text = textItem.TextContent,
                            DrawRect = textItem.TextRect,
                            PaintBrush = textItem.PaintBrush,
                            DrawActiveSearch = false,
                            SearchInfo = textItem
                        });
                    }
                }

                BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
                (baseLayer as SelectText).SetSearchInfo(searchInfo);
            }
        }

        /// <summary>
        /// Clear the previously cached search results
        /// </summary>
        public void CleanSearchInfo()
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            (baseLayer as SelectText).CleanSearchInfo();
        }

        /// <summary>
        /// 收掉页面上的搜索高亮。
        /// </summary>
        /// <remarks>
        /// 只清画在页面上的那份，搜索面板里的结果列表不受影响：再点结果时由面板重新
        /// 把结果交回来（SetPageSelectText），高亮照样亮起。
        /// </remarks>
        public void CleanSearchHighLight()
        {
            SelectText selectText = PDFViewer.GetViewForTag(selectTextTag) as SelectText;
            if (selectText == null || !selectText.HasSearchInfo())
            {
                return;
            }

            selectText.CleanSearchInfo();
            // 用 Draw 而不是 CleanDraw：后者只画搜索那份，会把当前的文字选区一起抹掉。
            selectText.Draw(PDFViewer);
        }

        public void HighLightSearchText(List<TextSearchItem> selectTexts)
        {
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectTextTag);
            if ((baseLayer as SelectText).HasSearchInfo())
            {
                TextSelectInfo searchTextInfo = (baseLayer as SelectText).GetSearchInfo();
                if (searchTextInfo.PageSelectTextRectList != null)
                {
                    foreach (int pageIndex in searchTextInfo.PageSelectTextRectList.Keys)
                    {
                        List<TextDrawRect> drawSearchList = searchTextInfo.PageSelectTextRectList[pageIndex];
                        foreach (TextDrawRect drawRect in drawSearchList)
                        {
                            drawRect.DrawActiveSearch = selectTexts.Contains(drawRect.SearchInfo);
                            if (drawRect.DrawActiveSearch)
                            {
                                drawRect.PaintBrush = drawRect.SearchInfo.PaintBrush;
                            }
                            else
                            {
                                drawRect.PaintBrush = drawRect.SearchInfo.BorderBrush;
                            }
                        }
                    }
                }
            } 
        }
    }
}
