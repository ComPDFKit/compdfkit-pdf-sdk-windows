Imports ComPDFKit.PDFDocument
Imports System
Imports System.IO

Module PDFATest
    Private outputPath As String = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory()))) & "\Output\VB"

    Sub Main()
        ' Perparation work
        Console.WriteLine("Running PDFA test sample…" & vbCrLf)

        SDKLicenseHelper.LicenseVerify()

        If Not Directory.Exists(outputPath) Then
            Directory.CreateDirectory(outputPath)
        End If

        ' PDF/A-1a
        ' Re-save a tagged document that already conforms to PDF/A-1a.
        Dim document As CPDFDocument = CPDFDocument.InitWithFilePath("PDF-A-1a-Text.pdf")

        If ConvertToPDFA1a(document) Then
            Console.WriteLine("Convert to PDF/A-1a done.")
        Else
            Console.WriteLine("Convert to PDF/A-1a failed.")
        End If

        document.Release()
        Console.WriteLine("--------------------")

        ' PDF/A-1b
        document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf")

        If CovertToPDFA1b(document) Then
            Console.WriteLine("Convert to PDF/A-1b done.")
        Else
            Console.WriteLine("Convert to PDF/A-1b failed.")
        End If

        document.Release()
        Console.WriteLine("--------------------")

        ' PDF/A-2b
        document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf")

        If CovertToPDFA2b(document) Then
            Console.WriteLine("Convert to PDF/A-2b done.")
        Else
            Console.WriteLine("Convert to PDF/A-2b failed.")
        End If

        document.Release()
        Console.WriteLine("--------------------")

        ' PDF/X-4
        document = CPDFDocument.InitWithFilePath("CommonFivePage.pdf")

        If CovertToPDFX4(document) Then
            Console.WriteLine("Convert to PDF/X-4 done.")
        Else
            Console.WriteLine("Convert to PDF/X-4 failed.")
        End If

        document.Release()
        Console.WriteLine("--------------------")

        ' Get standard type
        GetStandardType(Path.Combine(outputPath, "ConvertToPDFA2bTest.pdf"))
        GetStandardType(Path.Combine(outputPath, "ConvertToPDFX4Test.pdf"))
        Console.WriteLine("--------------------")

        ' Validate
        If ValidatePDFA2b(Path.Combine(outputPath, "ConvertToPDFA2bTest.pdf")) Then
            Console.WriteLine("Validate PDF/A-2b passed.")
        Else
            Console.WriteLine("Validate PDF/A-2b failed.")
        End If
        Console.WriteLine("--------------------")

        If ValidatePDFX4(Path.Combine(outputPath, "ConvertToPDFX4Test.pdf")) Then
            Console.WriteLine("Validate PDF/X-4 passed.")
        Else
            Console.WriteLine("Validate PDF/X-4 failed.")
        End If
        Console.WriteLine("--------------------")

        Console.WriteLine("Done!")
        Console.WriteLine("--------------------")

        Console.ReadLine()
    End Sub

    ' Save PDF as PDFA1a
    Public Function ConvertToPDFA1a(document As CPDFDocument) As Boolean
        Dim convertToPDFA1aPath As String = Path.Combine(outputPath, "ConvertToPDFA1aTest.pdf")
        If Not document.WritePDFAToFilePath(CPDFType.CPDFTypePDFA1a, convertToPDFA1aPath) Then
            Return False
        End If

        Console.WriteLine("Browse the changed file in " & convertToPDFA1aPath)
        Return True
    End Function

    ' Save PDF as PDFA1b
    Public Function CovertToPDFA1b(document As CPDFDocument) As Boolean
        Dim convertToPDFA1bPath As String = Path.Combine(outputPath, "ConvertToPDFA1bTest.pdf")
        If Not document.WritePDFAToFilePath(CPDFType.CPDFTypePDFA1b, convertToPDFA1bPath) Then
            Return False
        End If

        Console.WriteLine("Browse the changed file in " & convertToPDFA1bPath)
        Return True
    End Function

    ' Save PDF as PDFA2b
    Public Function CovertToPDFA2b(document As CPDFDocument) As Boolean
        Dim convertToPDFA2bPath As String = Path.Combine(outputPath, "ConvertToPDFA2bTest.pdf")
        If Not document.WritePDFAToFilePath(CPDFType.CPDFTypePDFA2b, convertToPDFA2bPath) Then
            Return False
        End If

        Console.WriteLine("Browse the changed file in " & convertToPDFA2bPath)
        Return True
    End Function

    ' Save PDF as PDF/X-4 with WriteStandardPDFToFilePath
    Public Function CovertToPDFX4(document As CPDFDocument) As Boolean
        Dim convertToPDFX4Path As String = Path.Combine(outputPath, "ConvertToPDFX4Test.pdf")

        Dim standardType As New CPDFStandardType()
        standardType.Format = CPDFStandardFormat.StandardPDFX
        ' TypeNum is the PDF/X version number: 1 (PDF/X-1a), 3 or 4.
        standardType.TypeNum = 4

        ' An empty ICC path uses the CMYK profile shipped with the SDK (PDFA\CoatedFOGRA39.icc).
        If Not document.WriteStandardPDFToFilePath(standardType, String.Empty, convertToPDFX4Path) Then
            Console.WriteLine("Failure reason: " & document.GetLastStandardConversionFailure().ToString())
            Return False
        End If

        Console.WriteLine("Browse the changed file in " & convertToPDFX4Path)
        Return True
    End Function

    ' Read the standard declared by a document
    Public Sub GetStandardType(filePath As String)
        Dim document As CPDFDocument = CPDFDocument.InitWithFilePath(filePath)
        If document Is Nothing Then
            Console.WriteLine("Open " & filePath & " failed.")
            Return
        End If

        Dim standardType As CPDFStandardType = document.GetPDFStandardType()
        Console.WriteLine(Path.GetFileName(filePath) & ": " & standardType.Format.ToString() &
                          ", TypeNum = " & standardType.TypeNum & ", Part = " & standardType.Type.ToString())
        document.Release()
    End Sub

    ' Check whether a document conforms to PDF/A-2b
    Public Function ValidatePDFA2b(filePath As String) As Boolean
        Dim document As CPDFDocument = CPDFDocument.InitWithFilePath(filePath)
        If document Is Nothing Then
            Return False
        End If

        Dim result As CPDFValidationResult = document.ValidatePDFStandard(CPDFType.CPDFTypePDFA2b)
        Console.WriteLine("Detected type: " & result.DetectedPDFAType.ToString())
        PrintIssues(result)
        document.Release()
        Return result.Passed
    End Function

    ' Check whether a document conforms to PDF/X-4
    Public Function ValidatePDFX4(filePath As String) As Boolean
        Dim document As CPDFDocument = CPDFDocument.InitWithFilePath(filePath)
        If document Is Nothing Then
            Return False
        End If

        Dim result As CPDFValidationResult = document.ValidatePDFX(CPDFPDFXType.PDFX4)
        PrintIssues(result)
        document.Release()
        Return result.Passed
    End Function

    Private Sub PrintIssues(result As CPDFValidationResult)
        Console.WriteLine("Issue count: " & result.IssueCount)
        If result.Issues Is Nothing Then
            Return
        End If

        ' Print the first few issues only.
        Dim printCount As Integer = Math.Min(result.Issues.Count, 5)
        For i As Integer = 0 To printCount - 1
            Dim issue As CPDFValidationIssue = result.Issues(i)
            Console.WriteLine("  [" & issue.Severity.ToString() & "] page " & issue.Page & ", " & issue.RuleId & ": " & issue.Message)
        Next
        If result.Issues.Count > printCount Then
            Console.WriteLine("  ...")
        End If
    End Sub
End Module
