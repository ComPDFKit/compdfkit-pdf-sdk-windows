using System.Reflection;
using System.Runtime.InteropServices;

// AssemblyTitle becomes the file description, which Task Manager shows as the process name.
[assembly: AssemblyTitle("ComPDFKit Process")]
[assembly: AssemblyDescription("Runs ComPDFKit file jobs (such as compression) outside the application process.")]
[assembly: AssemblyCompany("PDF Technologies, Inc.")]
[assembly: AssemblyProduct("ComPDFKit.NET")]
[assembly: AssemblyCopyright("Copyright © 2014-2026 PDF Technologies, Inc. All Rights Reserved.")]
[assembly: ComVisible(false)]
// Same version as ComPDFKit.NET.dll; the worker refuses an SDK of another version anyway.
[assembly: AssemblyVersion("3.2.0.0")]
[assembly: AssemblyFileVersion("3.2.0.0")]
