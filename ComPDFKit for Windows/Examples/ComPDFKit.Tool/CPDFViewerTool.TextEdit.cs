using ComPDFKit.Import;
using ComPDFKit.PDFDocument;
using ComPDFKit.PDFPage;
using ComPDFKit.PDFPage.Edit;
using ComPDFKit.Tool.DrawTool;
using ComPDFKit.Tool.Help;
using ComPDFKit.Tool.SettingParam;
using ComPDFKit.Tool.UndoManager;
using ComPDFKit.Viewer.Helper;
using ComPDFKit.Viewer.Layer;
using ComPDFKitViewer;
using ComPDFKitViewer.BaseObject;
using ComPDFKitViewer.Helper;
using ComPDFKitViewer.Layer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ComPDFKit.Tool
{
    /// <summary>
    /// Single text block related parameters
    /// </summary>
    public class EditAreaObject
    {
        internal CPDFEditArea cPDFEditArea { get; set; }

        internal CPDFEditPage cPDFEditPage { get; set; }

        internal CPDFEditTextArea ActiveTextArea { get; set; }

        /// <summary>
        /// 正在编辑的表格单元格所在行列，-1 表示没有。
        /// </summary>
        /// <remarks>
        /// 不能靠 ActiveTextArea 反查行列：GetCellTextArea 每次调用都 new 一个新的包装
        /// 对象，引用比不上。命中那一刻就把行列记下来最省事。
        /// </remarks>
        internal int ActiveCellRow { get; set; } = -1;

        internal int ActiveCellColumn { get; set; } = -1;

        internal CPDFEditTextArea GetTextArea()
        {
            return ActiveTextArea ?? cPDFEditArea as CPDFEditTextArea;
        }

        /// <summary>
        /// Current page number
        /// </summary>
        internal int PageIndex { get; set; }

        /// <summary>
        /// EditArea index of the current page
        /// </summary>
        internal int EditAreaIndex { get; set; }

        /// <summary>
        /// Draw the rectangle of the complete page
        /// </summary>
        public Rect PageBound { get; set; }

        /// <summary>
        /// Draw the rectangle of the visible range
        /// </summary>
        public Rect PaintRect { get; set; }

        /// <summary>
        /// State of the current control point
        /// </summary>
        public PointControlType ControlType { get; set; }
    }

    public enum CEditingLocation
    {
        CEditingLocationLineBegin = 0,
        CEditingLoadTypeLineEnd,
        CEditingLoadTypeSectionBegin,
        CEditingLoadTypeSectionEnd,
        CEditingLoadTypePreWord,
        CEditingLoadTypeNextWord,
        CEditingLoadTypePreCharPlace,
        CEditingLoadTypeNextCharPlace,
        CEditingLoadTypeUpCharPlace,
        CEditingLoadTypeDownCharPlace,
    }

    public enum AlignModes
    {
        AlignNone,
        AlignLeft,
        AlignVerticalCenter,
        AlignRight,
        AlignTop,
        AlignHorizonCenter,
        AlignBottom,
        DistributeVertical,
        DistributeHorizontal
    }

    public partial class CPDFViewerTool
    {
        /// <summary>
        /// Expend the area for taking pictures to avoid the edge of the picture not being completely covered due to accuracy
        /// </summary>
        private double editPadding = 5;
        private Point pointtest;
        private int pageindex;
        private SelectedRect lastSelectedRect = null;
        //start Multiple selection of first data record
        private SelectedRect startSelectedRect = null;
        private EditAreaObject startSelectedEditAreaObject = null;
        private int startSelectedIndex = -1;
        private int startSelectedPageIndex = -1;
        //end

        private SelectedRect lastHoverRect = null;
        private int cropIndex = -1;
        private int textEditTag = -1;
        private double currentZoom;
        private EditAreaObject currentEditAreaObject = null;

        private bool lastContentEditHistoryPatched;

        /// <summary>
        /// 上一次局部补丁真正提交的范围和页号，只用于日志。
        /// </summary>
        private Rect lastEditPatchRect = Rect.Empty;
        private int lastEditPatchPage = -1;

        private int selectedEditPageIndex = -1;
        private bool drawCaret = true;
        private int selectedEditAreaIndex = -1;
        private bool selectAllCharsForLine = false;
        private CPoint rawHitPos;
        private CPDFEditType baseContentEditType = CPDFEditType.EditText | CPDFEditType.EditImage |
            CPDFEditType.EditPath;
        private CPDFEditType contentEditType = CPDFEditType.EditText | CPDFEditType.EditImage |
            CPDFEditType.EditPath;
        private bool isAILayoutAnalysisEnabled;
        private bool isAITableRecognitionEnabled;

        /// <summary>
        /// Save Current Crop Box
        /// </summary>
        private Thickness ClipThickness = new Thickness(0, 0, 0, 0);

        /// <summary>
        /// Input variable string
        /// </summary>
        private StringBuilder delayTextBuilder { get; set; }
        private int delayCount = 0;

        /// <summary>
        /// 本次 TextInput 是否来自键盘自动重复（按住不放）。
        /// </summary>
        /// <remarks>
        /// TextInput 事件本身不带这个信息，只有 KeyDown 有（<see cref="KeyEventArgs.IsRepeat"/>）。
        /// 同一次按键里 WPF 先发 KeyDown 再发 TextInput，所以在那边记下、这边读。
        /// </remarks>
        private bool isKeyRepeatInput;

        /// <summary>
        /// 欠屏幕的重绘区域：按键自动重复的速度超过该页光栅化速度时在这里累积。
        /// </summary>
        /// <remarks>
        /// 复杂页面上 RenderPageBitmapWithMatrix 的耗时与请求矩形大小无关——原提交实测同样
        /// 1440x40 的条带，复杂页 64.9ms、普通页 0.4ms。而自动重复约每 31ms 来一次按键，这类
        /// 页面上"每删一个字同步渲一帧"物理上跟不上：UI 线程被占满，按键排队，松手后还在删。
        ///
        /// 删除本身不到 1ms（SDK 删字 + 历史 + 光标）。所以删除仍逐键同步执行——逐字语义、
        /// 逐条历史、光标立即移动都不变——只把画面刷新降级为 Background 优先级的追赶任务。
        /// 渲染永远画当下状态，跳过被顶掉的中间帧不会显示过期内容；正确性只要求累积的区域并集
        /// 不丢，而每次 DrawUpdateText 都会把欠账并进来。
        ///
        /// 快页面上这次调度会在下一次按键到达前跑完，行为与原来一致。
        /// </remarks>
        private Rect pendingEditRenderRect = Rect.Empty;
        private int pendingEditRenderPage = -1;
        private Rect pendingEditRenderPageBound = Rect.Empty;
        private bool pendingEditRenderScheduled;

        /// <summary>
        /// 延迟刷新落地时，要一并更新光标和选择框的那个编辑区。
        /// </summary>
        /// <remarks>
        /// 画面落后一批而光标逐键更新的话，光标会明显跑到还没消失的文字前面；所以慢页上光标、
        /// 选框、像素按该页的光栅化速度一起推进。DrawCaretVisualArea 读的是 SDK 当下的光标位置，
        /// 每批画一次拿到的就是最新位置。
        /// </remarks>
        private CPDFEditArea pendingEditRenderArea;

        /// <summary>
        /// Node of the object used for drawing when selecting/creating text in the current view tree, for easy removal
        /// </summary>
        private int operateChildrenIndex = -1;

        /// <summary>
        ///  Pressed point of selected text
        /// </summary>
        private Point pressPoint;

        private Dictionary<SelectedRect, EditAreaObject> editArea = new Dictionary<SelectedRect, EditAreaObject>();

        /// <summary>
        /// Multiple selection record list
        /// </summary>
        private Dictionary<SelectedRect, EditAreaObject> editAreaList = new Dictionary<SelectedRect, EditAreaObject>();

        /// <summary>
        /// Cache the hit test rectangle area when loading the text block each time
        /// </summary>
        private List<SelectedRect> hitTestRects = new List<SelectedRect>();

        private List<SelectedRect> image = new List<SelectedRect>();

        private List<SelectedRect> text = new List<SelectedRect>();

        private List<SelectedRect> path = new List<SelectedRect>();

        private List<CPDFEditPathArea> cachePathList = new List<CPDFEditPathArea>();

        protected List<PointControlType> ignoreTextPoints { get; set; } = new List<PointControlType>();

        protected List<PointControlType> ignoreImagePoints { get; set; } = new List<PointControlType>();

        protected DrawPointType drawEditPointType = DrawPointType.Square;

        protected Pen editPen = null;

        protected Pen editHoverPen = null;

        /// <summary>
        /// Cursor movement changes event
        /// </summary>
        public event EventHandler CaretVisualAreaChanged;

        /// <summary>
        /// Edit border point style settings
        /// </summary>
        /// <param name="ignoreTextPoints"></param>
        /// <param name="ignoreImagePoints"></param>
        /// <param name="drawEditPointType"></param>
        public void SetEditIgnorePints(List<PointControlType> ignoreTextPoints, List<PointControlType> ignoreImagePoints, DrawPointType drawEditPointType)
        {
            this.ignoreTextPoints = ignoreTextPoints;
            this.ignoreImagePoints = ignoreImagePoints;
            this.drawEditPointType = drawEditPointType;
        }

        /// <summary>
        /// Edit preliminary display of border style status
        /// </summary>
        /// <param name="editPen"></param>
        public void SetEditPen(Pen editPen = null, Pen editHoverPen = null)
        {
            this.editPen = editPen;
            this.editHoverPen = editHoverPen;
        }

        public Pen GetEditPen()
        {
            return editPen;
        }

        /// <summary>
        /// Restore Crop Box
        /// </summary>
        /// <param name="rect"></param>
        public void SetClipThickness(Thickness rect = new Thickness())
        {
            this.ClipThickness = rect;
        }

        /// <summary>
        /// Restore Crop Box
        /// </summary>
        /// <param name="rect"></param>
        public Thickness GetClipThickness()
        {
            return this.ClipThickness;
        }

        private void InsertTextEditView()
        {
            int selectedRectViewIndex = PDFViewer.GetMaxViewIndex();
            CustomizeLayer customizeLayer = new CustomizeLayer();

            PDFViewer.InsertView(selectedRectViewIndex, customizeLayer);
            textEditTag = customizeLayer.GetResTag();

            AddHandler(KeyDownEvent, new RoutedEventHandler(KeyInputEventHandler));
        }

        /// <summary>
        /// Set selected
        /// </summary>
        /// <param name="pageIndex"></param>
        /// <param name="editAreaIndex"></param>
        public void SelectedEditAreaForIndex(int pageIndex, int editAreaIndex, bool drawCaret = true)
        {
            selectAllCharsForLine = false;
            selectedEditPageIndex = pageIndex;
            selectedEditAreaIndex = editAreaIndex;
            this.drawCaret = drawCaret;
        }

        public void ClearLastSelectChars()
        {
            if (lastSelectedRect != null)
            {
                editArea.TryGetValue(lastSelectedRect, out EditAreaObject editAreaObject);
                CPDFEditTextArea textArea = GetTextArea(editAreaObject);
                if (textArea != null)
                {
                    textArea.ClearSelectChars();
                }
            }
        }

        /// <summary>
        /// Get the current set edit index
        /// </summary>
        /// <param name="pageIndex"></param>
        /// <param name="editAreaIndex"></param>
        public void GetSelectedEditAreaForIndex(out int pageIndex, out int editAreaIndex)
        {
            pageIndex = selectedEditPageIndex;
            editAreaIndex = selectedEditAreaIndex;
        }

        /// <summary>
        /// Refresh the cursor and selected drawing effect
        /// </summary>
        public void DrawSelectedEditAreaForIndex()
        {
            // 选中态要换了，先把欠下的画面刷新结清。
            FlushDeferredEditRender();

            if (lastSelectedRect != null)
            {
                lastSelectedRect.SetIsHover(false);
                lastSelectedRect.SetIsSelected(false);
                lastSelectedRect.SetIgnorePointsAll();
                lastSelectedRect.Draw();
            }
            foreach (KeyValuePair<SelectedRect, EditAreaObject> item in editArea)
            {
                if (selectedEditPageIndex == item.Value.PageIndex &&
                    selectedEditAreaIndex == item.Value.EditAreaIndex)
                {
                    if (currentEditAreaObject != null)
                    {
                        PointControlType controlType = currentEditAreaObject.ControlType;
                        CPDFEditTextArea activeTextArea = currentEditAreaObject.ActiveTextArea;
                        int activeCellRow = currentEditAreaObject.ActiveCellRow;
                        int activeCellColumn = currentEditAreaObject.ActiveCellColumn;
                        currentEditAreaObject = item.Value;
                        currentEditAreaObject.ControlType = controlType;
                        if (currentEditAreaObject.cPDFEditArea is CPDFEditTableArea)
                        {
                            currentEditAreaObject.ActiveTextArea = activeTextArea;
                            currentEditAreaObject.ActiveCellRow = activeCellRow;
                            currentEditAreaObject.ActiveCellColumn = activeCellColumn;
                        }
                    }
                    else
                    {
                        currentEditAreaObject = item.Value;
                        currentEditAreaObject.ControlType = PointControlType.Body;
                    }

                    CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
                    if (selectAllCharsForLine)
                    {
                        caretVisual.SetZoom(0);
                    }
                    else
                    {
                        caretVisual.SetZoom(currentZoom);
                    }

                    caretVisual.SetPaintOffset(item.Key.GetMaxRect());
                    CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
                    if (textArea != null && !selectAllCharsForLine)
                    {
                        DrawCaretVisualArea(textArea, drawCaret);
                    }
                    lastSelectedRect = item.Key;

                    item.Key.SetIsSelected(true);
                    List<PointControlType> ignorePoints = new List<PointControlType>();
                    //Set Box Selection Style
                    if (selectedEditAreaIndex == cropIndex)
                    {
                        item.Key.SetCurrentDrawPointType(DrawPointType.Crop);
                        if (!ClipThickness.Equals(new Thickness(0, 0, 0, 0)))
                        {
                            //Restore Crop Box
                            item.Key.SetClipThickness(ClipThickness);
                        }
                        ignorePoints.Add(PointControlType.Body);
                    }
                    else
                    {
                        lastSelectedRect.DataChanged -= LastSelectedRect_DataChanged;
                        lastSelectedRect.DataChanged += LastSelectedRect_DataChanged;
                    }
                    if (item.Value.cPDFEditArea is CPDFEditTableArea)
                    {
                        // 表格不支持拉伸，8 个边角点和旋转点都不给：留着只会让人以为能拖。
                        item.Key.SetCurrentDrawPointType(drawEditPointType);
                        item.Key.SetIgnorePointsAll();
                    }
                    else if (item.Value.cPDFEditArea is CPDFEditTextArea)
                    {
                        item.Key.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType);
                    }
                    else
                    {
                        if (selectedEditAreaIndex == cropIndex)
                        {
                            item.Key.SetIgnorePoints(ignorePoints);
                        }
                        else
                        {
                            item.Key.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType, false);
                        }
                    }

                    item.Key.Draw();
                    break;
                }
            }
        }

        /// <summary>
        /// Get the selected box of an annotation according to the index
        /// </summary>
        public SelectedRect GetEditAreaForIndex(int pageIndex, int editAreaIndex)
        {
            foreach (KeyValuePair<SelectedRect, EditAreaObject> item in editArea)
            {
                if (pageIndex == item.Value.PageIndex &&
                    editAreaIndex == item.Value.EditAreaIndex)
                {
                    return item.Key;
                }
            }
            return null;
        }

        /// <summary>
        /// Index Get List Value
        /// </summary>
        /// <param name="pageIndex"></param>
        /// <param name="editAreaIndex"></param>
        /// <returns></returns>
        public EditAreaObject GetSelectedForIndex(int pageIndex, int editAreaIndex)
        {
            foreach (KeyValuePair<SelectedRect, EditAreaObject> item in editArea)
            {
                if (pageIndex == item.Value.PageIndex &&
                    editAreaIndex == item.Value.EditAreaIndex)
                {
                    return item.Value;
                }
            }
            return null;
        }

        public void SetCurrentEditType(CPDFEditType editType)
        {
            baseContentEditType = editType & ~(CPDFEditType.EditAILayout | CPDFEditType.EditAITable);
            UpdateContentEditType();
        }

        /// <summary>
        /// Asked before AI layout or table recognition starts: when the AI options are switched on
        /// in content editing, and when content editing begins with them already on. Returns true
        /// to go ahead. The AI worker reads the saved file, so a host makes sure the document has
        /// no unsaved changes here (asking the user to save). Null always allows.
        /// </summary>
        public Func<bool> AIEditStarting { get; set; }

        /// <summary>
        /// Raised when the tool turned the AI options off itself because <see cref="AIEditStarting"/>
        /// refused; option panels read them again.
        /// </summary>
        public event EventHandler AIEditOptionsChanged;

        /// <summary>
        /// Sets the AI options. In content editing any change that leaves an AI option on - the
        /// first one, a second one, or another one instead - re-parses every page with AI from
        /// the saved file, so the host confirms first (<see cref="AIEditStarting"/>). Returns
        /// false when it refused; the options are then left as they were and nothing is re-parsed.
        /// </summary>
        public bool SetAIEditOptions(bool enableLayoutAnalysis, bool enableTableRecognition)
        {
            if (enableLayoutAnalysis == isAILayoutAnalysisEnabled && enableTableRecognition == isAITableRecognitionEnabled)
                return true;
            bool needsConfirm = currentModel == ToolType.ContentEdit && (enableLayoutAnalysis || enableTableRecognition);
            if (needsConfirm && AIEditStarting != null && !AIEditStarting())
            {
                // The panel shows what the user just clicked; put it back to the unchanged options.
                // Nothing is re-parsed, so the edit boxes on screen stay valid.
                AIEditOptionsChanged?.Invoke(this, EventArgs.Empty);
                return false;
            }
            isAILayoutAnalysisEnabled = enableLayoutAnalysis;
            isAITableRecognitionEnabled = enableTableRecognition;
            // The options did change: every page is re-parsed, so the boxes built on the old parse go.
            if (currentModel == ToolType.ContentEdit)
            {
                CleanEditAreasForReparse();
            }
            UpdateContentEditType();
            return true;
        }

        /// <summary>
        /// Called as content editing begins, before the viewer starts preparing pages: with the AI
        /// options on, the host confirms first, and they are turned off when it refuses.
        /// </summary>
        internal void ConfirmAIEditOnContentEditStart()
        {
            if ((isAILayoutAnalysisEnabled || isAITableRecognitionEnabled) && !ConfirmAIEditStart())
                UpdateContentEditType();
        }

        /// <summary>
        /// Asks the host whether AI recognition may start; on a refusal turns both AI options off
        /// (the caller applies the edit type) and tells the option panels.
        /// </summary>
        private bool ConfirmAIEditStart()
        {
            if (!isAILayoutAnalysisEnabled && !isAITableRecognitionEnabled)
                return true;
            Func<bool> starting = AIEditStarting;
            if (starting == null || starting())
                return true;
            isAILayoutAnalysisEnabled = false;
            isAITableRecognitionEnabled = false;
            AIEditOptionsChanged?.Invoke(this, EventArgs.Empty);
            return false;
        }

        /// <summary>
        /// Drops every edit box, the selection and the multi-selection built on the current edit
        /// pages.
        /// </summary>
        /// <remarks>
        /// Changing the AI options makes the viewer re-parse each page into a new edit page and
        /// destroy the old one. Boxes built on the old parse would stay on screen for the seconds
        /// AI recognition takes, and a click on one would reach a destroyed native object. The
        /// boxes come back from the new edit pages as each page is ready.
        /// Turning the options off is handled the same way: the page is re-parsed just the same,
        /// and the table boxes from the AI parse would otherwise outlive it.
        /// </remarks>
        private void CleanEditAreasForReparse()
        {
            // The caret lives in the edit layer that CleanEditView empties, so it has to be found
            // and stopped first; its timer would keep firing on a detached visual otherwise.
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
            caretVisual?.StopTimer();

            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(
                PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            multiSelectedRect?.ClearDraw();
            multiSelectedRect?.Children.Clear();
            multiSelectedRect?.CleanMulitSelectedRect();
            editAreaList.Clear();
            editAreaMultiIndex.Clear();

            currentEditAreaObject = null;
            startSelectedRect = null;
            startSelectedEditAreaObject = null;
            startSelectedIndex = -1;
            startSelectedPageIndex = -1;
            lastHoverRect = null;
            pendingEditRenderArea = null;
            cachePathList.Clear();
            image.Clear();
            text.Clear();
            path.Clear();
            SelectedEditAreaForIndex(-1, -1);
            CleanEditView();
        }

        public bool GetIsAILayoutAnalysisEnabled()
        {
            return isAILayoutAnalysisEnabled;
        }

        public bool GetIsAITableRecognitionEnabled()
        {
            return isAITableRecognitionEnabled;
        }

        private void UpdateContentEditType()
        {
            CPDFEditType aiEditTypes = CPDFEditType.None;
            if (isAILayoutAnalysisEnabled)
                aiEditTypes |= CPDFEditType.EditAILayout;
            if (isAITableRecognitionEnabled)
                aiEditTypes |= CPDFEditType.EditAITable;

            // 本层保留缩小后的集合，它只决定 SetEditTextRect 画哪些框。
            contentEditType = baseContentEditType | aiEditTypes;

            // 交给 Viewer 的必须是解析用的完整集合：SetContentEditType 的语义是"按这个类型解析
            // 页面"，类型一变就会销毁编辑页重建并清空 Undo 栈。工具栏点"添加文字"时把它缩成
            // EditText，等于让整页重新解析一次——编辑区全部作废（工具层手上的成了野指针，下一
            // 次点击直接崩），Undo 历史也被清掉，而我们真正想要的只是少画几个框。
            PDFViewer.SetContentEditType(CPDFEditType.EditText | CPDFEditType.EditImage
                | CPDFEditType.EditPath | aiEditTypes);
        }

        private CPDFEditTextArea GetTextArea(EditAreaObject editAreaObject)
        {
            return editAreaObject?.GetTextArea();
        }

        /// <summary>
        /// 取正在编辑的那个表格单元格的边框，直接算成视图坐标。
        /// </summary>
        /// <remarks>
        /// 要的是单元格的几何（GetCellFrame），不是单元格里文字块的包围盒——后者只贴着
        /// 文字，空格子还会缩成一点。行列是命中单元格时记下的。
        ///
        /// 换算放在这里而不是交给 CaretVisual：它缓存的 zoom / paintOffset 只在选中时更新，
        /// 全选文字时 zoom 还会被设成 0，用那两个值换算会让框朝页面原点塌缩。
        /// </remarks>
        private Rect GetActiveTableCellViewRect()
        {
            CPDFEditTableArea tableArea = currentEditAreaObject?.cPDFEditArea as CPDFEditTableArea;
            if (tableArea == null
                || currentEditAreaObject.ActiveCellRow < 0
                || currentEditAreaObject.ActiveCellColumn < 0
                || currentZoom <= 0)
            {
                return Rect.Empty;
            }

            return GetTableCellViewRect(tableArea, currentEditAreaObject.ActiveCellRow,
                currentEditAreaObject.ActiveCellColumn, currentEditAreaObject.PageBound);
        }

        /// <summary>
        /// 把某个单元格算成视图矩形。
        /// </summary>
        private Rect GetTableCellViewRect(CPDFEditTableArea tableArea, int row, int col, Rect pageBound)
        {
            if (tableArea == null || row < 0 || col < 0 || currentZoom <= 0
                || pageBound.Width <= 0 || pageBound.Height <= 0)
            {
                return Rect.Empty;
            }

            Rect cellPdfRect = DeflateRect(
                SnapRectToTableBorders(tableArea, GetTableCellOuterRect(tableArea, row, col)),
                CellFrameInset);
            Rect cellRect = DpiHelper.PDFRectToStandardRect(cellPdfRect);
            if (cellRect.Width <= 0 || cellRect.Height <= 0)
            {
                return Rect.Empty;
            }

            Rect viewRect = new Rect(
                cellRect.X * currentZoom + pageBound.X,
                cellRect.Y * currentZoom + pageBound.Y,
                cellRect.Width * currentZoom,
                cellRect.Height * currentZoom);

            // 描边是以矩形边线为中心画的，再让开半个画笔宽度，整条蓝线才完全在格子里。
            const double halfPenWidth = 1.0;
            if (viewRect.Width > halfPenWidth * 2 && viewRect.Height > halfPenWidth * 2)
            {
                viewRect = new Rect(
                    viewRect.X + halfPenWidth, viewRect.Y + halfPenWidth,
                    viewRect.Width - halfPenWidth * 2, viewRect.Height - halfPenWidth * 2);
            }

            return viewRect;
        }

        /// <summary>
        /// 单元格框相对单元格外框的内缩量（PDF 点）。
        /// </summary>
        /// <remarks>
        /// 往里让 1pt：既不压住表格线，也不会和停在内容区边界上的文字光标重合。
        /// 用 PDF 单位而不是像素，缩放时留白比例才一致。
        /// </remarks>
        private const double CellFrameInset = 1.0;

        /// <summary>
        /// 把单元格矩形扩到与相邻单元格之间的中线，得到"看上去那一格"的范围。
        /// </summary>
        /// <remarks>
        /// GetCellFrame 给的矩形在相邻两格之间留了一条沟，表格线就画在沟里。直接用它，
        /// 左上会贴着线、右下却空出一截。所以每条边都找同行/同列的相邻单元格，取两者之间的
        /// 中线；没有邻居的边（表格最外圈）用表格自身的边界。
        /// </remarks>
        private static Rect GetTableCellOuterRect(CPDFEditTableArea tableArea, int row, int col)
        {
            Rect cellRect = DataConversionForWPF.CRectConversionForRect(tableArea.GetCellFrame(row, col));
            if (cellRect.Width <= 0 || cellRect.Height <= 0)
            {
                return cellRect;
            }

            Rect tableRect = DataConversionForWPF.CRectConversionForRect(tableArea.GetFrame());
            int rowCount = tableArea.GetRowCount();
            int colCount = tableArea.GetColumnCount();
            const double tolerance = 0.01;

            double left = tableRect.Width > 0 ? tableRect.Left : cellRect.Left;
            double right = tableRect.Width > 0 ? tableRect.Right : cellRect.Right;
            double top = tableRect.Height > 0 ? tableRect.Top : cellRect.Top;
            double bottom = tableRect.Height > 0 ? tableRect.Bottom : cellRect.Bottom;

            for (int index = col - 1; index >= 0; index--)
            {
                Rect neighbor = DataConversionForWPF.CRectConversionForRect(tableArea.GetCellFrame(row, index));
                if (neighbor.Width > 0 && neighbor.Right <= cellRect.Left + tolerance)
                {
                    left = (neighbor.Right + cellRect.Left) / 2;
                    break;
                }
            }

            for (int index = col + 1; index < colCount; index++)
            {
                Rect neighbor = DataConversionForWPF.CRectConversionForRect(tableArea.GetCellFrame(row, index));
                if (neighbor.Width > 0 && neighbor.Left >= cellRect.Right - tolerance)
                {
                    right = (cellRect.Right + neighbor.Left) / 2;
                    break;
                }
            }

            for (int index = row - 1; index >= 0; index--)
            {
                Rect neighbor = DataConversionForWPF.CRectConversionForRect(tableArea.GetCellFrame(index, col));
                if (neighbor.Height > 0 && neighbor.Bottom <= cellRect.Top + tolerance)
                {
                    top = (neighbor.Bottom + cellRect.Top) / 2;
                    break;
                }
            }

            for (int index = row + 1; index < rowCount; index++)
            {
                Rect neighbor = DataConversionForWPF.CRectConversionForRect(tableArea.GetCellFrame(index, col));
                if (neighbor.Height > 0 && neighbor.Top >= cellRect.Bottom - tolerance)
                {
                    bottom = (cellRect.Bottom + neighbor.Top) / 2;
                    break;
                }
            }

            return right > left && bottom > top
                ? new Rect(left, top, right - left, bottom - top)
                : cellRect;
        }

        /// <summary>
        /// 把矩形四条边吸附到表格实际画出来的边框线上。
        /// </summary>
        /// <remarks>
        /// 这张表的网格整体比画出来的线小，误差在右/下累积，所以吸附阈值按单元格尺寸给
        /// （上限三分之一边长），小阈值会让右/下两条边吸不上、留出一大块空白。密集表格里
        /// 三分之一边长也不会吸到隔壁那条线上去。
        ///
        /// 边框的 Position 是未翻转的 PDF 坐标：竖线直接是 x，横线要翻成自上而下的 y——
        /// 用表格自身上下边界和横线极值做线性映射，不去查页高。
        /// </remarks>
        private static Rect SnapRectToTableBorders(CPDFEditTableArea tableArea, Rect pdfRect)
        {
            if (pdfRect.Width <= 0 || pdfRect.Height <= 0)
            {
                return pdfRect;
            }

            List<CPDFTableBorderInfo> borders = tableArea.GetBorders();
            Rect tableRect = DataConversionForWPF.CRectConversionForRect(tableArea.GetFrame());
            if (borders == null || borders.Count == 0 || tableRect.Height <= 0)
            {
                return pdfRect;
            }

            List<double> verticalX = borders
                .Where(item => item.Orientation == CPDFTableBorderOrientation.Vertical)
                .Select(item => (double)item.Position).ToList();
            List<double> horizontalRaw = borders
                .Where(item => item.Orientation != CPDFTableBorderOrientation.Vertical)
                .Select(item => (double)item.Position).ToList();

            double snapX = pdfRect.Width / 3;
            double left = SnapToNearest(verticalX, pdfRect.Left, snapX);
            double right = SnapToNearest(verticalX, pdfRect.Right, snapX);

            double top = pdfRect.Top;
            double bottom = pdfRect.Bottom;
            if (horizontalRaw.Count >= 2)
            {
                double rawMin = horizontalRaw.Min();
                double rawMax = horizontalRaw.Max();
                if (rawMax - rawMin > 0)
                {
                    // 横线最高的那条对应表格顶边，最低的对应底边。
                    double scale = tableRect.Height / (rawMax - rawMin);
                    List<double> horizontalY = horizontalRaw
                        .Select(raw => tableRect.Top + (rawMax - raw) * scale).ToList();
                    double snapY = pdfRect.Height / 3;
                    top = SnapToNearest(horizontalY, pdfRect.Top, snapY);
                    bottom = SnapToNearest(horizontalY, pdfRect.Bottom, snapY);
                }
            }

            return right > left && bottom > top
                ? new Rect(left, top, right - left, bottom - top)
                : pdfRect;
        }

        private static double SnapToNearest(List<double> positions, double value, double maxDistance)
        {
            double best = value;
            double bestDistance = maxDistance;
            foreach (double position in positions)
            {
                double distance = Math.Abs(position - value);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = position;
                }
            }

            return best;
        }

        private static Rect DeflateRect(Rect rect, double inset)
        {
            return rect.Width > inset * 2 && rect.Height > inset * 2
                ? new Rect(rect.X + inset, rect.Y + inset, rect.Width - inset * 2, rect.Height - inset * 2)
                : rect;
        }

        /// <summary>
        /// 更新鼠标悬停的表格单元格提示框。
        /// </summary>
        /// <remarks>
        /// 只有悬停的格子变了才重绘：光标的闪烁是跟着同一次绘制走的，鼠标每动一下都重绘
        /// 会把闪烁节奏打乱。
        /// </remarks>
        /// <summary>
        /// 鼠标离开页面时收掉悬停提示框。
        /// </summary>
        public void CleanHoverTableCell()
        {
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
            if (caretVisual != null && caretVisual.SetHoverCellRect(Rect.Empty))
            {
                caretVisual.Draw(true);
            }
        }

        private void UpdateHoverTableCell(Point point)
        {
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
            if (caretVisual == null)
            {
                return;
            }

            if (caretVisual.SetHoverCellRect(GetHoverTableCellViewRect(point)))
            {
                caretVisual.Draw(true);
            }
        }

        /// <summary>
        /// 取鼠标位置下那个表格单元格的视图矩形，没停在表格上就返回空矩形。
        /// </summary>
        private Rect GetHoverTableCellViewRect(Point point)
        {
            if (currentModel != ToolType.ContentEdit || currentZoom <= 0)
            {
                return Rect.Empty;
            }

            PDFViewer.GetePointToPage(point, out RenderData renderData, out Point pagePoint);
            if (renderData == null || renderData.CPDFEditPageObj == null)
            {
                return Rect.Empty;
            }

            Point pdfPoint = DpiHelper.StandardPointToPDFPoint(
                new Point(pagePoint.X / currentZoom, pagePoint.Y / currentZoom));
            List<CPDFEditArea> editAreas = renderData.CPDFEditPageObj.GetEditAreaList();
            if (editAreas == null)
            {
                return Rect.Empty;
            }

            foreach (CPDFEditArea editArea in editAreas)
            {
                CPDFEditTableArea tableArea = editArea as CPDFEditTableArea;
                // 先用表格外框排除：鼠标每动一下都要跑这段，不能对每张表都逐格问一遍 SDK。
                if (tableArea == null || !GetEditAreaPdfRect(tableArea).Contains(pdfPoint))
                {
                    continue;
                }

                if (TryHitTestTableCell(tableArea, pdfPoint, out int row, out int col))
                {
                    return GetTableCellViewRect(tableArea, row, col, renderData.PageBound);
                }
            }

            return Rect.Empty;
        }

        private CPDFEditTextArea HitTestTableCell(EditAreaObject editAreaObject, Point point)
        {
            CPDFEditTableArea tableArea = editAreaObject?.cPDFEditArea as CPDFEditTableArea;
            if (tableArea == null || currentZoom <= 0)
            {
                return null;
            }

            Point pagePoint = new Point(
                (point.X - editAreaObject.PageBound.X) / currentZoom,
                (point.Y - editAreaObject.PageBound.Y) / currentZoom);
            Point pdfPoint = DpiHelper.StandardPointToPDFPoint(pagePoint);

            if (TryHitTestTableCell(tableArea, pdfPoint, out int row, out int col))
            {
                editAreaObject.ActiveCellRow = row;
                editAreaObject.ActiveCellColumn = col;
                return tableArea.GetCellTextArea(row, col);
            }

            editAreaObject.ActiveCellRow = -1;
            editAreaObject.ActiveCellColumn = -1;
            return null;
        }

        /// <summary>
        /// 找出 PDF 坐标落在表格的哪一格。
        /// </summary>
        private static bool TryHitTestTableCell(CPDFEditTableArea tableArea, Point pdfPoint, out int row, out int col)
        {
            row = -1;
            col = -1;
            if (tableArea == null)
            {
                return false;
            }

            for (int rowIndex = 0; rowIndex < tableArea.GetRowCount(); rowIndex++)
            {
                for (int colIndex = 0; colIndex < tableArea.GetColumnCount(); colIndex++)
                {
                    Rect cellFrame = DataConversionForWPF.CRectConversionForRect(
                        tableArea.GetCellFrame(rowIndex, colIndex));
                    if (cellFrame.Contains(pdfPoint))
                    {
                        row = rowIndex;
                        col = colIndex;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Refresh the current edit data
        /// </summary>
        /// <param name="currentRenderFrame"></param>
        public void SetEditTextRect(RenderFrame currentRenderFrame)
        {
            if (currentRenderFrame == null)
                return;

            lastSelectedRect = null;
            editArea.Clear();
            hitTestRects.Clear();
            image.Clear();
            text.Clear();
            path.Clear();

            BaseLayer customizeLayer = PDFViewer.GetViewForTag(textEditTag);
            customizeLayer.Children.Clear();
            operateChildrenIndex = -1;
            CaretVisual caretVisual = new CaretVisual(GetDefaultDrawParam());
            customizeLayer.Children.Add(caretVisual);

            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            foreach (RenderData item in currentRenderFrame.GetRenderDatas())
            {
                if (item.CPDFEditPageObj == null)
                    continue;

                foreach (CPDFEditArea editArea in item.CPDFEditPageObj.GetEditAreaList().AsEnumerable().Reverse())
                {
                    if (editArea is CPDFEditPathArea)
                    {
                        if (!cachePathList.Contains(editArea))
                            continue;
                    }

                    SelectedRect selectedRect = new SelectedRect(GetDefaultDrawParam(), SelectedType.PDFEdit);
                    selectedRect.SetEditPen(editPen, editHoverPen);
                    selectedRect.SetDrawMoveType(DrawMoveType.kReferenceLine);
                    customizeLayer.Children.Add(selectedRect);

                    Rect editAreaRect = new Rect();
                    if (editArea.Type == CPDFEditType.EditImage)
                    {
                        if ((contentEditType & CPDFEditType.EditImage) != CPDFEditType.EditImage)
                        {
                            continue;
                        }

                        editAreaRect = DataConversionForWPF.CRectConversionForRect((editArea as CPDFEditImageArea).GetClipRect());
                    }
                    else if (editArea.Type == CPDFEditType.EditText)
                    {
                        if ((contentEditType & CPDFEditType.EditText) != CPDFEditType.EditText)
                        {
                            continue;
                        }

                        editAreaRect = DataConversionForWPF.CRectConversionForRect(editArea.GetFrame());
                    }
                    else if (editArea.Type == CPDFEditType.EditPath)
                    {
                        if ((contentEditType & CPDFEditType.EditPath) != CPDFEditType.EditPath)
                        {
                            continue;
                        }

                        editAreaRect = DataConversionForWPF.CRectConversionForRect((editArea as CPDFEditPathArea).GetClipRect());
                    }
                    else if (editArea.Type == CPDFEditType.EditAITable)
                    {
                        editAreaRect = DataConversionForWPF.CRectConversionForRect(editArea.GetFrame());
                    }
                    else
                    {
                        continue;
                    }

                    editAreaRect.X = (editAreaRect.X) * currentZoom;
                    editAreaRect.Y = (editAreaRect.Y) * currentZoom;
                    editAreaRect.Width *= currentZoom;
                    editAreaRect.Height *= currentZoom;
                    editAreaRect = DpiHelper.PDFRectToStandardRect(editAreaRect);
                    editAreaRect.X += item.PageBound.X;
                    editAreaRect.Y += item.PageBound.Y;

                    if (editArea is CPDFEditPathArea)
                    {
                        selectedRect.RectMinHeight = 1;
                        selectedRect.RectMinWidth = 1;
                    }

                    selectedRect.SetRectPadding(5);
                    selectedRect.SetRect(editAreaRect, currentZoom);
                    selectedRect.SetMaxRect(item.PageBound);
                    selectedRect.SetIgnorePointsAll();
                    if ((editArea is CPDFEditPathArea))
                    {
                        if (multiSelectedRect.selectedRects.Count==0)
                        {
                            selectedRect.Draw();
                        }

                        selectedRect.IsPath = true;
                    }
                    else
                    {
                        selectedRect.Draw();
                    }

                    EditAreaObject editAreaObject = new EditAreaObject();
                    editAreaObject.ControlType = PointControlType.None;
                    editAreaObject.cPDFEditArea = editArea;
                    editAreaObject.cPDFEditPage = item.CPDFEditPageObj;
                    editAreaObject.PageIndex = item.PageIndex;
                    editAreaObject.EditAreaIndex = item.CPDFEditPageObj.GetEditAreaList().IndexOf(editArea);

                    editAreaObject.PageBound = item.PageBound;
                    editAreaObject.PaintRect = item.PaintRect;

                    this.editArea.Add(selectedRect, editAreaObject);
                    switch (editArea.Type)
                    {
                        case CPDFEditType.None:
                            break;
                        case CPDFEditType.EditText:
                            text.Add(selectedRect);
                            break;
                        case CPDFEditType.EditImage:
                            image.Add(selectedRect);
                            break;
                        case CPDFEditType.EditPath:
                            path.Add(selectedRect);
                            break;
                        case CPDFEditType.EditAITable:
                            text.Add(selectedRect);
                            break;
                        default:
                            break;
                    }
                }
            }

            hitTestRects.AddRange(text);
            hitTestRects.AddRange(image);
            hitTestRects.AddRange(path);
        }

        public void DrawStartTextEdit(SelectedRect selectedRect, EditAreaObject editAreaObject)
        {
            Point point = Mouse.GetPosition(this);
            if (!GetIsCropMode())
            {
                if (editAreaObject.cPDFEditArea is CPDFEditTableArea)
                {
                    // 表格不支持拉伸，同上。
                    selectedRect.SetCurrentDrawPointType(drawEditPointType);
                    selectedRect.SetIgnorePointsAll();
                }
                else if (editAreaObject.cPDFEditArea is CPDFEditTextArea)
                {
                    //Crop judgment point position
                    selectedRect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType);
                }
                else
                {
                    selectedRect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType, false);
                }

            }
            if (selectedRect != null)
            {
                selectedRect.Draw();
                selectedRect.OnMouseLeftButtonDown(point);
                isDrawSelectRect = true;
            }
        }

        public void DrawMoveTextEdit(SelectedRect selectedRect, bool selectText)
        {
            Point point = Mouse.GetPosition(this);
            if (selectedRect != null && lastSelectedRect != null)
            {
                //CleanDraw();
                if (selectText)
                {
                    editArea.TryGetValue(lastSelectedRect, out EditAreaObject editAreaObject);
                    CPDFEditTextArea textArea = GetTextArea(editAreaObject);
                    if (textArea != null)
                    {
                        Rect checkRect = selectedRect.GetDrawRect();
                        if (point.X > checkRect.Right)
                        {
                            point.X = checkRect.Right;
                        }
                        if (point.X < checkRect.Left)
                        {
                            point.X = checkRect.Left;
                        }
                        if (point.Y > checkRect.Bottom)
                        {
                            point.Y = checkRect.Bottom;
                        }
                        if (point.Y < checkRect.Top)
                        {
                            point.Y = checkRect.Top;
                        }
                        Point startPoint = new Point(pressPoint.X - editAreaObject.PageBound.X, pressPoint.Y - editAreaObject.PageBound.Y);
                        Point endPoint = new Point(point.X - editAreaObject.PageBound.X, point.Y - editAreaObject.PageBound.Y);
                        SelectText(textArea, startPoint, endPoint);
                        CleanDraw();
                    }
                }
                else
                {
                    selectedRect.SetOutSideScaling(isOutSideScaling);
                    selectedRect.OnMouseMove(point, out bool Tag, PDFViewer.ActualWidth, PDFViewer.ActualHeight);
                    if (selectedEditAreaIndex == cropIndex)
                    {
                        //Refresh ClipRect
                        ClipThickness = selectedRect.GetClipThickness();
                    }
                    else
                    {
                        //reduction
                        ClipThickness = new Thickness(0, 0, 0, 0);
                    }

                    selectedRect.Draw();
                }
            }
        }

        public void DrawMoveMultiTextEdit(MultiSelectedRect selectedRect)
        {
            if (!CanEditSelectedPages()) return;
            //Point point = Mouse.GetPosition(this);
            //if (selectedRect != null)
            //{
            //        selectedRect.OnMouseMove(point, out bool Tag, PDFViewer.ActualWidth, PDFViewer.ActualHeight);
            //        selectedRect.Draw();
            //}
        }
        /// <summary>
        /// Mouse click to select text
        /// </summary>
        /// <param name="clickPoint">
        /// Mouse click position
        /// </param>
        /// <param name="isWord">
        /// If true, select the word; if false, select the line
        /// </param>
        public void HandleTextSelectClick(SelectedRect selectedRect, bool isWord)
        {
            Point point = Mouse.GetPosition(this);
            if (selectedRect != null && lastSelectedRect != null)
            {
                editArea.TryGetValue(lastSelectedRect, out EditAreaObject editAreaObject);
                CPDFEditTextArea textArea = GetTextArea(editAreaObject);
                if (textArea != null)
                {
                    Rect checkRect = selectedRect.GetDrawRect();
                    if (point.X > checkRect.Right)
                    {
                        point.X = checkRect.Right;
                    }
                    if (point.X < checkRect.Left)
                    {
                        point.X = checkRect.Left;
                    }
                    if (point.Y > checkRect.Bottom)
                    {
                        point.Y = checkRect.Bottom;
                    }
                    if (point.Y < checkRect.Top)
                    {
                        point.Y = checkRect.Top;
                    }
                    Point clickPoint = new Point(point.X - editAreaObject.PageBound.X, point.Y - editAreaObject.PageBound.Y);
                    Point zoomPoint = new Point(clickPoint.X / currentZoom, clickPoint.Y / currentZoom);
                    Point rawPoint = DpiHelper.StandardPointToPDFPoint(zoomPoint);
                    List<Rect> selectLineRects = new List<Rect>();
                    if (isWord)
                    {
                        Rect rawRect = DataConversionForWPF.CRectConversionForRect(
                            textArea.GetRectForWordAtPos(DataConversionForWPF.PointConversionForCPoint(rawPoint))
                            );
                        textArea.GetLastSelectChars();
                        selectLineRects.Add(rawRect);
                    }
                    else
                    {
                        textArea.GetSectionAtPos(DataConversionForWPF.PointConversionForCPoint(rawPoint));

                        foreach (CRect item in textArea.SelectLineRects)
                        {
                            selectLineRects.Add(DataConversionForWPF.CRectConversionForRect(item));
                        }
                    }
                    CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
                    caretVisual.SetSelectRect(selectLineRects);
                    caretVisual.Draw(true, false);
                    caretVisual.StopCaret();
                }
            }
        }

        public void DrawEndTextEdit(SelectedRect selectedRect)
        {
            Point point = Mouse.GetPosition(this);

            if (selectedRect != null)
            {
                pressPoint = new Point();
                selectedRect.OnMouseLeftButtonUp(point);
                selectedRect.Draw();
                EditAreaObject editAreaObject = GetEditAreaObjectForRect(selectedRect);
                if (editAreaObject != null)
                {
                    CPDFEditTextArea textArea = GetTextArea(editAreaObject);
                    if (textArea != null)
                    {
                        DrawCaretVisualArea(textArea);
                    }
                }
            }
        }

        /// <summary>
        /// Get the text editing object of the specified coordinates
        /// </summary>
        /// <returns>
        /// Return the text editing object of the specified coordinates
        /// </returns>
        public EditAreaObject GetHitTestAreaObject(Point point)
        {
            SelectedRect selectedRect = null;
            foreach (var item in hitTestRects.ToArray())
            {
                int hitIndex = (int)item.GetHitControlIndex(point);
                if (hitIndex != -1)
                {
                    selectedRect = item;
                    break;
                }
            }
            if (selectedRect == null)
            {
                return null;
            }

            if (editArea.TryGetValue(selectedRect, out EditAreaObject editAreaObject))
            {
                return editAreaObject;
            }
            else
            {
                return null;
            }
        }


        /// <summary>
        /// Update the background content of a region
        /// </summary>
        /// <param name="renderData">
        /// The key is the page number, and the value is the area to be updated
        /// </param>
        /// <param name="PaintRect">
        /// The area to be updated
        /// </param>
        /// <returns>是否至少有一页被局部补丁接受；false 表示调用方要整页刷新兜底。</returns>
        private bool DrawUpdateText(Dictionary<int, Rect> renderData, Rect PaintRect)
        {
            // 渲染永远画当下状态，所以顺手就能把欠账结清：同一页时并进本次区域。这样同步编辑、
            // Undo/Redo 补丁、延迟 flush 各条路径都一致，调用方不必知道有欠账这回事。
            if (pendingEditRenderPage >= 0 && pendingEditRenderRect != Rect.Empty
                && renderData.TryGetValue(pendingEditRenderPage, out Rect sameRegionRect))
            {
                renderData[pendingEditRenderPage] = Rect.Union(sameRegionRect, pendingEditRenderRect);
                pendingEditRenderPage = -1;
                pendingEditRenderRect = Rect.Empty;
                pendingEditRenderPageBound = Rect.Empty;
            }

            long traceId = PDFViewer != null
                ? PDFViewer.BeginEditRenderBitmapTrace(renderData.Keys, "TextEdit.DrawUpdateText")
                : 0;
            int Tag = PDFViewer.GetBackgroundTag();
            BaseLayer baseLayer = PDFViewer.GetViewForTag(Tag);
            Dictionary<int, RenderedPageData> renderedPages = new Dictionary<int, RenderedPageData>();
            bool patched = false;
            try
            {
                if (baseLayer != null)
                {
                    // renderAnnot 跟随隐藏注释开关。编辑模式下注释是由 SDK 烤进页面位图的，
                    // 这里无条件传 true，会让隐藏的注释在编辑那一刻被重新画回局部区域。
                    (baseLayer as BackgroundLayer).ReDrawBackgroundForBuffer(ActualHeight, ActualWidth, PDFViewer.GetDocument(), renderData, PaintRect, currentZoom, PDFViewer.GetDrawModes(), PDFViewer.GetPDFBackground(), PDFViewer.GetIsShowAnnot(), true, renderedPages);
                }
                foreach (var kv in renderData)
                {
                    RenderedPageData rpd;
                    if (renderedPages.TryGetValue(kv.Key, out rpd))
                        patched |= PDFViewer.TryPatchEditPageCache(kv.Key, kv.Value, rpd.ImageData, rpd.Width, rpd.Height);
                    else
                        patched |= PDFViewer.TryPatchEditPageCache(kv.Key, kv.Value);
                }

                return patched;
            }
            finally
            {
                if (traceId > 0)
                    PDFViewer.EndEditRenderBitmapTrace(traceId);
            }
        }

        public EditAreaObject GetEditAreaObjectForRect(SelectedRect selectedRect)
        {
            if (selectedRect == null)
            {
                return null;
            }
            EditAreaObject editAreaObject;
            editArea.TryGetValue(selectedRect, out editAreaObject);
            return editAreaObject;
        }

        public EditAreaObject GetEditAreaObjectListForRect(SelectedRect selectedRect)
        {
            if (selectedRect == null)
            {
                return null;
            }
            EditAreaObject editAreaObject;
            editAreaList.TryGetValue(selectedRect, out editAreaObject);
            return editAreaObject;
        }

        public EditAreaObject GetEditAreaObjectListForIndex(int pageIndex, int editIndex)
        {
            if (editAreaList == null || editAreaList.Count == 0)
            {
                return null;
            }

            foreach (EditAreaObject editArea in editAreaList.Values)
            {
                if (editArea.PageIndex == pageIndex && editArea.EditAreaIndex == editIndex)
                {
                    return editArea;
                }
            }

            return null;
        }

        public SelectedRect GetSelectedRectForEditAreaObject(CPDFEditArea editAreaObject)
        {
            if (editAreaObject == null)
            {
                return null;
            }
            foreach (var item in editArea)
            {
                if (item.Value.cPDFEditArea == editAreaObject || item.Value.GetTextArea() == editAreaObject)
                {
                    return item.Key;
                }
            }
            return null;
        }

        public SelectedRect GetLastSelectedRect()
        {
            return lastSelectedRect;
        }

        public MultiSelectedRect GetMultiSelectedRect()
        {
            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            return multiSelectedRect;
        }

        /// <summary>
        /// 清掉未选中路径上的蓝色虚线编辑框。
        /// </summary>
        /// <remarks>
        /// 路径的编辑框只为 cachePathList 里的路径而建，所以连登记带已经画出来的框一起清；
        /// hitTestRects 也要摘掉，否则这次点击还会命中残留的框，把路径重新选起来。
        /// 已经选中的路径要留着：右键菜单就是冲它来的，清掉等于右键把选中态取消了。
        /// </remarks>
        private void CleanPathEditRects()
        {
            List<SelectedRect> dropRects = new List<SelectedRect>();
            List<CPDFEditPathArea> keepPathAreas = new List<CPDFEditPathArea>();
            foreach (KeyValuePair<SelectedRect, EditAreaObject> item in editArea)
            {
                if (!(item.Value?.cPDFEditArea is CPDFEditPathArea pathArea))
                    continue;

                if (item.Key == lastSelectedRect || item.Key.GetIsSelected())
                {
                    keepPathAreas.Add(pathArea);
                }
                else
                {
                    dropRects.Add(item.Key);
                }
            }

            foreach (SelectedRect dropRect in dropRects)
            {
                dropRect.ClearDraw();
                hitTestRects.Remove(dropRect);
                editArea.Remove(dropRect);
            }

            cachePathList.Clear();
            cachePathList.AddRange(keepPathAreas);
        }

        private void GetDrawPathList(Point point)
        {
            if ((contentEditType & CPDFEditType.EditPath) != CPDFEditType.EditPath)
                return;

            PDFViewer.GetePointToPage(point, out RenderData renderData, out Point pagePoint);
            pagePoint = new Point(pagePoint.X / currentZoom, pagePoint.Y / currentZoom);
            if (renderData == null || renderData.CPDFEditPageObj == null)
                return;

            foreach (CPDFEditArea editArea in renderData.CPDFEditPageObj.GetEditAreaList())
            {
                if (editArea is CPDFEditPathArea)
                {
                    CPDFEditPathArea pathArea = editArea as CPDFEditPathArea;
                    Rect rect = DataConversionForWPF.CRectConversionForRect(pathArea.GetClipRect());
                    rect = DpiHelper.PDFRectToStandardRect(rect);
                    if(rect.Width <=1)
                        rect.Width += 1;

                    if (rect.Height <= 1)
                        rect.Height += 1;

                    if (rect.Contains(pagePoint))
                    {
                        if (cachePathList.Contains(pathArea) == false)
                        {
                            cachePathList.Add(pathArea);
                            return;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Select
        /// </summary>
        /// <returns></returns>
        /// <param name="hitTestPath">
        /// 是否允许这次点击让路径进入编辑态。右键只为弹菜单，传 false，路径不应该冒出虚线框。
        /// </param>
        public void DrawTextEditDownEvent(bool drawCaret = true, bool hitTestPath = true)
        {
            if (!hitTestPath)
            {
                CleanPathEditRects();
            }

            bool tempSelectAllCharsForLine = selectAllCharsForLine;
            TextCompositionManager.RemoveTextInputHandler(this, TextInputEventHandler);
            TextCompositionManager.AddTextInputHandler(this, TextInputEventHandler);
            RefreshInputMethod();
            currentEditAreaObject = null;
            SetPastePoint(new Point(-1, -1));
            SelectedEditAreaForIndex(-1, -1);
            Point point = Mouse.GetPosition(this);
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));

            EditAreaObject editAreaObject = null;
            if (lastSelectedRect != null)
            {
                editArea.TryGetValue(lastSelectedRect, out editAreaObject);
                CPDFEditTextArea selectedTextArea = GetTextArea(editAreaObject);
                if (drawCaret && selectedTextArea != null)
                {
                    selectedTextArea.ClearSelectChars();
                    caretVisual.CleanSelectRectDraw();
                }
            }

            //Prioritize the selected status
            //List<SelectedRect> checkList = new List<SelectedRect>();
            //if (hitTestRects != null && hitTestRects.Count > 0)
            //{
            //    List<SelectedRect> checkedList = hitTestRects.AsEnumerable().Where(x => x.GetIsSelected() == true).ToList();
            //    List<SelectedRect> unCheckList = hitTestRects.AsEnumerable().Where(x => x.GetIsSelected() == false).ToList();

            //    checkList.AddRange(checkedList);
            //    checkList.AddRange(unCheckList);
            //}

            foreach (SelectedRect rect in hitTestRects)
            {
                rect.SetIsHover(false);
                rect.SetIsSelected(false);
                PointControlType pointControlType = PointControlType.None;
                if (GetIsCropMode())
                {
                    pointControlType = rect.GetHitCropControlIndex(point, false);
                }
                else
                {
                    pointControlType = rect.GetHitControlIndex(point);
                }

                editArea.TryGetValue(rect, out EditAreaObject editObject);
                if (pointControlType != PointControlType.None)
                {
                    if (editObject.cPDFEditArea is CPDFEditTableArea)
                    {
                        editObject.ActiveTextArea = HitTestTableCell(editObject, point);
                    }

                    if (lastSelectedRect != null)
                    {
                        if (!lastSelectedRect.Equals(rect))
                        {
                            caretVisual.CleanSelectRectDraw();
                            lastSelectedRect.SetIgnorePointsAll();
                            lastSelectedRect.SetIsSelected(false);
                            lastSelectedRect.Draw();
                            lastSelectedRect.DataChanged -= LastSelectedRect_DataChanged;

                            if (editAreaObject.cPDFEditArea is CPDFEditTextArea)
                            {
                                string chars = (editAreaObject.cPDFEditArea as CPDFEditTextArea).GetAllChars();
                                if (string.IsNullOrEmpty(chars))
                                {
                                    int index = ResolveEditAreaIndex(editAreaObject);
                                    editAreaObject.cPDFEditPage.RemoveEditArea(index);
                                    lastSelectedRect.ClearDraw();

                                    // Update the index of the currently selected object
                                    if (editObject.EditAreaIndex > index)
                                    {
                                        editObject.EditAreaIndex--;
                                    }
                                    List<CPDFEditArea> editAreas = editAreaObject.cPDFEditPage.GetEditAreaList(true);
                                    if (editAreas.Count > editObject.EditAreaIndex)
                                    {
                                        editObject.cPDFEditArea = editAreas[editObject.EditAreaIndex];
                                    }
                                }
                            }

                            lastSelectedRect = rect;
                            lastSelectedRect.DataChanged += LastSelectedRect_DataChanged;
                            if (!GetIsCropMode())
                            {
                                if (editObject.cPDFEditArea is CPDFEditTableArea)
                                {
                                    rect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType, false);
                                }
                                else if (editObject.cPDFEditArea is CPDFEditTextArea)
                                {
                                    rect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType);
                                }
                                else
                                {
                                    rect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType, false);
                                }

                            }

                            rect.SetIsSelected(true);
                            rect.Draw();
                        }
                        else
                        {
                            rect.SetIsSelected(true);
                        }
                    }
                    else
                    {
                        lastSelectedRect = rect;
                        lastSelectedRect.DataChanged += LastSelectedRect_DataChanged;
                        if (!GetIsCropMode())
                        {
                            if (editObject.cPDFEditArea is CPDFEditTableArea)
                            {
                                rect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType, false);
                            }
                            else if (editObject.cPDFEditArea is CPDFEditTextArea)
                            {
                                rect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType);
                            }
                            else
                            {
                                rect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType, false);
                            }
                        }
                        rect.SetIsSelected(true);
                        rect.Draw();
                    }

                    SelectedEditAreaForIndex(editObject.PageIndex, editObject.EditAreaIndex, drawCaret);
                    currentEditAreaObject = editObject;
                    currentEditAreaObject.ControlType = pointControlType;
                    if (pointControlType == PointControlType.Body)
                    {
                        CPDFEditTextArea textArea = GetTextArea(editObject);
                        if (textArea == null)
                        {
                            caretVisual.StopTimer();
                            caretVisual.CleanDraw();
                            pressPoint = point;
                            return;
                        }

                        caretVisual.SetCaretVisualArea(textArea, currentZoom, rect.GetMaxRect(), point);
                        if (tempSelectAllCharsForLine && !drawCaret)
                        {
                            caretVisual.SetZoom(0);
                            selectAllCharsForLine = true;
                        }

                        SetPastePoint(point);
                        caretVisual.StartTimer();
                        caretVisual.Draw(true, drawCaret);
                        if (!drawCaret)
                        {
                            caretVisual.StopCaret();
                        }

                        Point clickPoint = new Point((point.X - editObject.PageBound.X) / currentZoom, (point.Y - editObject.PageBound.Y) / currentZoom);
                        Point rawPoint = DpiHelper.StandardPointToPDFPoint(clickPoint);
                        rawHitPos = new CPoint((float)rawPoint.X, (float)rawPoint.Y);
                    }
                    else
                    {
                        caretVisual.StopTimer();
                        caretVisual.CleanDraw();
                        if (pointControlType != PointControlType.None)
                        {
                            CPDFEditTextArea textArea = GetTextArea(editObject);
                            if (textArea != null)
                            {
                                textArea.SelectAllChars();
                                selectAllCharsForLine = true;
                            }
                        }
                    }

                    pressPoint = point;
                    return;
                }
            }

            // No edit box clicked
            if (lastSelectedRect != null)
            {
                if (lastSelectedRect.GetCurrentDrawPointType() == DrawPointType.Crop)
                {
                    // If the clicked point is not in the range of the cropped image
                    if (!lastSelectedRect.GetDrawRect().Contains(point))
                    {
                        lastSelectedRect.SetCurrentDrawPointType(DrawPointType.Square);
                        cropIndex = -1;
                        lastSelectedRect.SetIgnorePointsAll();
                        lastSelectedRect.SetIsSelected(false);
                        lastSelectedRect.Draw();
                    }
                }
                else
                {
                    lastSelectedRect.SetIgnorePointsAll();
                    lastSelectedRect.SetIsSelected(false);
                    lastSelectedRect.Draw();
                }

                if (editAreaObject.cPDFEditArea is CPDFEditTextArea)
                {
                    string chars = (editAreaObject.cPDFEditArea as CPDFEditTextArea).GetAllChars();
                    if (string.IsNullOrEmpty(chars))
                    {
                        int index = ResolveEditAreaIndex(editAreaObject);
                        if (index >= 0)
                        {
                            editAreaObject.cPDFEditPage.RemoveEditArea(index);
                        }
                        lastSelectedRect.ClearDraw();
                    }
                }

                lastSelectedRect.DataChanged -= LastSelectedRect_DataChanged;
                if (lastSelectedRect.GetCurrentDrawPointType() != DrawPointType.Crop)
                {
                    lastSelectedRect = null;
                }
            }

            if(editAreaList.Count == 0)
            {
                cachePathList.Clear();
                cachePathList = new List<CPDFEditPathArea>();
                if (hitTestPath)
                {
                    GetDrawPathList(point);
                }
            }

            caretVisual?.StopTimer();
            caretVisual?.CleanDraw();
        }

        /// <summary>
        /// delete multi selectRect
        /// </summary>
        /// <returns></returns>
        public bool DelMultiSelectRect()
        {
            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (multiSelectedRect != null && multiSelectedRect.Children.Count > 1)
            {
                Point point = Mouse.GetPosition(this);
                SelectedRect selectedRect = multiSelectedRect.GetHitControlRect(point);
                if (selectedRect != null)
                {
                    selectedRect = (SelectedRect)multiSelectedRect.Children[multiSelectedRect.GetMulitSelectedRectIndex(selectedRect)];
                    if (selectedRect != null)
                    {
                        EditAreaObject editAreaObject = GetEditAreaObjectListForRect(selectedRect);
                        if (editAreaObject != null)
                        {

                            multiSelectedRect.Children.Remove(selectedRect);
                            multiSelectedRect.DelMulitSelectedRect(selectedRect);
                            editAreaMultiIndex.Remove(editAreaObject.EditAreaIndex);
                            editAreaList.Remove(selectedRect);
                            multiSelectedRect.Draw();
                            PDFViewer.UpdateRenderFrame(editAreaObject.PageIndex);
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool TryGetSelectedTextAreas(out CPDFEditPage editPage, out int pageIndex,
            out List<CPDFEditTextArea> textAreas)
        {
            editPage = null;
            pageIndex = -1;
            textAreas = new List<CPDFEditTextArea>();

            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(
                PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (multiSelectedRect == null || multiSelectedRect.GetMulitSelectList().Count < 2)
            {
                return false;
            }

            foreach (SelectedRect selectedRect in multiSelectedRect.GetMulitSelectList())
            {
                EditAreaObject areaObject = GetEditAreaObjectListForRect(selectedRect);
                if (areaObject == null && multiSelectedRect.GetRelationKey(selectedRect, out int relationPage,
                        out int relationEditArea))
                {
                    areaObject = GetEditAreaObjectListForIndex(relationPage, relationEditArea);
                }

                CPDFEditTextArea textArea = areaObject?.cPDFEditArea as CPDFEditTextArea;
                if (textArea == null || textAreas.Contains(textArea))
                {
                    return false;
                }

                if (editPage == null)
                {
                    editPage = areaObject.cPDFEditPage;
                    pageIndex = areaObject.PageIndex;
                }
                else if (!ReferenceEquals(editPage, areaObject.cPDFEditPage) || pageIndex != areaObject.PageIndex)
                {
                    return false;
                }

                textAreas.Add(textArea);
            }

            return editPage != null && textAreas.Count >= 2;
        }

        public bool CanMergeSelectedTextAreas()
        {
            return CanEditSelectedPages() && TryGetSelectedTextAreas(out _, out _, out _);
        }

        public bool MergeSelectedTextAreas()
        {
            if (!CanEditSelectedPages()) return false;
            if (!TryGetSelectedTextAreas(out CPDFEditPage editPage, out int pageIndex,
                    out List<CPDFEditTextArea> textAreas))
            {
                return false;
            }

            CPDFEditTextArea mergedArea = editPage.MergeTextAreas(textAreas);
            if (mergedArea == null)
            {
                return false;
            }

            PDFViewer.UndoManager?.AddHistory(new PDFEditHistory
            {
                EditPage = editPage,
                PageIndex = pageIndex
            });

            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(
                PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            multiSelectedRect?.ClearDraw();
            multiSelectedRect?.Children.Clear();
            multiSelectedRect?.CleanMulitSelectedRect();
            editAreaList.Clear();
            editAreaMultiIndex.Clear();
            currentEditAreaObject = null;
            CleanEditView();

            List<CPDFEditArea> refreshedAreas = editPage.GetEditAreaList();
            SelectedEditAreaForIndex(pageIndex, refreshedAreas.Count - 1, false);
            PDFViewer.UpdateRenderFrame(pageIndex);
            return true;
        }

        public bool CanSplitCurrentTextArea()
        {
            if (currentEditAreaObject == null || !CanEditTargetPage(currentEditAreaObject.PageIndex)) return false;
            CPDFEditTextArea textArea = currentEditAreaObject?.cPDFEditArea as CPDFEditTextArea;
            CPDFEditPage editPage = currentEditAreaObject?.cPDFEditPage;
            return textArea != null && editPage != null && editPage.IsMergedTextArea(textArea);
        }

        public bool SplitCurrentTextArea()
        {
            if (!CanSplitCurrentTextArea())
            {
                return false;
            }

            CPDFEditPage editPage = currentEditAreaObject.cPDFEditPage;
            CPDFEditTextArea textArea = currentEditAreaObject.cPDFEditArea as CPDFEditTextArea;
            int pageIndex = currentEditAreaObject.PageIndex;
            List<CPDFEditTextArea> splitAreas = editPage.SplitMergedTextArea(textArea);
            if (splitAreas.Count == 0)
            {
                return false;
            }

            PDFViewer.UndoManager?.AddHistory(new PDFEditHistory
            {
                EditPage = editPage,
                PageIndex = pageIndex
            });

            currentEditAreaObject = null;
            CleanEditView();
            List<CPDFEditArea> refreshedAreas = editPage.GetEditAreaList();
            int firstSplitAreaIndex = refreshedAreas.Count - splitAreas.Count;
            SelectedEditAreaForIndex(pageIndex, firstSplitAreaIndex, false);
            PDFViewer.UpdateRenderFrame(pageIndex);
            return true;
        }

        public bool CanCopyCurrentTableToClipboard()
        {
            CPDFEditTableArea tableArea = currentEditAreaObject?.cPDFEditArea as CPDFEditTableArea;
            return tableArea != null && tableArea.GetRowCount() > 0 && tableArea.GetColumnCount() > 0;
        }

        public bool CopyCurrentTableToClipboard()
        {
            if (!CanCopyCurrentTableToClipboard())
            {
                return false;
            }

            CPDFEditTableArea tableArea = currentEditAreaObject.cPDFEditArea as CPDFEditTableArea;
            if (!tableArea.ExportCellsForClipboard(0, 0, tableArea.GetRowCount() - 1,
                    tableArea.GetColumnCount() - 1, out string tsv, out string html))
            {
                return false;
            }

            try
            {
                DataObject clipboardData = new DataObject();
                clipboardData.SetData(DataFormats.Text, tsv);
                clipboardData.SetData(DataFormats.UnicodeText, tsv);
                clipboardData.SetData(DataFormats.Html, html);
                Clipboard.SetDataObject(clipboardData, true);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool CanImportTableFromClipboard()
        {
            if (!CanEditTargetPage(GetPasteTargetPage())) return false;
            if (PDFViewer?.GetDocument() == null || currentZoom <= 0)
            {
                return false;
            }

            try
            {
                return Clipboard.ContainsData(DataFormats.Html) ||
                       Clipboard.ContainsData(DataFormats.UnicodeText) ||
                       Clipboard.ContainsText();
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool ImportTableFromClipboard()
        {
            if (!CanImportTableFromClipboard())
            {
                return false;
            }

            string tsv = string.Empty;
            string html = string.Empty;
            try
            {
                IDataObject clipboardData = Clipboard.GetDataObject();
                if (clipboardData == null)
                {
                    return false;
                }

                if (clipboardData.GetDataPresent(DataFormats.Html))
                {
                    html = clipboardData.GetData(DataFormats.Html) as string ?? string.Empty;
                }

                if (clipboardData.GetDataPresent(DataFormats.UnicodeText))
                {
                    tsv = clipboardData.GetData(DataFormats.UnicodeText) as string ?? string.Empty;
                }
                else if (clipboardData.GetDataPresent(DataFormats.Text))
                {
                    tsv = clipboardData.GetData(DataFormats.Text) as string ?? string.Empty;
                }
            }
            catch (Exception)
            {
                return false;
            }

            if (string.IsNullOrEmpty(tsv) && string.IsNullOrEmpty(html))
            {
                return false;
            }

            GetClipboardTableSize(tsv, out int rowCount, out int columnCount);

            Point hoverPoint = rightPressPoint;
            rightPressPoint = new Point(-1, -1);
            PDFViewer.GetePointToPage(hoverPoint, out RenderData renderData, out Point pagePoint);
            if (renderData == null)
            {
                return false;
            }

            double pageWidth = DpiHelper.StandardNumToPDFNum(renderData.PageBound.Width / currentZoom);
            double pageHeight = DpiHelper.StandardNumToPDFNum(renderData.PageBound.Height / currentZoom);
            if (pageWidth <= 0 || pageHeight <= 0)
            {
                return false;
            }

            Point pdfPoint = DpiHelper.StandardPointToPDFPoint(
                new Point(pagePoint.X / currentZoom, pagePoint.Y / currentZoom));
            double tableWidth = Math.Min(100D * columnCount, pageWidth);
            double tableHeight = Math.Min(30D * rowCount, pageHeight);
            double tableLeft = Math.Min(Math.Max(0, pdfPoint.X), pageWidth - tableWidth);
            double tableTop = Math.Min(Math.Max(0, pdfPoint.Y), pageHeight - tableHeight);
            Rect tableRect = new Rect(tableLeft, tableTop, tableWidth, tableHeight);

            int pageIndex = renderData.PageIndex;
            if (!CanEditTargetPage(pageIndex, true)) return false;
            CPDFPage page = PDFViewer.GetDocument().PageAtIndex(pageIndex);
            CPDFEditPage editPage = page?.GetEditPage();
            if (editPage == null || !editPage.IsValid())
            {
                return false;
            }

            CPDFEditTableArea tableArea = editPage.CreateNewTableArea(
                DataConversionForWPF.RectConversionForCRect(tableRect), rowCount, columnCount);
            if (tableArea == null)
            {
                return false;
            }

            if (!tableArea.ImportCellsFromClipboardData(0, 0, tsv, html))
            {
                editPage.Undo();
                editPage.GetEditAreaList(true);
                PDFViewer.UpdateRenderFrame(pageIndex);
                return false;
            }

            GroupHistory groupHistory = new GroupHistory();
            groupHistory.Histories.Add(new PDFEditHistory
            {
                EditPage = editPage,
                PageIndex = pageIndex
            });
            groupHistory.Histories.Add(new PDFEditHistory
            {
                EditPage = editPage,
                PageIndex = pageIndex
            });
            PDFViewer.UndoManager?.AddHistory(groupHistory);

            List<CPDFEditArea> editAreas = editPage.GetEditAreaList(true);
            SelectedEditAreaForIndex(pageIndex, editAreas.Count - 1, false);
            PDFViewer.UpdateRenderFrame(pageIndex);
            return true;
        }

        private static void GetClipboardTableSize(string tsv, out int rowCount, out int columnCount)
        {
            rowCount = 1;
            columnCount = 1;
            if (string.IsNullOrEmpty(tsv))
            {
                return;
            }

            string normalizedText = tsv.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalizedText.Split('\n');
            int parsedRows = 0;
            int maxColumns = 0;
            foreach (string line in lines)
            {
                string[] cells = line.Split('\t');
                bool hasContent = cells.Any(cell => !string.IsNullOrEmpty(cell));
                if (cells.Length == 1 && !hasContent)
                {
                    continue;
                }

                int cellsInRow = cells.Length;
                if (hasContent)
                {
                    while (cellsInRow > 1 && string.IsNullOrEmpty(cells[cellsInRow - 1]))
                    {
                        cellsInRow--;
                    }
                }

                parsedRows++;
                maxColumns = Math.Max(maxColumns, cellsInRow);
            }

            if (parsedRows > 0 && maxColumns > 0)
            {
                rowCount = parsedRows;
                columnCount = maxColumns;
            }
        }

        public void RightDownEvent()
        {

        }

        private void LastSelectedRect_DataChanged(object sender, SelectedAnnotData e)
        {
            if (currentEditAreaObject != null && !CanEditTargetPage(currentEditAreaObject.PageIndex)) return;
            SelectedRect selectedRect = sender as SelectedRect;
            Rect rect = selectedRect.GetRect();
            Rect MaxRect = selectedRect.GetMaxRect();
            if (editArea.TryGetValue(selectedRect, out EditAreaObject editAreaObject))
            {
                Rect OldRect = DataConversionForWPF.CRectConversionForRect(editAreaObject.cPDFEditArea.GetFrame());

                // Get the moved area and set it to the data layer
                Rect PDFRect = new Rect(rect.X - MaxRect.X, rect.Y - MaxRect.Y, rect.Width, rect.Height);
                PDFRect = DpiHelper.StandardRectToPDFRect(PDFRect);

                PDFRect.X = PDFRect.X / currentZoom;
                PDFRect.Y = PDFRect.Y / currentZoom;
                PDFRect.Width = PDFRect.Width / currentZoom;
                PDFRect.Height = PDFRect.Height / currentZoom;

                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                PDFEditHistory editHistory = new PDFEditHistory();
                editHistory.EditPage = editAreaObject.cPDFEditPage;
                editHistory.PageIndex = editAreaObject.PageIndex;

                // Update the display screen
                Dictionary<int, Rect> keyValuePairs = new Dictionary<int, Rect>();
                Rect NewRect = DataConversionForWPF.CRectConversionForRect(editAreaObject.cPDFEditArea.GetFrame());

                // 移动前后两处都要留给 Undo/Redo，否则撤销时旧位置会留下残影。
                editHistory.AddAffectedRect(OldRect);
                editHistory.AddAffectedRect(NewRect);
                PDFViewer.UndoManager.AddHistory(editHistory);
                // Calculate the rectangle
                OldRect.Union(NewRect);
                OldRect.X = OldRect.X - editPadding;
                OldRect.Y = OldRect.Y - editPadding;
                OldRect.Width = OldRect.Width + editPadding * 2;
                OldRect.Height = OldRect.Height + editPadding * 2;

                // Clamp to full page PDF bounds (not PaintRect which may be a stale visible subset)
                Rect movePB = currentEditAreaObject.PageBound;
                Rect movePagePdf = new Rect(0, 0, movePB.Width / currentZoom * 72.0 / 96.0, movePB.Height / currentZoom * 72.0 / 96.0);
                OldRect.Intersect(movePagePdf);

                keyValuePairs.Add(currentEditAreaObject.PageIndex, OldRect);
                DrawUpdateText(keyValuePairs, currentEditAreaObject.PageBound);
                UpdateSelectRect(editAreaObject.cPDFEditArea);

                // Move the moved selected box to the top layer of the selected logic
                switch (editAreaObject.cPDFEditArea.Type)
                {
                    case CPDFEditType.EditText:
                        text.Remove(selectedRect);
                        text.Insert(0, selectedRect);
                        break;
                    case CPDFEditType.EditImage:
                        image.Remove(selectedRect);
                        image.Insert(0, selectedRect);
                        break;
                    case CPDFEditType.EditPath:
                        path.Remove(selectedRect);
                        path.Insert(0, selectedRect);
                        break;
                    case CPDFEditType.EditAITable:
                        text.Remove(selectedRect);
                        text.Insert(0, selectedRect);
                        break;

                    default:
                        break;
                }

                hitTestRects.Clear();
                hitTestRects.AddRange(text);
                hitTestRects.AddRange(image);
                hitTestRects.AddRange(path);
            }
        }

        /// <summary>
        /// Reset the window binding and other states of the input method
        /// </summary>
        private void RefreshInputMethod()
        {
            if (InputMethod.GetIsInputMethodEnabled(this))
            {
                InputMethod.SetIsInputMethodEnabled(this, false);
            }

            if (InputMethod.GetIsInputMethodSuspended(this))
            {
                InputMethod.SetIsInputMethodSuspended(this, false);
            }

            InputMethod.SetIsInputMethodEnabled(this, true);
            InputMethod.SetIsInputMethodSuspended(this, true);
        }

        /// <summary>
        /// Use to handle keyboard event listening for up, down, left, and right cursor switching, and input method positioning
        /// </summary>
        private void KeyInputEventHandler(object sender, RoutedEventArgs e)
        {
            KeyEventArgs ke = e as KeyEventArgs;
            if (currentModel != ToolType.ContentEdit || Keyboard.Modifiers != ModifierKeys.None)
            {
                // 这里也要清：在内容编辑之外按的键，不能把上一次的 true 留着。
                isKeyRepeatInput = false;
                return;
            }

            isKeyRepeatInput = ke.IsRepeat;
            switch (ke.Key)
            {
                case Key.Left:
                    if (CanMoveCaret())
                    {
                        CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
                        textArea.GetPrevCharPlace();
                        textArea.ClearSelectChars();
                        DrawCaretVisualArea(textArea);
                        CaretVisualAreaChanged?.Invoke(null, null);
                        ke.Handled = true;
                    }
                    break;
                case Key.Right:
                    if (CanMoveCaret())
                    {
                        CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
                        textArea.GetNextCharPlace();
                        textArea.ClearSelectChars();
                        DrawCaretVisualArea(textArea);
                        CaretVisualAreaChanged?.Invoke(null, null);
                        ke.Handled = true;
                    }
                    break;
                case Key.Up:
                    if (CanMoveCaret())
                    {
                        CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
                        textArea.GetUpCharPlace();
                        textArea.ClearSelectChars();
                        DrawCaretVisualArea(textArea);
                        CaretVisualAreaChanged?.Invoke(null, null);
                        ke.Handled = true;
                    }
                    break;
                case Key.Down:
                    if (CanMoveCaret())
                    {
                        CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
                        textArea.GetDownCharPlace();
                        textArea.ClearSelectChars();
                        DrawCaretVisualArea(textArea);
                        CaretVisualAreaChanged?.Invoke(null, null);
                        ke.Handled = true;
                    }
                    break;
                default:
                    {
                        if (lastSelectedRect == null)
                        {
                            break;
                        }
                        IntPtr imeWnd = ImportWin32.ImmGetDefaultIMEWnd(IntPtr.Zero);
                        IntPtr imeHimc = IntPtr.Zero;
                        if (imeWnd != IntPtr.Zero)
                        {
                            imeHimc = ImportWin32.ImmGetContext(imeWnd);
                        }

                        if (imeHimc != IntPtr.Zero && currentEditAreaObject != null)
                        {
                            ImportWin32.CompositionForm showPos = new ImportWin32.CompositionForm();
                            Window parentWnd = Window.GetWindow(this);
                            if (parentWnd != null)
                            {
                                CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
                                Point HeightPoint = caretVisual.GetCaretHighPoint();
                                Point caretPos = new Point(
                                    HeightPoint.X * currentZoom + lastSelectedRect.GetMaxRect().X,
                                   HeightPoint.Y * currentZoom + lastSelectedRect.GetMaxRect().Y);

                                Point screenPoint = TranslatePoint(caretPos, parentWnd);
                                screenPoint = DpiHelper.StandardPointToCurrentPoint(screenPoint);
                                showPos.dwStyle = 0x0002;
                                showPos.ptCurrentPos.x = (int)screenPoint.X;
                                showPos.ptCurrentPos.y = (int)screenPoint.Y;
                                ImportWin32.ImmSetCompositionWindow(imeHimc, ref showPos);
                            }
                        }

                        if (imeHimc != IntPtr.Zero)
                        {
                            ImportWin32.ImmReleaseContext(imeWnd, imeHimc);
                        }
                    }
                    break;
            }
        }

        private bool CanMoveCaret()
        {
            if (currentEditAreaObject == null || currentEditAreaObject.cPDFEditPage == null)
            {
                return false;
            }

            if (currentEditAreaObject.ControlType != PointControlType.Body || currentEditAreaObject.cPDFEditArea == null)
            {
                return false;
            }

            if (GetTextArea(currentEditAreaObject) == null)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// Text input event
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void TextInputEventHandler(object sender, TextCompositionEventArgs e)
        {
            e.Handled = true;

            if (currentEditAreaObject != null)
            {
                SetText(e.Text);
            }
        }

        private void DeleteChars()
        {
            if (currentEditAreaObject != null && !CanEditTargetPage(currentEditAreaObject.PageIndex)) return;
            if (currentEditAreaObject != null)
            {
                CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
                if (textArea == null)
                {
                    return;
                }
                Rect OldRect = GetTextEditRefreshRect(currentEditAreaObject, textArea);

                if (textArea.SelectLineRects.Count > 0)
                {
                    textArea.DeleteChars();
                }
                else
                {
                    textArea.DeleteChar();
                }

                if (textArea.SelectLineRects.Count > 0)
                {
                    textArea.ClearSelectChars();
                }

                // Delete 键走命令路径，但它的 KeyDown 同样过了 KeyInputEventHandler，
                // 所以这里的自动重复标志也是有效的。
                UpdateRender(OldRect, textArea, isKeyRepeatInput);
            }
        }

        /// <summary>
        /// If it is currently empty, set the TextObject to be deleted
        /// </summary>
        /// <param name="areaObject"></param>
        public void RemoveTextBlock(EditAreaObject areaObject = null)
        {
            RemoveEditBlock(areaObject, CPDFEditType.EditText);
        }

        /// <summary>
        /// If it is currently empty, set the imageObject to be deleted
        /// </summary>
        /// <param name="areaObject"></param>
        public void RemoveImageBlock(EditAreaObject areaObject = null)
        {
            RemoveEditBlock(areaObject, CPDFEditType.EditImage);
        }

        public void RemovePathBlock(EditAreaObject areaObject = null)
        {
            RemoveEditBlock(areaObject, CPDFEditType.EditPath);
        }

        public void RemoveTableBlock(EditAreaObject areaObject = null)
        {
            RemoveEditBlock(areaObject, CPDFEditType.EditAITable);
        }

        /// <summary>
        /// 删除一整块编辑区，并把它留下的界面痕迹一起清掉。
        /// </summary>
        /// <remarks>
        /// 删完不再整页刷新（调用方改走局部补丁），所以这里必须自己把编辑框从各个集合里摘干净：
        /// 留在 hitTestRects 里下一次点击就会命中一个已经不存在的 SDK 对象。
        /// </remarks>
        /// <returns>是否真的删掉了一块。</returns>
        private bool RemoveEditBlock(EditAreaObject areaObject, CPDFEditType expectedType)
        {
            EditAreaObject targetAreaObject = areaObject ?? currentEditAreaObject;
            if (targetAreaObject != null && !CanEditTargetPage(targetAreaObject.PageIndex)) return false;
            if (targetAreaObject?.cPDFEditPage == null
                || targetAreaObject.cPDFEditArea == null
                || targetAreaObject.cPDFEditArea.Type != expectedType)
            {
                return false;
            }

            List<CPDFEditArea> currentAreas = targetAreaObject.cPDFEditPage.GetEditAreaList();
            if (currentAreas == null)
            {
                return false;
            }

            // 包装对象可能已经被换过一轮，先按引用找真实下标，找不到才退回记录的下标。
            int editAreaIndex = currentAreas.IndexOf(targetAreaObject.cPDFEditArea);
            if (editAreaIndex < 0)
            {
                editAreaIndex = targetAreaObject.EditAreaIndex;
            }

            if (!targetAreaObject.cPDFEditPage.RemoveEditArea(editAreaIndex))
            {
                return false;
            }

            SelectedRect targetRect = editArea.FirstOrDefault(
                item => ReferenceEquals(item.Value, targetAreaObject)).Key;
            DetachEditAreaVisual(targetRect);
            currentEditAreaObject = null;
            SelectedEditAreaForIndex(-1, -1);
            return true;
        }

        /// <summary>
        /// 把一个编辑框从所有集合和可视树里摘掉。
        /// </summary>
        private void DetachEditAreaVisual(SelectedRect removedRect)
        {
            if (removedRect == null)
            {
                return;
            }

            removedRect.DataChanged -= LastSelectedRect_DataChanged;
            removedRect.ClearDraw();
            editArea.Remove(removedRect);
            editAreaList.Remove(removedRect);
            text.Remove(removedRect);
            image.Remove(removedRect);
            path.Remove(removedRect);
            hitTestRects.Remove(removedRect);
            PDFViewer.GetViewForTag(textEditTag)?.Children.Remove(removedRect);
            if (lastSelectedRect == removedRect)
            {
                lastSelectedRect = null;
            }
        }

        private static Rect GetEditAreaPdfRect(CPDFEditArea editAreaItem)
        {
            return editAreaItem == null || !editAreaItem.IsValid()
                ? Rect.Empty
                : DataConversionForWPF.CRectConversionForRect(editAreaItem.GetFrame());
        }

        /// <summary>
        /// 试着只重渲 Undo/Redo 影响的那一块，替代整页刷新。
        /// </summary>
        /// <remarks>
        /// 补哪儿完全由历史自己说了算：EditRect 是记历史那一刻算好的"操作前 ∪ 操作后"，
        /// 撤销和重做补的是同一块。不去追踪 SDK 的编辑区对象——Undo 走完 native 会换掉
        /// 包装对象、改掉下标，还可能把对象重新追加到列表末尾，按身份认必然认错。
        ///
        /// 像素补完还要重建编辑框：局部补丁不触发 DrawChanged，没有这一步，撤销回来的块
        /// 没有框，被撤销掉的块反而留着一个指向已释放对象的框。
        /// </remarks>
        /// <returns>false 表示调用方要整页刷新兜底。</returns>
        internal bool TryPatchContentEditHistory(IHistory history, out string reason)
        {
            if (IsMulitiPDFEditSelected())
            {
                reason = "MultiSelection";
                return false;
            }

            Rect patchRect = Rect.Empty;
            int patchPageIndex = -1;
            CollectPDFEditHistoryRects(history, ref patchRect, ref patchPageIndex);
            if (patchPageIndex < 0 || patchRect.IsEmpty || patchRect.Width <= 0 || patchRect.Height <= 0)
            {
                reason = "NoHistoryEditRect";
                return false;
            }

            if (!UpdateEditAreaRender(patchPageIndex, patchRect))
            {
                reason = string.Format("EditPatchMiss rect={0} page={1}",
                    FormatRect(patchRect), patchPageIndex);
                return false;
            }

            RebuildEditVisualAfterHistoryPatch();
            reason = string.Format("Patched rect={0} patch={1} page={2}",
                FormatRect(patchRect), FormatRect(lastEditPatchRect), patchPageIndex);
            return true;
        }

        /// <summary>
        /// 局部补丁之后重建编辑框，并把选中态放回原来那一块。
        /// </summary>
        private void RebuildEditVisualAfterHistoryPatch()
        {
            // 手上的包装对象可能已经失效，先丢掉，让 SetEditTextRect 从 SDK 重新取一遍。
            currentEditAreaObject = null;
            SetEditTextRect(PDFViewer.CurrentRenderFrame);
            if (selectedEditPageIndex < 0 || selectedEditAreaIndex < 0)
            {
                return;
            }

            // 选中的块可能刚被撤销掉了，那就连选中态一起收掉。
            bool selectedAreaAlive = editArea.Values.Any(
                item => item.PageIndex == selectedEditPageIndex && item.EditAreaIndex == selectedEditAreaIndex);
            if (selectedAreaAlive)
            {
                DrawSelectedEditAreaForIndex();
                return;
            }

            SelectedEditAreaForIndex(-1, -1);
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
            caretVisual?.StopTimer();
            caretVisual?.CleanDraw();
        }

        /// <summary>
        /// 把一次 Undo/Redo 走没走局部补丁、为什么没走，写进 render_stats.log。
        /// </summary>
        internal static void WriteContentEditHistoryLog(UndoAction action, IHistory history,
            ToolType mode, bool localPatch, string reason)
        {
            if (!CPDFViewer.EnableLog)
            {
                return;
            }

            string line = string.Format(
                "[{0}] [EditUndoRedo] action={1} history={2} mode={3} localPatch={4} fullPageRefresh={5} reason={6}",
                DateTime.Now.ToString("HH:mm:ss.fff"),
                action,
                history?.GetType().Name ?? "null",
                mode,
                localPatch,
                !localPatch,
                reason ?? "Unknown");
            System.Diagnostics.Trace.WriteLine(line);
            try
            {
                string logPath = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, "render_stats.log");
                System.IO.File.AppendAllText(logPath, line + Environment.NewLine);
            }
            catch
            {
            }
        }

        /// <summary>
        /// 把一条历史（含分组）里记下的受影响区域并成一块。
        /// </summary>
        /// <remarks>
        /// 跨页时放弃：局部补丁一次只补一页，多页交给整页刷新。
        /// </remarks>
        private static void CollectPDFEditHistoryRects(IHistory history, ref Rect unionRect, ref int pageIndex)
        {
            if (history is PDFEditHistory editHistory)
            {
                if (editHistory.EditRect.IsEmpty || editHistory.PageIndex < 0)
                {
                    return;
                }

                if (pageIndex < 0)
                {
                    pageIndex = editHistory.PageIndex;
                }
                else if (pageIndex != editHistory.PageIndex)
                {
                    unionRect = Rect.Empty;
                    pageIndex = -1;
                    return;
                }

                unionRect = unionRect.IsEmpty ? editHistory.EditRect : Rect.Union(unionRect, editHistory.EditRect);
                return;
            }

            GroupHistory groupHistory = history as GroupHistory;
            if (groupHistory?.Histories == null)
            {
                return;
            }

            foreach (IHistory childHistory in groupHistory.Histories)
            {
                CollectPDFEditHistoryRects(childHistory, ref unionRect, ref pageIndex);
            }
        }

        /// <summary>
        /// 取走并清掉"上一次 Undo/Redo 已经局部补过"的标记。
        /// </summary>
        /// <returns>true 表示画面已经更新，调用方不必再整页刷新。</returns>
        public bool ConsumeContentEditHistoryPatch()
        {
            bool patched = lastContentEditHistoryPatched;
            lastContentEditHistoryPatched = false;
            return patched;
        }

        /// <summary>
        /// 只重渲页面上的一块区域，不走整页刷新。
        /// </summary>
        /// <returns>补丁是否被接受；false 表示调用方要整页刷新兜底。</returns>
        private bool UpdateEditAreaRender(EditAreaObject areaObject, Rect updateRect)
        {
            return areaObject == null
                ? false
                : UpdateEditAreaRender(areaObject.PageIndex, updateRect, areaObject.PageBound);
        }

        /// <summary>
        /// 没有 EditAreaObject 时按页号打局部补丁，页面范围从当前渲染帧取。
        /// </summary>
        private bool UpdateEditAreaRender(int pageIndex, Rect updateRect)
        {
            RenderData renderData = PDFViewer.GetCurrentRenderPageForIndex(pageIndex);
            return renderData == null
                ? false
                : UpdateEditAreaRender(pageIndex, updateRect, renderData.PageBound);
        }

        private bool UpdateEditAreaRender(int pageIndex, Rect updateRect, Rect pageBound)
        {
            if (updateRect.IsEmpty || pageBound.Width <= 0 || pageBound.Height <= 0)
            {
                return false;
            }

            updateRect.X = updateRect.X - editPadding;
            updateRect.Y = updateRect.Y - editPadding;
            updateRect.Width = updateRect.Width + editPadding * 2;
            updateRect.Height = updateRect.Height + editPadding * 2;

            Rect pagePdfRect = new Rect(0, 0, pageBound.Width / currentZoom * 72.0 / 96.0, pageBound.Height / currentZoom * 72.0 / 96.0);
            updateRect.Intersect(pagePdfRect);
            if (updateRect == Rect.Empty)
            {
                return false;
            }

            lastEditPatchRect = updateRect;
            lastEditPatchPage = pageIndex;
            Dictionary<int, Rect> renderData = new Dictionary<int, Rect>();
            renderData[pageIndex] = updateRect;
            return DrawUpdateText(renderData, pageBound);
        }

        private static string FormatRect(Rect rect)
        {
            return rect.IsEmpty
                ? "empty"
                : string.Format("({0:F1},{1:F1},{2:F1}x{3:F1})", rect.X, rect.Y, rect.Width, rect.Height);
        }

        public void CleanEditView()
        {
            lastSelectedRect = null;
            editArea.Clear();
            hitTestRects.Clear();
            BaseLayer customizeLayer = PDFViewer.GetViewForTag(textEditTag);

            customizeLayer?.Children.Clear();
            operateChildrenIndex = -1;
        }

        public void SetText(string content)
        {
            if (currentEditAreaObject == null || !CanEditTargetPage(currentEditAreaObject.PageIndex, true)) return;
            // 按住不放的退格直接同步执行，不过 DelayThread。
            //
            // DelayThread 是为输入法攒批设计的：IME 一个字一个字地给，要凑齐再交给底层。退格没有
            // 这个需要（本来就是一键一次），而且攒批反而是错的：DelaySetText 只认单独的 "\b"，
            // 攒成 "\b\b" 会掉进 else 分支，被 InsertText 当成内容写进页面。只是那 10ms 窗口比
            // 自动重复间隔短，这一批实际从未形成，缺陷一直没暴露。
            //
            // 代价是实打实的：一个线程池任务 + Thread.Sleep(10) + 一次阻塞的 Dispatcher.Invoke。
            // 每次退格的实际工作约 2.7ms，而自动重复间隔约 31ms，所以这不限制吞吐，但给"按键到
            // 重绘"固定加了 10ms 以上的延迟。反复点按时它藏在约 100ms 的间隔里，按住就藏不住。
            //
            // 直通不改变任何语义：一次退格、一条历史、一次重绘，与反复点按各调一次 DelaySetText
            // 完全相同。
            //
            // 只在没有待处理内容时直通：builder 非空说明 DelayThread 还攥着没交出去的 IME 字符，
            // 插队会把退格排到它们前面。
            if (content == "\b" && isKeyRepeatInput
                && (delayTextBuilder == null || delayTextBuilder.Length == 0))
            {
                DelaySetText(content);
                return;
            }

            Interlocked.Increment(ref delayCount);
            if (delayTextBuilder == null || delayTextBuilder.Length == 0)
            {
                delayTextBuilder = new StringBuilder();
                delayTextBuilder.Append(content);
                Task.Factory.StartNew(DelayThread);
            }
            else
            {
                delayTextBuilder.Append(content);
            }
            return;
        }

        /// <summary>
        /// Because the data given by the input method is given one by one, so get all the data in the thread and then pass it to the underlying library    
        /// </summary>
        private void DelayThread()
        {
            while (delayCount > 0)
            {
                if (delayCount == 1)
                {
                    Thread.Sleep(10);
                }
                else
                {
                    Thread.Sleep(1);
                }
                Interlocked.Decrement(ref delayCount);
            }

            if (delayTextBuilder != null && delayTextBuilder.Length > 0)
            {
                Dispatcher.Invoke(() =>
                {
                    DelaySetText(delayTextBuilder.ToString());
                });
                delayTextBuilder.Clear();
            }
        }

        /// <summary>
        /// Input text
        /// </summary>
        /// <param name="content"></param>
        private void DelaySetText(string content)
        {
            if (currentEditAreaObject != null && !CanEditTargetPage(currentEditAreaObject.PageIndex)) return;
            if (content == string.Empty || currentEditAreaObject == null || currentEditAreaObject.cPDFEditPage == null || content == "\u001b")
            {
                return;
            }
            PDFEditHistory editHistory = new PDFEditHistory();
            editHistory.EditPage = currentEditAreaObject.cPDFEditPage;
            editHistory.PageIndex = currentEditAreaObject.PageIndex;
            CPDFEditTextArea textArea = GetTextArea(currentEditAreaObject);
            if (textArea == null)
                return;

            Rect OldRect = GetTextEditRefreshRect(currentEditAreaObject, textArea);
            GroupHistory groupHistory = new GroupHistory();
            if (content == "\b")
            {
                if (textArea.SelectLineRects.Count > 0)
                {
                    textArea.DeleteChars();
                    groupHistory.Histories.Add(editHistory);
                }
                else
                {
                    textArea.BackSpaceChar();
                    groupHistory.Histories.Add(editHistory);
                }
            }
            else
            {
                if (textArea.SelectLineRects.Count > 0)
                {
                    textArea.DeleteChars();
                    groupHistory.Histories.Add(editHistory);
                }
                PDFEditHistory InsertHistory = new PDFEditHistory();
                InsertHistory.EditPage = currentEditAreaObject.cPDFEditPage;
                InsertHistory.PageIndex = currentEditAreaObject.PageIndex;
                textArea.InsertText(content);
                groupHistory.Histories.Add(InsertHistory);
            }
            if (textArea.SelectLineRects.Count > 0)
            {
                textArea.ClearSelectChars();
            }
            // 自动重复时把画面刷新延后；删除本身和历史入栈仍逐键同步。单次点按照旧立即渲染。
            UpdateRender(OldRect, textArea, isKeyRepeatInput);
            if (PDFViewer != null && PDFViewer.UndoManager != null)
            {
                // 输入前后的文字块范围，撤销/重做只需要重画这一块。
                Rect textAreaRectAfter = GetTextEditRefreshRect(currentEditAreaObject, textArea);
                foreach (IHistory item in groupHistory.Histories)
                {
                    PDFEditHistory textHistory = item as PDFEditHistory;
                    if (textHistory == null)
                    {
                        continue;
                    }

                    textHistory.AddAffectedRect(OldRect);
                    textHistory.AddAffectedRect(textAreaRectAfter);
                }

                PDFViewer.UndoManager.AddHistory(groupHistory);
            }

            // 兜底：UpdateRender 提前 return、没画光标的那些路径。已排了延迟 flush 时不画——
            // 它会在渲染落地时自己画，这里再画一次又会让光标跑到文字前面。
            if (!pendingEditRenderScheduled)
            {
                DrawCaretVisualArea(textArea);
            }
        }

        public void UpdateRender(Rect oldRect, CPDFEditArea newTextArea, bool deferRender = false)
        {
            if (currentEditAreaObject == null)
            {
                return;
            }

            if (newTextArea == null)
            {
                return;
            }

            Rect NewRect = GetTextEditRefreshRect(currentEditAreaObject, newTextArea);

            // Calculate the rectangle
            oldRect.Union(NewRect);
            oldRect.X = oldRect.X - editPadding;
            oldRect.Y = oldRect.Y - editPadding;
            oldRect.Width = oldRect.Width + editPadding * 2;
            oldRect.Height = oldRect.Height + editPadding * 2;

            var e = editArea.GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current.Value.cPDFEditArea.Equals(newTextArea) ||
                    e.Current.Value.GetTextArea() == newTextArea)
                {
                    currentEditAreaObject = e.Current.Value;
                }
            }

            // Clamp to full page PDF bounds (not PaintRect which may be a stale visible subset)
            Rect pageBound = currentEditAreaObject.PageBound;
            Rect pagePdfRect = new Rect(0, 0, pageBound.Width / currentZoom * 72.0 / 96.0, pageBound.Height / currentZoom * 72.0 / 96.0);
            oldRect.Intersect(pagePdfRect);

            if (oldRect == Rect.Empty)
            {
                return;
            }

            if (deferRender)
            {
                // 光标和选框也跟着 flush 走——画面落后一批而光标逐键更新的话，光标会跑到还没
                // 消失的文字前面。
                QueueDeferredEditRender(currentEditAreaObject.PageIndex, oldRect, currentEditAreaObject.PageBound);
                pendingEditRenderArea = newTextArea;
                return;
            }

            // DrawUpdateText 自己会把欠下的延迟区域并进来。
            Dictionary<int, Rect> keyValuePairs = new Dictionary<int, Rect>();
            keyValuePairs.Add(currentEditAreaObject.PageIndex, oldRect);
            DrawUpdateText(keyValuePairs, currentEditAreaObject.PageBound);
            UpdateSelectRect(currentEditAreaObject.cPDFEditArea);
            if (newTextArea.Type == CPDFEditType.EditText)
            {
                DrawCaretVisualArea(newTextArea as CPDFEditTextArea);
            }
        }

        /// <summary>
        /// 累积延迟刷新的区域，并保证已排了一次 flush。
        /// </summary>
        /// <remarks>
        /// 用 Background 优先级：按键（输入优先级）先处理，刷新在空隙里跑，执行时渲染当下状态。
        /// </remarks>
        private void QueueDeferredEditRender(int pageIndex, Rect regionRect, Rect pageBound)
        {
            if (pendingEditRenderPage >= 0 && pendingEditRenderPage != pageIndex)
            {
                // 欠着另一页——先结清。删除不会跨页，这是兜底而非常规路径。
                FlushDeferredEditRender();
            }

            pendingEditRenderPage = pageIndex;
            pendingEditRenderPageBound = pageBound;
            pendingEditRenderRect = pendingEditRenderRect == Rect.Empty
                ? regionRect
                : Rect.Union(pendingEditRenderRect, regionRect);

            if (!pendingEditRenderScheduled)
            {
                pendingEditRenderScheduled = true;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    pendingEditRenderScheduled = false;
                    FlushDeferredEditRender();
                }), DispatcherPriority.Background);
            }
        }

        /// <summary>
        /// 立刻渲染欠下的区域，再把光标和选框更新到与之一致的状态。没有欠账时什么都不做。
        /// </summary>
        private void FlushDeferredEditRender()
        {
            if (pendingEditRenderPage < 0 || pendingEditRenderRect == Rect.Empty)
            {
                // 已经被别的渲染结清了（DrawUpdateText 会并进去），顺带丢掉过期的视觉引用。
                pendingEditRenderArea = null;
                return;
            }

            int pageIndex = pendingEditRenderPage;
            Rect regionRect = pendingEditRenderRect;
            Rect pageBound = pendingEditRenderPageBound;
            CPDFEditArea visualArea = pendingEditRenderArea;
            pendingEditRenderPage = -1;
            pendingEditRenderRect = Rect.Empty;
            pendingEditRenderPageBound = Rect.Empty;
            pendingEditRenderArea = null;

            Dictionary<int, Rect> renderData = new Dictionary<int, Rect>();
            renderData[pageIndex] = regionRect;
            DrawUpdateText(renderData, pageBound);

            // 判等要带上单元格这一层：AI 表格里 visualArea 是单元格的文字区，而选中对象持有的是
            // 整张表，只比 cPDFEditArea 会判不相等、延迟路径下选框就永远不更新。选框本身仍按
            // cPDFEditArea 画（表格画整表边界），与同步路径一致。
            if (visualArea != null && currentEditAreaObject != null
                && (currentEditAreaObject.cPDFEditArea == visualArea
                    || currentEditAreaObject.GetTextArea() == visualArea))
            {
                UpdateSelectRect(currentEditAreaObject.cPDFEditArea);
                if (visualArea.Type == CPDFEditType.EditText)
                {
                    DrawCaretVisualArea(visualArea as CPDFEditTextArea);
                }
            }
        }

        private static Rect GetTextEditRefreshRect(EditAreaObject editAreaObject, CPDFEditArea textArea)
        {
            CPDFEditArea refreshArea = editAreaObject?.cPDFEditArea is CPDFEditTableArea
                ? editAreaObject.cPDFEditArea
                : textArea;
            return DataConversionForWPF.CRectConversionForRect(refreshArea.GetFrame());
        }

        /// <summary>
        /// 求编辑区在所属页里的下标。
        /// </summary>
        /// <remarks>
        /// IndexOf 按引用比较，而 GetEditAreaList 每次重建列表都会为同一个 native 区域换一批新的
        /// 包装对象，工具层手上的那个实例就可能不在列表里——实测空文字块删不掉正是因为这里返回
        /// -1。匹配不上时退回记录下来的 EditAreaIndex，并校验它确实指向同一个区域。
        /// </remarks>
        private static int ResolveEditAreaIndex(EditAreaObject areaObject)
        {
            if (areaObject?.cPDFEditPage == null || areaObject.cPDFEditArea == null)
                return -1;

            List<CPDFEditArea> editAreas = areaObject.cPDFEditPage.GetEditAreaList();
            if (editAreas == null)
                return -1;

            int index = editAreas.IndexOf(areaObject.cPDFEditArea);
            if (index >= 0)
                return index;

            index = areaObject.EditAreaIndex;
            if (index < 0 || index >= editAreas.Count)
                return -1;

            return editAreas[index] != null && editAreas[index].Type == areaObject.cPDFEditArea.Type ? index : -1;
        }

        /// <summary>
        /// 删除当前选中的空文字块，返回是否删除了。
        /// </summary>
        /// <remarks>
        /// 已有的空块清理都挂在"点中另一个编辑块"和"点到空白处取消选中"这两条选中态切换的路上。
        /// 在"添加文字"模式下点空白处走的是创建流程，两条都到不了，于是连续点几下就留下一串空框。
        /// 这里在开始下一次创建前补上同样的清理。
        ///
        /// 与那两处一样不记 Undo：空块没有内容，创建时那条历史由后续操作自行覆盖。
        /// </remarks>
        private bool RemoveSelectedEmptyTextArea()
        {
            // currentEditAreaObject 不能用：DrawTextEditDownEvent 在本次鼠标按下的更早一步就把它
            // 清成了 null，而 DrawTest 由工具管理器在那之后才调到。选中框仍然指向上一个块。
            EditAreaObject areaObject = currentEditAreaObject;
            if (areaObject == null && lastSelectedRect != null)
            {
                editArea.TryGetValue(lastSelectedRect, out areaObject);
            }

            CPDFEditTextArea textArea = areaObject?.cPDFEditArea as CPDFEditTextArea;
            if (areaObject?.cPDFEditPage == null || textArea == null || !textArea.IsValid())
                return false;

            if (!string.IsNullOrEmpty(textArea.GetAllChars()))
                return false;

            int removeIndex = ResolveEditAreaIndex(areaObject);
            if (removeIndex < 0 || !areaObject.cPDFEditPage.RemoveEditArea(removeIndex))
                return false;

            lastSelectedRect?.ClearDraw();
            lastSelectedRect = null;
            currentEditAreaObject = null;
            SelectedEditAreaForIndex(-1, -1);
            return true;
        }

        public void DrawTest(Rect maxRect, int index)
        {
            if (!CanEditTargetPage(index, true)) return;
            // 先删掉上一个空块，再按 SDK 的当前状态重建编辑框。重建这一步同样不能省：本次点击
            // 更早的 DrawTextEditDownEvent 也会删空块，但它只 ClearDraw 不重建，删掉的区域会在
            // 图层和字典里留下一个孤儿框——连续点几下就是一串空框。重建只读编辑区，不重渲页面。
            RemoveSelectedEmptyTextArea();
            SetEditTextRect(PDFViewer.CurrentRenderFrame);

            SelectedRect selectedRect = new SelectedRect(GetDefaultDrawParam(), SelectedType.PDFEdit);
            selectedRect.SetEditPen(editPen, editHoverPen);
            selectedRect.SetDrawMoveType(DrawMoveType.kReferenceLine);
            BaseLayer customizeLayer = PDFViewer.GetViewForTag(textEditTag);

            customizeLayer.Children.Add(selectedRect);
            operateChildrenIndex = customizeLayer.Children.IndexOf(selectedRect);
            pointtest = Mouse.GetPosition(this);
            selectedRect.SetIgnorePointsAll();
            selectedRect.SetRect(new Rect(pointtest.X, pointtest.Y, 0, 0), currentZoom);
            selectedRect.SetMaxRect(maxRect);
            selectedRect.SetShowCreatTextRect(true);
            selectedRect.Draw();
            pageindex = index;
        }

        public Cursor DrawMoveTest(SelectedRect selectedRect1)
        {
            Cursor cursor = Cursors.Arrow;
            BaseLayer customizeLayer = PDFViewer.GetViewForTag(textEditTag);
            if (operateChildrenIndex > 0 && operateChildrenIndex < customizeLayer.Children.Count)
            {
                SelectedRect selectedRect = (customizeLayer.Children[operateChildrenIndex] as SelectedRect);
                Point point = Mouse.GetPosition(this);
                Rect maxRect = selectedRect.GetMaxRect();
                Rect MoveRect = new Rect(pointtest, point);

                double cLeft = MoveRect.Left;
                double cRight = MoveRect.Right;
                double cUp = MoveRect.Top;
                double cDown = MoveRect.Bottom;
                if (cLeft < maxRect.Left)
                {
                    cLeft = maxRect.Left;
                }
                if (cUp < maxRect.Top)
                {
                    cUp = maxRect.Top;
                }
                if (cRight > maxRect.Right)
                {
                    cRight = maxRect.Right;
                }
                if (cDown > maxRect.Bottom)
                {
                    cDown = maxRect.Bottom;
                }
                selectedRect.SetRect(new Rect(cLeft, cUp, cRight - cLeft, cDown - cUp), currentZoom);
                selectedRect.Draw();
            }
            else
            {
                Point point = Mouse.GetPosition(this);
                UpdateHoverTableCell(point);

                // No edit box clicked
                if (lastHoverRect != null)
                {
                    lastHoverRect.SetIsHover(false);
                    lastHoverRect.Draw();
                    lastHoverRect = null;
                }

                //Prioritize the selected status
                //List<SelectedRect> checkList = new List<SelectedRect>();
                //if (hitTestRects != null && hitTestRects.Count > 0)
                //{
                //    List<SelectedRect> checkedList = hitTestRects.AsEnumerable().Where(x => x.GetIsSelected() == true).ToList();
                //    List<SelectedRect> unCheckList = hitTestRects.AsEnumerable().Where(x => x.GetIsSelected() == false).ToList();

                //    checkList.AddRange(checkedList);
                //    checkList.AddRange(unCheckList);
                //}

                //Multiple selection of mouse styles
                MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
                if (multiSelectedRect != null && multiSelectedRect.selectedRects.Count > 0)
                {
                    PointControlType pointMultiControlType = multiSelectedRect.GetHitControlIndex(point);
                    if (pointMultiControlType != PointControlType.None)
                    {
                        cursor = GetCursors(pointMultiControlType, true);
                        return cursor;
                    }
                }

                foreach (SelectedRect rect in hitTestRects)
                {
                    if (multiSelectedRect != null && multiSelectedRect.selectedRects.Contains(rect))
                    {
                        continue;
                    }

                    if (GetIsCropMode())
                    {
                        PointControlType pointCropControlType = rect.GetHitCropControlIndex(point, false);
                        if (pointCropControlType != PointControlType.None)
                        {
                            cursor = GetCursors(pointCropControlType, true);
                            break;
                        }
                    }
                    else
                    {
                        PointControlType pointControlType = rect.GetHitControlIndex(point, false);
                        if (pointControlType != PointControlType.None)
                        {
                            EditAreaObject editAreaObject = GetEditAreaObjectForRect(rect);
                            if (editAreaObject.cPDFEditArea.Type == CPDFEditType.EditImage || editAreaObject.cPDFEditArea.Type == CPDFEditType.EditPath)
                            {
                                //image hover
                                if (selectedRect1 == null)
                                {
                                    lastHoverRect = rect;
                                    rect.SetIsHover(true);
                                    rect.Draw();
                                }
                                else
                                {
                                    if (!selectedRect1.Equals(rect))
                                    {
                                        lastHoverRect = rect;
                                        rect.SetIsHover(true);
                                        rect.Draw();
                                    }
                                }
                                cursor = GetCursors(pointControlType, true);
                                break;
                            }
                            else
                            {
                                cursor = GetCursors(pointControlType, false);
                            }
                            // Not selected
                            if (selectedRect1 == null)
                            {
                                if (lastHoverRect != null)
                                {
                                    if (!lastHoverRect.Equals(rect))
                                    {
                                        lastHoverRect.SetIsHover(false);
                                        lastHoverRect.Draw();
                                        lastHoverRect = rect;
                                        rect.SetIsHover(true);
                                        rect.Draw();
                                    }
                                }
                                else
                                {
                                    lastHoverRect = rect;
                                    rect.SetIsHover(true);
                                    rect.Draw();
                                }
                            }
                            else
                            {
                                // Current selected box is inconsistent with hit test object
                                if (!selectedRect1.Equals(rect))
                                {
                                    lastHoverRect = rect;
                                    rect.SetIsHover(true);
                                    rect.Draw();
                                }
                            }
                            break;
                        }
                    }
                }
            }
            return cursor;
        }

        private Cursor GetCursors(PointControlType controlType, bool notText)
        {
            switch (controlType)
            {
                case PointControlType.LeftTop:
                case PointControlType.RightBottom:
                    return Cursors.SizeNWSE;

                case PointControlType.LeftMiddle:
                case PointControlType.RightMiddle:
                    return Cursors.SizeWE;

                case PointControlType.LeftBottom:
                case PointControlType.RightTop:
                    return Cursors.SizeNESW;

                case PointControlType.MiddleBottom:
                case PointControlType.MiddleTop:
                    return Cursors.SizeNS;

                case PointControlType.Body:
                    if (notText)
                    {
                        return Cursors.SizeAll;
                    }
                    else
                    {
                        return Cursors.IBeam;
                    }
                case PointControlType.Line:
                    return Cursors.SizeAll;
                default:
                    return Cursors.Arrow;
            }
        }

        public bool DrawEndTest()
        {
            if (!CanEditTargetPage(pageindex, true)) return false;
            BaseLayer customizeLayer = PDFViewer.GetViewForTag(textEditTag);
            if (operateChildrenIndex > 0 && operateChildrenIndex < customizeLayer.Children.Count)
            {
                SelectedRect selectedRect = (customizeLayer.Children[operateChildrenIndex] as SelectedRect);

                Rect rect = selectedRect.GetRect();
                Rect MaxRect = selectedRect.GetMaxRect();
                // Get the area and set it to the data layer
                Rect PDFRect = new Rect((rect.X - MaxRect.X) / currentZoom, (rect.Y - MaxRect.Y) / currentZoom, rect.Width / currentZoom, rect.Height / currentZoom);
                PDFRect = DpiHelper.StandardRectToPDFRect(PDFRect);

                CPDFPage docPage = PDFViewer.GetDocument().PageAtIndex(pageindex);
                CPDFEditPage EditPage = docPage.GetEditPage();
                DefaultSettingParam defaultSettingParam = GetDefaultSettingParam();
                TextEditParam textEditParam = defaultSettingParam.TextEditParamDef;
                textEditParam.EditIndex = EditPage.GetEditAreaList().Count;

                if (string.IsNullOrEmpty(textEditParam.FontName))
                {
                    textEditParam.FontName = "Helvetica";
                }

                if (textEditParam.FontSize <= 0)
                {
                    textEditParam.FontSize = 14;
                }

                if (textEditParam.FontColor == null || textEditParam.FontColor.Length < 3)
                {
                    textEditParam.FontColor = new byte[3] { 0, 0, 0 };
                }

                // 点击创建给出的是零尺寸临时矩形，先给 SDK 一个最小的文字尺寸；
                // 随后的 InsertText("") 会把它扩展成空文字块的默认大小。
                double minimumTextSize = Math.Max(textEditParam.FontSize, 1);
                if (PDFRect.Width <= 0)
                    PDFRect.Width = minimumTextSize;
                if (PDFRect.Height <= 0)
                    PDFRect.Height = minimumTextSize;

                RotateTransform rotateItem = new RotateTransform();
                rotateItem.Angle = -docPage.Rotation * 90;
                rotateItem.CenterX = PDFRect.X + PDFRect.Width / 2;
                rotateItem.CenterY = PDFRect.Y + PDFRect.Height / 2;
                PDFRect = rotateItem.TransformBounds(PDFRect);

                CPDFEditTextArea textArea = EditPage.CreateNewTextArea(
                    DataConversionForWPF.RectConversionForCRect(PDFRect),
                    textEditParam.FontName,
                    (float)textEditParam.FontSize,
                    textEditParam.FontColor,
                    textEditParam.Transparency,
                    textEditParam.IsBold,
                    textEditParam.IsItalic,
                    textEditParam.TextAlign
                    );

                if (textArea == null)
                {
                    textEditParam.FontName = "Helvetica";
                    textArea = EditPage.CreateNewTextArea(
                        DataConversionForWPF.RectConversionForCRect(PDFRect),
                        textEditParam.FontName,
                        (float)textEditParam.FontSize,
                        textEditParam.FontColor,
                        textEditParam.Transparency,
                        textEditParam.IsBold,
                        textEditParam.IsItalic,
                        textEditParam.TextAlign
                        );
                }

                // 两次创建都失败时把临时选框清掉再退出，否则它会留在图层上、且
                // operateChildrenIndex 仍指向它。
                if (textArea == null)
                {
                    customizeLayer.Children.Remove(selectedRect);
                    operateChildrenIndex = -1;
                    return false;
                }

                textArea.Rotate(docPage.Rotation * 90);
                textArea.SetReadingOrder(textEditParam.ReadingOrder);
                // Adjust the size of the creation box for the empty state, so the undo/redo needs to be performed one more time below.
                textArea.InsertText("");

                // 用 SDK 返回的实际下标，而不是创建前预估的 textEditParam.EditIndex：
                // InsertText("") 之后列表内容可能与预估不一致，错下标会绑到别的区域上。
                List<CPDFEditArea> editAreaListAfterCreate = EditPage.GetEditAreaList(true);
                int createdEditAreaIndex = editAreaListAfterCreate.Count - 1;
                if (createdEditAreaIndex < 0)
                {
                    customizeLayer.Children.Remove(selectedRect);
                    operateChildrenIndex = -1;
                    return false;
                }

                // 必须绑列表里的那个实例，而不是 CreateNewTextArea 返回的 textArea：上面这次
                // GetEditAreaList(true) 已经重建了整张列表，同一个 native 区域换了新的包装对象。
                // 绑错实例的话，之后所有 IndexOf 都返回 -1——空块删不掉、索引也调不了。
                CPDFEditTextArea createdTextArea = editAreaListAfterCreate[createdEditAreaIndex] as CPDFEditTextArea ?? textArea;

                // 先按创建矩形摆一次选框，UpdateSelectRect 再按 SDK 扩展后的实际尺寸校正。
                Rect fallbackRect = PDFRect;
                fallbackRect.X *= currentZoom;
                fallbackRect.Y *= currentZoom;
                fallbackRect.Width *= currentZoom;
                fallbackRect.Height *= currentZoom;
                fallbackRect = DpiHelper.PDFRectToStandardRect(fallbackRect);
                fallbackRect.X += MaxRect.X;
                fallbackRect.Y += MaxRect.Y;
                selectedRect.SetRect(fallbackRect, currentZoom);

                GroupHistory groupHistory = new GroupHistory();
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.EditPage = EditPage;
                pDFEditHistory.PageIndex = pageindex;
                groupHistory.Histories.Add(pDFEditHistory);

                PDFEditHistory pDFEditHistory1 = new PDFEditHistory();
                pDFEditHistory1.EditPage = EditPage;
                pDFEditHistory1.PageIndex = pageindex;
                groupHistory.Histories.Add(pDFEditHistory1);
                PDFViewer.UndoManager.AddHistory(groupHistory);

                defaultSettingParam.SetPDFEditParam(textEditParam);

                // 新建的文字块是空的，页面像素没有任何变化，这里刷新只会让该页纹理和页面缓存
                // 失效、白跑一次整页光栅化并闪一下。真正要刷新的是第一次输入文字，那条路径走
                // DrawUpdateText，已经是局部补丁。
                //
                // 但选框原本是靠那次刷新触发的整体重建顺带产生的，所以改为把创建用的那个
                // SelectedRect 直接绑到新建的编辑区上，空文字块也能立刻显示选框。
                EditAreaObject newTextAreaObject = new EditAreaObject
                {
                    ControlType = PointControlType.Body,
                    cPDFEditArea = createdTextArea,
                    cPDFEditPage = EditPage,
                    PageIndex = pageindex,
                    EditAreaIndex = createdEditAreaIndex,
                    PageBound = MaxRect,
                    PaintRect = MaxRect
                };
                editArea[selectedRect] = newTextAreaObject;
                text.Add(selectedRect);
                hitTestRects.Add(selectedRect);
                selectedRect.SetShowCreatTextRect(false);
                selectedRect.SetRectPadding(5);
                selectedRect.SetEditIgnorePoints(ignoreTextPoints, ignoreImagePoints, drawEditPointType);
                // 同步 InsertText("") 之后由 SDK 扩展出的默认框尺寸。
                UpdateSelectRect(createdTextArea);
                operateChildrenIndex = -1;
                SelectedEditAreaForIndex(pageindex, createdEditAreaIndex);
                DrawSelectedEditAreaForIndex();

                return true;
            }

            return false;
        }

        public bool MoveEditArea(Point moveOffset)
        {
            if (!CanEditSelectedPages()) return false;
            EditAreaObject areaObj = currentEditAreaObject;

            if (PDFViewer == null || GetToolType() != ToolType.ContentEdit)
            {
                return false;
            }

            if (areaObj == null || areaObj.cPDFEditArea == null)
            {
                return false;
            }

            CPDFDocument pdfDoc = PDFViewer.GetDocument();
            if (pdfDoc == null)
            {
                return false;
            }
            CPDFPage pdfPage = pdfDoc.PageAtIndex(areaObj.PageIndex);
            if (pdfPage == null)
            {
                return false;
            }
            CPDFEditArea editArea = areaObj.cPDFEditArea;
            CRect cRect = editArea.GetFrame();
            Rect rect = DataConversionForWPF.CRectConversionForRect(cRect);
            Rect preRect = rect;
            double boundOffset = 5;
            rect.X = Math.Min(pdfPage.PageSize.width - rect.Width - boundOffset, rect.X + moveOffset.X);
            rect.Y = Math.Min(pdfPage.PageSize.height - rect.Height - boundOffset, rect.Y + moveOffset.Y);

            rect.X = Math.Max(rect.X, boundOffset);
            rect.Y = Math.Max(rect.Y, boundOffset);

            editArea.SetFrame(DataConversionForWPF.RectConversionForCRect(rect));
            UpdateSelectRect(editArea);
            if ((int)preRect.Left != (int)rect.Left ||
                (int)preRect.Top != (int)rect.Top ||
                (int)preRect.Width != (int)rect.Width ||
                (int)preRect.Height != (int)rect.Height)
            {
                PDFViewer.UpdateRenderFrame(areaObj.PageIndex);
            }
            return true;
        }

        public void CropImage(CPDFEditImageArea cPDFEditImageArea)
        {
            SelectedRect selectedRect = null;
            foreach (var item in editArea)
            {
                if (item.Value.cPDFEditArea == cPDFEditImageArea)
                {
                    selectedRect = item.Key;
                }
            }
            selectedRect.SetIgnorePointsAll();
        }

        /// <summary>
        /// Update the selected box related to the specified CPDFEditArea
        /// </summary>
        /// <param name="textArea"></param>
        private void UpdateSelectRect(CPDFEditArea editArea)
        {
            SelectedRect selectedRect = null;
            foreach (var item in this.editArea)
            {
                if (item.Value.cPDFEditArea == editArea)
                {
                    selectedRect = item.Key;
                }
            }

            if (selectedRect != null)
            {
                Rect maxrect = selectedRect.GetMaxRect();
                Rect rect = new Rect();
                if (editArea.Type == CPDFEditType.EditText)
                {
                    if ((contentEditType & CPDFEditType.EditText) == CPDFEditType.EditText)
                    {
                        rect = DataConversionForWPF.CRectConversionForRect(editArea.GetFrame());
                    }
                }
                else if (editArea.Type == CPDFEditType.EditImage)
                {
                    if ((contentEditType & CPDFEditType.EditImage) == CPDFEditType.EditImage)
                    {
                        rect = DataConversionForWPF.CRectConversionForRect((editArea as CPDFEditImageArea).GetClipRect());
                    }
                }
                else if (editArea.Type == CPDFEditType.EditPath)
                {
                    if ((contentEditType & CPDFEditType.EditPath) == CPDFEditType.EditPath)
                    {
                        rect = DataConversionForWPF.CRectConversionForRect((editArea as CPDFEditPathArea).GetClipRect());
                    }
                }
                else if (editArea.Type == CPDFEditType.EditAITable)
                {
                    rect = DataConversionForWPF.CRectConversionForRect(editArea.GetFrame());
                }

                // 类型被 contentEditType 过滤掉时 rect 仍是默认值，按它摆位会把选框缩成零尺寸。
                if (rect.Width <= 0 || rect.Height <= 0)
                {
                    return;
                }

                // 选框刚按 SDK 的最新范围摆过，追踪值跟着走一遍，下次 Undo 才有正确的旧范围。
                if (currentEditAreaObject != null
                    && ReferenceEquals(currentEditAreaObject.cPDFEditArea, editArea))
                {
                }

                rect.X = (rect.X) * currentZoom;
                rect.Y = (rect.Y) * currentZoom;
                rect.Width *= currentZoom;
                rect.Height *= currentZoom;
                rect = DpiHelper.PDFRectToStandardRect(rect);
                rect.X += maxrect.X;
                rect.Y += maxrect.Y;
                selectedRect.SetRect(rect, currentZoom);
                selectedRect.Draw();
            }
        }

        /// <summary>
        /// Select text
        /// </summary>
        private void SelectText(CPDFEditTextArea textArea, Point startPoint, Point endPoint)
        {
            Point zoomStartPoint = new Point(startPoint.X / currentZoom, startPoint.Y / currentZoom);
            Point zoomEndPoint = new Point(endPoint.X / currentZoom, endPoint.Y / currentZoom);
            Point start_point = DpiHelper.StandardPointToPDFPoint(zoomStartPoint);
            Point end_point = DpiHelper.StandardPointToPDFPoint(zoomEndPoint);
            textArea.ClearSelectChars();
            textArea.GetSelectChars(
                DataConversionForWPF.PointConversionForCPoint(start_point),
                DataConversionForWPF.PointConversionForCPoint(end_point)
                );

            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
            List<Rect> SelectLineRects = new List<Rect>();
            foreach (CRect item in textArea.SelectLineRects)
            {
                SelectLineRects.Add(
                    DataConversionForWPF.CRectConversionForRect(item)
                    );
            }

            caretVisual.SetSelectRect(SelectLineRects);
            caretVisual.Draw(true);
        }

        /// <summary>
        /// Draw the cursor to the specified text block position immediately
        /// </summary>
        /// <param name="textArea"></param>
        private void DrawCaretVisualArea(CPDFEditTextArea textArea, bool drawCaret = true)
        {
            if (textArea == null)
            {
                return;
            }
            CPoint cursorCPoint = new CPoint(0, 0);
            CPoint highCpoint = new CPoint(0, 0);
            textArea.GetTextCursorPoints(ref cursorCPoint, ref highCpoint);
            rawHitPos = cursorCPoint;
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));

            Point cursorPoint = DataConversionForWPF.CPointConversionForPoint(cursorCPoint);
            Point pointHigh = DataConversionForWPF.CPointConversionForPoint(highCpoint);
            caretVisual.SetCaretVisualArea(cursorPoint, pointHigh);

            // 编辑表格单元格时把这一格框出来：表格的编辑框圈的是整张表，光标落在哪一格
            // 单看编辑框分辨不出来。非表格（或没有选中单元格）时传空矩形，等于不画。
            caretVisual.SetActiveCellRect(GetActiveTableCellViewRect());

            textArea.GetLastSelectChars();
            List<Rect> SelectLineRects = new List<Rect>();
            foreach (CRect item in textArea.SelectLineRects)
            {
                SelectLineRects.Add(DataConversionForWPF.CRectConversionForRect(item));
            }
            caretVisual.SetSelectRect(SelectLineRects);
            if (SelectLineRects.Count > 0)
            {
                if (GetSelectedRectForEditAreaObject(textArea) != null)
                {
                    caretVisual.Draw(true, false);
                    Point HeightPoint = caretVisual.GetCaretHighPoint();
                    Point caretPos = new Point(
                        HeightPoint.X * currentZoom + GetSelectedRectForEditAreaObject(textArea).GetMaxRect().X,
                       HeightPoint.Y * currentZoom + GetSelectedRectForEditAreaObject(textArea).GetMaxRect().Y);
                    SetPastePoint(caretPos);
                }
                caretVisual.StopCaret();
            }
            else
            {
                caretVisual.Draw(true, drawCaret);
                if (drawCaret)
                {
                    if (GetSelectedRectForEditAreaObject(textArea) != null)
                    {
                        Point HeightPoint = caretVisual.GetCaretHighPoint();

                        Point caretPos = new Point(
                            HeightPoint.X * currentZoom + GetSelectedRectForEditAreaObject(textArea).GetMaxRect().X,
                           HeightPoint.Y * currentZoom + GetSelectedRectForEditAreaObject(textArea).GetMaxRect().Y);
                        SetPastePoint(caretPos);
                        caretVisual.StartTimer();
                    }
                    else
                    {
                        caretVisual.StopCaret();
                    }
                }
                else
                {
                    caretVisual.StopCaret();
                }
            }
        }

        /// <summary>
        /// Stop displaying the cursor, but do not erase the selected effect
        /// </summary>
        private void CleanDraw()
        {
            CaretVisual caretVisual = CommonHelper.FindVisualChild<CaretVisual>(PDFViewer.GetViewForTag(textEditTag));
            caretVisual.Draw(true, false);
            caretVisual.StopCaret();
        }

        /// <summary>
        /// Jump cursor to a specific position in a text area.
        /// </summary>
        /// <param name="editingLocation">Cursor position.</param>
        /// <param name="isSelectRanage"> Whether to select text from the current cursor position till the end of the cursor position.</param>
        public void GoToEditingLoction(CEditingLocation editingLocation, bool isSelectRanage)
        {
            EditAreaObject areaObj = currentEditAreaObject;

            if (areaObj == null || GetTextArea(areaObj) == null)
            {
                return;
            }
            if (PDFViewer == null)
            {
                return;
            }

            CPDFEditTextArea textArea = GetTextArea(areaObj);

            switch (editingLocation)
            {
                case CEditingLocation.CEditingLocationLineBegin:
                    textArea.GetLineBeginCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeLineEnd:
                    textArea.GetLineEndCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeSectionBegin:
                    textArea.GetSectionBeginCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeSectionEnd:
                    textArea.GetSectionEndCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypePreWord:
                    textArea.GetPreWordCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeNextWord:
                    textArea.GetNextWordCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypePreCharPlace:
                    textArea.GetPrevCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeNextCharPlace:
                    textArea.GetNextCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeUpCharPlace:
                    textArea.GetUpCharPlace();
                    break;
                case CEditingLocation.CEditingLoadTypeDownCharPlace:
                    textArea.GetDownCharPlace();
                    break;
                default:
                    return;
            }

            CPoint cursorPoint = new CPoint(-1, -1);
            CPoint pointHigh = new CPoint(0, 0);

            textArea.GetTextCursorPoints(ref cursorPoint, ref pointHigh);
            textArea.ClearSelectChars();

            Rect caretRect = new Rect(new Point(cursorPoint.x, cursorPoint.y), new Point(pointHigh.x, pointHigh.y));
            Point endPoint = DpiHelper.PDFPointToStandardPoint(new Point(caretRect.Left, (caretRect.Top + caretRect.Bottom) / 2));
            Point startPoint = DpiHelper.PDFPointToStandardPoint(new Point(rawHitPos.x, rawHitPos.y));

            startPoint.X = startPoint.X * currentZoom;
            startPoint.Y = startPoint.Y * currentZoom;

            endPoint.X = endPoint.X * currentZoom;
            endPoint.Y = endPoint.Y * currentZoom;

            if (isSelectRanage)
            {
                SelectText(textArea, startPoint, endPoint);
                CleanDraw();
            }
            else
            {
                DrawCaretVisualArea(textArea);
                rawHitPos = cursorPoint;
            }

            Point caretPoint = new Point(endPoint.X + areaObj.PageBound.Left, endPoint.Y + areaObj.PageBound.Top);
            int direction = 1;
            if (caretPoint.X < 0 || caretPoint.X > PDFViewer.ViewportWidth)
            {
                if (caretPoint.X < 0)
                {
                    direction = -1;
                }
                double horizontal = PDFViewer.HorizontalOffset + PDFViewer.ViewportWidth / 2 * direction;
                PDFViewer.SetHorizontalOffset(horizontal);
            }
            if (caretPoint.Y < 0 || caretPoint.Y > PDFViewer.ViewportHeight)
            {
                if (caretPoint.Y < 0)
                {
                    direction = -1;
                }
                double vertical = PDFViewer.VerticalOffset + PDFViewer.ViewportHeight / 2 * direction;
                PDFViewer.SetVerticalOffset(vertical);
            }

        }

        public EditAreaObject CurrentEditAreaObject()
        {
            return currentEditAreaObject;
        }

        public CPDFEditTextArea GetCurrentTextArea()
        {
            return currentEditAreaObject?.GetTextArea();
        }

        /// <summary>
        /// 当前选中的内容编辑对象及其所在页：表格单元格返回单元格里的文字区，其余返回区域本身。
        /// </summary>
        /// <remarks>
        /// 区域和页号取自同一个 EditAreaObject。此前调用方按"页号取自选中框的反查、区域取自
        /// GetCurrentTextArea()"两个来源各取一半，两者不同步时页号是 -1 而区域非空，调用方拿
        /// -1 去 PageAtIndex 得到 null，随即空引用。
        /// </remarks>
        public CPDFEditArea GetSelectedEditArea(out int pageIndex)
        {
            EditAreaObject areaObject = currentEditAreaObject;
            if (areaObject == null && lastSelectedRect != null)
            {
                editArea.TryGetValue(lastSelectedRect, out areaObject);
            }

            if (areaObject == null || areaObject.cPDFEditArea == null)
            {
                pageIndex = -1;
                return null;
            }

            pageIndex = areaObject.PageIndex;
            return areaObject.GetTextArea() ?? areaObject.cPDFEditArea;
        }

        #region FrameSelect
        int selectFrameSelectToolTag = -1;
        private void InsertFrameSelectToolView()
        {
            FrameSelectTool frameSelectTool = new FrameSelectTool();
            int annotViewindex = PDFViewer.GetMaxViewIndex();
            PDFViewer.InsertView(annotViewindex, frameSelectTool);
            selectFrameSelectToolTag = frameSelectTool.GetResTag();
        }

        public void DrawFrameSelect()
        {
            if (!isMultiSelected)
            {
                return;
            }
            if (PDFViewer.CurrentRenderFrame == null)
            {
                return;
            }
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectFrameSelectToolTag);
            Point point = Mouse.GetPosition(this);
            PDFViewer.GetPointPageInfo(point, out int index, out Rect paintRect, out Rect pageBound);
            (baseLayer as FrameSelectTool).StartDraw(point, pageBound, pageBound, PDFViewer.CurrentRenderFrame.ZoomFactor, index);
        }

        public void DrawMoveFrameSelect()
        {
            if (!isMultiSelected)
            {
                return;
            }
            if (PDFViewer.CurrentRenderFrame == null)
            {
                return;
            }
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectFrameSelectToolTag);
            Point point = Mouse.GetPosition(this);
            (baseLayer as FrameSelectTool).MoveDraw(point, PDFViewer.CurrentRenderFrame.ZoomFactor);
        }

        int FrameSelectPageIndex = -1;

        public Rect DrawEndFrameSelect()
        {
            if (PDFViewer.CurrentRenderFrame == null)
            {
                return new Rect();
            }
            BaseLayer baseLayer = PDFViewer.GetViewForTag(selectFrameSelectToolTag);
            return (baseLayer as FrameSelectTool).EndDraw(ref FrameSelectPageIndex);
        }

        /// <summary>
        /// Add multi Selected
        /// </summary>
        /// <param name="rectFrameSelect"></param>
        public void FrameSelectAddRect(Rect rectFrameSelect)
        {
            if (rectFrameSelect.Width == 0 || rectFrameSelect.Height == 0 || PDFViewer.CurrentRenderFrame == null)
                return;

            RenderFrame currentRenderFrame = PDFViewer.CurrentRenderFrame;
            BaseLayer customizeLayer = PDFViewer.GetViewForTag(textEditTag);
            customizeLayer.Children.Clear();
            CaretVisual caretVisual = new CaretVisual(GetDefaultDrawParam());
            customizeLayer.Children.Add(caretVisual);

            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            foreach (RenderData item in currentRenderFrame.GetRenderDatas())
            {
                if (item.PageIndex == FrameSelectPageIndex && item.CPDFEditPageObj != null)
                {
                    foreach (CPDFEditArea editArea in item.CPDFEditPageObj.GetEditAreaList())
                    {
                        Rect editAreaRect = new Rect();
                        if (editArea.Type == CPDFEditType.EditImage)
                        {
                            if ((contentEditType & CPDFEditType.EditImage) != CPDFEditType.EditImage)
                                continue;

                            editAreaRect = DataConversionForWPF.CRectConversionForRect((editArea as CPDFEditImageArea).GetClipRect());
                        }
                        else if (editArea.Type == CPDFEditType.EditText)
                        {
                            if ((contentEditType & CPDFEditType.EditText) != CPDFEditType.EditText)
                                continue;

                            editAreaRect = DataConversionForWPF.CRectConversionForRect(editArea.GetFrame());
                        }
                        else if (editArea.Type == CPDFEditType.EditPath)
                        {
                            if ((contentEditType & CPDFEditType.EditPath) != CPDFEditType.EditPath)
                                continue;

                            editAreaRect = DataConversionForWPF.CRectConversionForRect((editArea as CPDFEditPathArea).GetClipRect());
                        }

                        if (rectFrameSelect.IntersectsWith(editAreaRect))
                        {
                            SelectedRect editAreaSelectedRect = GetSelectedRectForEditAreaObject(editArea);
                            if (editAreaSelectedRect == null && editArea is CPDFEditPathArea)
                            {
                                cachePathList.Add(editArea as CPDFEditPathArea);

                                editAreaRect.X = (editAreaRect.X) * currentZoom;
                                editAreaRect.Y = (editAreaRect.Y) * currentZoom;
                                editAreaRect.Width *= currentZoom;
                                editAreaRect.Height *= currentZoom;
                                editAreaRect = DpiHelper.PDFRectToStandardRect(editAreaRect);
                                editAreaRect.X += item.PageBound.X;
                                editAreaRect.Y += item.PageBound.Y;

                                editAreaSelectedRect = new SelectedRect(GetDefaultDrawParam(), SelectedType.PDFEdit);
                                editAreaSelectedRect.SetEditPen(editPen, editHoverPen);
                                editAreaSelectedRect.SetDrawMoveType(DrawMoveType.kReferenceLine);
                                customizeLayer.Children.Add(editAreaSelectedRect);

                                editAreaSelectedRect.SetRectPadding(5);
                                editAreaSelectedRect.SetRect(editAreaRect, currentZoom);
                                editAreaSelectedRect.SetMaxRect(item.PageBound);
                                editAreaSelectedRect.SetIgnorePointsAll();

                                EditAreaObject editAreaObjects = new EditAreaObject();
                                editAreaObjects.ControlType = PointControlType.None;
                                editAreaObjects.cPDFEditArea = editArea;
                                editAreaObjects.cPDFEditPage = item.CPDFEditPageObj;
                                editAreaObjects.PageIndex = item.PageIndex;
                                editAreaObjects.EditAreaIndex = item.CPDFEditPageObj.GetEditAreaList().IndexOf(editArea);
                                editAreaObjects.PageBound = item.PageBound;
                                editAreaObjects.PaintRect = item.PaintRect;

                                this.editArea.Add(editAreaSelectedRect, editAreaObjects);
                            }

                            SelectedRect selectedRect = new SelectedRect(GetDefaultDrawParam(), SelectedType.PDFEdit);
                            selectedRect.SetEditPen(editPen, editHoverPen);
                            multiSelectedRect.SetSelectedType(SelectedType.PDFEdit);
                            selectedRect.SetDrawMoveType(DrawMoveType.kReferenceLine);
                            selectedRect.SetRect(editAreaSelectedRect.GetRect(), currentZoom);
                            selectedRect.SetMaxRect(editAreaSelectedRect.GetMaxRect());

                            EditAreaObject editAreaObject = null;
                            foreach (var eitem in this.editArea)
                            {
                                if (eitem.Value.cPDFEditArea == editArea)
                                {
                                    editAreaObject = eitem.Value;
                                    break;
                                }
                            }

                            int pageIndex = editAreaObject.PageIndex;
                            if (multiPage != pageIndex && editAreaList.Count > 0)
                            {
                                foreach (int itemIndex in editAreaMultiIndex)
                                {
                                    SelectedRect oldRect = GetEditAreaForIndex(multiPage, itemIndex);
                                    oldRect?.Draw();
                                }

                                editAreaMultiIndex.Clear();
                                multiSelectedRect.ClearDraw();
                                multiSelectedRect.CleanMulitSelectedRect();
                            }

                            multiPage = pageIndex;
                            editAreaMultiIndex.Add(editAreaObject.EditAreaIndex);
                            editAreaList.Add(selectedRect, editAreaObject);
                            multiSelectedRect.Children.Add(selectedRect);
                            multiSelectedRect.SetMulitSelectedRect(selectedRect, editAreaObject.PageIndex, editAreaObject.EditAreaIndex);

                            multiSelectedRect.SetRect(editAreaSelectedRect.GetRect());
                            multiSelectedRect.SetMaxRect(editAreaSelectedRect.GetMaxRect());
                            //multiSelectedRect.Draw();
                        }
                    }
                }
            }

            //PDFViewer.UpdateRenderFrame();
            SetEditTextRect(PDFViewer.CurrentRenderFrame);
            ReDrawSelectedMultiRect();
        }

        #endregion

        #region Multiple selection alignment
        public void SetPDFEditAlignment(AlignModes align)
        {
            if (!CanEditSelectedPages()) return;
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect multiSelectedRect = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (multiSelectedRect == null || multiSelectedRect.Children.Count <= 1 || align == AlignModes.AlignNone)
            {
                return;
            }
            Dictionary<AlignModes, Action> processAction = new Dictionary<AlignModes, Action>();
            processAction[AlignModes.AlignLeft] = SetPDFEditAlignLeft;
            processAction[AlignModes.AlignVerticalCenter] = SetPDFEditAlignVerticalCenter;
            processAction[AlignModes.AlignRight] = SetPDFEditAlignRight;
            processAction[AlignModes.AlignTop] = SetPDFEditAlignTop;
            processAction[AlignModes.AlignHorizonCenter] = SetPDFEditAlignHorizonCenter;
            processAction[AlignModes.AlignBottom] = SetPDFEditAlignBottom;
            processAction[AlignModes.DistributeHorizontal] = SetPDFEditDistributeHorizontal;
            processAction[AlignModes.DistributeVertical] = SetPDFEditDistributeVertical;

            if (processAction.ContainsKey(align))
            {
                processAction[align].Invoke();
            }
        }

        private Rect GetDrawAlignRect(Point RectMovePoint, Rect drawRect, Rect maxRect)
        {
            double TmpLeft, TmpRight, TmpUp, TmpDown;
            Point OffsetPos = CalcMoveBound(drawRect, RectMovePoint, maxRect);
            TmpLeft = drawRect.Left + OffsetPos.X;
            TmpRight = drawRect.Right + OffsetPos.X;
            TmpUp = drawRect.Top + OffsetPos.Y;
            TmpDown = drawRect.Bottom + OffsetPos.Y;
            return new Rect(TmpLeft, TmpUp, TmpRight - TmpLeft, TmpDown - TmpUp);
        }

        protected Point CalcMoveBound(Rect currentRect, Point offsetPoint, Rect maxRect)
        {
            double cLeft = currentRect.Left;
            double cRight = currentRect.Right;
            double cUp = currentRect.Top;
            double cDown = currentRect.Bottom;

            double TmpLeft = cLeft + offsetPoint.X;
            double TmpRight = cRight + offsetPoint.X;
            double TmpUp = cUp + offsetPoint.Y;
            double TmpDown = cDown + offsetPoint.Y;
            if (TmpLeft <= maxRect.Left)
            {
                TmpRight = (cRight - cLeft) + maxRect.Left;
                TmpLeft = maxRect.Left;
            }
            if (TmpUp <= maxRect.Top)
            {
                TmpDown = (cDown - cUp) + maxRect.Top;
                TmpUp = maxRect.Top;
            }
            if (TmpRight >= maxRect.Right)
            {
                TmpLeft = maxRect.Right - (cRight - cLeft);
                TmpRight = maxRect.Right;
            }
            if (TmpDown >= maxRect.Bottom)
            {
                TmpUp = maxRect.Bottom - (cDown - cUp);
                TmpDown = maxRect.Bottom;
            }
            offsetPoint = new Point(TmpLeft - cLeft, TmpUp - cUp);
            return offsetPoint;
        }

        private void SetPDFEditAlignLeft()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }

            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            Rect MaxRect = MultiSelectEditList.GetMaxRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                rect.X = rect.X + item.GetRectPadding();
                item.SetRect(GetDrawAlignRect(AlignmentsHelp.SetAlignLeft(rect, drawRect), rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                rect2.X = rect2.X + item.GetRectPadding();
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));

                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditAlignVerticalCenter()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }

            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                if (currentZoom < 1)
                {
                    rect.Y = rect.Y + currentZoom;
                }
                else
                {
                    rect.Y = rect.Y;
                }
                item.SetRect(GetDrawAlignRect(AlignmentsHelp.SetAlignVerticalCenter(rect, drawRect), rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                if (currentZoom < 1)
                {
                    rect2.Y = rect2.Y + currentZoom;
                }
                else
                {
                    rect2.Y = rect2.Y;
                }
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));
                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditAlignRight()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }

            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                if (currentZoom < 1)
                {
                    rect.X = rect.X - editPadding;
                }
                else
                {
                    rect.X = rect.X - editPadding;
                }

                item.SetRect(GetDrawAlignRect(AlignmentsHelp.SetAlignRight(rect, drawRect), rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                if (currentZoom < 1)
                {
                    rect2.X = rect2.X - editPadding;
                }
                else
                {
                    rect2.X = rect2.X - editPadding;
                }

                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));
                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditAlignTop()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }

            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                if (editAreaObject == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                rect.Y = rect.Y + editPadding;
                item.SetRect(GetDrawAlignRect(AlignmentsHelp.SetAlignTop(rect, drawRect), rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                rect2.Y = rect2.Y + editPadding;
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));

                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditAlignHorizonCenter()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }

            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                item.SetRect(GetDrawAlignRect(AlignmentsHelp.SetAlignHorizonCenter(rect, drawRect), rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));
                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditAlignBottom()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }

            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                rect.Y = rect.Y - editPadding;
                item.SetRect(GetDrawAlignRect(AlignmentsHelp.SetAlignBottom(rect, drawRect), rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                rect2.Y = rect2.Y - editPadding;
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));
                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditDistributeHorizontal()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }
            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            List<Rect> rects = new List<Rect>();
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect item in MultiSelectEditList.GetMulitSelectList())
            {
                Rect rect = item.GetRect();
                rects.Add(rect);
            }
            Dictionary<Rect, Point> rectandpoint = AlignmentsHelp.SetGapDistributeHorizontal(rects, drawRect);
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                item.SetRect(GetDrawAlignRect(rectandpoint[rect], rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));
                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }

        private void SetPDFEditDistributeVertical()
        {
            List<CPDFEditArea> editAreaObjectlist = new List<CPDFEditArea>();
            MultiSelectedRect MultiSelectEditList = CommonHelper.FindVisualChild<MultiSelectedRect>(PDFViewer.GetViewForTag(MultiSelectedRectViewTag));
            if (MultiSelectEditList == null || MultiSelectEditList.Children.Count <= 1)
            {
                return;
            }
            Rect maxRect = MultiSelectEditList.GetDrawRect();
            if (maxRect == Rect.Empty || (maxRect.Width * maxRect.Height) == 0)
            {
                return;
            }
            List<Rect> rects = new List<Rect>();
            Rect drawRect = MultiSelectEditList.GetDrawRect();
            GroupHistory groupHistory = new GroupHistory();
            CPDFDocument cPDFDocument = GetCPDFViewer().GetDocument();
            CPDFPage cPDFPage = cPDFDocument.PageAtIndex(multiPage);
            CPDFEditPage cPDFEditPage = cPDFPage.GetEditPage();
            // The selected areas come from the page the viewer prepared; beginning editing again
            // would wait for AI or, under another type, invalidate the areas being aligned.
            if (!CanEditTargetPage(multiPage)) return;
            foreach (SelectedRect item in MultiSelectEditList.GetMulitSelectList())
            {
                Rect rect = item.GetRect();
                rects.Add(rect);
            }
            Dictionary<Rect, Point> rectandpoint = AlignmentsHelp.SetGapDistributeVertical(rects, drawRect);
            foreach (SelectedRect checkItem in MultiSelectEditList.GetMulitSelectList())
            {
                SelectedRect item = checkItem;
                EditAreaObject editAreaObject = GetEditAreaObjectListForRect(item);
                if (editAreaObject == null)
                {
                    if (MultiSelectEditList.GetRelationKey(item, out int checkPage, out int checkEdit))
                    {
                        editAreaObject = GetEditAreaObjectListForIndex(checkPage, checkEdit);
                    }
                }
                if (item == null)
                {
                    continue;
                }
                PDFEditHistory pDFEditHistory = new PDFEditHistory();
                pDFEditHistory.PageIndex = multiPage;
                pDFEditHistory.EditPage = cPDFEditPage;
                if (editAreaObject == null)
                {
                    continue;
                }
                EditAreaObject newEditAreaObject = GetSelectedForIndex(multiPage, editAreaObject.EditAreaIndex);
                Rect rect = item.GetRect();
                item.SetRect(GetDrawAlignRect(rectandpoint[rect], rect, drawRect), currentZoom);
                Rect rect2 = item.GetRect();
                Rect pageBound = newEditAreaObject.PageBound;
                Rect PDFRect = DpiHelper.StandardRectToPDFRect(new Rect((rect2.Left - pageBound.Left) / currentZoom, (rect2.Top - pageBound.Top) / currentZoom, rect2.Width / currentZoom, rect2.Height / currentZoom));
                editAreaObject.cPDFEditArea.SetFrame(DataConversionForWPF.RectConversionForCRect(PDFRect));
                groupHistory.Histories.Add(pDFEditHistory);
            }
            PDFViewer.UndoManager.AddHistory(groupHistory);
            MultiSelectEditList.Draw();
            PDFViewer.UpdateRenderFrame(multiPage);
        }
        #endregion
    }
}
