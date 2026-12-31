using AwesomeAssertions;
using GitCommands.Git.Tag;
using GitExtensions.Extensibility.Git;
using GitExtensions.XK.Core.Operations;
using NSubstitute;
using NUnit.Framework;

namespace GitExtensions.XK.Core.Tests;

internal sealed class CreateTagDialogTests
{
    [Test]
    public void Operations_should_be_upstreams_kinds_in_its_order()
        => CreateTagDialog.Operations.Should().Equal(
            (TagOperation.Lightweight, "Lightweight tag"),
            (TagOperation.Annotate, "Annotated tag"),
            (TagOperation.SignWithDefaultKey, "Sign with default GPG"),
            (TagOperation.SignWithSpecificKey, "Sign with specific GPG"));

    [TestCase("fork", "origin,Fork", "Fork")]
    [TestCase("gone", "other,Origin", "Origin")]
    [TestCase("", "first,second", "first")]
    [TestCase("origin", "", "")]
    public void PushRemote_should_be_an_existing_remote_the_current_one_first(string current, string remotes, string expected)
    {
        IGitModule module = Substitute.For<IGitModule>();
        module.GetCurrentRemote().Returns(current);
        module.GetRemoteNames().Returns(remotes.Split(',', StringSplitOptions.RemoveEmptyEntries));

        CreateTagDialog.PushRemote(module).Should().Be(expected);
    }

    [TestCase(TagOperation.Lightweight, false, false)]
    [TestCase(TagOperation.Annotate, false, true)]
    [TestCase(TagOperation.SignWithDefaultKey, false, true)]
    [TestCase(TagOperation.SignWithSpecificKey, true, true)]
    public void UsesKeyId_and_UsesMessage_should_follow_the_kind(TagOperation operation, bool keyId, bool message)
    {
        CreateTagDialog.UsesKeyId(operation).Should().Be(keyId);
        CreateTagDialog.UsesMessage(operation).Should().Be(message);
    }
}
