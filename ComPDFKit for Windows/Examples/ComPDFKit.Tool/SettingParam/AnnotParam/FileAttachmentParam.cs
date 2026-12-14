using ComPDFKit.PDFAnnotation;
using System;
using System.IO;
using System.Text;

namespace ComPDFKit.Tool.SettingParam
{
    public class FileAttachmentParam : AnnotParam
    {
        public FileAttachmentParam()
        {
            CurrentType = C_ANNOTATION_TYPE.C_ANNOTATION_FILEATTACHMENT;
        }

        /// <summary>
        /// Default icon size in PDF points. The SDK draws the icon scaled and centered in the
        /// annotation rectangle.
        /// </summary>
        public const float DefaultIconSize = 24;

        /// <summary>
        /// The file to embed when the annotation is created from the toolbar.
        /// </summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>
        /// The embedded file's content, read back from an existing annotation. Lets undo bring a
        /// deleted attachment back when there is no source file to embed from - an annotation
        /// loaded from a PDF never had one.
        /// </summary>
        public byte[] FileData { get; set; }

        /// <summary>
        /// The attachment name shown to the user.
        /// </summary>
        public string FileName { get; set; } = string.Empty;

        public string FileDescription { get; set; } = string.Empty;

        /// <summary>
        /// Graph, PushPin, Paperclip or Tag.
        /// </summary>
        public string IconName { get; set; } = "PushPin";

        /// <summary>
        /// Turns an attachment name into a bare file name that is safe to create on disk.
        /// </summary>
        /// <remarks>
        /// The name comes from the PDF, so it can carry folders ("..\..\x.exe") or characters
        /// Windows rejects, and Path.GetFileName throws on the latter. Only the last segment is
        /// kept and invalid characters become '_'.
        /// </remarks>
        public static string ToSafeFileName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "attachment";
            }

            int separator = name.LastIndexOfAny(new[] { '\\', '/' });
            if (separator >= 0)
            {
                name = name.Substring(separator + 1);
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder builder = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            }

            string safe = builder.ToString().Trim(' ', '.');
            if (safe.Length == 0)
            {
                return "attachment";
            }

            // CON, NUL, COM1 and the like name devices, with or without an extension.
            string stem = Path.GetFileNameWithoutExtension(safe).ToUpperInvariant();
            bool reserved = stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL"
                || ((stem.StartsWith("COM") || stem.StartsWith("LPT")) && stem.Length == 4 && char.IsDigit(stem[3]));
            return reserved ? "_" + safe : safe;
        }

        public override bool CopyTo(AnnotParam transfer)
        {
            FileAttachmentParam attachmentTransfer = transfer as FileAttachmentParam;
            if (attachmentTransfer == null)
            {
                return false;
            }

            if (!base.CopyTo(attachmentTransfer))
            {
                return false;
            }

            attachmentTransfer.FilePath = FilePath;
            attachmentTransfer.FileData = FileData;
            attachmentTransfer.FileName = FileName;
            attachmentTransfer.FileDescription = FileDescription;
            attachmentTransfer.IconName = IconName;
            return true;
        }
    }
}
