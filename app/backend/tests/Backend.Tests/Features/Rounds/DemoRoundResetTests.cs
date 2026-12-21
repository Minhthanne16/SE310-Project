using Backend.Application.Common.Security;
using Backend.Application.Common.Storage;
using Backend.Domain.Entities;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Backend.Tests;

// Khởi động lại dự án: đợt demo về nguyên trạng, tài khoản và đợt khác còn nguyên.
// ExecuteDelete và khóa ngoại cần PostgreSQL thật; chỉ chạy khi đặt QLKLTN_TEST_POSTGRES.
public sealed class DemoRoundResetTests : IAsyncLifetime
{
    private string _database = string.Empty;
    private string _adminConnection = string.Empty;
    private readonly InMemoryDocumentStorage _storage = new();
    private ServiceProvider? _services;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(server)) return;

        _database = $"qlkltn_test_{Guid.NewGuid():N}"[..30];
        _adminConnection = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = _database }.ConnectionString;
        _services = new ServiceCollection().AddLogging()
            .AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(connection))
            .AddSingleton<IPasswordHasher, FakePasswordHasher>()
            .AddSingleton<IDocumentStorage>(_storage)
            .BuildServiceProvider();
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_services is null) return;
        await _services.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(_adminConnection);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    [PostgresFact]
    public async Task SeedingAgainWipesEverythingDoneInTheDemoRoundOnly()
    {
        await DemoRoundSeeder.SeedAsync(_services!);

        Guid demoId, otherId;
        await using (var scope = _services!.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.ThesisRounds.SingleAsync();
            demoId = demo.Id;
            var student = await db.Users.SingleAsync(u => u.UserCode == "23520001");
            var lecturer = await db.Users.SingleAsync(u => u.UserCode == "GV1001");
            var secretary = await db.Users.SingleAsync(u => u.UserCode == "GV1002");

            var other = new ThesisRound { Name = "Đợt thật", NormalizedName = "đợt thật", Program = "Văn bằng 1", PeriodLabel = "K" };
            otherId = other.Id;
            var otherTopic = new ThesisTopic { RoundId = other.Id, Number = 1, Title = "Giữ lại", Field = "CNPM", Description = "x", SupervisorId = lecturer.Id };
            db.AddRange(other, otherTopic);
            db.Add(new RoundParticipant { RoundId = other.Id, UserId = lecturer.Id, Kind = ParticipantKind.Lecturer });

            var topic = await db.ThesisTopics.SingleAsync(t => t.RoundId == demoId && t.Number == 1);
            var group = new ThesisGroup { RoundId = demoId, RepresentativeId = student.Id };
            group.Members.Add(new GroupMember { GroupId = group.Id, RoundId = demoId, StudentId = student.Id });
            db.Add(group);
            topic.GroupId = group.Id;
            var council = new DefenseCouncil { RoundId = demoId, Name = "HĐ", ChairId = lecturer.Id, SecretaryId = secretary.Id };
            var template = new EvaluationTemplate { Name = "Mẫu", NormalizedName = "MẪU", MaxScore = 10 };
            var file = new TopicSubmission { TopicId = topic.Id, Kind = SubmissionKind.Final, VersionNo = 1, ObjectKey = "demo.pdf", FileName = "a.pdf", SizeBytes = 1, SubmittedById = student.Id };
            var request = new RevisionRequest { TopicId = topic.Id, Kind = SubmissionKind.Final, RaisedOnSubmissionId = file.Id, CreatedById = lecturer.Id, Content = "Sửa" };
            var sheet = new ScoreSheet
            {
                TopicId = topic.Id, StudentId = student.Id, Role = ScoreRole.Chair, GraderId = lecturer.Id, EnteredById = secretary.Id,
                CouncilId = council.Id, TemplateId = template.Id, Total = 8, MaxScore = 10, Score = 8
            };
            db.AddRange(council, template, file, sheet);
            await db.SaveChangesAsync();
            db.AddRange(request, new ScoreSheetLog { SheetId = sheet.Id, ActorUserId = secretary.Id, Action = ScoreSheetActions.Created, NewScore = 8 },
                new EvaluationTemplateAssignment { RoundId = demoId.ToString(), Role = GradingRole.Supervisor, TemplateId = template.Id },
                new Notification { RecipientUserId = lecturer.Id, Text = "demo", Href = $"/de-tai/{topic.Id}" },
                new Notification { RecipientUserId = student.Id, Text = "demo", Href = "/" },
                new Notification { RecipientUserId = lecturer.Id, Text = "đợt thật", Href = $"/de-tai/{otherTopic.Id}" });
            await db.SaveChangesAsync();
            await _storage.SaveAsync("demo.pdf", [1], "application/pdf");
        }

        await DemoRoundSeeder.SeedAsync(_services!);

        await using (var scope = _services!.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.ThesisRounds.SingleAsync(r => r.Id != otherId);
            Assert.NotEqual(demoId, demo.Id);
            Assert.All(await db.ThesisTopics.Where(t => t.RoundId == demo.Id).ToListAsync(), t => Assert.Null(t.GroupId));
            Assert.Equal(0, await db.TopicSubmissions.CountAsync() + await db.ScoreSheets.CountAsync() + await db.ScoreSheetLogs.CountAsync() +
                await db.DefenseCouncils.CountAsync() + await db.ThesisGroups.CountAsync() + await db.EvaluationTemplateAssignments.CountAsync());
            Assert.Null(await _storage.ReadAsync("demo.pdf"));
            Assert.False(await db.Notifications.AnyAsync(n => n.Text == "demo"));

            Assert.Equal("Giữ lại", (await db.ThesisTopics.SingleAsync(t => t.RoundId == otherId)).Title);
            Assert.True(await db.Notifications.AnyAsync(n => n.Text == "đợt thật"));
            // Không tạo trùng tài khoản: 4 giảng viên và 10 sinh viên demo.
            Assert.Equal(14, await db.Users.CountAsync());
        }
    }
}
