using System.Text.RegularExpressions;
using DisputePortal.Domain.Disputes;

namespace DisputePortal.Domain.Tests.Disputes;

public sealed partial class DisputeReferenceTests
{
    [Fact]
    public void Generates_a_dated_reference_without_ambiguous_characters()
    {
        var reference = DisputeReference.Generate(new DateTimeOffset(2026, 12, 2, 23, 30, 0, TimeSpan.FromHours(2)));

        ReferenceFormat().IsMatch(reference).ShouldBeTrue(reference);
        reference.ShouldStartWith("DSP-261202-"); // dated in UTC
    }

    [Fact]
    public void References_are_practically_unique()
    {
        var references = Enumerable.Range(0, 2_000).Select(_ => DisputeReference.Generate(TestData.Now)).ToHashSet();

        references.Count.ShouldBeGreaterThan(1_990);
    }

    [GeneratedRegex("^DSP-[0-9]{6}-[A-HJ-KMNP-Z2-9]{5}$")]
    private static partial Regex ReferenceFormat();
}
