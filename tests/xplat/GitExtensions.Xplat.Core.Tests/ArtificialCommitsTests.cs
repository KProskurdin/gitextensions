using GitExtensions.Xplat.Core.CommitHistory;
using NUnit.Framework;

namespace GitExtensions.Xplat.Core.Tests;

internal sealed class ArtificialCommitsTests
{
    private const string Head = "head";

    [Test]
    public void Insert_should_put_the_rows_before_head()
        => Insert(["newer", Head, "older"]).Should()
            .Equal("newer", ArtificialCommits.WorkTreeHash, ArtificialCommits.IndexHash, Head, "older");

    [Test]
    public void Insert_should_put_the_rows_before_the_nearest_listed_ancestor_of_a_hidden_head()
        => Insert(["other", "parent", "grandparent"], "hidden", "parent", "grandparent").Should()
            .Equal("other", ArtificialCommits.WorkTreeHash, ArtificialCommits.IndexHash, "parent", "grandparent");

    [Test]
    public void Insert_should_put_the_rows_first_when_no_ancestor_is_listed()
        => Insert(["other"], "parent").Should()
            .Equal(ArtificialCommits.WorkTreeHash, ArtificialCommits.IndexHash, "other");

    [Test]
    public void Insert_should_leave_the_rows_out_while_head_may_be_on_a_later_page()
        => Hashes(ArtificialCommits.Insert([Row("other")], "me", Head, () => ["parent"], more: true)).Should().Equal("other");

    private static IEnumerable<string> Insert(string[] rows, params string[] ancestors)
        => Hashes(ArtificialCommits.Insert([.. rows.Select(Row)], "me", Head, () => ancestors));

    private static IEnumerable<string> Hashes(IEnumerable<CommitRow> rows) => rows.Select(row => row.Hash);

    private static CommitRow Row(string hash) => new(hash, hash, "subject", "me", "", [], [], []);
}
