using Backend.Application.Submissions;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Xunit;

namespace Backend.Tests;

// B09/R08/PDR-067 mục 4: mốc thiếu ngày đầu/cuối không được coi là đúng hạn; biên hạn thường và hạn trễ.
public sealed class SubmissionWindowTests
{
    private static readonly DateOnly D10 = new(2026, 10, 10);

    private static RoundMilestone Midterm(DateOnly? start, DateOnly? end, bool allowLate = false, DateOnly? lateEnd = null) => new()
    {
        Key = MilestoneKey.Midterm, StartDate = start, EndDate = end, AllowLate = allowLate, LateEndDate = lateEnd
    };

    [Fact]
    public void MissingMilestoneStartOrEndIsNotConfiguredInsteadOfOnTime()
    {
        Assert.Equal(SubmissionWindow.NotConfigured, SubmissionRules.Window((RoundMilestone?)null, D10));
        Assert.Equal(SubmissionWindow.NotConfigured, SubmissionRules.Window(Midterm(null, null), D10));
        Assert.Equal(SubmissionWindow.NotConfigured, SubmissionRules.Window(Midterm(D10.AddDays(-5), null), D10));
        Assert.Equal(SubmissionWindow.NotConfigured, SubmissionRules.Window(Midterm(null, D10), D10));
    }

    [Fact]
    public void OnTimeLateAndClosedFollowTheDeadlineBoundaries()
    {
        var withLate = Midterm(D10.AddDays(-5), D10, allowLate: true, lateEnd: D10.AddDays(2));
        Assert.Equal(SubmissionWindow.OnTime, SubmissionRules.Window(withLate, D10.AddDays(-1)));
        Assert.Equal(SubmissionWindow.OnTime, SubmissionRules.Window(withLate, D10));
        Assert.Equal(SubmissionWindow.Late, SubmissionRules.Window(withLate, D10.AddDays(1)));
        Assert.Equal(SubmissionWindow.Late, SubmissionRules.Window(withLate, D10.AddDays(2)));
        Assert.Equal(SubmissionWindow.Closed, SubmissionRules.Window(withLate, D10.AddDays(3)));
        // Công tắc nộp trễ tắt, hoặc hạn trễ không sau hạn thường: sau hạn là đóng.
        Assert.Equal(SubmissionWindow.Closed, SubmissionRules.Window(Midterm(D10.AddDays(-5), D10, false, D10.AddDays(2)), D10.AddDays(1)));
        Assert.Equal(SubmissionWindow.Closed, SubmissionRules.Window(Midterm(D10.AddDays(-5), D10, true, D10), D10.AddDays(1)));
    }

    [Fact]
    public void ABlockedMilestoneNamesTheMissingConfigurationInsteadOfAcceptingTheFile()
    {
        var round = new ThesisRound
        {
            Status = RoundStatus.Running, TopicsPublishedAt = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            Milestones =
            [
                new RoundMilestone { Key = MilestoneKey.TopicRegistration, StartDate = D10.AddDays(-30), EndDate = D10.AddDays(-20) },
                Midterm(null, null)
            ]
        };
        var topic = new ThesisTopic { GroupId = Guid.NewGuid(), Status = TopicStatus.InProgress, OutlineApprovedAt = new DateTime(2026, 9, 20, 0, 0, 0, DateTimeKind.Utc) };

        Assert.Equal(SubmissionRules.NotConfiguredMessage(SubmissionKind.Midterm), SubmissionRules.Blocker(topic, round, SubmissionKind.Midterm, D10));
        round.Milestones[1] = Midterm(D10.AddDays(-5), D10);
        Assert.Null(SubmissionRules.Blocker(topic, round, SubmissionKind.Midterm, D10));
        Assert.Equal(SubmissionRules.ClosedMessage(SubmissionKind.Midterm, round.Milestones[1]), SubmissionRules.Blocker(topic, round, SubmissionKind.Midterm, D10.AddDays(1)));
    }
}
