using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO; 
using System.Reflection;
using System.Resources; 
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using System.Xml;
using ComPDFKit.NativeMethod;
using ComPDFKit.PDFDocument;
using ComPDFKit.Worker;
using ComPDFKit.Controls.Helper;
using ComPDFKitViewer;
using PDFViewer.Properties;

namespace PDFViewer
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static string CurrentCulture = Settings.Default.Cultrue;
        public static List<string> SupportedCultureList = new List<string>()
        {
            "en-US", "zh-CN"
        };

        public static FilePathList OpenedFilePathList = new FilePathList();
        public static ResourceManager MainResourceManager = new ResourceManager("PDFViewer.Strings.SettingDialog", Assembly.GetExecutingAssembly());

        public static bool LicenseVerify()
        {
            if (!CPDFSDKVerifier.LoadNativeLibrary())
            { 
                return false; 
            }

            LicenseErrorCode verifyResult = CPDFSDKVerifier.LicenseVerify(SDKLicenseHelper.GetLicenseXMLPath());
            CPDFSDKVerifier.PrintPermissions();
            return (verifyResult == LicenseErrorCode.E_LICENSE_SUCCESS); 
        }

        private static void InitializeDocumentAI()
        {
            // Loads DocumentAI and its dependencies from the x64 folder next to ComPDFKit.NET.dll.
            if (!CPDFSDKVerifier.LoadDocumentAILibrary())
            {
                return;
            }

            string model = "layout.model";
            string modelPath = Environment.GetEnvironmentVariable("COMPDFKIT_DOCUMENT_AI_MODEL_PATH");
            if (string.IsNullOrWhiteSpace(modelPath))
            {
                modelPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "models", model);
            }
            else if (Directory.Exists(modelPath))
            {
                modelPath = Path.Combine(modelPath, model);
            }

            if (File.Exists(modelPath))
            {
                CPDFSDKVerifier.SetDocumentAIModelPath(modelPath);
                CPDFSDKVerifier.InitializeDocumentAITableModel();
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Pairs with InitializeDocumentAITableModel: with out-of-process AI this stops the AI
            // worker at once, instead of when this process has finished exiting.
            CPDFSDKVerifier.ReleaseDocumentAITableModel();
            base.OnExit(e);
        }

        protected override void OnStartup(StartupEventArgs e)
        { 
            if (string.IsNullOrEmpty(CurrentCulture))
            {
                CurrentCulture = CultureInfo.CurrentCulture.Name;
                if (!SupportedCultureList.Contains(CurrentCulture))
                {
                    CurrentCulture = "en-US";
                }
                Settings.Default.Cultrue = CurrentCulture;
                Settings.Default.Save();
            }

            Thread.CurrentThread.CurrentUICulture = new CultureInfo(CurrentCulture);
            Thread.CurrentThread.CurrentCulture = new CultureInfo(CurrentCulture);

            base.OnStartup(e);
             
            LicenseVerify();

            // Move the process-wide part of the Direct2D startup cost - loading the native bridge and
            // letting the driver bring up D3D/D2D - into idle startup time, so it does not land on the
            // first frame of the first document. On a background thread: this API touches no WPF object.
            Task.Run(() => CPDFViewer.PrewarmRenderPipeline());

            CPDFWorker.Configure(new CPDFWorkerOptions
            {
                AIOutOfProcess = true,
                FallbackInProcess = false
            });
            // Compression, batch watermark and full-text search; off by default. AI is set above.
            ComPDFKit.Tool.DocumentWorkerSettings.UseWorkerProcess = Settings.Default.UseWorkerProcess;
            InitializeDocumentAI();
            //CPDFSDKVerifier.PrintPermissions();
            //CPDFSDKVerifier.LicenseRefreshed -= CPDFSDKVerifier_LicenseRefreshed;
            //CPDFSDKVerifier.LicenseRefreshed += CPDFSDKVerifier_LicenseRefreshed;
            HistoryFile(@"TestFile\ComPDFKit_Sample_File_Windows.pdf");
            FileHistoryHelper<PDFFileInfo>.Instance.LoadHistory();
        }

        //private void CPDFSDKVerifier_LicenseRefreshed(object sender, ResponseModel e)
        //{
        //    if(e != null)
        //    {
        //        string message = string.Format("{0} {1}", e.Code, e.Message);
        //        Trace.WriteLine(message);
        //    }
        //    else
        //    {
        //        Trace.WriteLine("Network not connected."); 
        //    } 
        //}

        private void HistoryFile(string item)
        {
            PDFFileInfo fileInfo = new PDFFileInfo();
            fileInfo.FilePath = item;
            fileInfo.FileName = Path.GetFileName(item);
            fileInfo.FileSize = CommonHelper.GetFileSize(fileInfo.FilePath);
            fileInfo.OpenDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            FileHistoryHelper<PDFFileInfo>.Instance.AddHistory(fileInfo);
            FileHistoryHelper<PDFFileInfo>.Instance.SaveHistory();
        }
    }

    public class FilePathList : List<string>
    {
        public new void Add(string item)
        {
            base.Add(item);
        }
    }

    public class ResourceConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (parameter == null || string.IsNullOrEmpty(parameter.ToString()))
            {
                return string.Empty;
            }
            return App.MainResourceManager.GetString(parameter.ToString());
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

}
