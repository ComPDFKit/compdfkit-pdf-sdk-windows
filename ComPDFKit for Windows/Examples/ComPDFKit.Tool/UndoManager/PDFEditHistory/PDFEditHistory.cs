using ComPDFKit.PDFPage;
using ComPDFKitViewer.Helper;
using System.Windows;

namespace ComPDFKit.Tool.UndoManager
{
    public class PDFEditHistory : IHistory
    {
        public CPDFEditPage EditPage { get; set; }
        public int PageIndex { get; set; }

        /// <summary>
        /// 这步历史影响的 PDF 区域，空表示没记录、只能整页刷新。
        /// </summary>
        /// <remarks>
        /// 要填"操作前范围 ∪ 操作后范围"：撤销和重做各走一个方向，两处都得重画。
        /// </remarks>
        public Rect EditRect { get; set; } = Rect.Empty;

        /// <summary>
        /// 把一块受影响的 PDF 区域并进 <see cref="EditRect"/>。
        /// </summary>
        /// <remarks>
        /// 记历史的那一刻调用方清楚改的是哪块，事后再向 SDK 反推并不可靠——
        /// Undo 报回来的受影响区域可能是别的块，补丁就补到错的位置去了。
        /// </remarks>
        public void AddAffectedRect(Rect rect)
        {
            if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
                return;

            EditRect = EditRect.IsEmpty ? rect : Rect.Union(EditRect, rect);
        }
        public bool Redo()
        {
            if (EditPage != null && EditPage.IsValid())
            {
                return EditPage.Redo();
            }

            return false;
        }

        public bool Undo()
        {
            if (EditPage != null && EditPage.IsValid())
            {
                return EditPage.Undo();
            }

            return false;
        }

        public void Check(IHistory changeItem, bool undo, bool redo, bool add)
        {

        }
    }
}
