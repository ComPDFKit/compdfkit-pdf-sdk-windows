using ComPDFKit.PDFDocument;
using System;
using System.IO;

namespace DocumentCompressionTest
{
    internal class DocumentCompressionTest
    {
        private static string outputPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) ?? string.Empty, "Output", "CS");

        static void Main(string[] args)
        {
            #region Preparation work

            Console.WriteLine("Running Document Compression test sample…\r\n");

            SDKLicenseHelper.LicenseVerify();

            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }

            #endregion

            #region Sample 1: Basic Compression

            CPDFDocument document = CPDFDocument.InitWithFilePath("DocumentCompression.pdf");

            if (BasicCompression(document))
            {
                Console.WriteLine("Basic compression done.");
            }
            else
            {
                Console.WriteLine("Basic compression failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 2: Compression with Image Quality Control

            document = CPDFDocument.InitWithFilePath("DocumentCompression.pdf");

            if (CompressWithImageQuality(document))
            {
                Console.WriteLine("Compression with image quality control done.");
            }
            else
            {
                Console.WriteLine("Compression with image quality control failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 3: Compression with Progress Callback

            document = CPDFDocument.InitWithFilePath("DocumentCompression.pdf");

            if (CompressWithProgress(document))
            {
                Console.WriteLine("Compression with progress callback done.");
            }
            else
            {
                Console.WriteLine("Compression with progress callback failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            #region Sample 4: Comprehensive Compression

            document = CPDFDocument.InitWithFilePath("DocumentCompression.pdf");

            if (ComprehensiveCompression(document))
            {
                Console.WriteLine("Comprehensive compression done.");
            }
            else
            {
                Console.WriteLine("Comprehensive compression failed.");
            }

            document.Release();
            Console.WriteLine("--------------------");

            #endregion

            Console.WriteLine("Done!");
            Console.WriteLine("--------------------");

            Console.ReadLine();
        }

        /// <summary>
        /// Basic compression: Remove unused resources and use Flate compression.
        /// This is the simplest optimization that reduces file size without affecting quality.
        /// </summary>
        /// <param name="document">PDF document to compress</param>
        /// <returns>True if compression succeeded</returns>
        static public bool BasicCompression(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "BasicCompressionTest.pdf");

            // Get optimize option from document
            CPDFOptimizeOption optimizeOption = document.GetOptimizeOption();

            // Set basic optimization flags:
            // - OPTIMIZE_FLAG_RMNOTUSE: Remove unused objects/resources
            // - OPTIMIZE_FLAG_USEFLATE: Use Flate compression for streams
            CPDF_OPTIMIZE_FLAG flags =
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_RMNOTUSE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_USEFLATE;
            optimizeOption.SetFlag(flags);

            // Write optimized document (fontSubset = true to subset fonts)
            if (!document.WriteOptimizeToFilePath(outputFilePath, true))
            {
                return false;
            }

            Console.WriteLine("Browse the compressed file in " + outputFilePath);
            return true;
        }

        /// <summary>
        /// Compression with image quality control: Configure image resampling and compression settings.
        /// This method demonstrates fine-grained control over image compression parameters.
        /// </summary>
        /// <param name="document">PDF document to compress</param>
        /// <returns>True if compression succeeded</returns>
        static public bool CompressWithImageQuality(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "ImageQualityCompressionTest.pdf");

            CPDFOptimizeOption optimizeOption = document.GetOptimizeOption();

            // Enable image compression flag
            CPDF_OPTIMIZE_FLAG flags =
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_RMNOTUSE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_BCOMPRESSIMAGE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_USEFLATE;
            optimizeOption.SetFlag(flags);

            // Configure image compression options
            CPDFOptimizeImageOption imageOption = new CPDFOptimizeImageOption();
            
            // Images above this PPI will be downsampled (default: 225)
            imageOption.UperPpi = 225;
            
            // Target PPI for downsampled images (default: 150)
            imageOption.TargetPpi = 150;
            
            // Compression algorithm: JPEG for photos, JPEG2000 for high quality
            // Available: COMP_ALG_JPEG2000, COMP_ALG_JPEG, COMP_ALG_JBIG2, COMP_ALG_CCITT4, COMP_ALG_CCITT3
            imageOption.CompAlg = CPDF_COMP_ALG.COMP_ALG_JPEG;
            
            // Quality: 1-100, lower = smaller file but lower quality (default: 40)
            imageOption.Quality = 60;
            
            // Block size for compression (default: 256)
            imageOption.BlockSize = 256;

            optimizeOption.SetImageOption(imageOption);

            if (!document.WriteOptimizeToFilePath(outputFilePath, true))
            {
                return false;
            }

            Console.WriteLine("Browse the compressed file in " + outputFilePath);
            return true;
        }

        /// <summary>
        /// Compression with progress callback: Monitor compression progress page by page.
        /// Useful for long documents or when you need to show progress in UI.
        /// </summary>
        /// <param name="document">PDF document to compress</param>
        /// <returns>True if compression succeeded</returns>
        static public bool CompressWithProgress(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "ProgressCompressionTest.pdf");

            CPDFOptimizeOption optimizeOption = document.GetOptimizeOption();

            CPDF_OPTIMIZE_FLAG flags =
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_RMNOTUSE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_BCOMPRESSIMAGE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_USEFLATE;
            optimizeOption.SetFlag(flags);

            // Set image quality using the quick method
            // Parameter: quality factor (0.0 - 1.0), lower = more compression
            optimizeOption.SetImageQuality(0.5f);

            // Set progress callback to monitor compression progress
            // The callback receives the current page index (0-based)
            // Return 0 to continue, non-zero to cancel
            int totalPages = document.PageCount;
            optimizeOption.SetGetPageIndexDelegate((pageIndex) =>
            {
                Console.WriteLine($"Compressing page {pageIndex + 1}/{totalPages}...");
                return 0; // Return 0 to continue compression
            });

            if (!document.WriteOptimizeToFilePath(outputFilePath, true))
            {
                return false;
            }

            Console.WriteLine("Browse the compressed file in " + outputFilePath);
            return true;
        }

        /// <summary>
        /// Comprehensive compression: Apply multiple optimization strategies for maximum size reduction.
        /// This combines all available optimization flags for best results.
        /// </summary>
        /// <param name="document">PDF document to compress</param>
        /// <returns>True if compression succeeded</returns>
        static public bool ComprehensiveCompression(CPDFDocument document)
        {
            string outputFilePath = Path.Combine(outputPath, "ComprehensiveCompressionTest.pdf");

            CPDFOptimizeOption optimizeOption = document.GetOptimizeOption();

            // Combine multiple optimization flags for maximum compression:
            // - OPTIMIZE_FLAG_RMNOTUSE: Remove unused objects
            // - OPTIMIZE_FLAG_BCOMPRESSIMAGE: Enable image compression
            // - OPTIMIZE_FLAG_RMDOCINFO: Remove document info dictionary
            // - OPTIMIZE_FLAG_RMMEDTADATA: Remove metadata
            // - OPTIMIZE_FLAG_USEFLATE: Use Flate compression
            // - OPTIMIZE_FLAG_OPTIMIZEPAGECONTENT: Optimize page content streams
            CPDF_OPTIMIZE_FLAG flags =
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_RMNOTUSE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_BCOMPRESSIMAGE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_RMDOCINFO |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_RMMEDTADATA |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_USEFLATE |
                CPDF_OPTIMIZE_FLAG.OPTIMIZE_FLAG_OPTIMIZEPAGECONTENT;
            optimizeOption.SetFlag(flags);

            // Configure aggressive image compression
            CPDFOptimizeImageOption imageOption = new CPDFOptimizeImageOption();
            imageOption.UperPpi = 150;      // Lower threshold for downsampling
            imageOption.TargetPpi = 100;    // Lower target PPI
            imageOption.CompAlg = CPDF_COMP_ALG.COMP_ALG_JPEG2000; // Best quality/size ratio
            imageOption.Quality = 40;        // Lower quality for smaller size
            imageOption.BlockSize = 256;

            optimizeOption.SetImageOption(imageOption);

            // Set progress callback
            int totalPages = document.PageCount;
            optimizeOption.SetGetPageIndexDelegate((pageIndex) =>
            {
                Console.WriteLine($"Optimizing page {pageIndex + 1}/{totalPages}...");
                return 0;
            });

            if (!document.WriteOptimizeToFilePath(outputFilePath, true))
            {
                return false;
            }

            Console.WriteLine("Browse the compressed file in " + outputFilePath);
            return true;
        }
    }
}
