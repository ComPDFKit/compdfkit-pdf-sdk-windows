using ComPDFKit.PDFAnnotation;
using ComPDFKit.PDFPage;
using ComPDFKit.Tool.Help;
using ComPDFKit.Tool.SettingParam;
using System;
using System.IO;

namespace ComPDFKit.Tool.UndoManager
{
    public class FileAttachmentAnnotHistory : AnnotHistory
    {
        public override int GetAnnotIndex()
        {
            if (CurrentParam != null)
            {
                return CurrentParam.AnnotIndex;
            }
            return base.GetAnnotIndex();
        }

        public override int GetPageIndex()
        {
            if (CurrentParam != null)
            {
                return CurrentParam.PageIndex;
            }
            return base.GetPageIndex();
        }

        public override void SetAnnotIndex(int newIndex)
        {
            if (CurrentParam != null)
            {
                CurrentParam.AnnotIndex = newIndex;
            }

            if (PreviousParam != null)
            {
                PreviousParam.AnnotIndex = newIndex;
            }
        }

        /// <summary>
        /// Embeds the file described by the parameter: the source file when there is one, otherwise
        /// the content read back from an earlier annotation.
        /// </summary>
        /// <remarks>
        /// The SDK only embeds from a path, so stored content goes through a temporary file.
        /// </remarks>
        internal static bool EmbedFile(CPDFFileAttachmentAnnotation attachment, FileAttachmentParam param)
        {
            if (attachment == null || param == null)
            {
                return false;
            }

            string fileName = FileAttachmentParam.ToSafeFileName(string.IsNullOrEmpty(param.FileName)
                ? Path.GetFileName(param.FilePath)
                : param.FileName);

            bool embedded = false;
            if (!string.IsNullOrEmpty(param.FilePath) && File.Exists(param.FilePath))
            {
                embedded = attachment.SetFile(param.FilePath, fileName);
            }
            else if (param.FileData != null && param.FileData.Length > 0)
            {
                string tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(tempDirectory);
                    string tempPath = Path.Combine(tempDirectory, fileName);
                    File.WriteAllBytes(tempPath, param.FileData);
                    embedded = attachment.SetFile(tempPath, fileName);
                }
                catch (Exception)
                {
                    embedded = false;
                }
                finally
                {
                    try { Directory.Delete(tempDirectory, true); } catch (Exception) { }
                }
            }

            if (embedded && !string.IsNullOrEmpty(param.FileDescription))
            {
                attachment.SetFileDescription(param.FileDescription);
            }
            return embedded;
        }

        internal override bool Add()
        {
            FileAttachmentParam currentParam = CurrentParam as FileAttachmentParam;
            if (currentParam == null || PDFDoc == null || !PDFDoc.IsValid())
            {
                return false;
            }

            CPDFPage pdfPage = PDFDoc.PageAtIndex(currentParam.PageIndex);
            CPDFFileAttachmentAnnotation attachment =
                pdfPage?.CreateAnnot(C_ANNOTATION_TYPE.C_ANNOTATION_FILEATTACHMENT) as CPDFFileAttachmentAnnotation;
            if (attachment == null)
            {
                return false;
            }

            int annotIndex = pdfPage.GetAnnotCount() - 1;
            attachment.SetRect(currentParam.ClientRect);
            attachment.SetTransparency(currentParam.Transparency);
            if (!string.IsNullOrEmpty(currentParam.IconName))
            {
                attachment.SetIconName(currentParam.IconName);
            }
            EmbedFile(attachment, currentParam);

            if (!string.IsNullOrEmpty(currentParam.Author))
            {
                attachment.SetAuthor(currentParam.Author);
            }

            if (!string.IsNullOrEmpty(currentParam.Content))
            {
                attachment.SetContent(currentParam.Content);
            }
            attachment.SetIsLocked(currentParam.Locked);
            attachment.SetCreationDate(PDFHelp.GetCurrentPdfTime());
            attachment.UpdateAp();
            attachment.ReleaseAnnot();

            currentParam.AnnotIndex = annotIndex;
            if (PreviousParam != null)
            {
                PreviousParam.AnnotIndex = annotIndex;
            }
            return true;
        }

        internal override bool Update(bool isUndo)
        {
            if (CurrentParam as FileAttachmentParam == null || PreviousParam as FileAttachmentParam == null)
            {
                return false;
            }

            if (!MakeAnnotValid(CurrentParam))
            {
                return false;
            }

            CPDFFileAttachmentAnnotation attachment = Annot as CPDFFileAttachmentAnnotation;
            if (attachment == null || !attachment.IsValid())
            {
                return false;
            }

            FileAttachmentParam updateParam = (isUndo ? PreviousParam : CurrentParam) as FileAttachmentParam;
            FileAttachmentParam checkParam = (isUndo ? CurrentParam : PreviousParam) as FileAttachmentParam;

            if (updateParam.Transparency != checkParam.Transparency)
            {
                attachment.SetTransparency(updateParam.Transparency);
            }

            if (!updateParam.ClientRect.Equals(checkParam.ClientRect))
            {
                attachment.SetRect(updateParam.ClientRect);
            }

            if (updateParam.IconName != checkParam.IconName && !string.IsNullOrEmpty(updateParam.IconName))
            {
                attachment.SetIconName(updateParam.IconName);
            }

            if (updateParam.Author != checkParam.Author)
            {
                attachment.SetAuthor(updateParam.Author);
            }

            if (updateParam.Content != checkParam.Content)
            {
                attachment.SetContent(updateParam.Content);
            }

            if (updateParam.Locked != checkParam.Locked)
            {
                attachment.SetIsLocked(updateParam.Locked);
            }

            attachment.SetModifyDate(PDFHelp.GetCurrentPdfTime());
            // The icon is drawn into the appearance for the current rectangle and opacity.
            attachment.UpdateAp();
            return true;
        }

        internal override bool Remove()
        {
            if (MakeAnnotValid(CurrentParam))
            {
                Annot.RemoveAnnot();
                return true;
            }
            return false;
        }
    }
}
