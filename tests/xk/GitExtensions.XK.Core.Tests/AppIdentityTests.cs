using AwesomeAssertions;
using GitCommands;
using GitExtensions.XK.Core.Diagnostics;
using GitExtensions.XK.Core.Platform;
using GitExtensions.XK.Core.Repository;
using NUnit.Framework;

namespace GitExtensions.XK.Core.Tests;

internal sealed class AppIdentityTests
{
    [Test]
    public void The_names_should_be_the_ones_the_shared_core_uses()
    {
        AppIdentity.Name.Should().Be(AppSettings.ApplicationName);
        AppIdentity.ExecutableName.Should().Be(AppSettings.ApplicationId);
    }

    [Test]
    public void The_project_links_should_lead_to_the_forks_repository()
    {
        new[] { Contributors.ProjectUrl, BrowseToolbarViewModel.DevelopUrl, BrowseToolbarViewModel.IssuesUrl, ErrorReports.NewIssueUrl }
            .Should().OnlyContain(url => url.StartsWith(AppIdentity.RepositoryUrl));
    }
}
