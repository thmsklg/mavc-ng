namespace MavcNg.Tests;

/// <summary>
/// The tests that measure time. They run one by one after all the others, because a test beside them would take the
/// processor and be measured too. Put <c>[Collection(TimingTests.Name)]</c> on a class that measures time.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class TimingTests
{
    public const string Name = "Timing";
}
