using Content.Server.Github.Requests;
using Content.Server.BugReports;

namespace Content.Server.Github;

public sealed partial class GithubApiManager
{
    [Dependency] private GithubBackgroundWorker _githubWorker = default!;

    public bool TryCreateIssue(ValidatedPlayerBugReport bugReport)
    {
        var createIssueRequest = ConvertToCreateIssue(bugReport);
        return TryMakeRequest(createIssueRequest);
    }

    public bool TryMakeRequest(IGithubRequest request)
    {
        return _githubWorker.Writer.TryWrite(request);
    }

    private CreateIssueRequest ConvertToCreateIssue(ValidatedPlayerBugReport bugReport)
    {
        var request = new CreateIssueRequest
        {
            Title = bugReport.Title,
            Labels = bugReport.Tags,
        };

        var metadata = bugReport.MetaData;

        request.Body = Loc.GetString("github-issue-format",
            ("description", bugReport.Description),
            ("buildVersion", metadata.BuildVersion),
            ("sourceUrl", metadata.BuildVersion),
            ("sourceCommitId", metadata.BuildVersion),
            ("sourceBranchName", metadata.BuildVersion),
            ("engineVersion", metadata.EngineVersion),
            ("engineSourceUrl", metadata.EngineVersion),
            ("engineSourceCommitId", metadata.EngineVersion),
            ("engineSourceBranchName", metadata.EngineVersion),
            ("serverName", metadata.ServerName),
            ("submittedTime", metadata.SubmittedTime.ToString("YYYY-MM-dd HH:mm:ss")),
            ("roundNumber", metadata.RoundNumber.ToString() ?? ""),
            ("roundTime", metadata.RoundTime?.ToString(@"hh\:mm\:ss") ?? ""),
            ("roundType", metadata.RoundType ?? ""),
            ("map", metadata.Map ?? ""),
            ("numberOfPlayers", metadata.NumberOfPlayers),
            ("username", metadata.Username),
            ("playerGUID", metadata.PlayerGUID));

        return request;
    }
}
