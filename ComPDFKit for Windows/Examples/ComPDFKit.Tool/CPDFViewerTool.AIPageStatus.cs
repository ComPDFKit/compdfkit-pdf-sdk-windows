using ComPDFKit.Viewer.Layer;
using ComPDFKitViewer;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace ComPDFKit.Tool
{
    public partial class CPDFViewerTool
    {
        private int aiPageStatusViewTag = -1;

        /// <summary>
        /// Adds the layer that shows the AI content editing state on the pages. Inserted last, so
        /// it is drawn above the other layers.
        /// </summary>
        private void InsertAIPageStatusView()
        {
            var layer = new AIPageStatusLayer(PDFViewer);
            PDFViewer.InsertView(PDFViewer.GetMaxViewIndex(), layer);
            aiPageStatusViewTag = layer.GetResTag();
        }
    }

    /// <summary>
    /// Shows the AI preparation state in AI content editing: a shade and a label over every page
    /// that cannot be edited yet, and a short hint on a page whose AI analysis failed.
    /// </summary>
    /// <remarks>
    /// The viewer only reports the state (<see cref="CPDFViewer.GetPageAIState"/> and its AI
    /// events) and draws nothing for it. It draws this layer with the other customize layers on
    /// every frame; state changes and the end of a hint redraw it directly. The layer takes no
    /// part in hit testing, so it never gets in the way of the tool's own mouse handling.
    /// </remarks>
    internal sealed class AIPageStatusLayer : CustomizeLayer
    {
        private static readonly TimeSpan FailureHintDuration = TimeSpan.FromSeconds(4);
        // Strings\AIStatus.resx and AIStatus.zh.resx; looked up with CurrentUICulture, like the
        // demo's other strings, so zh-CN picks the Chinese text and anything else the English.
        private static readonly ResourceManager Texts = new ResourceManager("ComPDFKit.Tool.Strings.AIStatus", typeof(AIPageStatusLayer).Assembly);
        private static readonly Brush ShadeBrush = Frozen(new SolidColorBrush(Color.FromArgb(45, 100, 100, 100)));
        private static readonly Brush LabelBrush = Frozen(new SolidColorBrush(Colors.DimGray));
        private static readonly Typeface LabelTypeface = new Typeface("Segoe UI");
        private const double LabelFontSize = 13;

        private readonly CPDFViewer viewer;
        private readonly Dictionary<int, DateTime> failureHints = new Dictionary<int, DateTime>();
        private readonly DispatcherTimer hintTimer;

        public AIPageStatusLayer(CPDFViewer viewer)
        {
            this.viewer = viewer;
            hintTimer = new DispatcherTimer(DispatcherPriority.Background, viewer.Dispatcher);
            hintTimer.Tick += (sender, e) =>
            {
                hintTimer.Stop();
                Draw();
            };
            viewer.AIPageStateChanged += (sender, e) => Draw();
            // Raised after the viewer clears its edit-scroll translation (see Draw).
            viewer.DrawChanged += (sender, e) => Draw();
            viewer.AIPageAnalysisFailed += (sender, e) =>
            {
                failureHints[e.PageIndex] = DateTime.UtcNow + FailureHintDuration;
                Draw();
            };
        }

        public override void Draw()
        {
            DrawingContext dc = Open();
            // While content edit scrolls, the viewer moves every customize layer with a
            // translation instead of redrawing it, and clears it when the scroll settles. The
            // page rectangles read here are already where the pages are now, so that translation
            // is undone for this drawing; later steps of the same scroll then move it with the
            // pages, as they move the edit boxes.
            bool shifted = PushScrollCompensation(dc);
            try
            {
                DateTime now = DateTime.UtcNow;
                foreach (int page in failureHints.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToList())
                    failureHints.Remove(page);

                RenderFrame frame = viewer.CurrentRenderFrame;
                if (frame?.Renders == null)
                    return;

                foreach (KeyValuePair<int, Rect> page in PageBounds(frame))
                {
                    CPDFAIPageState state = viewer.GetPageAIState(page.Key);
                    if (state != CPDFAIPageState.Ready)
                    {
                        dc.DrawRectangle(ShadeBrush, null, page.Value);
                        DrawLabel(dc, page.Value, StateText(state), true);
                    }
                    else if (failureHints.ContainsKey(page.Key))
                    {
                        DrawLabel(dc, page.Value, Text("AIStatus_Unavailable"), false);
                    }
                }
            }
            finally
            {
                if (shifted)
                    dc.Pop();
                Present();
                ScheduleHintTimer();
            }
        }

        private bool PushScrollCompensation(DrawingContext dc)
        {
            if (Transform == null)
                return false;
            Matrix inverse = Transform.Value;
            if (inverse.IsIdentity || !inverse.HasInverse)
                return false;
            inverse.Invert();
            dc.PushTransform(new MatrixTransform(inverse));
            return true;
        }

        protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters)
        {
            return null;
        }

        protected override GeometryHitTestResult HitTestCore(GeometryHitTestParameters hitTestParameters)
        {
            return null;
        }

        /// <summary>Wakes up when the earliest remaining failure hint is due to go.</summary>
        private void ScheduleHintTimer()
        {
            hintTimer.Stop();
            if (failureHints.Count == 0)
                return;
            TimeSpan wait = failureHints.Values.Min() - DateTime.UtcNow;
            hintTimer.Interval = wait > TimeSpan.Zero ? wait : TimeSpan.FromMilliseconds(1);
            hintTimer.Start();
        }

        /// <summary>Screen rectangle of each page in the frame (a page may be drawn in tiles).</summary>
        private static Dictionary<int, Rect> PageBounds(RenderFrame frame)
        {
            var bounds = new Dictionary<int, Rect>();
            foreach (List<RenderData> items in frame.Renders.Values)
            {
                if (items == null)
                    continue;
                foreach (RenderData item in items)
                {
                    if (item == null || item.PaintRect.IsEmpty || item.PaintRect.Width <= 0 || item.PaintRect.Height <= 0)
                        continue;
                    Rect rect;
                    if (bounds.TryGetValue(item.PageIndex, out rect))
                        rect.Union(item.PaintRect);
                    else
                        rect = item.PaintRect;
                    bounds[item.PageIndex] = rect;
                }
            }
            return bounds;
        }

        private static string StateText(CPDFAIPageState state)
        {
            switch (state)
            {
                case CPDFAIPageState.Queued: return Text("AIStatus_Queued");
                case CPDFAIPageState.Analyzing: return Text("AIStatus_Analyzing");
                case CPDFAIPageState.GivenUp: return Text("AIStatus_Failed");
                default: return Text("AIStatus_Required");
            }
        }

        private static string Text(string key)
        {
            return Texts.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        }

        /// <summary>A rounded label centred horizontally, in the middle of the page or near its top.</summary>
        private static void DrawLabel(DrawingContext dc, Rect page, string text, bool centred)
        {
#pragma warning disable 618 // .NET 4.5 target: no pixels-per-dip overload
            var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                LabelTypeface, LabelFontSize, Brushes.White);
#pragma warning restore 618
            double width = Math.Min(page.Width, formatted.Width + 24);
            double height = formatted.Height + 12;
            double top = centred ? page.Top + Math.Max(0, (page.Height - height) / 2) : page.Top + 8;
            var label = new Rect(page.Left + (page.Width - width) / 2, top, width, height);
            dc.DrawRoundedRectangle(LabelBrush, null, label, 4, 4);
            dc.PushClip(new RectangleGeometry(label));
            dc.DrawText(formatted, new Point(label.Left + 12, label.Top + 6));
            dc.Pop();
        }

        private static Brush Frozen(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
