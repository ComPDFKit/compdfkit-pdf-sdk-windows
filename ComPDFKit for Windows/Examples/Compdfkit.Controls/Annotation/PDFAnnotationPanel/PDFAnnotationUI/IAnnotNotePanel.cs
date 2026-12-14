namespace ComPDFKit.Controls.PDFControlUI
{
    /// <summary>
    /// 带"批注"输入框的属性面板。
    /// </summary>
    /// <remarks>
    /// 批注属于某一条注释，不是创建样式。创建模式下的面板是缓存复用的，每次显示前要清空，
    /// 否则上一条注释的批注会留在框里，看上去像新注释自带了内容。
    /// </remarks>
    internal interface IAnnotNotePanel
    {
        void ClearNoteText();
    }
}
