using Backend.Application;
using Backend.Application.Evaluations;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Evaluations;
using FluentValidation;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// Chạy handler thật trên repository EF Core thật (SQLite trong bộ nhớ) để kiểm tra
// cả quy tắc nghiệp vụ lẫn việc thay tiêu chí khi lưu.
public sealed class EvaluationTemplateWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;

    // Mẫu chỉ gán được cho đợt có thật; thứ tự mã đợt giữ nguyên thứ tự mà test liệt kê gán mong đợi.
    internal const string Ths = "11111111-1111-1111-1111-111111111111";
    internal const string Vb1 = "22222222-2222-2222-2222-222222222222";
    internal const string Vb2 = "33333333-3333-3333-3333-333333333333";
    internal const string R1 = "44444444-4444-4444-4444-444444444444";

    internal static async Task SeedRounds(ApplicationDbContext db)
    {
        foreach (var id in new[] { Ths, Vb1, Vb2, R1 })
            if (!await db.ThesisRounds.AnyAsync(r => r.Id == Guid.Parse(id)))
                db.ThesisRounds.Add(new ThesisRound { Id = Guid.Parse(id), Name = id, NormalizedName = id, Program = "Văn bằng 1", PeriodLabel = "K1" });
        await db.SaveChangesAsync();
    }

    public EvaluationTemplateWorkflowTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
        SeedRounds(db).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    // Mỗi lần gửi dùng một scope riêng, giống một HTTP request.
    private async Task<T> Send<T>(IRequest<T> request)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    internal static EvaluationTemplateInputDto CommitteeTemplate(string name = "Phiếu thành viên hội đồng", string status = "Active") => new()
    {
        Name = name,
        Description = "Phần chấm điểm dành cho thành viên hội đồng",
        MaxScore = 10,
        Status = status,
        Criteria =
        [
            Criterion("Ý nghĩa khoa học, giá trị thực tiễn", 3, ("Tính mới và độ phức tạp", 1.5m), ("Tính thực tiễn và đóng góp", 1.5m)),
            Criterion("Vận dụng kiến thức", 3, ("Nền tảng", 1), ("Chuyên sâu", 1), ("Công cụ", 1)),
            Criterion("Trình bày kết quả", 4, ("Cuốn báo cáo", 2), ("Thuyết trình", 2))
        ]
    };

    internal static EvaluationCriterionInputDto Criterion(string name, decimal max, params (string Name, decimal Max)[] subs) => new()
    {
        Name = name,
        MaxScore = max,
        SubCriteria = subs.Select(s => new EvaluationSubCriterionInputDto { Name = s.Name, MaxScore = s.Max }).ToList()
    };

    private async Task<EvaluationTemplateDto> Create(EvaluationTemplateInputDto input)
    {
        var result = await Send(new CreateEvaluationTemplateCommand(input));
        Assert.Equal(EvaluationResultStatus.Created, result.Status);
        return result.Response.Data!;
    }

    [Fact]
    public async Task CreatesActiveTemplateKeepingCriteriaOrder()
    {
        var input = CommitteeTemplate();
        input.Criteria[0].Description = "  Đánh giá qua phần trình bày ";
        var created = await Create(input);

        var loaded = (await Send(new GetEvaluationTemplateQuery(created.Id))).Response.Data!;
        Assert.Equal("Đánh giá qua phần trình bày", loaded.Criteria[0].Description);
        Assert.Null(loaded.Criteria[1].Description);
        Assert.Equal("Active", loaded.Status);
        Assert.Equal(10, loaded.MaxScore);
        Assert.Equal(["Ý nghĩa khoa học, giá trị thực tiễn", "Vận dụng kiến thức", "Trình bày kết quả"], loaded.Criteria.Select(c => c.Name));
        Assert.Equal(["Nền tảng", "Chuyên sâu", "Công cụ"], loaded.Criteria[1].SubCriteria.Select(s => s.Name));
        Assert.Equal(1.5m, loaded.Criteria[0].SubCriteria[0].MaxScore);
    }

    [Fact]
    public async Task ActiveTemplateMustHaveMatchingTotals()
    {
        var input = CommitteeTemplate();
        input.Criteria[2].MaxScore = 3; // tổng tiêu chí chung = 9, hạng mục con của tiêu chí 3 = 4

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(input)));

        var messages = ex.Errors.Select(e => e.ErrorMessage).ToList();
        Assert.Contains(messages, m => m.Contains("Tổng điểm tiêu chí chung (9) phải bằng thang điểm phiếu (10)"));
        Assert.Contains(messages, m => m.Contains("Tổng điểm hạng mục con của \"Trình bày kết quả\" (4) phải bằng điểm tiêu chí (3)"));
    }

    [Fact]
    public async Task DraftMayBeIncompleteButNotDuplicated()
    {
        var draft = CommitteeTemplate(status: "Draft");
        draft.Criteria[2].MaxScore = 1;
        draft.Criteria.Add(Criterion("Câu hỏi", 1));
        Assert.Equal("Draft", (await Create(draft)).Status);

        var duplicated = CommitteeTemplate("Mẫu khác", "Draft");
        duplicated.Criteria.Add(Criterion("  trình bày KẾT QUẢ ", 1, ("A", 1)));
        duplicated.Criteria[0].SubCriteria.Add(new EvaluationSubCriterionInputDto { Name = "tính mới và độ phức tạp", MaxScore = 1 });
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(duplicated)));
        var messages = ex.Errors.Select(e => e.ErrorMessage).ToList();
        Assert.Contains(messages, m => m.StartsWith("Trùng tên tiêu chí chung"));
        Assert.Contains(messages, m => m.StartsWith("Trùng tên hạng mục con"));
    }

    [Theory]
    [InlineData("", 10, "Active", "Nhập tên mẫu phiếu.")]
    [InlineData("Mẫu", 0, "Active", "Thang điểm phiếu phải lớn hơn 0.")]
    [InlineData("Mẫu", 10.001, "Active", "Thang điểm phiếu tối đa hai chữ số thập phân.")]
    [InlineData("Mẫu", 10, "Closed", "Trạng thái phải là một trong: Draft, Active.")]
    [InlineData("Mẫu", 10, "2", "Trạng thái phải là một trong: Draft, Active.")]
    [InlineData("Mẫu", 10, "Active", "Mô tả tối đa 500 ký tự.", 501)]
    public async Task RejectsInvalidTemplateFields(string name, double maxScore, string status, string message, int descriptionLength = 0)
    {
        var input = CommitteeTemplate(name, status);
        if (descriptionLength > 0) input.Description = new string('a', descriptionLength);
        input.MaxScore = (decimal)maxScore;

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(input)));

        Assert.Contains(ex.Errors, e => e.ErrorMessage == message);
    }

    [Fact]
    public async Task RejectsDuplicateTemplateNameIgnoringCaseAndSpaces()
    {
        var first = await Create(CommitteeTemplate("Phiếu hướng dẫn"));
        await Create(CommitteeTemplate("Phiếu phản biện"));

        var created = await Send(new CreateEvaluationTemplateCommand(CommitteeTemplate("  phiếu HƯỚNG dẫn ")));
        var renamed = await Send(new UpdateEvaluationTemplateCommand(first.Id, CommitteeTemplate("Phiếu phản biện")));
        var sameName = await Send(new UpdateEvaluationTemplateCommand(first.Id, CommitteeTemplate("Phiếu hướng dẫn")));

        Assert.Equal(EvaluationResultStatus.Conflict, created.Status);
        Assert.Equal("Tên mẫu phiếu đã tồn tại. Đặt tên khác.", created.Response.Message);
        Assert.Equal(EvaluationResultStatus.Conflict, renamed.Status);
        Assert.Equal(EvaluationResultStatus.Ok, sameName.Status);
    }

    [Fact]
    public async Task UpdateReplacesCriteria()
    {
        var created = await Create(CommitteeTemplate());
        var input = CommitteeTemplate("Phiếu đã sửa");
        input.Criteria = [Criterion("Toàn bộ", 10, ("Phần A", 6), ("Phần B", 4))];

        var result = await Send(new UpdateEvaluationTemplateCommand(created.Id, input));

        Assert.Equal(EvaluationResultStatus.Ok, result.Status);
        Assert.NotNull(result.Response.Data!.UpdatedAt);
        var loaded = (await Send(new GetEvaluationTemplateQuery(created.Id))).Response.Data!;
        Assert.Equal("Phiếu đã sửa", loaded.Name);
        var criterion = Assert.Single(loaded.Criteria);
        Assert.Equal(["Phần A", "Phần B"], criterion.SubCriteria.Select(s => s.Name));
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.EvaluationCriteria.CountAsync());
        Assert.Equal(2, await db.EvaluationSubCriteria.CountAsync());
    }

    [Fact]
    public async Task StatusTransitions()
    {
        var draft = CommitteeTemplate(status: "Draft");
        draft.Criteria[0].MaxScore = 2;
        var created = await Create(draft);

        var activateIncomplete = await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Active"));
        Assert.Equal(EvaluationResultStatus.Invalid, activateIncomplete.Status);
        Assert.Contains(activateIncomplete.Response.Errors!, e => e.StartsWith("Tổng điểm tiêu chí chung"));

        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new UpdateEvaluationTemplateCommand(created.Id, CommitteeTemplate()))).Status);
        var closed = await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Closed"));
        Assert.Equal("Closed", closed.Response.Data!.Status);
        var backToDraft = await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Draft"));
        Assert.Equal(EvaluationResultStatus.Invalid, backToDraft.Status);
        var reopened = await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Active"));
        Assert.Equal("Active", reopened.Response.Data!.Status);
        // Đủ điều kiện ⇄ Nháp tự do khi chưa được gán.
        var editToDraft = await Send(new UpdateEvaluationTemplateCommand(created.Id, CommitteeTemplate(status: "Draft")));
        Assert.Equal("Draft", editToDraft.Response.Data!.Status);
        Assert.Equal("Active", (await Send(new UpdateEvaluationTemplateCommand(created.Id, CommitteeTemplate()))).Response.Data!.Status);

        // Đang được gán thì phải giữ đủ điều kiện.
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Committee", created.Id));
        var assignedToDraft = await Send(new UpdateEvaluationTemplateCommand(created.Id, CommitteeTemplate(status: "Draft")));
        Assert.Equal(EvaluationResultStatus.Invalid, assignedToDraft.Status);
        Assert.Equal(EvaluationMapping_AssignedKeepValid, assignedToDraft.Response.Message);
        var statusToDraft = await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Draft"));
        Assert.Equal(EvaluationResultStatus.Invalid, statusToDraft.Status);
    }

    [Fact]
    public async Task AssignsOnlyActiveTemplatesAndBlocksDeletingAssignedOnes()
    {
        var active = await Create(CommitteeTemplate("Mẫu hội đồng"));
        var other = await Create(CommitteeTemplate("Mẫu hội đồng 2"));
        var draft = await Create(CommitteeTemplate("Mẫu nháp", "Draft"));

        var notActive = await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Ths, "Committee", draft.Id));
        Assert.Equal(EvaluationResultStatus.Invalid, notActive.Status);
        var missing = await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Ths, "Committee", Guid.NewGuid()));
        Assert.Equal(EvaluationResultStatus.NotFound, missing.Status);

        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Ths, "Committee", other.Id))).Status);
        var reassigned = await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Ths, "Committee", active.Id));
        Assert.Equal("Mẫu hội đồng", reassigned.Response.Data!.TemplateName);
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Supervisor", active.Id));

        var forRound = (await Send(new GetEvaluationAssignmentsQuery(EvaluationTemplateWorkflowTests.Ths))).Data!;
        var only = Assert.Single(forRound);
        Assert.Equal(("Committee", active.Id, "Mẫu hội đồng"), (only.Role, only.TemplateId, only.TemplateName));
        var listed = (await Send(new GetEvaluationTemplatesQuery())).Data!.Single(t => t.Id == active.Id);
        Assert.Equal([$"{EvaluationTemplateWorkflowTests.Ths}:Committee", $"{EvaluationTemplateWorkflowTests.Vb1}:Supervisor"], listed.Assignments.Select(a => $"{a.RoundId}:{a.Role}"));

        var blocked = await Send(new DeleteEvaluationTemplateCommand(active.Id));
        Assert.Equal(EvaluationResultStatus.Conflict, blocked.Status);
        Assert.Equal(DeleteEvaluationTemplateHandler.AssignedMessage, blocked.Response.Message);

        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Ths, "Committee"))).Status);
        Assert.Equal(EvaluationResultStatus.NotFound, (await Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Ths, "Committee"))).Status);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Supervisor"))).Status);
        Assert.Equal(EvaluationResultStatus.Conflict, (await Send(new DeleteEvaluationTemplateCommand(active.Id))).Status);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new GetEvaluationTemplateQuery(active.Id))).Status);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new DeleteEvaluationTemplateCommand(draft.Id))).Status);
        Assert.Equal(EvaluationResultStatus.NotFound, (await Send(new GetEvaluationTemplateQuery(draft.Id))).Status);
    }

    // PDR-035: biên tổng điểm khi đưa vào dùng; mẫu nháp vẫn lưu được.
    [Theory]
    [InlineData(9.99, false)]
    [InlineData(10, true)]
    [InlineData(10.01, false)]
    public async Task OnlyATotalOfExactlyTenCanBePutIntoUse(double total, bool accepted)
    {
        EvaluationTemplateInputDto Input(string name, string status)
        {
            var input = CommitteeTemplate(name, status);
            input.MaxScore = (decimal)total;
            input.Criteria = [Criterion("Một", (decimal)total, ("Hạng mục", (decimal)total))];
            return input;
        }
        var draft = await Create(Input("Mẫu biên", "Draft"));

        var activate = await Send(new ChangeEvaluationTemplateStatusCommand(draft.Id, "Active"));

        Assert.Equal(accepted ? EvaluationResultStatus.Ok : EvaluationResultStatus.Invalid, activate.Status);
        if (accepted) return;
        Assert.Contains(EvaluationTemplateRules.UsableScoreMessage, activate.Response.Errors!);
        var create = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(Input("Mẫu biên 2", "Active"))));
        Assert.Contains(create.Errors, e => e.ErrorMessage == EvaluationTemplateRules.UsableScoreMessage);
    }

    // Mẫu thang 100 có từ trước: không gán mới, không mở lại, nhưng vẫn đóng được; liên kết đã gán giữ nguyên.
    [Fact]
    public async Task LegacyTemplateOnAnotherScaleCannotBeNewlyUsed()
    {
        var template = await Create(CommitteeTemplate());
        await Send(new AssignEvaluationTemplateCommand(R1, "Committee", template.Id));
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.EvaluationTemplates.SingleAsync(t => t.Id == template.Id)).MaxScore = 100m;
            await db.SaveChangesAsync();
        }

        var same = await Send(new AssignEvaluationTemplateCommand(R1, "Committee", template.Id));
        var newRound = await Send(new AssignEvaluationTemplateCommand(Vb1, "Committee", template.Id));

        Assert.Equal(EvaluationResultStatus.Ok, same.Status);
        Assert.Equal(EvaluationResultStatus.Invalid, newRound.Status);
        Assert.Equal(EvaluationTemplateRules.UsableScoreMessage, newRound.Response.Message);
        var active = (await Send(new GetEvaluationTemplateQuery(template.Id))).Response.Data!;
        Assert.Equal(100m, active.MaxScore);
        Assert.Single(active.Assignments);
    }

    // Mã đợt viết hoa hoặc không gạch nối vẫn lưu và tìm theo dạng chuẩn.
    [Fact]
    public async Task AssignmentStoresTheCanonicalRoundId()
    {
        var template = await Create(CommitteeTemplate());
        var id = Guid.NewGuid();
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.ThesisRounds.Add(new ThesisRound { Id = id, Name = "Đợt chuẩn hóa", NormalizedName = "đợt chuẩn hóa", Program = "Văn bằng 1", PeriodLabel = "K1" });
            await db.SaveChangesAsync();
        }

        var assigned = await Send(new AssignEvaluationTemplateCommand(id.ToString("N").ToUpperInvariant(), "Committee", template.Id));

        Assert.Equal(id.ToString(), assigned.Response.Data!.RoundId);
        Assert.Single((await Send(new GetEvaluationAssignmentsQuery(id.ToString().ToUpperInvariant()))).Data!);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new UnassignEvaluationTemplateCommand(id.ToString("N"), "Committee"))).Status);
    }

    [Fact]
    public async Task UnknownRoundIsRejected()
    {
        var template = await Create(CommitteeTemplate());
        foreach (var roundId in new[] { Guid.NewGuid().ToString(), "khong-phai-ma-dot" })
        {
            var result = await Send(new AssignEvaluationTemplateCommand(roundId, "Committee", template.Id));
            Assert.Equal(EvaluationResultStatus.NotFound, result.Status);
            Assert.Equal("Không tìm thấy đợt khóa luận.", result.Response.Message);
        }
        var stored = (await Send(new GetEvaluationTemplateQuery(template.Id))).Response.Data!;
        Assert.False(stored.IsVersionLocked);
        Assert.Empty(stored.AssignmentHistory);
    }

    [Fact]
    public async Task RepeatingAnAssignmentOfAClosedTemplateIsStillAccepted()
    {
        var template = await Create(CommitteeTemplate());
        await Send(new AssignEvaluationTemplateCommand(R1, "Committee", template.Id));
        await Send(new ChangeEvaluationTemplateStatusCommand(template.Id, "Closed"));

        var again = await Send(new AssignEvaluationTemplateCommand(R1, "Committee", template.Id));
        var newRound = await Send(new AssignEvaluationTemplateCommand(Vb1, "Committee", template.Id));

        Assert.Equal(EvaluationResultStatus.Ok, again.Status);
        Assert.Equal(EvaluationResultStatus.Invalid, newRound.Status);
        Assert.Single((await Send(new GetEvaluationTemplateQuery(template.Id))).Response.Data!.AssignmentHistory);
    }

    [Fact]
    public async Task ClosingAndReopeningKeepsWhoAndWhen()
    {
        var template = await Create(CommitteeTemplate());
        Guid actor;
        using (var scope = _provider.CreateScope())
            actor = await RoundWorkflowTests.SeedUser(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                UserRole.AcademicAffairs, "GVU9", "Giáo vụ Chín", "CNPM");
        await Send(new ChangeEvaluationTemplateStatusCommand(template.Id, "Closed", actor));
        await Send(new ChangeEvaluationTemplateStatusCommand(template.Id, "Closed", actor));
        await Send(new ChangeEvaluationTemplateStatusCommand(template.Id, "Active", actor));

        var history = (await Send(new GetEvaluationTemplateQuery(template.Id))).Response.Data!.StatusHistory;

        // Lần đóng lặp không ghi thêm; mới nhất đứng trước.
        Assert.Equal([("Closed", "Active"), ("Active", "Closed")], history.Select(h => (h.From, h.To)));
        Assert.All(history, h => Assert.Equal((actor, "Giáo vụ Chín"), (h.ActorUserId!.Value, h.ActorName)));
        Assert.All(history, h => Assert.NotEqual(default, h.ChangedAt));
    }

    [Theory]
    [InlineData(1000, 1)]
    [InlineData(1, 1000)]
    public async Task DraftRejectsScoresOutsideTheStorableRange(int criterionScore, int subScore)
    {
        var draft = CommitteeTemplate("Mẫu tràn số", "Draft");
        draft.Criteria = [Criterion("Một", criterionScore, ("Hạng mục", subScore))];

        var error = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(draft)));

        Assert.Contains(error.Errors, e => e.ErrorMessage.EndsWith("tối đa 100."));
    }

    [Fact]
    public async Task RepeatingSameAssignmentDoesNotCreateAnotherHistoryRecord()
    {
        var template = await Create(CommitteeTemplate());
        var command = new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", template.Id);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(command)).Status);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(command)).Status);
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Single(await db.EvaluationTemplateAssignmentHistory.ToListAsync());
    }

    [Fact]
    public async Task ReplacementAndUnassignmentCloseOnlyTheMatchingInterval()
    {
        var first = await Create(CommitteeTemplate("First"));
        var second = await Create(CommitteeTemplate("Second"));
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", first.Id));
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Reviewer", first.Id));
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", second.Id));

        var old = (await Send(new GetEvaluationTemplateQuery(first.Id))).Response.Data!;
        var replacement = (await Send(new GetEvaluationTemplateQuery(second.Id))).Response.Data!;
        Assert.Equal("Reviewer", Assert.Single(old.Assignments).Role);
        var ended = old.AssignmentHistory.Single(h => h.Role == "Committee");
        Assert.Equal(Assert.Single(replacement.AssignmentHistory).AssignedAt, ended.EndedAt);
        Assert.Null(old.AssignmentHistory.Single(h => h.Role == "Reviewer").EndedAt);

        await Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee"));
        var unassigned = (await Send(new GetEvaluationTemplateQuery(second.Id))).Response.Data!;
        Assert.Empty(unassigned.Assignments);
        Assert.NotNull(Assert.Single(unassigned.AssignmentHistory).EndedAt);
        Assert.True(unassigned.IsVersionLocked);

        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", second.Id));
        var listed = (await Send(new GetEvaluationTemplatesQuery())).Data!.Single(t => t.Id == second.Id);
        Assert.Single(listed.Assignments);
        Assert.Equal(2, listed.AssignmentHistory.Count);
        Assert.Single(listed.AssignmentHistory, h => h.EndedAt == null);
    }

    [Fact]
    public async Task AmbiguousHistoricalRecordsRemainLockedAndAreNotClosedAsCurrent()
    {
        var template = await Create(CommitteeTemplate("Legacy"));
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var entity = await db.EvaluationTemplates.SingleAsync(t => t.Id == template.Id);
            entity.IsVersionLocked = true;
            db.EvaluationTemplateAssignmentHistory.Add(new EvaluationTemplateAssignmentHistory
            {
                TemplateId = template.Id, RoundId = EvaluationTemplateWorkflowTests.R1, Role = GradingRole.Committee, IsLegacyUncertain = true
            });
            await db.SaveChangesAsync();
        }
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee", template.Id));
        await Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.R1, "Committee"));
        var loaded = (await Send(new GetEvaluationTemplateQuery(template.Id))).Response.Data!;
        Assert.True(loaded.IsVersionLocked);
        Assert.Empty(loaded.Assignments);
        Assert.Null(loaded.AssignmentHistory.Single(h => h.IsLegacyUncertain).EndedAt);
        Assert.NotNull(loaded.AssignmentHistory.Single(h => !h.IsLegacyUncertain).EndedAt);
    }

    [Fact]
    public async Task CannotDeleteAssignedTemplateEvenWhenRemovalIsConfirmed()
    {
        var template = await Create(CommitteeTemplate("Mẫu gỡ gán"));
        var kept = await Create(CommitteeTemplate("Mẫu giữ lại"));
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Committee", template.Id));
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb2, "Reviewer", template.Id));
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Supervisor", kept.Id));

        var result = await Send(new DeleteEvaluationTemplateCommand(template.Id, RemoveAssignments: true));

        Assert.Equal(EvaluationResultStatus.Conflict, result.Status);
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new GetEvaluationTemplateQuery(template.Id))).Status);
        Assert.Equal(3, (await Send(new GetEvaluationAssignmentsQuery(null))).Data!.Count);
    }

    [Fact]
    public async Task PreviouslyAssignedTemplateRetainsCriteriaAfterUnassignment()
    {
        var created = await Create(CommitteeTemplate());
        await Send(new AssignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Committee", created.Id));
        var input = CommitteeTemplate("Phiếu sửa");
        input.Criteria = [Criterion("Tiêu chí mới", 10, ("A", 10))];
        Assert.False((await Send(new UpdateEvaluationTemplateCommand(created.Id, input))).Response.Success);
        await Send(new UnassignEvaluationTemplateCommand(EvaluationTemplateWorkflowTests.Vb1, "Committee"));
        Assert.False((await Send(new UpdateEvaluationTemplateCommand(created.Id, input))).Response.Success);
        Assert.False((await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Draft"))).Response.Success);
        var loaded = (await Send(new GetEvaluationTemplateQuery(created.Id))).Response.Data!;
        Assert.Equal(created.Criteria.Select(c => c.Id), loaded.Criteria.Select(c => c.Id));
        Assert.Equal(EvaluationResultStatus.Ok, (await Send(new ChangeEvaluationTemplateStatusCommand(created.Id, "Closed"))).Status);
        Assert.Equal(EvaluationResultStatus.Conflict, (await Send(new DeleteEvaluationTemplateCommand(created.Id, true))).Status);
        Assert.True(loaded.IsVersionLocked);
        Assert.Empty(loaded.Assignments);
        var version = CommitteeTemplate("Phiếu phiên bản 2");
        version.SourceTemplateId = created.Id;
        version.Criteria = input.Criteria;
        var newVersion = await Create(version);
        Assert.Equal(created.Id, newVersion.SourceTemplateId);
        Assert.NotEqual(created.Id, newVersion.Id);
        Assert.False(newVersion.IsVersionLocked);
        Assert.Empty(newVersion.Assignments);
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var history = Assert.Single(await db.EvaluationTemplateAssignmentHistory.ToListAsync());
        Assert.Equal((created.Id, EvaluationTemplateWorkflowTests.Vb1, GradingRole.Committee), (history.TemplateId, history.RoundId, history.Role));
    }

    [Fact]
    public async Task CannotDeleteActiveOrClosedTemplateEvenIfNeverAssigned()
    {
        var active = await Create(CommitteeTemplate());
        Assert.Equal(EvaluationResultStatus.Conflict, (await Send(new DeleteEvaluationTemplateCommand(active.Id))).Status);
        await Send(new ChangeEvaluationTemplateStatusCommand(active.Id, "Closed"));
        Assert.Equal(EvaluationResultStatus.Conflict, (await Send(new DeleteEvaluationTemplateCommand(active.Id))).Status);
    }

    private const string EvaluationMapping_AssignedKeepValid = "Phiên bản mẫu đã được khóa. Hãy tạo phiên bản mới để chỉnh sửa.";

    [Fact]
    public async Task DraftMayHaveZeroScoresButActiveMayNot()
    {
        var input = CommitteeTemplate("Mẫu mới", "Draft");
        input.Criteria = [Criterion("Tiêu chí 1", 0, ("Hạng mục 1.1", 0))];
        Assert.Equal("Draft", (await Create(input)).Status);

        input.Name = "Mẫu mới 2";
        input.Status = "Active";
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(input)));
        Assert.Contains(ex.Errors, e => e.ErrorMessage.Contains("phải lớn hơn 0"));

        input.Name = "Mẫu âm";
        input.Status = "Draft";
        input.Criteria[0].MaxScore = -1;
        var negative = await Assert.ThrowsAsync<ValidationException>(() => Send(new CreateEvaluationTemplateCommand(input)));
        Assert.Contains(negative.Errors, e => e.ErrorMessage == "Điểm tiêu chí chung không được âm.");
    }

    [Fact]
    public async Task DraftCanBeActivatedByStatusChange()
    {
        var draft = await Create(CommitteeTemplate("Mẫu nháp hoàn chỉnh", "Draft"));

        var result = await Send(new ChangeEvaluationTemplateStatusCommand(draft.Id, "Active"));

        Assert.Equal(EvaluationResultStatus.Ok, result.Status);
        Assert.Equal("Active", result.Response.Data!.Status);
    }

    [Theory]
    [InlineData("r 1", "Committee", "Mã đợt không hợp lệ.")]
    [InlineData(EvaluationTemplateWorkflowTests.R1, "Chair", "Vai trò chấm phải là Supervisor, Reviewer hoặc Committee.")]
    [InlineData(EvaluationTemplateWorkflowTests.R1, "1", "Vai trò chấm phải là Supervisor, Reviewer hoặc Committee.")]
    public async Task RejectsInvalidAssignmentKeys(string roundId, string role, string message)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            Send(new AssignEvaluationTemplateCommand(roundId, role, Guid.NewGuid())));

        Assert.Contains(ex.Errors, e => e.ErrorMessage == message);
    }
}

public sealed class ThesisScoreTests
{
    [Theory]
    [InlineData(7.05, 8, 8.5, 8.5, 8.2)] // 49,05 / 6 = 8,175 → làm tròn nửa lên một chữ số
    [InlineData(10, 10, 10, 10, 10)]
    [InlineData(6, 7, 8, 9, 7.8)]
    public void CalculatesThesisScoreRoundingHalfAwayFromZero(double chair, double secretary, double supervisor, double reviewer, double expected) =>
        Assert.Equal((decimal)expected, ThesisScore.Calculate((decimal)chair, (decimal)secretary, (decimal)supervisor, (decimal)reviewer));

    [Fact]
    public void ConvertsTemplateScoreToScale10()
    {
        Assert.Equal(8.5m, ThesisScore.ToScale10(8.5m, 10));
        Assert.Equal(8.5m, ThesisScore.ToScale10(85, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThesisScore.ToScale10(5, 0));
    }
}
