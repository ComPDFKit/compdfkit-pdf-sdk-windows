namespace ComPDFKit.Tool
{
    /// <summary>
    /// Whether document jobs - compression, batch watermark and full-text search - run in a
    /// ComPDFKit.Worker process (CPDFWorker) or in this process with the plain SDK calls.
    /// </summary>
    /// <remarks>
    /// AI content editing is not affected: it follows CPDFWorkerOptions.AIOutOfProcess. Read when a
    /// job starts, so a change applies to the next job.
    /// </remarks>
    public static class DocumentWorkerSettings
    {
        /// <summary>True: run the jobs in a worker process. False (default): run them in this process.</summary>
        public static bool UseWorkerProcess { get; set; }
    }
}
