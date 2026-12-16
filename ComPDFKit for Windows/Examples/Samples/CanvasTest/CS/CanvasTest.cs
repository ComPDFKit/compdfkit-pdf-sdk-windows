using ComPDFKit.NativeMethod;
using ComPDFKit.PDFCanvas;
using ComPDFKit.PDFDocument;
using System;
using System.IO;

namespace CanvasTest
{
    internal class CanvasTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running Canvas test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            #endregion

            #region Sample 1: Create a document and draw on it

            if (CreateDocumentAndDraw())
            {
                Console.WriteLine("Create document with canvas done.");
            }
            else
            {
                Console.WriteLine("Create document with canvas failed.");
            }
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 2: Draw on an existing page

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (DrawOnExistingPage(document))
            {
                Console.WriteLine("Draw on existing page done.");
            }
            else
            {
                Console.WriteLine("Draw on existing page failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: Shut down the SDK

            // TryTerminate shuts the SDK down only when every document and SDK object has been released.
            // Otherwise it returns false and the SDK stays usable.
            Console.WriteLine("SDK shut down: {0}", CPDFSDKVerifier.TryTerminate());
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Create a new PDF and draw text, an image, paths, a gradient and a link on it.
        /// Canvas coordinates are in points, with the origin at the bottom-left corner of the page.
        /// </summary>
        static private bool CreateDocumentAndDraw()
        {
            CPDFCanvasDocument canvasDocument = CPDFCanvasDocument.Create();
            if (canvasDocument == null)
            {
                return false;
            }

            try
            {
                // An A4 page. Every canvas holds its own document reference and must be released.
                CPDFCanvas page = canvasDocument.AddPage(595, 842);
                if (page == null)
                {
                    return false;
                }

                try
                {
                    // Text. Colors are RGBA with components from 0 to 1.
                    CPDFCanvasFont font = canvasDocument.StandardFont("Helvetica-Bold");
                    page.DrawTextLine("ComPDFKit Canvas", font, 28, new CPDFCanvasPoint(72, 760),
                        new CPDFCanvasColor(0.1f, 0.2f, 0.5f, 1));
                    float textWidth = canvasDocument.MeasureText(font, 28, "ComPDFKit Canvas");
                    Console.WriteLine("Title width: {0:F1} pt", textWidth);

                    // An image drawn into a box given by its left, bottom, right and top edges.
                    // The box keeps the aspect ratio of the image.
                    byte[] imageData = File.ReadAllBytes("logo.png");
                    CPDFCanvasImage image = canvasDocument.EmbedImage(imageData, new CPDFCanvasImageDesc { Format = 0 });
                    if (image != null)
                    {
                        page.DrawImage(image, new CPDFCanvasBox(72, 640, 280, 720));
                    }

                    // A filled rounded rectangle with an RGBA color.
                    CPDFCanvasPathBuilder roundRect = new CPDFCanvasPathBuilder()
                        .AddRoundRect(new CPDFCanvasBox(300, 620, 523, 720), 12);
                    page.DrawPath(roundRect, CPDFCanvasPaint.Default(new CPDFCanvasColor(1, 0.8f, 0.2f, 1)));

                    // A circle and an arc, filled with CMYK and stroked with RGB device colors.
                    CPDFCanvasPathBuilder shapes = new CPDFCanvasPathBuilder()
                        .AddCircle(new CPDFCanvasPoint(150, 500), 60)
                        .AddArc(new CPDFCanvasBox(300, 440, 520, 560), 0, 270, CPDFCanvasArcConnection.MoveTo);
                    CPDFCanvasPathPaint paint = CPDFCanvasPathPaint.Default();
                    paint.Fill = CPDFCanvasDeviceColor.Cmyk(0, 0.6f, 1, 0);
                    paint.Stroke = CPDFCanvasDeviceColor.Rgb(0, 0, 0);
                    paint.FillOpacity = 0.8f;
                    page.DrawPathWithPaint(shapes, paint);

                    // An axial gradient filling a rectangle.
                    CPDFCanvasGradient gradient = CPDFCanvasGradient.Default();
                    if (gradient != null)
                    {
                        gradient.Kind = 0;
                        gradient.P0 = new CPDFCanvasPoint(72, 0);
                        gradient.P1 = new CPDFCanvasPoint(523, 0);
                        gradient.Stops = new[]
                        {
                            new CPDFCanvasGradientStop { Offset = 0, Color = new CPDFCanvasColor(0.2f, 0.4f, 0.9f, 1) },
                            new CPDFCanvasGradientStop { Offset = 1, Color = new CPDFCanvasColor(0.9f, 0.2f, 0.4f, 1) }
                        };
                        gradient.Path = new CPDFCanvasPathBuilder().AddRect(72, 300, 523, 400).ToSegments();
                        page.DrawGradient(gradient);
                    }

                    // A link that opens a web page.
                    page.DrawTextLine("www.compdf.com", canvasDocument.StandardFont("Helvetica"), 14,
                        new CPDFCanvasPoint(72, 250), new CPDFCanvasColor(0, 0, 1, 1));
                    page.AddLink(new CPDFCanvasLink
                    {
                        Area = new CPDFCanvasBox(72, 245, 180, 265),
                        Action = CPDFCanvasLinkAction.Uri,
                        Target = "https://www.compdf.com/"
                    });
                }
                finally
                {
                    // Releasing the canvas does not delete the page.
                    page.Release();
                }

                canvasDocument.SetDocumentInfo(new CPDFCanvasDocumentInfo { Title = "Canvas Sample", Author = "ComPDFKit" });

                string path = Path.Combine(outputPath, "CanvasCreateTest.pdf");
                if (!canvasDocument.Save(path))
                {
                    Console.WriteLine("Save failed: " + CPDFCanvasDocument.LastError());
                    return false;
                }
                Console.WriteLine("Browse the new file in " + path);
                return true;
            }
            finally
            {
                canvasDocument.Release();
            }
        }

        /// <summary>
        /// Draw a watermark behind the content of an existing page and a line in front of it.
        /// </summary>
        static private bool DrawOnExistingPage(CPDFDocument document)
        {
            // Background: draws behind the page content. Annotations and form fields are not affected.
            CPDFPageCanvas background = document.CreateCanvas(0, CPDFCanvasPlacement.Background);
            if (background == null)
            {
                return false;
            }
            CPDFCanvasFont font = background.StandardFont("Helvetica-Bold");
            background.DrawTextLine("DRAFT", font, 96, new CPDFCanvasPoint(150, 400),
                new CPDFCanvasColor(1, 0, 0, 0.2f));
            bool committed = background.Commit();
            background.Release();
            // A page can have only one open canvas; close it before opening another one on the same page.
            if (!document.CloseCanvas(0) || !committed)
            {
                return false;
            }

            // Foreground: draws on top of the page content.
            CPDFPageCanvas foreground = document.CreateCanvas(0);
            if (foreground == null)
            {
                return false;
            }
            foreground.SetStrokeColor(new CPDFCanvasColor(0, 0, 1, 1));
            foreground.SetLineWidth(2);
            foreground.StrokePath(new CPDFCanvasPathBuilder().MoveTo(72, 100).LineTo(520, 100));
            committed = foreground.Commit();
            foreground.Release();
            // Saving fails while a canvas has uncommitted drawing; close canvases before changing pages.
            if (!document.CloseCanvas(0) || !committed)
            {
                return false;
            }

            string path = Path.Combine(outputPath, "CanvasExistingPageTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }
    }
}
