using ComPDFKit.Worker;

namespace ComPDFKit.WorkerApp
{
    /// <summary>
    /// ComPDFKit.Worker.exe: started by ComPDFKit.NET to run file jobs out of the host process.
    /// All logic lives in ComPDFKit.NET so worker and SDK are always the same version.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            return CPDFWorkerHost.Run(args);
        }
    }
}
