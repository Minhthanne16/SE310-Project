using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Backend.Application;
using Backend.Application.Common.Export;
using Backend.Application.Common.Storage;
using Backend.Application.Rounds;
using Backend.Application.Scores;
using Backend.Application.Statistics;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Backend.Infrastructure.Repositories.Councils;
using Backend.Infrastructure.Repositories.Evaluations;
using Backend.Infrastructure.Repositories.Notifications;
using Backend.Infrastructure.Repositories.Rounds;
using Backend.Infrastructure.Repositories.Submissions;
using Backend.Infrastructure.Repositories.Topics;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Backend.Tests;

// PDR-079 (P6a): Xuất hồ sơ đợt. Handler thật trên EF Core SQLite; quyền và mã HTTP ở TopicApiTests.RoundDossierExportOverHttp.
public sealed class RoundExportTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _provider;
    private readonly InMemoryAvatarStorage _storage = new();
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

    public RoundExportTests()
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
        services.AddScoped<IReviewerRepository, ReviewerRepository>();
        services.AddScoped<ICouncilRepository, CouncilRepository>();
        services.AddScoped<IEvaluationTemplateRepository, EvaluationTemplateRepository>();
        services.AddScoped<IScoreRepository, ScoreRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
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

    private async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = _provider.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<RoundExportResult> Export(ScoreWorkflowTests.World w, params string[] sections)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ExportRoundQuery(w.RoundId, w.Staff, sections));
    }

    private Task<int> SetStatus(Guid topicId, TopicStatus status) => Read(async db =>
    {
        (await db.ThesisTopics.SingleAsync(t => t.Id == topicId)).Status = status;
        return await db.SaveChangesAsync();
    });

    // Bốn phiếu thang 10 cho một sinh viên.
    private Task<int> Grade(ScoreWorkflowTests.World w, ScoreWorkflowTests.TopicInfo t, int student, decimal hd, decimal pb, decimal ct, decimal tk) =>
        Read(db =>
        {
            foreach (var (role, score) in new[] { (ScoreRole.Supervisor, hd), (ScoreRole.Reviewer, pb), (ScoreRole.Chair, ct), (ScoreRole.Secretary, tk) })
                db.ScoreSheets.Add(new ScoreSheet
                {
                    TopicId = t.Id, StudentId = t.Students[student], Role = role, GraderId = w.A, EnteredById = w.A,
                    TemplateId = w.TemplateId, Total = score, MaxScore = 10, Score = score,
                    CouncilId = role is ScoreRole.Chair or ScoreRole.Secretary ? w.CouncilId : null
                });
            return db.SaveChangesAsync();
        });

    // Bản khóa luận đã chốt (và một bản cũ chưa chốt) có tệp trong storage.
    private async Task<string> FinalThesis(ScoreWorkflowTests.TopicInfo t, string fileName, bool stored = true)
    {
        var old = await Read(db => ScoreWorkflowTests.AddSubmission(db, t.Id, SubmissionKind.Thesis, t.Students[0]));
        var final = await Read(db => ScoreWorkflowTests.AddSubmission(db, t.Id, SubmissionKind.Thesis, t.Students[0]));
        var key = await Read(async db =>
        {
            var row = await db.TopicSubmissions.SingleAsync(s => s.Id == final);
            row.FileName = fileName;
            (await db.ThesisTopics.SingleAsync(x => x.Id == t.Id)).FinalThesisSubmissionId = final;
            await db.SaveChangesAsync();
            var oldKey = (await db.TopicSubmissions.SingleAsync(s => s.Id == old)).ObjectKey;
            await _storage.SaveAsync(oldKey, "ban cu"u8.ToArray(), "application/pdf");
            return row.ObjectKey;
        });
        if (stored) await _storage.SaveAsync(key, System.Text.Encoding.UTF8.GetBytes($"%PDF {fileName}"), "application/pdf");
        return key;
    }

    // Đọc các sheet của tệp xlsx: tên sheet → các dòng (chuỗi từng ô).
    private static Dictionary<string, List<List<string>>> Sheets(Stream xlsx)
    {
        using var zip = new ZipArchive(xlsx, ZipArchiveMode.Read, leaveOpen: true);
        XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XDocument Load(string path)
        {
            using var s = zip.GetEntry(path)!.Open();
            return XDocument.Load(s);
        }
        var workbook = Load("xl/workbook.xml");
        return workbook.Descendants(main + "sheet").Select((sheet, i) => (
                Name: sheet.Attribute("name")!.Value,
                Rows: Load($"xl/worksheets/sheet{i + 1}.xml").Descendants(main + "row")
                    .Select(r => r.Elements(main + "c").Select(c => c.Descendants(main + "t").Single().Value).ToList()).ToList()))
            .ToDictionary(x => x.Name, x => x.Rows);
    }

    private static List<string> Column(List<List<string>> rows, string header) =>
        rows.Skip(1).Select(r => r[rows[0].IndexOf(header)]).ToList();

    [Fact]
    public async Task FullyConfirmedRoundExportsTheFourSheetsAndOnlyTheFinalThesisOfEachTopic()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t1 = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 2, finalReport: false));
        var t2 = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        var noGroup = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await SetStatus(t1.Id, TopicStatus.Confirmed);
        await SetStatus(t2.Id, TopicStatus.Completed);
        // Đề tài Không có nhóm không chặn xuất (OQ-042(a): tạm).
        await SetStatus(noGroup.Id, TopicStatus.NoGroup);
        await Grade(w, t1, 0, 8, 8, 8, 8);
        await Grade(w, t1, 1, 7.5m, 7, 8, 8);
        await Grade(w, t2, 0, 9, 9, 9, 9);
        await FinalThesis(t1, "Khoa luan nhom 1.pdf");
        await FinalThesis(t2, "../../evil.pdf");
        // Đề tài đã chốt nhưng tệp không còn trong storage: ghi vào danh sách riêng.
        await Read(async db =>
        {
            var topic = await db.ThesisTopics.SingleAsync(t => t.Id == noGroup.Id);
            topic.Title = "=HYPERLINK(\"http://x\")";
            // Đính chính lịch sau phiếu (PDR-018) đi cùng lịch gốc trong hồ sơ đợt.
            db.DefenseCouncilLogs.Add(new DefenseCouncilLog
            {
                CouncilId = (await db.DefenseCouncils.SingleAsync(c => c.RoundId == w.RoundId)).Id,
                Action = DefenseCouncilActions.Correction, Detail = "Bảo vệ ở phòng B9", Reason = "Mất điện", CreatedAt = DateTime.UtcNow
            });
            return await db.SaveChangesAsync();
        });

        var result = await Export(w, ExportSections.All);

        Assert.Equal(RoundExportStatus.Ok, result.Status);
        Assert.Equal(ExportRoundHandler.ZipType, result.ContentType);
        Assert.Matches(new Regex("^ho-so-dot-dot-[0-9a-f]+\\.zip$"), result.FileName);
        await using var content = result.Content!;
        using var zip = new ZipArchive(content, ZipArchiveMode.Read);
        var names = zip.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.Equal(["ho-so-dot.xlsx", "tep/DT-001/Khoa luan nhom 1.pdf", "tep/DT-002/evil.pdf"], names);
        using (var pdf = new StreamReader(zip.GetEntry("tep/DT-001/Khoa luan nhom 1.pdf")!.Open()))
            Assert.Equal("%PDF Khoa luan nhom 1.pdf", await pdf.ReadToEndAsync());

        using var xlsx = new MemoryStream();
        await using (var entry = zip.GetEntry("ho-so-dot.xlsx")!.Open()) await entry.CopyToAsync(xlsx);
        xlsx.Position = 0;
        var sheets = Sheets(xlsx);
        Assert.Equal(["Đề tài", "Điểm chi tiết", "Hội đồng", "Giảng viên"], sheets.Keys);

        var topics = sheets["Đề tài"];
        Assert.Equal(["Mã đề tài", "Tên đề tài", "Mã SV1", "Họ tên SV1", "Điểm KL SV1", "Xếp loại SV1",
            "Mã SV2", "Họ tên SV2", "Điểm KL SV2", "Xếp loại SV2",
            "GV hướng dẫn", "GV phản biện", "Hội đồng", "Trạng thái", "Tệp bản cuối"], topics[0]);
        Assert.Equal(["8.00", "9.00", string.Empty], Column(topics, "Điểm KL SV1"));
        Assert.Equal(["Khoa luan nhom 1.pdf", "../../evil.pdf", string.Empty], Column(topics, "Tệp bản cuối"));
        // Chặn công thức ở ô chuỗi.
        Assert.Equal("'=HYPERLINK(\"http://x\")", Column(topics, "Tên đề tài")[2]);

        var scores = sheets["Điểm chi tiết"];
        Assert.Equal(["Mã đề tài", "MSSV", "Họ tên", "CBHD", "CBPB", "CTHĐ", "TKHĐ", "Điểm KL", "Xếp loại", "Đã công bố"], scores[0]);
        Assert.Equal(3, scores.Count - 1);
        Assert.Equal(["8", "7.5", "9"], Column(scores, "CBHD"));
        // (CT 8 + TK 8 + 2 × HD 7.5 + 2 × PB 7) / 6 = 7.50
        Assert.Equal(["8.00", "7.50", "9.00"], Column(scores, "Điểm KL"));

        var councils = sheets["Hội đồng"];
        Assert.Equal(["HĐ 1", "GV Chủ tịch", "GV Thư ký", "25/11/2026"], councils[1].Take(4));
        Assert.Equal("3", Column(councils, "Số đề tài")[0]);
        Assert.Equal("DT-001, DT-002, DT-003", Column(councils, "Mã đề tài")[0]);
        Assert.Equal("Bảo vệ ở phòng B9 (Lý do: Mất điện)", Column(councils, "Đính chính")[0]);

        var lecturers = sheets["Giảng viên"];
        var supervisor = lecturers.Single(r => r[1] == "GV Hướng dẫn");
        Assert.Equal("2", supervisor[lecturers[0].IndexOf("Số đề tài hướng dẫn")]);
        var chair = lecturers.Single(r => r[1] == "GV Chủ tịch");
        Assert.Equal("HĐ 1 (Chủ tịch)", chair[lecturers[0].IndexOf("Hội đồng tham gia")]);

        // Ghi nhật ký đợt, không ghi nội dung.
        var audit = await Read(db => db.RoundAuditEntries.SingleAsync(a => a.RoundId == w.RoundId && a.Action == "DossierExported"));
        Assert.Equal(w.Staff, audit.ActorUserId);
        Assert.Equal("topics,scores,councils,lecturers,files", audit.Details);
    }

    [Fact]
    public async Task UnconfirmedTopicsBlockScoresAndFilesButNotTheOtherSheets()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var confirmed = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        var grading = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        var ineligible = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await SetStatus(confirmed.Id, TopicStatus.Confirmed);
        await SetStatus(grading.Id, TopicStatus.Deviation);
        await SetStatus(ineligible.Id, TopicStatus.Ineligible);

        foreach (var sections in new[] { new[] { ExportSections.Scores }, [ExportSections.Files], [ExportSections.Topics, ExportSections.Scores] })
        {
            var blocked = await Export(w, sections);
            Assert.Equal(RoundExportStatus.Blocked, blocked.Status);
            Assert.Equal(1, blocked.Blocked!.UnconfirmedCount);
            var only = Assert.Single(blocked.Blocked.Topics);
            Assert.Equal(grading.Id, only.Id);
            Assert.Equal("DT-002", only.Code);
            Assert.Equal("Có lệch điểm", only.Status);
            Assert.Contains("Còn 1 đề tài chưa xác nhận", blocked.Message);
        }

        // Sheet Đề tài không điểm vẫn xuất, bỏ hẳn cột Điểm KL/Xếp loại; chỉ sheet → .xlsx.
        var ok = await Export(w, ExportSections.Topics, ExportSections.Councils);
        Assert.Equal(RoundExportStatus.Ok, ok.Status);
        Assert.Equal(ExportRoundHandler.XlsxType, ok.ContentType);
        Assert.EndsWith(".xlsx", ok.FileName);
        await using var content = ok.Content!;
        var sheets = Sheets(content);
        Assert.Equal(["Đề tài", "Hội đồng"], sheets.Keys);
        Assert.DoesNotContain(sheets["Đề tài"][0], h => h.StartsWith("Điểm KL") || h.StartsWith("Xếp loại"));
    }

    [Fact]
    public async Task MissingFinalFilesAreListedInsteadOfFailingTheWholeArchive()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await SetStatus(t.Id, TopicStatus.Completed);
        await FinalThesis(t, "mat.pdf", stored: false);

        var result = await Export(w, ExportSections.Files);

        Assert.Equal(RoundExportStatus.Ok, result.Status);
        await using var content = result.Content!;
        using var zip = new ZipArchive(content, ZipArchiveMode.Read);
        Assert.Equal([ExportRoundHandler.UnreadableList], zip.Entries.Select(e => e.FullName));
        using var reader = new StreamReader(zip.Entries[0].Open());
        Assert.Contains("DT-001\tmat.pdf", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task UnconfirmingAfterAnExportBlocksAgainAndLongListsAreCapped()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var first = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await SetStatus(first.Id, TopicStatus.Confirmed);
        var ok = await Export(w, ExportSections.Scores);
        Assert.Equal(RoundExportStatus.Ok, ok.Status);
        await ok.Content!.DisposeAsync();

        // Hủy xác nhận, thêm đủ đề tài để danh sách vượt giới hạn.
        await SetStatus(first.Id, TopicStatus.Graded);
        await Read(async db =>
        {
            var seed = await db.ThesisTopics.AsNoTracking().SingleAsync(t => t.Id == first.Id);
            for (var i = 1; i <= ExportRules.MaxListed; i++)
                db.ThesisTopics.Add(new ThesisTopic
                {
                    RoundId = seed.RoundId, Number = 100 + i, Title = $"Đề tài {i}", Field = "x", Description = "x",
                    SupervisorId = seed.SupervisorId, Source = seed.Source, Status = TopicStatus.Graded
                });
            return await db.SaveChangesAsync();
        });
        var blocked = await Export(w, ExportSections.Scores);

        Assert.Equal(RoundExportStatus.Blocked, blocked.Status);
        Assert.Equal(ExportRules.MaxListed + 1, blocked.Blocked!.UnconfirmedCount);
        Assert.Equal(ExportRules.MaxListed, blocked.Blocked.Topics.Count);
    }

    private async Task<(ScoreWorkflowTests.World World, List<string> Keys)> CompletedWithFinals(int count)
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var keys = new List<string>();
        for (var i = 1; i <= count; i++)
        {
            var t = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
            await SetStatus(t.Id, TopicStatus.Completed);
            keys.Add(await FinalThesis(t, $"kl{i}.pdf"));
        }
        return (w, keys);
    }

    // QA-15: một tệp ném lỗi đọc thì gói vẫn có tệp tốt và ghi tên tệp lỗi.
    [Fact]
    public async Task OneUnreadableFileDoesNotFailTheArchive()
    {
        var (w, keys) = await CompletedWithFinals(2);
        _storage.BrokenKeys.Add(keys[0]);

        var result = await Export(w, ExportSections.Files);

        Assert.Equal(RoundExportStatus.Ok, result.Status);
        await using var content = result.Content!;
        using var zip = new ZipArchive(content, ZipArchiveMode.Read);
        Assert.Equal(["tep/DT-002/kl2.pdf", ExportRoundHandler.UnreadableList], zip.Entries.Select(e => e.FullName));
        using var reader = new StreamReader(zip.GetEntry(ExportRoundHandler.UnreadableList)!.Open());
        var text = await reader.ReadToEndAsync();
        Assert.Contains("DT-001	kl1.pdf", text);
        Assert.DoesNotContain("Read failed", text);
    }

    // Storage hỏng toàn bộ (kể cả giữa chừng) không được trình bày như thiếu vài tệp.
    [Theory]
    [InlineData(2, 0)]
    [InlineData(5, 1)]
    public async Task StorageOutageFailsTheExport(int files, int readableFirst)
    {
        var (w, keys) = await CompletedWithFinals(files);
        foreach (var key in keys.Skip(readableFirst)) _storage.BrokenKeys.Add(key);

        await Assert.ThrowsAsync<StorageUnavailableException>(() => Export(w, ExportSections.Files));
        Assert.Equal(0, await Read(db => db.RoundAuditEntries.CountAsync(a => a.Action == "DossierExported")));
    }

    // QA-15: yêu cầu bị hủy giữa chừng không được trả gói thiếu như thể đã xong, và không ghi nhật ký đã xuất.
    [Fact]
    public async Task CancellingDuringPackagingIsNotReportedAsSuccess()
    {
        var (w, _) = await CompletedWithFinals(2);
        using var cancel = new CancellationTokenSource();
        var reads = 0;
        _storage.BeforeRead = () => { if (++reads == 2) cancel.Cancel(); };
        using var scope = _provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sender.Send(new ExportRoundQuery(w.RoundId, w.Staff, [ExportSections.Files]), cancel.Token));

        Assert.Equal(0, await Read(db => db.RoundAuditEntries.CountAsync(a => a.Action == "DossierExported")));
    }

    // Tên tệp do người dùng đặt không được thoát khỏi thư mục của đề tài trong ZIP; nội dung giữ nguyên byte.
    [Theory]
    [InlineData("../../../evil.pdf")]
    [InlineData("..\\..\\evil.pdf")]
    [InlineData("/etc/evil.pdf")]
    [InlineData("C:\\Windows\\evil.pdf")]
    public async Task FileNamesCannotEscapeTheTopicFolder(string fileName)
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        var t = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        await SetStatus(t.Id, TopicStatus.Completed);
        await FinalThesis(t, fileName);

        var result = await Export(w, ExportSections.Files);

        await using var content = result.Content!;
        using var zip = new ZipArchive(content, ZipArchiveMode.Read);
        var entry = Assert.Single(zip.Entries);
        Assert.Equal("tep/DT-001/evil.pdf", entry.FullName);
        using var bytes = new MemoryStream();
        await using (var stream = entry.Open()) await stream.CopyToAsync(bytes);
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes($"%PDF {fileName}"), bytes.ToArray());
    }

    // C10: cùng SV có cùng bốn điểm, Điểm KL và xếp loại theo cận của đợt ở kết quả, thống kê và Excel; nhóm 1/2/3 người.
    [Fact]
    public async Task ResultsStatisticsAndExcelAgreeRowByRow()
    {
        var w = await Read(ScoreWorkflowTests.SeedWorld);
        await Read(async db =>
        {
            var config = (await db.ThesisRounds.SingleAsync(r => r.Id == w.RoundId)).GradingConfig;
            (config.ExcellentMin, config.GoodMin, config.FairMin, config.AverageMin) = (9.5m, 8.5m, 7.5m, 6m);
            return await db.SaveChangesAsync();
        });
        var solo = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 1, finalReport: false));
        var pair = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 2, finalReport: false));
        var trio = await Read(db => ScoreWorkflowTests.SeedTopic(db, w, 3, finalReport: false));
        await Grade(w, solo, 0, 9, 9, 9, 9);          // 9.00: Giỏi theo cận đợt, Xuất sắc theo cận mặc định
        await Grade(w, pair, 0, 7, 7, 7, 7);          // 7.00: Trung bình
        await Grade(w, pair, 1, 9.5m, 9.5m, 9.5m, 9.5m);
        await Grade(w, trio, 0, 5.99m, 5.99m, 5.99m, 5.99m);
        await Grade(w, trio, 1, 6, 6, 6, 6);
        await Grade(w, trio, 2, 7.5m, 7.5m, 7.5m, 7.5m);
        await SetStatus(solo.Id, TopicStatus.Confirmed);
        await SetStatus(pair.Id, TopicStatus.Completed);
        await SetStatus(trio.Id, TopicStatus.Graded);

        // Thống kê chỉ lấy đề tài đã xác nhận; xuất điểm thì chờ xác nhận hết (PDR-079).
        var partial = await Statistics(w);
        Assert.Equal(3, partial.Grades.Count);
        Assert.Equal(3, partial.GradeDistribution.Buckets.Sum(b => b.Count));
        Assert.Equal(RoundExportStatus.Blocked, (await Export(w, ExportSections.Scores)).Status);

        await SetStatus(trio.Id, TopicStatus.Confirmed);
        var stats = await Statistics(w);
        var result = await Export(w, ExportSections.Topics, ExportSections.Scores);
        await using var content = result.Content!;
        var sheets = Sheets(content);

        Assert.Equal(6, stats.Grades.Count);
        // Thứ tự thành viên trong nhóm theo mã SV sinh ngẫu nhiên, nên đối chiếu theo từng sinh viên.
        Assert.Equal(["Giỏi", "Trung bình", "Xuất sắc", "Không đạt", "Trung bình", "Khá"],
            solo.Students.Concat(pair.Students).Concat(trio.Students).Select(id => stats.Grades.Single(g => g.StudentId == id).Grade));
        Assert.Equal(6, stats.GradeDistribution.Buckets.Sum(b => b.Count));
        Assert.Equal((5.99m, 9.5m, 7.50m), (stats.GradeDistribution.Lowest!.Value, stats.GradeDistribution.Highest!.Value,
            stats.GradeDistribution.Average!.Value));

        var scores = sheets["Điểm chi tiết"];
        Assert.Equal(stats.Grades.Count, scores.Count - 1);
        foreach (var topic in new[] { solo, pair, trio })
        {
            using var scope = _provider.CreateScope();
            var shown = (await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new GetTopicResultQuery(topic.Id, w.Staff, ViewerRole.AcademicAffairs))).Response.Data!;
            foreach (var student in shown.Students)
            {
                var statRow = stats.Grades.Single(g => g.StudentId == student.StudentId);
                var excelRow = scores.Skip(1).Single(r => r[scores[0].IndexOf("MSSV")] == statRow.StudentCode);
                Assert.Equal((student.Total, student.Grade), (statRow.Total, statRow.Grade));
                Assert.Equal(ResultRules.FormatTotal(student.Total!.Value), excelRow[scores[0].IndexOf("Điểm KL")]);
                Assert.Equal(student.Grade, excelRow[scores[0].IndexOf("Xếp loại")]);
                Assert.Equal(
                    [ResultRules.Format(statRow.SupervisorScore!.Value), ResultRules.Format(statRow.ReviewerScore!.Value),
                        ResultRules.Format(statRow.Chair!.Value), ResultRules.Format(statRow.Secretary!.Value)],
                    new[] { "CBHD", "CBPB", "CTHĐ", "TKHĐ" }.Select(h => excelRow[scores[0].IndexOf(h)]));
            }
        }
        var topics = sheets["Đề tài"];
        Assert.Contains("Xếp loại SV3", topics[0]);
        // Mỗi dòng đề tài ghi đúng Điểm KL của từng thành viên, ở đúng cột mang mã của người đó.
        foreach (var row in topics.Skip(1))
            foreach (var grade in stats.Grades.Where(g => g.TopicCode == row[0]))
            {
                var at = row.IndexOf(grade.StudentCode);
                Assert.Equal(ResultRules.FormatTotal(grade.Total!.Value), row[at + 2]);
                Assert.Equal(grade.Grade, row[at + 3]);
            }

        // Hủy xác nhận (về Đã cho điểm) thì đề tài rời thống kê tới khi xác nhận lại.
        await SetStatus(trio.Id, TopicStatus.Graded);
        Assert.Equal(3, (await Statistics(w)).Grades.Count);
    }

    private async Task<RoundStatisticsDto> Statistics(ScoreWorkflowTests.World w)
    {
        using var scope = _provider.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetRoundStatisticsQuery(w.RoundId))).Response.Data!;
    }

    [Theory]
    [InlineData("=SUM(1)", "'=SUM(1)")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@x", "'@x")]
    [InlineData("\t=1", "'\t=1")]
    [InlineData(" =1", "' =1")]
    [InlineData("\n@a", "'\n@a")]
    [InlineData("Nguyễn Văn An", "Nguyễn Văn An")]
    [InlineData("7.13", "7.13")]
    [InlineData("", "")]
    public void ExcelCellNeutralisesFormulas(string input, string expected) => Assert.Equal(expected, ExcelCell.Safe(input));

    [Theory]
    [InlineData("Đợt HK1 2026–2027 · Văn bằng 1", "dot-hk1-2026-2027-van-bang-1")]
    [InlineData("!!!", "dot")]
    public void SlugMatchesTheFrontendSlugify(string name, string expected) => Assert.Equal(expected, ExportNames.Slug(name));

    [Fact]
    public void SafeFileNamesDropPathsAndNumberDuplicates()
    {
        var taken = new HashSet<string>();
        Assert.Equal("evil.pdf", ExportNames.SafeFileName("../../evil.pdf", taken));
        Assert.Equal("evil (2).pdf", ExportNames.SafeFileName("C:\\x\\evil.pdf", taken));
        Assert.Equal("tep.pdf", ExportNames.SafeFileName("..", taken));
        Assert.Equal("ab.pdf", ExportNames.SafeFileName("a\u0001b.pdf", taken));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("topics,topics", false)]
    [InlineData("topics,pdf", false)]
    [InlineData("Topics, files", true)]
    public void SectionsMustBeKnownAndDistinct(string? raw, bool valid) => Assert.Equal(valid, ExportRules.ParseSections(raw) is not null);
}
