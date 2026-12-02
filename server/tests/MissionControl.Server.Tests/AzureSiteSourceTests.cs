using System.Net;
using Azure.Core;
using Azure.ResourceManager;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;

namespace MissionControl.Server.Tests;

public sealed class AzureSiteSourceTests
{
    private static readonly Project ScoreMap = new("ScoreMap", "phillipbritain/ScoreMap", new Uri("https://scoremap.example"),
        "scoremap-rg", "scoremap", "scoremap-insights");

    [Fact]
    public async Task Still_says_whether_the_site_is_up_when_Azure_is_not_set_up()
    {
        var source = new AzureSiteSource(new HttpClient(new Answer(HttpStatusCode.OK)), new ArmClient(new NoCredential()), new AzureOptions(null));

        var site = await source.GetAsync(ScoreMap, TestContext.Current.CancellationToken);

        Assert.True(site.Up);
        Assert.Null(site.Revision);
        Assert.Contains("No Azure subscription is set", site.Problem);
    }

    [Fact]
    public async Task Is_down_when_the_site_answers_an_error()
    {
        var source = new AzureSiteSource(new HttpClient(new Answer(HttpStatusCode.ServiceUnavailable)), new ArmClient(new NoCredential()), new AzureOptions(null));

        var site = await source.GetAsync(ScoreMap, TestContext.Current.CancellationToken);

        Assert.False(site.Up);
        Assert.Equal(503, site.HttpStatus);
        Assert.StartsWith("The site answered 503", site.Problem);
    }

    private sealed class Answer(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    private sealed class NoCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The test asked Azure for a token");

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The test asked Azure for a token");
    }
}
