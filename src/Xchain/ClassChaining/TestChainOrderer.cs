using System.Collections;
using System.Reflection;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace Xchain;

/// <summary>
/// Custom test case orderer for Xchain that supports ordering test methods
/// based on the 'Link' property in <see cref="ChainFactAttribute"/> or <see cref="ChainTheoryAttribute"/>.
/// Rows of a <see cref="ChainTheoryAttribute"/> run in the order their data source yields them.
/// </summary>
public class TestChainOrderer : ITestCaseOrderer
{
    /// <summary>
    /// Orders the test cases based on their declared Link value, then by method name, then by theory row position.
    /// If a method lacks a ChainFact or ChainTheory attribute, it receives the default order (int.MaxValue).
    /// </summary>
    /// <typeparam name="TTestCase">The test case type.</typeparam>
    /// <param name="testCases">The collection of test cases to be ordered.</param>
    /// <returns>An ordered sequence of test cases based on the Link value.</returns>
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases) where TTestCase : ITestCase
    {
        var rowsByMethod = new Dictionary<MethodInfo, IReadOnlyList<object?[]>>();

        return testCases
            .Select(tc =>
            {
                var method = tc.TestMethod.Method;

                // Try to retrieve ChainFact or ChainTheory attributes
                var factAttr = method.GetCustomAttributes(typeof(ChainFactAttribute).AssemblyQualifiedName).FirstOrDefault();
                var theoryAttr = method.GetCustomAttributes(typeof(ChainTheoryAttribute).AssemblyQualifiedName).FirstOrDefault();

                // Extract the Link value; fallback to int.MaxValue if not present
                int order = factAttr?.GetNamedArgument<int>(nameof(ChainFactAttribute.Link))
                            ?? theoryAttr?.GetNamedArgument<int>(nameof(ChainTheoryAttribute.Link))
                            ?? int.MaxValue;

                int row = theoryAttr is null ? 0 : RowPosition(tc, rowsByMethod);

                return new { TestCase = tc, Order = order, Row = row };
            })
            .ToList()
            .OrderBy(x => x.Order)
            .ThenBy(x => x.TestCase.TestMethod.Method.Name) // stable tiebreaker for duplicate Link values
            .ThenBy(x => x.Row)                              // theory rows in data-source order
            .Select(x => x.TestCase);
    }

    /// <summary>
    /// The zero-based position of a pre-enumerated theory row in its method's data attributes
    /// (<c>InlineData</c>, <c>MemberData</c>, <c>ClassData</c>, in declaration order).
    /// xUnit does not hand rows to the orderer in data order, so the position is recovered by matching arguments.
    /// Rows that cannot be matched (no pre-enumerated arguments, data that cannot be re-read) keep their relative order.
    /// </summary>
    private static int RowPosition(ITestCase testCase, Dictionary<MethodInfo, IReadOnlyList<object?[]>> rowsByMethod)
    {
        var arguments = testCase.TestMethodArguments;
        if (arguments is null || testCase.TestMethod.Method is not IReflectionMethodInfo { MethodInfo: { } method })
            return int.MaxValue;

        if (!rowsByMethod.TryGetValue(method, out var rows))
            rowsByMethod[method] = rows = ReadRows(method);

        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Length == arguments.Length && rows[i].Zip(arguments, StructuralComparisons.StructuralEqualityComparer.Equals).All(equal => equal))
                return i;
        }

        return int.MaxValue;
    }

    private static IReadOnlyList<object?[]> ReadRows(MethodInfo method)
    {
        try
        {
            return method.GetCustomAttributes<DataAttribute>(inherit: true)
                .SelectMany(data => data.GetData(method) ?? [])
                .ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }
}
