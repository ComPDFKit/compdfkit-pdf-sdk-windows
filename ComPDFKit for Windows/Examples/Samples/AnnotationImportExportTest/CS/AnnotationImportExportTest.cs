using ComPDFKit.PDFAnnotation;
using ComPDFKit.PDFAnnotation.Form;
using ComPDFKit.PDFDocument;
using System;
using System.Collections.Generic;
using System.IO; 
using System.Linq;

namespace AnnotationImportExportTest
{
    internal class AnnotationImportExportTest
    {
        static private string parentPath = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory())));
        static private string outputPath = Path.Combine(parentPath, "Output", "CS");
        private static string tempPath = Path.Combine(outputPath, "temp");

        static void Main(string[] args)
        {

            Console.WriteLine("Running annotation import export test sample…" + Environment.NewLine);

            #region Preparation work

            SDKLicenseHelper.LicenseVerify();
             
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }
            if (!Directory.Exists(tempPath))
            {
                Directory.CreateDirectory(tempPath);
            }

            #endregion

            #region Sample 1: Export Annotation 

            CPDFDocument annotationsDocument = CPDFDocument.InitWithFilePath("Annotations.pdf"); 
            if (ExportAnnotaiton(annotationsDocument))
            {
                Console.WriteLine("Export annotaiton done.");
            }
            Console.WriteLine("--------------------");
            
            #endregion

            #region Sample 2: Import Annotations

            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf"); 
            if (ImportAnnotaiton(document))
            {
                Console.WriteLine("Import annotaiton done.");
            }

            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: Export Specific Annotations

            annotationsDocument = CPDFDocument.InitWithFilePath("Annotations.pdf");
            if (ExportSpecificAnnotations(annotationsDocument))
            {
                Console.WriteLine("Export specific annotations done.");
            }
            else
            {
                Console.WriteLine("Export specific annotations failed.");
            }
            annotationsDocument.Release();
            Console.WriteLine("--------------------");
            
            #endregion
             
            Console.WriteLine("Done");
            Console.WriteLine("--------------------");
            Console.ReadLine();
        }

        /// <summary>
        ///  Export the annotations in the document to XFDF format.
        ///  Parameters in function "ImportAnnotationFromXFDFPath":
        ///  1. path: The path to the exported XFDF file
        ///  2. tempPath: The path for storing temporary files. 
        /// </summary>
        /// <param name="document">A document with multiple annotations</param>
        /// <returns></returns>
        static private bool ExportAnnotaiton(CPDFDocument document)
        {
            var path = Path.Combine(outputPath, "ExportAnnotationTest.xfdf");
            if (!document.ExportAnnotationToXFDFPath(path, tempPath))
            {
                return false;
            }
            Console.WriteLine("Xfdf file in " + path);

            return true;
        }

        /// <summary>
        ///  Importing XFDF into the document.
        ///  Parameters in function "ImportAnnotationFromXFDFPath":
        ///  1. The path to the XFDF file for importing.
        ///  2. The path for storing temporary files.  
        /// </summary>
        /// <param name="document">A document without annotations used for importing XFDF.</param>
        /// <returns></returns>
        static private bool ImportAnnotaiton(CPDFDocument document)
        {
            var path = Path.Combine(outputPath, "ImportAnnotationTest.pdf");

            if (!document.ImportAnnotationFromXFDFPath("Annotations.xfdf", tempPath))
            {
                return false;
            }
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path); 
            return true;
        }

        /// <summary>
        ///  Export only some annotations, to memory or to a file, as XFDF or FDF.
        ///  The annotations must belong to the document; form fields have their own export methods.
        /// </summary>
        /// <param name="document">A document with multiple annotations</param>
        /// <returns></returns>
        static private bool ExportSpecificAnnotations(CPDFDocument document)
        {
            List<CPDFAnnotation> annotations = document.PageAtIndex(0).GetAnnotations()
                .Where(annotation => !(annotation is CPDFWidget)).ToList();
            if (annotations.Count == 0)
            {
                return false;
            }

            // One annotation to memory, as XFDF.
            CPDFXFDFError error = document.ExportAnnotationToXFDF(annotations[0], out byte[] xfdfData);
            if (error != CPDFXFDFError.Success)
            {
                Console.WriteLine("Export failed: " + error);
                return false;
            }
            Console.WriteLine("First annotation exported as {0} bytes of XFDF", xfdfData.Length);

            // The annotations of the first page to a file, as FDF.
            var path = Path.Combine(outputPath, "ExportSpecificAnnotationsTest.fdf");
            error = document.ExportAnnotationsToXFDFFile(annotations, path, CPDFFDFFormat.FDF);
            if (error != CPDFXFDFError.Success)
            {
                Console.WriteLine("Export failed: " + error);
                return false;
            }
            Console.WriteLine("{0} annotations exported to {1}", annotations.Count, path);
            return true;
        }
    }
}
