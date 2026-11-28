using Xunit;

// Test berbasis waktu (timeout, break duration) lebih stabil jika tidak berjalan paralel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
