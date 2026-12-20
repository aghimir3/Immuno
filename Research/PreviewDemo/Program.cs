using System;

// The app has already checked what each user may read.
var mira = new PreviewJob(42, "Mira's report");
var leo = new PreviewJob(99, "Leo's diary");

mira.Read(42);  // Normal request
mira.Read(99);  // Wrong document
mira.Read(42);  // This job is now stopped
leo.Read(99);   // Leo's job still works

class PreviewJob
{
    private readonly int allowedId;
    private readonly string text;
    private bool stopped;

    public PreviewJob(int id, string document)
    {
        allowedId = id;
        text = document;
    }

    public void Read(int requestedId)
    {
        if (stopped)
        {
            Console.WriteLine("Job already stopped.");
            return;
        }

        if (requestedId != allowedId)
        {
            stopped = true;
            Console.WriteLine("Blocked. Stopping this job.");
            return;
        }

        Console.WriteLine(text);
    }
}
