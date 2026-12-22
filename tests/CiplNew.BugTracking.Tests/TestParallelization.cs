using Xunit;

// Several tests replace the process-wide BugTrack reporter, so test classes must not run at the same time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
