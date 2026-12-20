using AwesomeAssertions;
using GitExtensions.Xplat.Core.Presentation;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

// Upstream's TextBoxWordBreakExtensionsTests (78e16775d), case by case.
internal sealed class WordBoundariesTests
{
    [TestCase("src/app/Foo-bar.cs", 0, 3)]
    [TestCase("src/app/Foo-bar.cs", 3, 4)]
    [TestCase("src/app/Foo-bar.cs", 4, 7)]
    [TestCase("src/app/Foo-bar.cs", 8, 15, Description = "jumps over \"Foo-bar\" as a single word")]
    [TestCase("src/app/Foo-bar.cs", 16, 18, Description = "last word -> end of text")]
    [TestCase("a/.b", 0, 1)]
    [TestCase("a/.b", 1, 2)]
    [TestCase("a/.b", 2, 3)]
    [TestCase("foo  bar", 0, 5)]
    [TestCase("foo  bar", 5, 8)]
    [TestCase("(foo)", 0, 1)]
    [TestCase("(foo)", 1, 4)]
    [TestCase("a_b+c-d", 0, 7)]
    [TestCase("abc", 3, 3)]
    [TestCase("", 0, 0)]
    [TestCase("a\U0001F600b", 0, 1)]
    [TestCase("a\U0001F600b", 1, 3)]
    [TestCase("a\U0001F600b", 2, 3)]
    [TestCase("\U0001F600b", 0, 2)]
    public void Next_should_be_the_start_of_the_next_word(string text, int position, int expected)
        => WordBoundaries.Next(text, position).Should().Be(expected);

    [TestCase("src/app/Foo-bar.cs", 18, 16)]
    [TestCase("src/app/Foo-bar.cs", 16, 15)]
    [TestCase("src/app/Foo-bar.cs", 7, 4)]
    [TestCase("src/app/Foo-bar.cs", 3, 0)]
    [TestCase("a/.b", 4, 3)]
    [TestCase("a/.b", 3, 2)]
    [TestCase("a/.b", 1, 0)]
    [TestCase("foo  bar", 8, 5)]
    [TestCase("foo  bar", 5, 0)]
    [TestCase("(foo)", 5, 4)]
    [TestCase("(foo)", 4, 1)]
    [TestCase("(foo)", 1, 0)]
    [TestCase("a_b+c-d", 7, 0)]
    [TestCase("abc", 0, 0)]
    [TestCase("", 0, 0)]
    [TestCase("a\U0001F600b", 4, 3)]
    [TestCase("a\U0001F600b", 3, 1)]
    [TestCase("a\U0001F600b", 2, 1)]
    [TestCase("a\U0001F600b", 1, 0)]
    public void Previous_should_be_the_start_of_the_current_or_previous_word(string text, int position, int expected)
        => WordBoundaries.Previous(text, position).Should().Be(expected);

    [TestCase("src/app/Foo-bar.cs", 9, 8, 15)]
    [TestCase("src/app/Foo-bar.cs", 3, 3, 4)]
    [TestCase("foo  bar", 4, 3, 5)]
    [TestCase("a\U0001F600b", 1, 1, 3)]
    [TestCase("a\U0001F600b", 2, 1, 3)]
    [TestCase("a\U0001F600\U0001F600b", 3, 1, 5)]
    [TestCase("\U0001F600", 1, 0, 2)]
    [TestCase("abc", 3, 3, 3)]
    public void WordAt_should_be_the_run_of_one_class_without_splitting_surrogate_pairs(string text, int index, int start, int end)
        => WordBoundaries.WordAt(text, index).Should().Be((start, end));
}
