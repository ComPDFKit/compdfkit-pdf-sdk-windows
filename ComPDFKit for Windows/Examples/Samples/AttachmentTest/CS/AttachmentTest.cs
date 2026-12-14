using ComPDFKit.Attachment;
using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AttachmentTest
{
    internal class AttachmentTest
    {
        static private string parentPath = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory())));
        static private string outputPath = Path.Combine(parentPath, "Output", "CS");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running Attachment test sample…" + Environment.NewLine);
            SDKLicenseHelper.LicenseVerify();
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            #endregion

            #region Sample 1: Add attachments

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            string addedPath = Path.Combine(outputPath, "AddAttachmentsTest.pdf");
            if (AddAttachments(document, addedPath))
            {
                Console.WriteLine("Add attachments done.");
            }
            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 2: Read and extract attachments

            CPDFDocument addedDocument = CPDFDocument.InitWithFilePath(addedPath);
            if (ReadAttachments(addedDocument))
            {
                Console.WriteLine("Read attachments done.");
            }
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: Change and remove attachments

            if (EditAttachments(addedDocument))
            {
                Console.WriteLine("Edit attachments done.");
            }
            addedDocument.Release();
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Embed files in the document
        /// </summary>
        /// <param name="document"></param>
        /// <param name="path">Where to save the document</param>
        /// <returns></returns>
        static private bool AddAttachments(CPDFDocument document, string path)
        {
            // Embed a file, using the file's own name as the attachment name.
            CPDFAttachment logo = document.AddAttachment("logo.png");
            if (logo == null)
            {
                return false;
            }
            logo.SetDescription("ComPDFKit logo");

            // Embed a file under a specified attachment name.
            CPDFAttachment sound = document.AddAttachment("Bird.wav", "BirdSound.wav");
            if (sound == null)
            {
                return false;
            }
            sound.SetDescription("Bird sound");

            // Attachment names must be unique; adding the same name again fails.
            if (document.AddAttachment("logo.png") == null)
            {
                Console.WriteLine("An attachment named logo.png already exists.");
            }

            Console.WriteLine("Attachment count: " + document.GetAttachmentCount());
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }

        /// <summary>
        /// Print the information of every attachment and save the files
        /// </summary>
        /// <param name="document"></param>
        /// <returns></returns>
        static private bool ReadAttachments(CPDFDocument document)
        {
            List<CPDFAttachment> attachments = document.GetAttachmentList();
            if (attachments.Count == 0)
            {
                return false;
            }

            foreach (CPDFAttachment attachment in attachments)
            {
                string name = attachment.GetName();
                Console.WriteLine("Name: " + name);
                Console.WriteLine("Description: " + attachment.GetDescription());
                Console.WriteLine("MIME type: " + attachment.GetMimeType());
                Console.WriteLine("Size: " + attachment.GetSize() + " bytes");
                if (attachment.HasKey("CreationDate"))
                {
                    Console.WriteLine("Creation date: " + attachment.GetStringValue("CreationDate"));
                }

                // The name comes from the document, so strip any path from it before saving.
                string savePath = Path.Combine(outputPath, Path.GetFileName(name));
                if (!attachment.SaveTo(savePath))
                {
                    return false;
                }
                Console.WriteLine("Saved to " + savePath);
                Console.WriteLine();
            }
            return true;
        }

        /// <summary>
        /// Replace the contents of an attachment, change its description and remove another
        /// </summary>
        /// <param name="document"></param>
        /// <returns></returns>
        static private bool EditAttachments(CPDFDocument document)
        {
            CPDFAttachment first = document.GetAttachment(0);
            if (first == null)
            {
                return false;
            }

            // Replace the contents and the description of the first attachment.
            byte[] newData = Encoding.UTF8.GetBytes("Replaced by the ComPDFKit attachment sample.");
            if (!first.ReplaceData(newData) || !first.SetDescription("Replaced contents"))
            {
                return false;
            }
            first.SetStringValue("ModDate", "D:" + DateTime.Now.ToString("yyyyMMddHHmmss"));

            // Remove the last attachment. Removing can shift the indices of the others.
            if (!document.RemoveAttachment(document.GetAttachmentCount() - 1))
            {
                return false;
            }
            Console.WriteLine("Attachment count after removing: " + document.GetAttachmentCount());

            string path = Path.Combine(outputPath, "EditAttachmentsTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }
    }
}
