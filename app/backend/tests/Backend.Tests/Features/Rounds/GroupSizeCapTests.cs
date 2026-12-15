using Backend.Application;
using Backend.Application.Common.Storage;
using Backend.Application.Councils;
using Backend.Application.Evaluations;
using Backend.Application.Reviewers;
using Backend.Application.Rounds;
using Backend.Application.Submissions;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests.Features.Rounds;

// B04 (PDR-084 mục 3): trần chung MVP là 2 sinh viên/nhóm (cấu hình 1–2, mặc định 2).
// Mọi đường ghi nhóm bị kẹp về min(round.MaxGroupSize, 2); cấu hình cũ > 2 vẫn đọc được;
// nhóm lịch sử > 2 thành viên giữ nguyên thành viên, bài nộp và phiếu điểm.
public sealed class GroupSizeCapTests : IDisposable
{
    private static readonly DateTimeOffset DuringSubmission = new(2026, 9, 2, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DuringRegistration = new(2026, 9, 10, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DuringMidterm = new(2026, 9, 23, 3, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly ManualTimeProvider _clock = new(DuringSubmission);
    private readonly InMemoryDocumentStorage _storage = new();

    public GroupSizeCapTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplicationServices();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IRoundRepository, RoundRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IOutlineRepository, OutlineRepository>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<IScoreSheetRepository, ScoreSheetRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        services.AddScoped<ICouncilRepository, CouncilRepository>();
        services.AddSingleton<IDocumentStorage>(_storage);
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
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task Db(Func<ApplicationDbContext, Task> action)
    {
        using var scope = _provider.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        using var scope = _provider.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private sealed record Person(Guid Id, string Code);

    private async Task<Person> SeedUser(UserRole role, string code)
    {
        using var scope = _provider.CreateScope();
        var id = await RoundWorkflowTests.SeedUser(
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            role,
            code,
            $"Người {code}",
            role == UserRole.Student ? "KTPM2023" : "CNPM");
        return new Person(id, code);
    }

    private static RoundMilestonesInputDto DatedMilestones()
    {
        var start = new DateOnly(2026, 9, 1);
        return new RoundMilestonesInputDto
        {
            Milestones = RoundRules.OrderedKeys.Select((key, i) => new RoundMilestoneInputDto
            {
                Key = RoundRules.KeyName(key),
                StartDate = start.AddDays(i * 7).ToString("yyyy-MM-dd"),
                EndDate = start.AddDays(i * 7 + 5).ToString("yyyy-MM-dd"),
                NotifyAudience = "Tất cả",
                AllowLate = ThesisRound.HasLateToggle(key) ? true : null,
                LateEndDate = ThesisRound.HasLateToggle(key) ? start.AddDays(i * 7 + 6).ToString("yyyy-MM-dd") : null
            }).ToList()
        };
    }

    private async Task<(Guid RoundId, Person Lecturer, Person[] Students, Guid[] Topics)> SetupPublishedRoundAsync(
        int configuredMaxGroupSize,
        int topicCount = 2)
    {
        _clock.Set(DuringSubmission);
        var s = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var lecturer = await SeedUser(UserRole.Lecturer, $"GV{s}");
        var students = new[]
        {
            await SeedUser(UserRole.Student, $"SV{s}1"),
            await SeedUser(UserRole.Student, $"SV{s}2"),
            await SeedUser(UserRole.Student, $"SV{s}3"),
            await SeedUser(UserRole.Student, $"SV{s}4")
        };
        var round = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = $"Đợt {s}",
            Program = "Văn bằng 1",
            PeriodLabel = "K1"
        }))).Response.Data!;
        await Send(new UpdateRoundMilestonesCommand(round.Id, DatedMilestones()));
        await Send(new AddParticipantsCommand(round.Id, "lecturers", [lecturer.Code]));
        await Send(new AddParticipantsCommand(round.Id, "students", students.Select(x => x.Code).ToList()));
        Assert.Equal(RoundResultStatus.Ok, (await Send(new OpenRoundCommand(round.Id))).Status);

        // Mô phỏng đợt cấu hình 1, 2 hoặc đợt lịch sử trong DB có MaxGroupSize = 3.
        await Db(async db =>
        {
            var stored = await db.ThesisRounds.SingleAsync(r => r.Id == round.Id);
            stored.MaxGroupSize = configuredMaxGroupSize;
            await db.SaveChangesAsync();
        });

        var topicIds = new List<Guid>();
        for (var i = 1; i <= topicCount; i++)
        {
            var created = await Send(new CreateTopicCommand(lecturer.Id, new TopicInputDto
            {
                RoundId = round.Id,
                Title = $"Đề tài {i}",
                Field = "CNPM",
                Description = "Mô tả"
            }));
            Assert.Equal(TopicResultStatus.Created, created.Status);
            topicIds.Add(created.Response.Data!.Id);
        }

        _clock.Set(DuringRegistration);
        Assert.Equal(RoundResultStatus.Ok, (await Send(new PublishRoundTopicsCommand(round.Id))).Status);
        return (round.Id, lecturer, students, topicIds.ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(10)]
    public async Task UpdateRound_RejectsMaxGroupSizeOutsideOneToTwo(int invalidSize)
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = $"Đợt sai cỡ nhóm {invalidSize}",
            Program = "Văn bằng 1",
            PeriodLabel = "K1"
        }));
        var roundId = created.Response.Data!.Id;

        var ex = await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            Send(new UpdateRoundCommand(roundId, new RoundInfoDto
            {
                Name = $"Đợt sai cỡ nhóm {invalidSize}",
                Program = "Văn bằng 1",
                PeriodLabel = "K1",
                MaxGroupSize = invalidSize,
                SaveGroupSizeAsProgramDefault = true
            })));

        Assert.Contains(ex.Errors, e => e.ErrorMessage == "Số sinh viên tối đa mỗi nhóm từ 1 đến 2.");
    }

    [Fact]
    public async Task UpdateRound_RejectsSavingLegacyMaxGroupSizeOverTwoAsProgramDefault()
    {
        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt cũ lưu mặc định",
            Program = "Văn bằng 2",
            PeriodLabel = "K1"
        }));
        var roundId = created.Response.Data!.Id;
        await Db(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == roundId)).MaxGroupSize = 3;
            await db.SaveChangesAsync();
        });

        var result = await Send(new UpdateRoundCommand(roundId, new RoundInfoDto
        {
            Name = "Đợt cũ lưu mặc định",
            Program = "Văn bằng 2",
            PeriodLabel = "K1",
            MaxGroupSize = null,
            SaveGroupSizeAsProgramDefault = true
        }));

        Assert.Equal(RoundResultStatus.Invalid, result.Status);
        Assert.Equal("Số sinh viên tối đa mỗi nhóm từ 1 đến 2.", result.Response.Message);
    }

    [Fact]
    public async Task LegacyProgramDefaultsOverTwo_AreClampedToTwoOnReadAndNewRoundCreation()
    {
        await Db(async db =>
        {
            db.ProgramRoundDefaults.Add(new ProgramRoundDefaults
            {
                Program = "Thạc sĩ",
                MaxGroupSize = 4
            });
            await db.SaveChangesAsync();
        });

        var defaults = await Send(new GetProgramDefaultsQuery("Thạc sĩ"));
        Assert.True(defaults.Success);
        Assert.Equal(2, defaults.Data!.MaxGroupSize);

        var created = await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt mới từ mặc định cũ",
            Program = "Thạc sĩ",
            PeriodLabel = "K2026"
        }));
        Assert.Equal(RoundResultStatus.Created, created.Status);
        Assert.Equal(2, created.Response.Data!.MaxGroupSize);
    }

    [Fact]
    public async Task CopyRound_ClampsLegacyMaxGroupSizeToTwoAndDoesNotCopyMilestoneDates()
    {
        var source = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt nguồn cũ",
            Program = "Văn bằng 1",
            PeriodLabel = "K1"
        }))).Response.Data!;
        await Send(new UpdateRoundCommand(source.Id, new RoundInfoDto
        {
            Name = "Đợt nguồn cũ",
            Program = "Văn bằng 1",
            PeriodLabel = "K1",
            LecturerLoadMin = 2,
            LecturerLoadMax = 5
        }));
        await Send(new UpdateRoundMilestonesCommand(source.Id, DatedMilestones()));
        await Db(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == source.Id)).MaxGroupSize = 4;
            await db.SaveChangesAsync();
        });

        // Đợt cũ vẫn đọc được bình thường.
        var readSource = await Send(new GetRoundQuery(source.Id));
        Assert.Equal(RoundResultStatus.Ok, readSource.Status);
        Assert.Equal(4, readSource.Response.Data!.MaxGroupSize);

        // Sao chép đợt: kẹp MaxGroupSize về 2, giữ cấu hình khác, không sao chép mốc thời gian.
        var copy = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt sao chép từ cũ",
            Program = "Văn bằng 1",
            PeriodLabel = "K2",
            CopyFromId = source.Id.ToString()
        }))).Response.Data!;

        Assert.Equal(2, copy.MaxGroupSize);
        Assert.Equal(2, copy.LecturerLoadMin);
        Assert.Equal(5, copy.LecturerLoadMax);
        Assert.All(copy.Milestones, m =>
        {
            Assert.Equal("", m.StartDate);
            Assert.Equal("", m.EndDate);
            Assert.Equal("", m.LateEndDate);
        });

        // Sao chép đợt cấu hình 1 thì giữ nguyên 1.
        var oneRound = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt 1 SV",
            Program = "Thạc sĩ",
            PeriodLabel = "K1"
        }))).Response.Data!;
        await Send(new UpdateRoundCommand(oneRound.Id, new RoundInfoDto
        {
            Name = "Đợt 1 SV",
            Program = "Thạc sĩ",
            PeriodLabel = "K1",
            MaxGroupSize = 1
        }));
        var copyOne = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = "Đợt sao chép 1 SV",
            Program = "Thạc sĩ",
            PeriodLabel = "K2",
            CopyFromId = oneRound.Id.ToString()
        }))).Response.Data!;
        Assert.Equal(1, copyOne.MaxGroupSize);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)] // đợt cũ trong DB có MaxGroupSize = 3 vẫn bị kẹp về 2
    public async Task RegisterAndProposal_AllowUpToTwoAndBlockThreeEvenOnLegacyRound(int dbMaxGroupSize)
    {
        var (roundId, lecturer, s, topics) = await SetupPublishedRoundAsync(dbMaxGroupSize, topicCount: 2);

        // Ghi danh 3 SV -> bị chặn.
        var regThree = await Send(new RegisterTopicCommand(s[0].Id, topics[0], [s[1].Code, s[2].Code]));
        Assert.Equal(TopicResultStatus.Invalid, regThree.Status);
        Assert.Contains("tối đa 2 sinh viên", regThree.Response.Message);

        // Đề xuất 3 SV -> bị chặn.
        var propThree = await Send(new CreateProposalCommand(s[0].Id, new ProposalInputDto
        {
            RoundId = roundId,
            SupervisorId = lecturer.Id,
            Title = "Đề xuất 3 người",
            Field = "CNPM",
            Description = "Mô tả",
            MemberCodes = [s[1].Code, s[2].Code]
        }));
        Assert.Equal(TopicResultStatus.Invalid, propThree.Status);
        Assert.Contains("tối đa 2 sinh viên", propThree.Response.Message);

        // Ghi danh 2 SV -> hợp lệ.
        var regTwo = await Send(new RegisterTopicCommand(s[0].Id, topics[0], [s[1].Code]));
        Assert.Equal(TopicResultStatus.Ok, regTwo.Status);
        Assert.Equal(2, regTwo.Response.Data!.Group!.Members.Count);

        // Đề xuất 2 SV cho nhóm khác -> hợp lệ.
        var propTwo = await Send(new CreateProposalCommand(s[2].Id, new ProposalInputDto
        {
            RoundId = roundId,
            SupervisorId = lecturer.Id,
            Title = "Đề xuất 2 người",
            Field = "CNPM",
            Description = "Mô tả",
            MemberCodes = [s[3].Code]
        }));
        Assert.Equal(TopicResultStatus.Created, propTwo.Status);
        Assert.Equal(2, propTwo.Response.Data!.Group.Count);
    }

    [Fact]
    public async Task ConfigOneStudent_AllowsSingleAndBlocksTwoOnRegisterProposalAndReservation()
    {
        var (roundId, lecturer, s, topics) = await SetupPublishedRoundAsync(1, topicCount: 2);

        var regTwo = await Send(new RegisterTopicCommand(s[0].Id, topics[0], [s[1].Code]));
        Assert.Equal(TopicResultStatus.Invalid, regTwo.Status);
        Assert.Contains("tối đa 1 sinh viên", regTwo.Response.Message);

        var regOne = await Send(new RegisterTopicCommand(s[0].Id, topics[0], []));
        Assert.Equal(TopicResultStatus.Ok, regOne.Status);

        var propTwo = await Send(new CreateProposalCommand(s[1].Id, new ProposalInputDto
        {
            RoundId = roundId,
            SupervisorId = lecturer.Id,
            Title = "Đề xuất 2 người ở đợt 1",
            Field = "CNPM",
            Description = "Mô tả",
            MemberCodes = [s[2].Code]
        }));
        Assert.Equal(TopicResultStatus.Invalid, propTwo.Status);
        Assert.Contains("tối đa 1 sinh viên", propTwo.Response.Message);

        var propOne = await Send(new CreateProposalCommand(s[1].Id, new ProposalInputDto
        {
            RoundId = roundId,
            SupervisorId = lecturer.Id,
            Title = "Đề xuất 1 người",
            Field = "CNPM",
            Description = "Mô tả",
            MemberCodes = []
        }));
        Assert.Equal(TopicResultStatus.Created, propOne.Status);
    }

    [Fact]
    public async Task Reservations_ClampLegacyMaxGroupSizeThreeToTwoOnInviteAndConfirm()
    {
        _clock.Set(DuringSubmission);
        var s = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var lecturer = await SeedUser(UserRole.Lecturer, $"GV{s}");
        var students = new[]
        {
            await SeedUser(UserRole.Student, $"SV{s}1"),
            await SeedUser(UserRole.Student, $"SV{s}2"),
            await SeedUser(UserRole.Student, $"SV{s}3")
        };
        var round = (await Send(new CreateRoundCommand(new RoundInputDto
        {
            Name = $"Đợt giữ chỗ cũ {s}",
            Program = "Văn bằng 1",
            PeriodLabel = "K1"
        }))).Response.Data!;
        await Send(new UpdateRoundMilestonesCommand(round.Id, DatedMilestones()));
        await Send(new AddParticipantsCommand(round.Id, "lecturers", [lecturer.Code]));
        await Send(new AddParticipantsCommand(round.Id, "students", students.Select(x => x.Code).ToList()));
        Assert.Equal(RoundResultStatus.Ok, (await Send(new OpenRoundCommand(round.Id))).Status);
        await Db(async db =>
        {
            (await db.ThesisRounds.SingleAsync(r => r.Id == round.Id)).MaxGroupSize = 3;
            await db.SaveChangesAsync();
        });

        // Mời 3 sinh viên giữ chỗ -> bị chặn do trần hiệu lực là 2.
        var inviteThree = await Send(new CreateTopicCommand(lecturer.Id, new TopicInputDto
        {
            RoundId = round.Id,
            Title = "Đề tài giữ chỗ 3",
            Field = "CNPM",
            Description = "Mô tả",
            ReservedStudentIds = [students[0].Id, students[1].Id, students[2].Id]
        }));
        Assert.Equal(TopicResultStatus.Invalid, inviteThree.Status);
        Assert.Contains("tối đa 2 sinh viên", inviteThree.Response.Message);

        // Tạo đề tài với 2 lời mời hợp lệ, sau đó chèn thêm lời mời chờ thứ 3 kiểu dữ liệu cũ trong DB.
        var created = await Send(new CreateTopicCommand(lecturer.Id, new TopicInputDto
        {
            RoundId = round.Id,
            Title = "Đề tài giữ chỗ cũ",
            Field = "CNPM",
            Description = "Mô tả",
            ReservedStudentIds = [students[0].Id, students[1].Id]
        }));
        Assert.Equal(TopicResultStatus.Created, created.Status);
        var topicId = created.Response.Data!.Id;

        var legacyThirdReservationId = Guid.NewGuid();
        await Db(async db =>
        {
            db.TopicReservations.Add(new TopicReservation
            {
                Id = legacyThirdReservationId,
                TopicId = topicId,
                RoundId = round.Id,
                StudentId = students[2].Id,
                CreatedById = lecturer.Id,
                Status = ReservationStatus.Pending,
                CreatedAt = DuringSubmission.UtcDateTime
            });
            await db.SaveChangesAsync();
        });

        _clock.Set(DuringRegistration);
        Assert.Equal(RoundResultStatus.Ok, (await Send(new PublishRoundTopicsCommand(round.Id))).Status);

        var resIds = await Read(db => db.TopicReservations
            .Where(r => r.TopicId == topicId)
            .ToDictionaryAsync(r => r.StudentId, r => r.Id));

        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(students[0].Id, resIds[students[0].Id]))).Status);
        Assert.Equal(TopicResultStatus.Ok, (await Send(new ConfirmReservationCommand(students[1].Id, resIds[students[1].Id]))).Status);

        // Xác nhận người thứ 3 ở đợt cũ cấu hình 3 -> bị chặn vì nhóm đã đạt trần 2.
        var thirdConfirm = await Send(new ConfirmReservationCommand(students[2].Id, legacyThirdReservationId));
        Assert.Equal(TopicResultStatus.Conflict, thirdConfirm.Status);
        Assert.Equal("Nhóm của đề tài đã đủ sinh viên.", thirdConfirm.Response.Message);
    }

    [Fact]
    public async Task HistoricalThreeMemberGroup_PreservesMembersSubmissionsAndGrading()
    {
        ScoreWorld w = null!;
        Guid student3Id = Guid.Empty;
        await Db(async db =>
        {
            w = await ScoreSeed.SeedAsync(db, finalReport: true, council: true, assignTemplates: true);
            var round = await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId);
            round.MaxGroupSize = 3;
            round.TopicsPublishedAt = DateTime.UtcNow;
            student3Id = await RoundWorkflowTests.SeedUser(db, UserRole.Student, "SVHIST3", "Sinh viên 3", "KTPM2022");
            db.RoundParticipants.Add(new RoundParticipant
            {
                RoundId = w.RoundId,
                UserId = student3Id,
                Kind = ParticipantKind.Student
            });
            var topic = await db.ThesisTopics.SingleAsync(t => t.Id == w.TopicId);
            db.GroupMembers.Add(new GroupMember
            {
                GroupId = topic.GroupId!.Value,
                RoundId = w.RoundId,
                StudentId = student3Id,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        // 1. Đợt cũ MaxGroupSize = 3 và đề tài có nhóm 3 người vẫn đọc được đầy đủ.
        var roundDto = await Send(new GetRoundQuery(w.RoundId));
        Assert.Equal(RoundResultStatus.Ok, roundDto.Status);
        Assert.Equal(3, roundDto.Response.Data!.MaxGroupSize);

        var detail = await Send(new GetTopicQuery(w.TopicId, student3Id, ViewerRole.Student));
        Assert.Equal(TopicResultStatus.Ok, detail.Status);
        Assert.Equal(3, detail.Response.Data!.Group.Count);
        Assert.Contains(detail.Response.Data.Group, m => m.Id == student3Id);

        // 2. Thành viên thứ 3 vẫn đọc và nộp báo cáo được cho nhóm lịch sử.
        _clock.Set(DuringMidterm);
        await Db(async db =>
        {
            var midterm = await db.RoundMilestones.SingleOrDefaultAsync(m => m.RoundId == w.RoundId && m.Key == MilestoneKey.Midterm);
            if (midterm is null)
            {
                db.RoundMilestones.Add(new RoundMilestone
                {
                    RoundId = w.RoundId,
                    Key = MilestoneKey.Midterm,
                    StartDate = new DateOnly(2026, 9, 20),
                    EndDate = new DateOnly(2026, 9, 30),
                    AllowLate = false
                });
            }
            else
            {
                midterm.StartDate = new DateOnly(2026, 9, 20);
                midterm.EndDate = new DateOnly(2026, 9, 30);
            }
            await db.SaveChangesAsync();
        });
        var submitted = await Send(new SubmitReportCommand(
            student3Id,
            ViewerRole.Student,
            w.TopicId,
            "midterm",
            "bao-cao-nhom-3.pdf",
            SubmissionWorkflowTests.Pdf("hist-3"),
            "Bản nộp của thành viên 3"));
        Assert.Equal(TopicResultStatus.Created, submitted.Status);

        var listed = await Send(new ListSubmissionsQuery(student3Id, ViewerRole.Student, w.TopicId));
        Assert.Equal(TopicResultStatus.Ok, listed.Status);
        Assert.Contains(listed.Response.Data!.Kinds.Single(k => k.Kind == "midterm").Versions,
            v => v.FileName == "bao-cao-nhom-3.pdf");

        // 3. Chấm điểm cho cả 3 sinh viên trong nhóm lịch sử vẫn hoạt động bình thường.
        _clock.Set(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));
        var supervisorTemplate = w.Templates[GradingRole.Supervisor];
        foreach (var (studentId, score) in new[] { (w.S1, 8.5m), (w.S2, 7.5m), (student3Id, 9.0m) })
        {
            var saved = await Send(new SaveScoreSheetCommand(
                w.A,
                w.TopicId,
                studentId,
                ScoreRole.Supervisor.ToString(),
                new ScoreSheetInputDto { Items = ScoreSeed.ItemsFor(supervisorTemplate, score) }));
            Assert.Equal(TopicResultStatus.Ok, saved.Status);
        }

        var board = (await Send(new GetScoreBoardQuery(w.A, UserRole.Lecturer, w.TopicId))).Response.Data!;
        Assert.Equal(3, board.Students.Count);
        Assert.Equal(8.5m, board.Entries.Single(e => e.StudentId == w.S1 && e.Role == ScoreRole.Supervisor.ToString()).Sheet!.Score);
        Assert.Equal(7.5m, board.Entries.Single(e => e.StudentId == w.S2 && e.Role == ScoreRole.Supervisor.ToString()).Sheet!.Score);
        Assert.Equal(9.0m, board.Entries.Single(e => e.StudentId == student3Id && e.Role == ScoreRole.Supervisor.ToString()).Sheet!.Score);
    }
}
