using Backend.Application;
using Backend.Application.Common;
using Backend.Application.Evaluations;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Notifications;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using FluentValidation;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// P07-S03: xác nhận, hủy xác nhận, công bố, nhắc lệch điểm theo cả nhóm đề tài (PDR-005/049/059/066),
// chạy handler thật trên repository EF Core thật (SQLite trong bộ nhớ).
public sealed class ResultWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    // Đề tài mà kho giả lập ném lỗi ngoài dự kiến khi đọc.
    private Guid _broken;

    public ResultWorkflowTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
        services.AddScoped<IResultRepository>(sp =>
            new FaultyResults(new ResultRepository(sp.GetRequiredService<ApplicationDbContext>()), () => _broken));
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<T> Send<T>(IRequest<T> request)
    {
        _clock.Advance(TimeSpan.FromMinutes(1));
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task Db(Func<ApplicationDbContext, Task> action)
    {
        using var scope = _provider.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<ScoreWorld> NewWorld()
    {
        ScoreWorld w = null!;
        await Db(async db => w = await ScoreSeed.SeedAsync(db));
        return w;
    }

    private async Task Save(ScoreWorld w, Guid student, ScoreRole role, decimal score, int? version = null)
    {
        var actor = role switch { ScoreRole.Supervisor => w.A, ScoreRole.Reviewer => w.B, _ => w.D };
        var result = await Send(new SaveScoreSheetCommand(actor, w.TopicId, student, role.ToString(),
            new ScoreSheetInputDto { Version = version, Items = ScoreSeed.ItemsFor(w.Templates[ScoreRules.TemplateRole(role)], score) }));
        Assert.Equal(TopicResultStatus.Ok, result.Status);
    }

    // CT, TK, HD, PB của một sinh viên.
    private async Task Grade(ScoreWorld w, Guid student, decimal ct, decimal tk, decimal hd, decimal pb)
    {
        await Save(w, student, ScoreRole.Chair, ct);
        await Save(w, student, ScoreRole.Secretary, tk);
        await Save(w, student, ScoreRole.Supervisor, hd);
        await Save(w, student, ScoreRole.Reviewer, pb);
    }

    private async Task<ScoreWorld> GradedWorld()
    {
        var w = await NewWorld();
        await Grade(w, w.S1, 8m, 8m, 8.5m, 8m);
        await Grade(w, w.S2, 7m, 7m, 7m, 7m);
        return w;
    }

    private Task<TopicStatus> Status() => Read(db => db.ThesisTopics.Select(t => t.Status).SingleAsync());

    private async Task<ResultOutcomeDto> Confirm(ScoreWorld w) =>
        Assert.Single((await Send(new ConfirmResultsCommand(w.Staff, [w.TopicId]))).Data!);

    private async Task<ResultOutcomeDto> Publish(ScoreWorld w) =>
        Assert.Single((await Send(new PublishResultsCommand(w.Staff, [w.TopicId]))).Data!);

    private Task AddThesis(ScoreWorld w, bool locked) => Db(async db =>
    {
        var thesis = ScoreSeed.Submission(w.TopicId, w.S1, SubmissionKind.Thesis);
        db.TopicSubmissions.Add(thesis);
        if (locked) (await db.ThesisTopics.SingleAsync()).FinalThesisSubmissionId = thesis.Id;
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task StatusFollowsTheSheetsOfEveryStudent()
    {
        var w = await NewWorld();
        await Grade(w, w.S1, 8m, 8m, 8m, 8m);
        Assert.Equal(TopicStatus.Grading, await Status());

        await Grade(w, w.S2, 7m, 7m, 7m, 7m);
        Assert.Equal(TopicStatus.Graded, await Status());

        // PDR-066: CBHD 8, CBPB 8, CTHĐ 5, TKHĐ 7 → CTHĐ lệch so với Điểm KL ≈ 7,33.
        await Save(w, w.S1, ScoreRole.Chair, 5m, version: 1);
        await Save(w, w.S1, ScoreRole.Secretary, 7m, version: 1);
        Assert.Equal(TopicStatus.Deviation, await Status());

        await Save(w, w.S1, ScoreRole.Chair, 7m, version: 2);
        Assert.Equal(TopicStatus.Graded, await Status());
    }

    [Fact]
    public async Task IncompleteGroupIsSkippedWithTheMissingSheetsAndABatchReportsEveryTopic()
    {
        var w = await NewWorld();
        await Grade(w, w.S1, 8m, 8m, 8m, 8m);
        var unknown = Guid.NewGuid();

        var response = await Send(new ConfirmResultsCommand(w.Staff, [w.TopicId, unknown, w.TopicId]));

        Assert.Equal(2, response.Data!.Count);
        Assert.All(response.Data, o => Assert.False(o.Ok));
        Assert.Equal("Bỏ qua: Chưa đủ điểm. Thiếu CTHĐ, TKHĐ, CBHD, CBPB của SV Hai.", response.Data[0].Message);
        Assert.Equal(TopicStatus.Grading, await Status());
        await Assert.ThrowsAsync<ValidationException>(() => Send(new ConfirmResultsCommand(w.Staff, [])));
    }

    [Fact]
    public async Task ConfirmRecomputesFromTheSheetsInsteadOfTrustingTheStoredStatus()
    {
        var w = await NewWorld();
        await Grade(w, w.S1, 8m, 8m, 8m, 8m);
        await Db(async db => { (await db.ThesisTopics.SingleAsync()).Status = TopicStatus.Graded; await db.SaveChangesAsync(); });

        Assert.False((await Confirm(w)).Ok);
        Assert.Equal(TopicStatus.Graded, await Status());
    }

    [Fact]
    public async Task StudentsNeverSeeScoreHistoryOfTheirOwnProposal()
    {
        var w = await GradedWorld();
        Guid roundId = default;
        await Db(async db =>
        {
            var topic = await db.ThesisTopics.SingleAsync();
            topic.Source = TopicSource.StudentProposal;
            roundId = topic.RoundId;
            var round = await db.ThesisRounds.SingleAsync();
            round.TopicsPublishedAt = _clock.GetUtcNow().UtcDateTime;
            db.Add(new RoundParticipant { RoundId = roundId, UserId = w.S1, Kind = ParticipantKind.Student });
            await db.SaveChangesAsync();
        });
        Assert.True((await Confirm(w)).Ok);
        await Send(new UnconfirmResultCommand(w.Staff, w.TopicId, "CBPB nhập 8 chưa đúng"));
        Assert.True((await Confirm(w)).Ok);

        var asStudent = await Send(new GetTopicQuery(w.TopicId, w.S1, ViewerRole.Student));
        Assert.True(asStudent.Status == TopicResultStatus.Ok, asStudent.Response.Message);
        var detail = asStudent.Response.Data!;
        var asMember = await Send(new ListMyProposalsQuery(w.S1, roundId));
        Assert.True(asMember.Status == TopicResultStatus.Ok, asMember.Response.Message);
        var mine = asMember.Response.Data!;
        foreach (var history in new[] { detail.History, Assert.Single(mine.Items).History })
            Assert.DoesNotContain(history, h => h.Category == TopicHistoryCategories.Score
                || (h.Detail ?? "").Contains("Điểm KL") || (h.Detail ?? "").Contains("CBPB") || h.Action.Contains("ác nhận"));

        var staff = (await Send(new GetTopicQuery(w.TopicId, w.Staff, ViewerRole.AcademicAffairs))).Response.Data!;
        Assert.Contains(staff.History, h => h.Action == "Xác nhận kết quả");
    }

    [Fact]
    public async Task ConfirmLocksTheSheetsAndUnconfirmNeedsAReasonAndKeepsHistory()
    {
        var w = await GradedWorld();

        Assert.True((await Confirm(w)).Ok);
        Assert.Equal(TopicStatus.Confirmed, await Status());
        var edit = await Send(new SaveScoreSheetCommand(w.A, w.TopicId, w.S1, "Supervisor",
            new ScoreSheetInputDto { Version = 1, Items = ScoreSeed.ItemsFor(w.Templates[GradingRole.Supervisor], 9m) }));
        Assert.Equal(ScoreSheetPolicy.ConfirmedMessage, edit.Response.Message);
        Assert.False((await Confirm(w)).Ok);

        await Assert.ThrowsAsync<ValidationException>(() => Send(new UnconfirmResultCommand(w.Staff, w.TopicId, "  ")));
        var undone = await Send(new UnconfirmResultCommand(w.Staff, w.TopicId, "Sai điểm phản biện"));

        Assert.Equal(TopicResultStatus.Ok, undone.Status);
        Assert.Equal(TopicStatus.Graded, await Status());
        var history = await Read(db => db.TopicHistoryEntries.Where(h => h.TopicId == w.TopicId).ToListAsync());
        Assert.Single(history, h => h.Action == "Xác nhận kết quả");
        Assert.Contains("Sai điểm phản biện", Assert.Single(history, h => h.Action == "Hủy xác nhận kết quả").Detail);
        Assert.Equal(TopicResultStatus.Conflict, (await Send(new UnconfirmResultCommand(w.Staff, w.TopicId, "x"))).Status);
        await Save(w, w.S1, ScoreRole.Supervisor, 9m, version: 1);
    }

    [Fact]
    public async Task PublishNeedsAConfirmedTopicWithALockedThesisThenNotifiesOnlyTheGroup()
    {
        var w = await GradedWorld();
        Assert.StartsWith("Bỏ qua: Chưa xác nhận kết quả.", (await Publish(w)).Message);
        await Confirm(w);

        Assert.Equal($"Bỏ qua: {ResultRules.NoThesisMessage}", (await Publish(w)).Message);
        await AddThesis(w, locked: false);
        Assert.Equal($"Bỏ qua: {ResultRules.NotFinalisedMessage}", (await Publish(w)).Message);
        Assert.Equal(TopicStatus.Confirmed, await Status());
        Assert.Equal(0, await Read(db => db.Notifications.CountAsync()));

        // Chưa công bố thì sinh viên không thấy điểm.
        var before = await Send(new GetMyResultQuery(w.S1, w.TopicId));
        Assert.False(before.Response.Data!.Published);
        Assert.Null(before.Response.Data.Result);
        var finish = await Send(new FinishRoundCommand(w.RoundId, w.Staff));
        Assert.Equal(RoundResultStatus.Conflict, finish.Status);

        await Db(async db =>
        {
            var topic = await db.ThesisTopics.SingleAsync();
            topic.FinalThesisSubmissionId = await db.TopicSubmissions.Where(s => s.Kind == SubmissionKind.Thesis).Select(s => s.Id).SingleAsync();
            await db.SaveChangesAsync();
        });
        Assert.True((await Publish(w)).Ok);

        Assert.Equal(TopicStatus.Completed, await Status());
        var recipients = await Read(db => db.Notifications.Select(n => n.RecipientUserId).ToListAsync());
        Assert.Equal(new[] { w.S1, w.S2 }.Order(), recipients.Order());
        var mine = (await Send(new GetMyResultQuery(w.S2, w.TopicId))).Response.Data!;
        Assert.True(mine.Published);
        Assert.Equal(7m, mine.Result!.Chair);
        Assert.Equal(7m, mine.Result.Total);
        Assert.Equal(ThesisGrade.Fair, mine.Result.Grade);
        Assert.Equal(TopicResultStatus.NotFound, (await Send(new GetMyResultQuery(w.A, w.TopicId))).Status);

        var reopen = await Send(new UnconfirmResultCommand(w.Staff, w.TopicId, "Muốn sửa"));
        Assert.Equal(ResultRules.PublishedNoUnconfirmMessage, reopen.Response.Message);
        Assert.Equal($"Bỏ qua: {ResultRules.AlreadyPublishedMessage}", (await Publish(w)).Message);
        // Đề tài đã công bố không còn tính vào số đề tài chờ kết quả của đợt (PDR-031).
        Assert.Equal(RoundResultStatus.Ok, (await Send(new FinishRoundCommand(w.RoundId, w.Staff))).Status);
    }

    [Fact]
    public async Task AfterTheFinalDeadlinePublishLocksTheLatestThesisVersion()
    {
        var w = await GradedWorld();
        await Confirm(w);
        await AddThesis(w, locked: false);
        await Db(async db =>
        {
            db.Add(new RoundMilestone { RoundId = w.RoundId, Key = MilestoneKey.Finalize, EndDate = new DateOnly(2026, 11, 30) });
            await db.SaveChangesAsync();
        });

        Assert.True((await Publish(w)).Ok);

        var topic = await Read(db => db.ThesisTopics.AsNoTracking().SingleAsync());
        Assert.NotNull(topic.FinalThesisSubmissionId);
        Assert.Equal(TopicStatus.Completed, topic.Status);
    }

    [Fact]
    public async Task DeviationBlocksConfirmAndRemindsOnlyTheGradersConcerned()
    {
        var w = await NewWorld();
        await Grade(w, w.S1, 5m, 7m, 8m, 8m);
        await Grade(w, w.S2, 7m, 7m, 7m, 7m);

        Assert.StartsWith("Bỏ qua: Còn điểm lệch từ 2 điểm so với Điểm KL.", (await Confirm(w)).Message);
        var sent = await Send(new RemindDeviationCommand(w.Staff, w.TopicId, "Nhờ xem lại"));

        Assert.Equal(TopicResultStatus.Ok, sent.Status);
        var notices = await Read(db => db.Notifications.ToListAsync());
        // Điểm hội đồng lệch: cả Chủ tịch và Thư ký; GVHD, GVPB, sinh viên không nhận.
        Assert.Equal(new[] { w.C, w.D }.Order(), notices.Select(n => n.RecipientUserId).Order());
        Assert.All(notices, n => Assert.Contains("Nhờ xem lại", n.Text));
        Assert.Equal(1, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.Category == TopicHistoryCategories.Score)));

        await Save(w, w.S1, ScoreRole.Chair, 7m, version: 1);
        var again = await Send(new RemindDeviationCommand(w.Staff, w.TopicId, null));
        Assert.Equal(TopicResultStatus.Conflict, again.Status);
        Assert.True((await Confirm(w)).Ok);
    }

    [Fact]
    public async Task DeviationReminderReachesEachGraderOncePerTopicPerVietnamDay()
    {
        var w = await NewWorld();
        await Grade(w, w.S1, 5m, 7m, 8m, 8m);
        await Grade(w, w.S2, 7m, 7m, 7m, 7m);
        Task<TopicResult<ResultOutcomeDto>> Remind() => Send(new RemindDeviationCommand(w.Staff, w.TopicId, null));
        Task<int> Notices() => Read(db => db.Notifications.CountAsync());

        Assert.Equal(TopicResultStatus.Ok, (await Remind()).Status);
        var again = await Remind();
        Assert.Equal(TopicResultStatus.Conflict, again.Status);
        Assert.Equal(ResultPolicy.AlreadyRemindedMessage, again.Response.Message);
        Assert.Equal(2, await Notices());
        Assert.Equal(1, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.Category == TopicHistoryCategories.Score)));

        // 17:00 UTC là 00:00 ngày hôm sau ở Việt Nam.
        _clock.Set(new DateTimeOffset(2026, 12, 1, 17, 0, 0, TimeSpan.Zero));
        Assert.Equal(TopicResultStatus.Ok, (await Remind()).Status);
        Assert.Equal(4, await Notices());

        // Một người đã được nhắc hôm nay thì chỉ gửi người còn lại và báo cho Giáo vụ.
        _clock.Set(new DateTimeOffset(2026, 12, 2, 17, 0, 0, TimeSpan.Zero));
        await Db(async db =>
        {
            db.ReminderDispatches.Add(new ReminderDispatch
            {
                RoundId = w.RoundId, Key = ResultPolicy.ReminderKey(w.TopicId), DueDate = new DateOnly(2026, 12, 3),
                RecipientUserId = w.C
            });
            await db.SaveChangesAsync();
        });
        var partial = await Remind();
        Assert.Equal("Đã gửi nhắc cho 1 giảng viên có điểm lệch. 1 người đã được nhắc hôm nay nên không gửi lại.",
            partial.Response.Message);
        Assert.Equal(5, await Notices());
    }

    [Fact]
    public async Task ReminderMarkTakenByAnotherRequestWritesNothing()
    {
        var w = await NewWorld();
        ReminderDispatch Mark() => new()
        {
            RoundId = w.RoundId, Key = ResultPolicy.ReminderKey(w.TopicId), DueDate = new DateOnly(2026, 12, 1),
            RecipientUserId = w.C
        };
        await Db(async db => { db.ReminderDispatches.Add(Mark()); await db.SaveChangesAsync(); });
        using var scope = _provider.CreateScope();

        var saved = await scope.ServiceProvider.GetRequiredService<IResultRepository>().AddReminderAsync(
            [Mark()],
            new TopicHistoryEntry { TopicId = w.TopicId, Category = TopicHistoryCategories.Score, Action = "x" },
            [new Notification { RecipientUserId = w.C, Kind = NotificationKinds.Result, Text = "x", Href = "/x" }]);

        Assert.False(saved);
        Assert.Equal(0, await Read(db => db.Notifications.CountAsync()));
        Assert.Equal(0, await Read(db => db.TopicHistoryEntries.CountAsync(h => h.Action == "x")));
    }

    [Fact]
    public async Task UnexpectedErrorOnOneTopicIsReportedWithoutFailingTheBatch()
    {
        var w = await GradedWorld();
        _broken = Guid.NewGuid();

        var response = await Send(new ConfirmResultsCommand(w.Staff, [_broken, w.TopicId]));

        Assert.Equal(new[] { false, true }, response.Data!.Select(o => o.Ok));
        Assert.Equal(ResultPolicy.UnexpectedErrorMessage, response.Data![0].Message);
        _broken = w.TopicId;
        var failed = Assert.Single((await Send(new PublishResultsCommand(w.Staff, [w.TopicId]))).Data!);
        Assert.False(failed.Ok);
    }

    private sealed class FaultyResults(IResultRepository inner, Func<Guid> broken) : IResultRepository
    {
        public Task<ResultContext?> LoadAsync(Guid topicId, CancellationToken cancellationToken = default) =>
            topicId == broken() ? throw new InvalidOperationException("Lỗi giả lập.") : inner.LoadAsync(topicId, cancellationToken);
        public Task<IReadOnlyDictionary<Guid, TopicScores>> LoadScoresAsync(IReadOnlyCollection<ThesisTopic> topics,
            CancellationToken cancellationToken = default) => inner.LoadScoresAsync(topics, cancellationToken);
        public Task<bool> ConfirmAsync(Guid topicId, Func<TopicScores, bool> isGraded, TopicHistoryEntry history,
            CancellationToken cancellationToken = default) => inner.ConfirmAsync(topicId, isGraded, history, cancellationToken);
        public Task<bool> UnconfirmAsync(Guid topicId, TopicHistoryEntry history, CancellationToken cancellationToken = default) =>
            inner.UnconfirmAsync(topicId, history, cancellationToken);
        public Task<bool> PublishAsync(Guid topicId, bool deadlinePassed, DateTime now, TopicHistoryEntry history,
            Func<TopicSubmission, TopicHistoryEntry> lockHistory, IReadOnlyList<Notification> notifications,
            CancellationToken cancellationToken = default) =>
            inner.PublishAsync(topicId, deadlinePassed, now, history, lockHistory, notifications, cancellationToken);
        public Task<bool> AddReminderAsync(IReadOnlyList<ReminderDispatch> dispatches, TopicHistoryEntry history,
            IReadOnlyList<Notification> notifications, CancellationToken cancellationToken = default) =>
            inner.AddReminderAsync(dispatches, history, notifications, cancellationToken);
    }

    [Fact]
    public async Task ResultDataUsesTheRoundWeightsThresholdAndGradeBounds()
    {
        var w = await NewWorld();
        await Db(async db =>
        {
            var round = await db.ThesisRounds.SingleAsync();
            round.GradingConfig.WeightSupervisor = 6;
            round.GradingConfig.WeightReviewer = 0;
            round.GradingConfig.DeviationThreshold = 3m;
            round.GradingConfig.GoodMin = 7.5m;
            await db.SaveChangesAsync();
        });
        await Grade(w, w.S1, 5m, 7m, 8m, 8m);

        TopicScores scores = null!;
        ResultContext context = null!;
        using (var scope = _provider.CreateScope())
        {
            context = (await scope.ServiceProvider.GetRequiredService<IResultRepository>().LoadAsync(w.TopicId))!;
            scores = context.Scores;
        }
        var dto = ResultMapping.ToDto(context.Topic, context.Round, scores, new DateOnly(2026, 12, 1));
        var first = dto.Students.Single(s => s.StudentId == w.S1);

        // (1×5 + 1×7 + 6×8 + 0×8) / 8 = 7,5.
        Assert.Equal(7.5m, first.Total);
        Assert.Equal(ThesisGrade.Good, first.Grade);
        Assert.Empty(first.Deviations);
        Assert.Equal("GV Chủ tịch", dto.Chair!.Name);
        Assert.Null(dto.Students.Single(s => s.StudentId == w.S2).Total);
    }

    [Fact]
    public async Task FinishedRoundResultsCannotChange()
    {
        var w = await GradedWorld();
        await Db(async db => { (await db.ThesisRounds.SingleAsync()).Status = RoundStatus.Finished; await db.SaveChangesAsync(); });

        Assert.Equal($"Bỏ qua: {ResultRules.RoundNotRunningMessage}", (await Confirm(w)).Message);
        Assert.Equal(TopicStatus.Graded, await Status());
    }
}
