using System.Collections.Concurrent;

namespace Xchain.Tests;

[TestCaseOrderer("Xchain.TestChainOrderer", "Xchain")]
public class TheoryRowOrderTest(TestChainContextFixture chain) : IClassFixture<TestChainContextFixture>
{
    private static readonly ConcurrentQueue<string> Ran = new();

    private static readonly string[] Expected =
    [
        "inline-q", "inline-a", "inline-m",
        "member-e05", "member-e01", "member-e03", "member-e02", "member-e04", "member-e10", "member-e07",
        "pair-z-2", "pair-z-1", "pair-a-9"
    ];

    public static TheoryData<string> Rows => new() { "e05", "e01", "e03", "e02", "e04", "e10", "e07" };

    public static TheoryData<string, int> Pairs => new() { { "z", 2 }, { "z", 1 }, { "a", 9 } };

    [ChainTheory(Link = 1, Name = "Inline rows")]
    [InlineData("q")]
    [InlineData("a")]
    [InlineData("m")]
    public void Step1_InlineRows(string name) =>
        chain.Link(_ => Ran.Enqueue("inline-" + name));

    [ChainTheory(Link = 2, Name = "Member rows")]
    [MemberData(nameof(Rows))]
    public void Step2_MemberRows(string name) =>
        chain.Link(_ => Ran.Enqueue("member-" + name));

    [ChainTheory(Link = 3, Name = "Multi-argument rows")]
    [MemberData(nameof(Pairs))]
    public void Step3_MultiArgumentRows(string name, int number) =>
        chain.Link(_ => Ran.Enqueue($"pair-{name}-{number}"));

    [ChainFact(Link = 4, Name = "Rows ran in data order")]
    public void Step4_RowsRanInDataOrder() =>
        chain.Link(_ => Assert.Equal(Expected, Ran));
}
