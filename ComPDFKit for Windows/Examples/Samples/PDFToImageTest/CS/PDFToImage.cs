using ComPDFKit.Import;
using ComPDFKit.PDFCanvas;
using System.Runtime.InteropServices;
using ComPDFKit.PDFDocument;
using ComPDFKit.PDFPage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PDFToImageTest
{
    internal class PDFToImage
    {
        private static string parentPath =
                    Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory())));
        private static string outputPath = parentPath + @"\Output\CS";
        static void Main(string[] args)
        {
            Console.WriteLine("Running PDFToImage test sample…" + Environment.NewLine);

            SDKLicenseHelper.LicenseVerify();
            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            PDFPageToImage(document);
            PDFToImage2(document);
            RenderPageToBufferWithRotation(document);
            RenderPageToBufferWithMatrix(document);
            document.Release();
            Console.WriteLine("--------------------");
            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        private static void PDFToImage2(CPDFDocument document)
        {
            document.PdfToImage("1", outputPath);
        }

        /// <summary>
        /// Render the first page into unmanaged memory, rotated 90 degrees clockwise.
        /// </summary>
        static private bool RenderPageToBufferWithRotation(CPDFDocument document)
        {
            CPDFPage pdfPage = document.PageAtIndex(0);
            CSize pageSize = document.GetPageSize(0);

            // Rotated by 90 degrees, the bitmap is as wide as the page is tall. 1 point = 1 pixel here.
            int width = (int)pageSize.height;
            int height = (int)pageSize.width;
            int stride = width * 4;
            IntPtr buffer = Marshal.AllocHGlobal(stride * height);
            try
            {
                // flag 1 renders annotations; the last argument is the number of 90-degree clockwise turns.
                if (!pdfPage.RenderPageBitmapToBuffer(0, 0, width, height, 0xFFFFFFFF, buffer, stride, 1, true, 1))
                {
                    Console.WriteLine("Render with rotation failed.");
                    return false;
                }
                return SaveBgraBuffer(buffer, width, height, stride, "RenderRotatedTest.png");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>
        /// Render the top-left quarter of the first page at twice its size with a transformation matrix.
        /// </summary>
        static private bool RenderPageToBufferWithMatrix(CPDFDocument document)
        {
            CPDFPage pdfPage = document.PageAtIndex(0);
            CSize pageSize = document.GetPageSize(0);

            // The output has the size of the whole page; the matrix scales the page by 2, so only
            // its top-left quarter fits. Page coordinates start at the top-left corner, Y pointing down.
            int width = (int)pageSize.width;
            int height = (int)pageSize.height;
            int stride = width * 4;
            CPDFCanvasMatrix matrix = new CPDFCanvasMatrix { A = 2, D = 2 };
            CRect clip = new CRect(0, height, width, 0);
            IntPtr buffer = Marshal.AllocHGlobal(stride * height);
            try
            {
                if (!pdfPage.RenderPageBitmapWithMatrixToBuffer(width, height, matrix, clip, 0xFFFFFFFF, buffer, stride, 1, true))
                {
                    Console.WriteLine("Render with matrix failed.");
                    return false;
                }
                return SaveBgraBuffer(buffer, width, height, stride, "RenderMatrixTest.png");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>
        /// Save a BGRA buffer as a PNG file.
        /// </summary>
        static private bool SaveBgraBuffer(IntPtr buffer, int width, int height, int stride, string fileName)
        {
            WriteableBitmap bitmap = new WriteableBitmap(width, height, 72, 72, PixelFormats.Bgra32, null);
            bitmap.WritePixels(new Int32Rect(0, 0, width, height), buffer, stride * height, stride);
            string path = Path.Combine(outputPath, fileName);
            SaveWriteableBitmapAsPng(bitmap, path);
            Console.WriteLine("PNG image saved in {0}", path);
            return true;
        }

        static private void SaveWriteableBitmapAsPng(WriteableBitmap writeableBitmap, string fileName)
        {
            using (FileStream stream = new FileStream(fileName, FileMode.Create))
            {
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(writeableBitmap));
                encoder.Save(stream);
            }
        }

        /// <summary>
        /// Convert PDF to image
        /// </summary>
        static private bool PDFPageToImage(CPDFDocument document)
        {
            for (int i = 0; i < document.PageCount; i++)
            {
                CPDFPage pdfPage = document.PageAtIndex(i, true);
                CSize pageSize = document.GetPageSize(0);
                CRect pageRect = new CRect(0, (int)(pageSize.height / 72.0 * 96), (int)(pageSize.width / 72.0 * 96), 0);
                byte[] bmpData = new byte[(int)(pageRect.width() * pageRect.height() * (96 / 72.0) * (96 / 72.0) * 4)];
                pdfPage.RenderPageBitmapWithMatrix((float)(96 / 72.0), pageRect, 0xFFFFFFFF, bmpData, 0, true);

                WriteableBitmap writeableBitmap = new WriteableBitmap((int)pageRect.width(), (int)pageRect.height(), 96, 96, PixelFormats.Bgra32, null);

                writeableBitmap.WritePixels(new Int32Rect(0, 0, (int)pageRect.width(), (int)pageRect.height()), bmpData, writeableBitmap.BackBufferStride, 0);
                var path = outputPath + @"\PDFToImageTest" + i + ".png";
                SaveWriteableBitmapAsPng(writeableBitmap, path);
                Console.WriteLine("Png image saved in {0}", path);
            }
            return false;
        }
    }
}
