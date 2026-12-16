 using ComPDFKit.Import;
using ComPDFKit.PDFAnnotation;
using ComPDFKit.PDFAnnotation.Form;
using ComPDFKit.PDFDocument;
using ComPDFKit.PDFDocument.Action;
using ComPDFKit.PDFPage;
using ComPDFKit.PDFPage.Edit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace InteractiveFormsTest
{
    internal class InteractiveFormsTest
    {
        static private string outputPath = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) + "\\Output\\CS";
          
        static void Main(string[] args)
        {
            Console.WriteLine("Running interactive forms test sample…\r\n");
            SDKLicenseHelper.LicenseVerify();
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }
            CPDFDocument document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (CreateForms(document))
            {
                Console.WriteLine("Create forms done.");
            }
            else
            {
                Console.WriteLine("Create forms failed."); 
            }
            document.Release();
            Console.WriteLine("--------------------");

            document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf");
            if (EditFormFieldProperties(document))
            {
                Console.WriteLine("Edit form field properties done.");
            }
            else
            {
                Console.WriteLine("Edit form field properties failed.");
            }
            document.Release();
            Console.WriteLine("--------------------");
            Console.WriteLine("Done");
            Console.WriteLine("--------------------");
            Console.ReadLine();
        }

        /// <summary>
        /// Create text field.
        /// Text field: used to input text
        /// </summary> 
        static private void CreateTextField(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFTextWidget textField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_TEXTFIELD) as CPDFTextWidget;
            textField.SetRect(new CRect( 28, 75, 235, 32));
            textField.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            textField.SetWidgetBgRGBColor(new byte[] {240,255,240});
        }

        /// <summary>
        ///  Create push button.
        ///  Push button:  Click to perform some actions, such as jumping to a page or website.
        /// </summary> 
        static private void CreatePushButton(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFPushButtonWidget pushButton1 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_PUSHBUTTON) as CPDFPushButtonWidget;
            pushButton1.SetRect(new CRect(28, 150, 150, 100));
            pushButton1.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            pushButton1.SetWidgetBgRGBColor(new byte[] { 180, 180, 220 });
            pushButton1.SetButtonTitle("Go To Page 2");
            CTextAttribute attribute = new CTextAttribute();
            attribute.FontColor = new byte[] { 0, 0, 0 };
            attribute.FontSize = 14;
            attribute.FontName = "Helvetica";
            pushButton1.SetTextAttribute(attribute);
            CPDFGoToAction gotoAction = new CPDFGoToAction();
            CPDFDestination dest = new CPDFDestination();
            dest.PageIndex = 1;
            gotoAction.SetDestination(document, dest);
            pushButton1.SetButtonAction(gotoAction);
            pushButton1.UpdateFormAp();

            CPDFPushButtonWidget pushButton2 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_PUSHBUTTON) as CPDFPushButtonWidget;
            pushButton2.SetRect(new CRect(168, 150, 290, 100));
            pushButton2.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            pushButton2.SetWidgetBgRGBColor(new byte[] { 180, 180, 220 });
            pushButton2.SetButtonTitle("Go To ComPDFKit");
            CTextAttribute attribute2 = new CTextAttribute();
            attribute2.FontColor = new byte[] { 0, 0, 0 };
            attribute2.FontSize = 14;
            attribute2.FontName = "Helvetica";
            pushButton2.SetTextAttribute(attribute);

            CPDFUriAction uriAction = new CPDFUriAction();
            uriAction.SetUri("https://www.compdf.com/");

            pushButton2.SetButtonAction(uriAction);
            pushButton2.UpdateFormAp();
        }

        /// <summary>
        /// Create ListBox
        /// </summary> 
        static private void CreateListBox(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFListBoxWidget listbox = page.CreateWidget(C_WIDGET_TYPE.WIDGET_LISTBOX) as CPDFListBoxWidget; 
            listbox.SetRect(new CRect(28, 330, 150, 230));
            listbox.AddOptionItem(0, "1", "ComPDFKit1");
            listbox.AddOptionItem(1, "2", "ComPDFKit2");
            listbox.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            listbox.SetWidgetBgRGBColor(new byte[] { 200, 180, 180 });
        }

        /// <summary>
        /// Create SignatureField
        /// Provide an area for electronic signatures.
        /// </summary> 
        static private void CreateSignatureField(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFSignatureWidget signatureField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_SIGNATUREFIELDS) as CPDFSignatureWidget;
            signatureField.SetRect(new CRect(28, 420, 150, 370));

            signatureField.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            signatureField.SetWidgetBgRGBColor(new byte[] { 150, 180, 210 });
        }

        /// <summary>
        /// Create CheckBox
        /// </summary>
        static private void CreateCheckBox(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFCheckBoxWidget checkBox1 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_CHECKBOX) as CPDFCheckBoxWidget;
            checkBox1.SetRect(new CRect(28, 470, 48, 450));
            checkBox1.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            checkBox1.SetWidgetBgRGBColor(new byte[] { 150, 180, 210 });

            CPDFCheckBoxWidget checkBox2 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_CHECKBOX) as CPDFCheckBoxWidget;
            checkBox2.SetRect(new CRect(58, 470, 78, 450));
            checkBox2.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            checkBox2.SetWidgetBgRGBColor(new byte[] { 150, 180, 210 });

            CPDFCheckBoxWidget checkBox3 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_CHECKBOX) as CPDFCheckBoxWidget;
            checkBox3.SetRect(new CRect(88, 470, 108, 450));
            checkBox3.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            checkBox3.SetWidgetBgRGBColor(new byte[] { 150, 180, 210 });
        }

        /// <summary>
        /// Create RadioButton
        /// </summary>
        static private void CreateRadioButton(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);
            CPDFRadioButtonWidget radioButton1 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_RADIOBUTTON) as CPDFRadioButtonWidget;
            radioButton1.SetRect(new CRect(28, 500, 48, 480));
            radioButton1.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            radioButton1.SetWidgetBgRGBColor(new byte[] { 210, 180, 150 });
            radioButton1.SetWidgetCheckStyle(C_CHECK_STYLE.CK_CIRCLE);

            CPDFRadioButtonWidget radioButton2 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_RADIOBUTTON) as CPDFRadioButtonWidget;
            radioButton2.SetRect(new CRect(58, 500, 78, 480));
            radioButton2.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            radioButton2.SetWidgetBgRGBColor(new byte[] { 210, 180, 150 });
            radioButton2.SetWidgetCheckStyle(C_CHECK_STYLE.CK_CIRCLE);

            CPDFRadioButtonWidget radioButton3 = page.CreateWidget(C_WIDGET_TYPE.WIDGET_RADIOBUTTON) as CPDFRadioButtonWidget;
            radioButton3.SetRect(new CRect(88, 500, 108, 480));
            radioButton3.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            radioButton3.SetWidgetBgRGBColor(new byte[] { 210, 180, 150 });
            radioButton3.SetWidgetCheckStyle(C_CHECK_STYLE.CK_CIRCLE);
        }

        /// <summary>
        /// Generate various signatures.
        /// </summary>
        static private bool CreateForms(CPDFDocument document)
        {
            CreateTextField(document);
            CreatePushButton(document);
            CreateListBox(document);
            CreateSignatureField(document);
            CreateCheckBox(document);
            CreateRadioButton(document);

            // Save to pointed path so you can observe the effect.
            string path = Path.Combine(outputPath, "CreateFormsTest.pdf");

            if (!document.WriteToFilePath(path)) 
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);

            return true;
        }

        /// <summary>
        /// Read and write form field properties: visibility, alignment, rotation, trigger actions,
        /// required flag, default values, password, comb, maximum length, button captions and highlight mode.
        /// Every Set method returns false on failure; call UpdateFormAp afterwards to redraw the field.
        /// </summary>
        static private bool EditFormFieldProperties(CPDFDocument document)
        {
            CPDFPage page = document.PageAtIndex(0);

            // Text field: a 6-digit code spread over 6 evenly spaced cells, centered, required.
            CPDFTextWidget codeField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_TEXTFIELD) as CPDFTextWidget;
            codeField.SetRect(new CRect(28, 75, 235, 45));
            codeField.SetFieldName("VerificationCode");
            codeField.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            if (!codeField.SetMaxLength(6) || !codeField.SetComb(true))
            {
                return false;
            }
            codeField.SetTextAlignment(C_TEXT_ALIGNMENT.ALIGNMENT_CENTER);
            codeField.SetIsRequired(true);
            codeField.SetText("123456");
            codeField.UpdateFormAp();
            Console.WriteLine("Code field: max length {0}, comb {1}, required {2}",
                codeField.GetMaxLength(), codeField.GetComb(), codeField.GetIsRequired());

            // Password field shown on screen but not printed.
            CPDFTextWidget passwordField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_TEXTFIELD) as CPDFTextWidget;
            passwordField.SetRect(new CRect(28, 120, 235, 90));
            passwordField.SetFieldName("Password");
            passwordField.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            passwordField.SetPassword(true);
            passwordField.SetVisibility(CPDFWidgetVisibility.VisibleNoPrint);
            passwordField.UpdateFormAp();

            // Text field whose content is rotated by 90 degrees. SetWidgetRotation takes degrees,
            // while UpdateFormAp takes 0, 1, 2 or 3 quarter turns.
            CPDFTextWidget verticalField = page.CreateWidget(C_WIDGET_TYPE.WIDGET_TEXTFIELD) as CPDFTextWidget;
            verticalField.SetRect(new CRect(250, 200, 280, 45));
            verticalField.SetFieldName("Vertical");
            verticalField.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            verticalField.SetText("Vertical");
            verticalField.SetWidgetRotation(90);
            verticalField.UpdateFormAp();

            // Check box and radio button: export value and state after a form reset.
            CPDFCheckBoxWidget checkBox = page.CreateWidget(C_WIDGET_TYPE.WIDGET_CHECKBOX) as CPDFCheckBoxWidget;
            checkBox.SetRect(new CRect(28, 160, 48, 140));
            checkBox.SetFieldName("Agree");
            checkBox.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            checkBox.SetExportValue("Yes");
            checkBox.SetDefaultChecked(true);
            checkBox.UpdateFormAp();

            CPDFRadioButtonWidget radioButton = page.CreateWidget(C_WIDGET_TYPE.WIDGET_RADIOBUTTON) as CPDFRadioButtonWidget;
            radioButton.SetRect(new CRect(58, 160, 78, 140));
            radioButton.SetFieldName("Choice");
            radioButton.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            radioButton.SetDefaultSelected(true);
            radioButton.UpdateFormAp();

            // Combo box: default value and default selection after a form reset.
            CPDFComboBoxWidget comboBox = page.CreateWidget(C_WIDGET_TYPE.WIDGET_COMBOBOX) as CPDFComboBoxWidget;
            comboBox.SetRect(new CRect(28, 220, 235, 190));
            comboBox.SetFieldName("City");
            comboBox.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            comboBox.AddOptionItem(0, "BJ", "Beijing");
            comboBox.AddOptionItem(1, "SH", "Shanghai");
            comboBox.SetDefaultValue("SH");
            comboBox.SetDefaultSelectedItems(1);
            comboBox.UpdateFormAp();
            Console.WriteLine("Combo box default value: {0}", comboBox.GetDefaultValue());

            // Push button: captions per state are shown with the Push highlight mode.
            CPDFPushButtonWidget pushButton = page.CreateWidget(C_WIDGET_TYPE.WIDGET_PUSHBUTTON) as CPDFPushButtonWidget;
            pushButton.SetRect(new CRect(28, 280, 150, 240));
            pushButton.SetFieldName("Website");
            pushButton.SetWidgetBorderRGBColor(new byte[] { 0, 0, 0 });
            pushButton.SetWidgetBgRGBColor(new byte[] { 180, 180, 220 });
            pushButton.SetHighlightMode(CPDFButtonHighlightMode.Push);
            pushButton.SetButtonCaption(CPDFButtonCaptionState.Normal, "Website");
            pushButton.SetButtonCaption(CPDFButtonCaptionState.Rollover, "Open");
            pushButton.SetButtonCaption(CPDFButtonCaptionState.Down, "Opening");

            // The field stores a copy of the action; the caller keeps its own object.
            CPDFUriAction uriAction = new CPDFUriAction();
            uriAction.SetUri("https://www.compdf.com/");
            pushButton.SetAction(CPDFFormActionTrigger.MouseUp, uriAction);
            pushButton.UpdateFormAp();
            Console.WriteLine("Button action on mouse up: {0}", pushButton.GetAction(CPDFFormActionTrigger.MouseUp) != null);

            string path = Path.Combine(outputPath, "FormFieldPropertiesTest.pdf");
            if (!document.WriteToFilePath(path))
            {
                return false;
            }
            Console.WriteLine("Browse the changed file in " + path);
            return true;
        }

    }
}
