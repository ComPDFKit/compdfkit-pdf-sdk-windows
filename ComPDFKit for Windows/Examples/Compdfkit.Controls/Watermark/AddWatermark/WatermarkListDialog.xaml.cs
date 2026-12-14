using ComPDFKit.PDFDocument;
using ComPDFKit.PDFWatermark;
using ComPDFKit.Controls.Helper;
using ComPDFKit.Tool;
using ComPDFKit.Worker;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;

using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Xml.Linq;
using MessageBox = System.Windows.MessageBox;
using Path = System.IO.Path;

namespace ComPDFKit.Controls.PDFControl
{
    /// <summary>
    /// Interaction logic for WatermarkListDialog.xaml
    /// </summary>
    public partial class WatermarkListDialog : Window
    {
        private WatermarkData watermarkData;
        public WatermarkListDialog()
        {
            InitializeComponent();
            Title = LanguageHelper.SecurityManager.GetString("Title_AddWatermark");
        }

        private void NextBtn_Click(object sender, RoutedEventArgs e)
        {
            WatermarkDialog watermarkDialog = new WatermarkDialog
            {
                Owner = this
            };

            watermarkDialog.WindowClosed += WatermarkDialog_WindowClosed;
            if (watermarkDialog.InitWithFileInfo(FileGridListWithPageRangeControl.FileForDisplay))
            {
                watermarkDialog.ShowDialog();
            }
            else
            {
                MessageBox.Show("No file selected.");
            }
        }

        private async void WatermarkDialog_WindowClosed(object sender, WatermarkData watermarkData)
        {
            if (watermarkData != null)
            {
                this.watermarkData = watermarkData;
                var dialog = new FolderBrowserDialog();
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }
                else
                {
                    if (watermarkData.Type != C_Watermark_Type.WATERMARK_TYPE_TEXT && watermarkData.Type != C_Watermark_Type.WATERMARK_TYPE_IMG)
                    {
                        return;
                    }

                    var path = dialog.SelectedPath;
                    List<string> failed = new List<string>();
                    if (DocumentWorkerSettings.UseWorkerProcess)
                    {
                        // Each file is watermarked in a ComPDFKit.Worker process, from the file on disk; the
                        // SDK runs several at once. The window stays open, disabled, until all are done.
                        IsEnabled = false;
                        Cursor = System.Windows.Input.Cursors.Wait;
                        List<Task> jobs = new List<Task>();
                        foreach (var fileInfo in FileGridListWithPageRangeControl.FileInfoDataList)
                        {
                            jobs.Add(AddWatermarkAsync(fileInfo, GetSavePath(path, fileInfo), failed));
                        }
                        await Task.WhenAll(jobs);
                        Cursor = null;
                        IsEnabled = true;
                    }
                    else
                    {
                        // In this process, on the documents already opened for the list.
                        foreach (var fileInfo in FileGridListWithPageRangeControl.FileInfoDataList)
                        {
                            AddWatermarkInProcess(fileInfo, GetSavePath(path, fileInfo), failed);
                        }
                    }

                    if (failed.Count > 0)
                    {
                        MessageBox.Show(string.Join(Environment.NewLine, failed));
                    }
                    System.Diagnostics.Process.Start("explorer.exe", "/select," + path + Path.DirectorySeparatorChar + Path.GetFileNameWithoutExtension(FileGridListWithPageRangeControl.FileInfoDataList[0].Document.FileName) + "_Watermark.pdf");
                }
            }
            Close();
        }

        private static string GetSavePath(string folder, FileInfoWithRange fileInfo)
        {
            return Path.Combine(folder, Path.GetFileNameWithoutExtension(fileInfo.Document.FileName) + "_"
                + LanguageHelper.SecurityManager.GetString("FileName_Watermark")) + ".pdf";
        }

        private void AddWatermarkInProcess(FileInfoWithRange fileInfo, string savePath, List<string> failed)
        {
            CPDFDocument document = fileInfo.Document;
            CPDFWatermark watermark = document.InitWatermark(watermarkData.Type);
            if (watermarkData.Type == C_Watermark_Type.WATERMARK_TYPE_TEXT)
            {
                watermark.SetText(watermarkData.Text);
                watermark.SetFontName(watermarkData.FontName);
                watermark.SetTextRGBColor(watermarkData.Color);
                watermark.SetFontSize(watermarkData.FontSize);
                watermark.SetScale(1);
            }
            else
            {
                Bitmap bitmap = CommonHelper.ConvertTo32bppArgb(new Bitmap(watermarkData.ImagePath));
                byte[] byteArray = CommonHelper.ConvertBitmapToByteArray(bitmap);
                watermark.SetImage(byteArray, bitmap.Width, bitmap.Height);
                watermark.SetScale((float)(watermarkData.ImageScale / 100.0));
            }

            // The list holds 1-based page numbers; the watermark takes a 0-based range.
            watermark.SetPages(CommonHelper.GetPageParmFromList(fileInfo.PageRangeList.Select(page => page - 1).ToList()));
            watermark.SetRotation((float)(watermarkData.Rotation * Math.PI / 180.0));
            watermark.SetOpacity(watermarkData.Opacity);
            watermark.SetVertalign((C_Watermark_Vertalign)(watermarkData.Align / 3));
            watermark.SetHorizalign((C_Watermark_Horizalign)(watermarkData.Align % 3));
            watermark.SetVertOffset(watermarkData.VertOffset);
            watermark.SetHorizOffset(watermarkData.HorizOffset);
            watermark.SetFront(watermarkData.IsFront);
            watermark.SetFullScreen(watermarkData.IsFullScreen);
            watermark.SetVerticalSpacing(watermarkData.VerticalSpacing);
            watermark.SetHorizontalSpacing(watermarkData.HorizontalSpacing);
            watermark.CreateWatermark();
            if (!document.WriteToFilePath(savePath))
            {
                failed.Add(fileInfo.Path);
            }
        }

        private async Task AddWatermarkAsync(FileInfoWithRange fileInfo, string savePath, List<string> failed)
        {
            try
            {
                CPDFWatermarkOptions watermark = watermarkData.Type == C_Watermark_Type.WATERMARK_TYPE_TEXT
                    ? CreateTextWatermarkOptions()
                    : CreateImageWatermarkOptions();
                SetCommonWatermarkOptions(watermark, fileInfo.PageRangeList);
                await CPDFWorker.AddWatermarkFileAsync(fileInfo.Path, savePath, watermark,
                    new CPDFFileJobOptions { Password = fileInfo.Password });
            }
            catch (Exception ex) when (ex is CPDFWorkerException || ex is ArgumentException || ex is IOException)
            {
                failed.Add(fileInfo.Path + ": " + ex.Message);
            }
        }

        private CPDFWatermarkOptions CreateImageWatermarkOptions()
        {
            Bitmap bitmap = new Bitmap(watermarkData.ImagePath);
            bitmap = CommonHelper.ConvertTo32bppArgb(bitmap);
            byte[] byteArray = CommonHelper.ConvertBitmapToByteArray(bitmap);
            return new CPDFWatermarkOptions
            {
                Type = C_Watermark_Type.WATERMARK_TYPE_IMG,
                ImageData = byteArray,
                ImageWidth = bitmap.Width,
                ImageHeight = bitmap.Height,
                Scale = (float)(watermarkData.ImageScale / 100.0)
            };
        }

        private CPDFWatermarkOptions CreateTextWatermarkOptions()
        {
            return new CPDFWatermarkOptions
            {
                Type = C_Watermark_Type.WATERMARK_TYPE_TEXT,
                Text = watermarkData.Text,
                FontName = watermarkData.FontName,
                TextColor = watermarkData.Color,
                FontSize = watermarkData.FontSize,
                Scale = 1
            };
        }

        private void SetCommonWatermarkOptions(CPDFWatermarkOptions watermark, List<int> pageRangeList)
        {
            // The list holds 1-based page numbers; the watermark takes a 0-based range.
            watermark.Pages = CommonHelper.GetPageParmFromList(pageRangeList.Select(page => page - 1).ToList());
            watermark.Rotation = (float)(watermarkData.Rotation * Math.PI / 180.0);
            watermark.Opacity = watermarkData.Opacity;

            watermark.Vertalign = (C_Watermark_Vertalign)(watermarkData.Align / 3);
            watermark.Horizalign = (C_Watermark_Horizalign)(watermarkData.Align % 3);

            watermark.VertOffset = watermarkData.VertOffset;
            watermark.HorizOffset = watermarkData.HorizOffset;
            watermark.Front = watermarkData.IsFront;
            watermark.FullScreen = watermarkData.IsFullScreen;
            watermark.VerticalSpacing = watermarkData.VerticalSpacing;
            watermark.HorizontalSpacing = watermarkData.HorizontalSpacing;
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            foreach (var fileInfo in FileGridListWithPageRangeControl.FileInfoDataList)
            {
                fileInfo.Document.Release();
            }
            base.OnClosed(e);
        }
    }
}
