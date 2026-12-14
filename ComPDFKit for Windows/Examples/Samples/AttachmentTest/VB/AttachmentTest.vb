Imports System.IO
Imports System.Text
Imports ComPDFKit.Attachment
Imports ComPDFKit.PDFDocument

Module AttachmentTest
    Private parentPath = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(System.IO.Directory.GetCurrentDirectory())))
    Private outputPath As String = Path.Combine(parentPath, "Output", "VB")

    Sub Main()
        ' Preparation work
        Console.WriteLine("Running Attachment test sample..." & vbCrLf)
        SDKLicenseHelper.LicenseVerify()
        If Not Directory.Exists(outputPath) Then
            Directory.CreateDirectory(outputPath)
        End If

        ' Sample 1: Add attachments
        Dim document As CPDFDocument = CPDFDocument.InitWithFilePath("CommonFivePage.pdf")
        Dim addedPath As String = Path.Combine(outputPath, "AddAttachmentsTest.pdf")
        If AddAttachments(document, addedPath) Then
            Console.WriteLine("Add attachments done.")
        End If
        document.Release()
        Console.WriteLine("--------------------")

        ' Sample 2: Read and extract attachments
        Dim addedDocument As CPDFDocument = CPDFDocument.InitWithFilePath(addedPath)
        If ReadAttachments(addedDocument) Then
            Console.WriteLine("Read attachments done.")
        End If
        Console.WriteLine("--------------------")

        ' Sample 3: Change and remove attachments
        If EditAttachments(addedDocument) Then
            Console.WriteLine("Edit attachments done.")
        End If
        addedDocument.Release()
        Console.WriteLine("--------------------")

        Console.WriteLine("Done")
        Console.WriteLine("--------------------")

        Console.ReadLine()
    End Sub

    Private Function AddAttachments(document As CPDFDocument, path As String) As Boolean
        ' Embed a file, using the file's own name as the attachment name.
        Dim logo As CPDFAttachment = document.AddAttachment("logo.png")
        If logo Is Nothing Then
            Return False
        End If
        logo.SetDescription("ComPDFKit logo")

        ' Embed a file under a specified attachment name.
        Dim sound As CPDFAttachment = document.AddAttachment("Bird.wav", "BirdSound.wav")
        If sound Is Nothing Then
            Return False
        End If
        sound.SetDescription("Bird sound")

        ' Attachment names must be unique; adding the same name again fails.
        If document.AddAttachment("logo.png") Is Nothing Then
            Console.WriteLine("An attachment named logo.png already exists.")
        End If

        Console.WriteLine("Attachment count: " & document.GetAttachmentCount())
        If Not document.WriteToFilePath(path) Then
            Return False
        End If
        Console.WriteLine("Browse the changed file in " & path)
        Return True
    End Function

    Private Function ReadAttachments(document As CPDFDocument) As Boolean
        Dim attachments As List(Of CPDFAttachment) = document.GetAttachmentList()
        If attachments.Count = 0 Then
            Return False
        End If

        For Each attachment As CPDFAttachment In attachments
            Dim name As String = attachment.GetName()
            Console.WriteLine("Name: " & name)
            Console.WriteLine("Description: " & attachment.GetDescription())
            Console.WriteLine("MIME type: " & attachment.GetMimeType())
            Console.WriteLine("Size: " & attachment.GetSize() & " bytes")
            If attachment.HasKey("CreationDate") Then
                Console.WriteLine("Creation date: " & attachment.GetStringValue("CreationDate"))
            End If

            ' The name comes from the document, so strip any path from it before saving.
            Dim savePath As String = Path.Combine(outputPath, Path.GetFileName(name))
            If Not attachment.SaveTo(savePath) Then
                Return False
            End If
            Console.WriteLine("Saved to " & savePath)
            Console.WriteLine()
        Next
        Return True
    End Function

    Private Function EditAttachments(document As CPDFDocument) As Boolean
        Dim first As CPDFAttachment = document.GetAttachment(0)
        If first Is Nothing Then
            Return False
        End If

        ' Replace the contents and the description of the first attachment.
        Dim newData As Byte() = Encoding.UTF8.GetBytes("Replaced by the ComPDFKit attachment sample.")
        If Not first.ReplaceData(newData) OrElse Not first.SetDescription("Replaced contents") Then
            Return False
        End If
        first.SetStringValue("ModDate", "D:" & DateTime.Now.ToString("yyyyMMddHHmmss"))

        ' Remove the last attachment. Removing can shift the indices of the others.
        If Not document.RemoveAttachment(document.GetAttachmentCount() - 1) Then
            Return False
        End If
        Console.WriteLine("Attachment count after removing: " & document.GetAttachmentCount())

        Dim path As String = System.IO.Path.Combine(outputPath, "EditAttachmentsTest.pdf")
        If Not document.WriteToFilePath(path) Then
            Return False
        End If
        Console.WriteLine("Browse the changed file in " & path)
        Return True
    End Function
End Module
