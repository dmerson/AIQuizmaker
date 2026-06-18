// Disable parallel test execution across all test classes.
// All DB specs share one remote Neon DB; concurrent TRUNCATEs would collide.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
