using GitExtensions.Xplat.Core.Diff;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class MatchingBracketTests
{
    [TestCase("} else {\n    x();\n}", 8, 7, 18, TestName = "Find_should_match_an_opening_brace_before_the_caret_across_lines")]
    [TestCase("} else {\n    x();\n}", 19, 7, 18, TestName = "Find_should_match_a_closing_brace_before_the_caret_across_lines")]
    [TestCase("f(a(b), c)", 10, 1, 9, TestName = "Find_should_skip_nested_pairs")]
    [TestCase("a[1]", 2, 1, 3, TestName = "Find_should_match_square_brackets")]
    public void Find_should_return_both_brackets(string text, int caret, int open, int close)
    {
        Find(text, caret).Should().Be((open, close));
    }

    [TestCase("f(a)", 0, TestName = "Find_should_find_nothing_at_the_start")]
    [TestCase("f(a)", 1, TestName = "Find_should_find_nothing_after_a_letter")]
    [TestCase("f(a)", 3, TestName = "Find_should_look_only_before_the_caret")]
    [TestCase("f(a", 2, TestName = "Find_should_find_nothing_without_a_match")]
    [TestCase("f(\")\")", 2, TestName = "Find_should_stop_forward_at_a_quote")]
    [TestCase("('x')", 5, TestName = "Find_should_stop_backward_at_a_quote")]
    [TestCase("{ // }\n}", 1, TestName = "Find_should_stop_forward_at_a_line_comment")]
    [TestCase("{ /* } */ }", 1, TestName = "Find_should_stop_forward_at_a_block_comment")]
    [TestCase("{ // }\n}", 8, TestName = "Find_should_stop_backward_at_a_line_comment")]
    public void Find_should_return_null(string text, int caret)
    {
        Find(text, caret).Should().BeNull();
    }

    private static (int Open, int Close)? Find(string text, int caret)
        => MatchingBracket.Find(text.Length, offset => text[offset], caret);
}
