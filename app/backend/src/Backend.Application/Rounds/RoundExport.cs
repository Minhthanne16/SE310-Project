using System.IO.Compression;
using System.Text;
using Backend.Application.Common.Export;
using Backend.Application.Common.Storage;
using Backend.Application.Councils;
using Backend.Application.Scores;
using Backend.Application.Statistics;
using Backend.Application.Topics;
using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Rounds;

// Xuất hồ sơ đợt (PDR-079 mục 4, quyết định 2026-12-06 14:41): một Excel bốn sheet và thư mục PDF
// bản khóa luận cuối. Điểm và PDF chỉ xuất khi đợt đã xác nhận hết đề tài.
public static class ExportSections
{
    public const string Topics = "topics";
    public const string Scores = "scores";
    public const string Councils = "councils";
    public const string Lecturers = "lecturers";
    public const string Files = "files";
    public static readonly string[] All = [Topics, Scores, Councils, Lecturers, Files];
    // Mục cần đợt đã xác nhận hết.
    public static readonly string[] NeedConfirmed = [Scores, Files];
}

public static class ExportRules
{
    public const int MaxListed = 50; // OQ-042(e): tạm, tổng + tối đa 50 mã.

    // OQ-042(a)(b): tạm. Đề tài Không có nhóm, Không đủ điều kiện công bố và đề tài chưa từng có nhóm
    // (Đã hủy, Bị từ chối, Chưa đăng ký, Chờ GV duyệt) không tính; còn lại phải Đã xác nhận/Đã hoàn tất.
    public static readonly string[] Unconfirmed =
    [
        TopicRules.Label(TopicStatus.Registered), TopicRules.Label(TopicStatus.InProgress),
        TopicRules.Label(TopicStatus.Grading), TopicRules.Label(TopicStatus.Graded), TopicRules.Label(TopicStatus.Deviation)
    ];
    public static readonly string[] Confirmed = [TopicRules.Label(TopicStatus.Confirmed), TopicRules.Label(TopicStatus.Completed)];

    // Trạng thái là nhãn của trạng thái hiệu lực (TopicDto.Status, TopicRules.Effective).
    public static List<TopicDto> UnconfirmedTopics(IEnumerable<TopicDto> topics) =>
        topics.Where(t => Unconfirmed.Contains(t.Status)).OrderBy(t => t.Code, StringComparer.Ordinal).ToList();

    // Đủ điều kiện xuất điểm/PDF: không còn đề tài chưa xác nhận và có ít nhất một đề tài đã xác nhận (OQ-042(c)).
    public static bool AllConfirmed(IReadOnlyCollection<TopicDto> topics) =>
        UnconfirmedTopics(topics).Count == 0 && topics.Any(t => Confirmed.Contains(t.Status));

    // "topics,scores" → danh sách; null khi rỗng, sai mã hoặc trùng.
    public static IReadOnlyList<string>? ParseSections(string? raw)
    {
        var parts = (raw ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.ToLowerInvariant()).ToList();
        return parts.Count == 0 || parts.Any(p => !ExportSections.All.Contains(p)) || parts.Distinct().Count() != parts.Count
            ? null
            : parts;
    }
}

public sealed record ExportRoundQuery(Guid RoundId, Guid ActorId, IReadOnlyList<string> Sections) : IRequest<RoundExportResult>;

public sealed class ExportBlockedTopicDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

// Thân của 409: tổng số và tối đa ExportRules.MaxListed đề tài chưa xác nhận.
public sealed class ExportBlockedDto
{
    public int UnconfirmedCount { get; set; }
    public List<ExportBlockedTopicDto> Topics { get; set; } = [];
}

public enum RoundExportStatus { Ok, Invalid, NotFound, Blocked }

// Ok: FileName, ContentType và Content (tệp tạm, người gọi đóng để xóa). Lỗi: Message (+ Blocked với 409).
public sealed class RoundExportResult
{
    public RoundExportStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public ExportBlockedDto? Blocked { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public Stream? Content { get; init; }
}

public sealed class ExportRoundHandler(
    ISender sender, IRoundRepository rounds, ITopicRepository topicRepository, ISubmissionRepository submissions,
    IDocumentStorage storage, TimeProvider clock) : IRequestHandler<ExportRoundQuery, RoundExportResult>
{
    public const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string ZipType = "application/zip";
    public const string UnreadableList = "tep/_khong-doc-duoc.txt";
    // OQ-041(d): tạm. Từng này lần đọc liên tiếp ném lỗi, hoặc không đọc được tệp nào, là storage hỏng.
    private const int OutageAfter = 3;

    public async Task<RoundExportResult> Handle(ExportRoundQuery request, CancellationToken ct)
    {
        var sections = request.Sections;
        if (sections.Count == 0 || sections.Any(s => !ExportSections.All.Contains(s)) || sections.Distinct().Count() != sections.Count)
            return new RoundExportResult { Status = RoundExportStatus.Invalid, Message = "Chọn ít nhất một mục xuất hợp lệ." };
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null) return new RoundExportResult { Status = RoundExportStatus.NotFound, Message = RoundRules.NotFoundMessage };

        var stats = (await sender.Send(new GetRoundStatisticsQuery(round.Id), ct)).Response.Data!;
        var topics = stats.Items.Select(i => i.Topic).ToList();
        var allConfirmed = ExportRules.AllConfirmed(topics);
        if (sections.Any(s => ExportSections.NeedConfirmed.Contains(s)) && !allConfirmed)
        {
            var pending = ExportRules.UnconfirmedTopics(topics);
            return new RoundExportResult
            {
                Status = RoundExportStatus.Blocked,
                Message = pending.Count == 0
                    ? "Đợt chưa có đề tài nào được xác nhận kết quả nên chưa xuất được điểm và bản khóa luận cuối."
                    : $"Còn {pending.Count} đề tài chưa xác nhận kết quả. Xác nhận hết rồi mới xuất được điểm và bản khóa luận cuối.",
                Blocked = new ExportBlockedDto
                {
                    UnconfirmedCount = pending.Count,
                    Topics = pending.Take(ExportRules.MaxListed)
                        .Select(t => new ExportBlockedTopicDto { Id = t.Id, Code = t.Code, Title = t.Title, Status = t.Status }).ToList()
                }
            };
        }

        var entities = (await topicRepository.ListByRoundAsync(round.Id, cancellationToken: ct)).ToDictionary(t => t.Id);
        var finals = (await submissions.ListThesesForTopicsAsync(entities.Keys.ToList(), ct))
            .Where(s => entities.TryGetValue(s.TopicId, out var t) && t.FinalThesisSubmissionId == s.Id)
            .ToDictionary(s => s.TopicId);

        var sheets = new List<XlsxSheet>();
        if (sections.Contains(ExportSections.Topics)) sheets.Add(TopicSheet(topics, finals, allConfirmed));
        if (sections.Contains(ExportSections.Scores)) sheets.Add(ScoreSheet(stats.Grades));
        CouncilBoardDto? board = null;
        if (sections.Contains(ExportSections.Councils) || sections.Contains(ExportSections.Lecturers))
            board = (await sender.Send(new GetCouncilBoardQuery(round.Id), ct)).Response.Data;
        var councils = board?.Councils.Where(c => c.CancelledAt is null).OrderBy(c => c.Name, StringComparer.Ordinal).ToList() ?? [];
        if (sections.Contains(ExportSections.Councils)) sheets.Add(CouncilSheet(councils));
        if (sections.Contains(ExportSections.Lecturers))
        {
            var roles = (await sender.Send(new GetRoundQuery(round.Id), ct)).Response.Data?.LecturerRoles ?? [];
            sheets.Add(LecturerSheet(roles, topics, councils));
        }

        var slug = ExportNames.Slug(round.Name);
        var temp = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920,
            FileOptions.DeleteOnClose);
        try
        {
            string fileName, contentType;
            if (!sections.Contains(ExportSections.Files))
            {
                XlsxWriter.Write(temp, sheets);
                fileName = $"ho-so-dot-{slug}.xlsx";
                contentType = XlsxType;
            }
            else
            {
                using (var zip = new ZipArchive(temp, ZipArchiveMode.Create, leaveOpen: true))
                {
                    if (sheets.Count > 0)
                    {
                        using var xlsx = zip.CreateEntry("ho-so-dot.xlsx", CompressionLevel.NoCompression).Open();
                        using var buffer = new MemoryStream();
                        XlsxWriter.Write(buffer, sheets);
                        buffer.Position = 0;
                        await buffer.CopyToAsync(xlsx, ct);
                    }
                    await WriteFiles(zip, topics, finals, ct);
                }
                fileName = $"ho-so-dot-{slug}.zip";
                contentType = ZipType;
            }
            temp.Position = 0;
            await rounds.AuditExportAsync(round.Id, request.ActorId, clock.GetUtcNow().UtcDateTime, string.Join(",", sections), ct);
            return new RoundExportResult { Status = RoundExportStatus.Ok, FileName = fileName, ContentType = contentType, Content = temp };
        }
        catch
        {
            await temp.DisposeAsync();
            throw;
        }
    }

    // Mỗi đề tài có bản cuối đã chốt một thư mục tep/{mã}/; chưa có bản cuối thì không tạo (OQ-041(d): tạm).
    // Đọc từng tệp một; tệp không đọc được ghi vào danh sách riêng, không làm hỏng cả gói.
    private async Task WriteFiles(ZipArchive zip, List<TopicDto> topics, Dictionary<Guid, TopicSubmission> finals, CancellationToken ct)
    {
        var unreadable = new List<string>();
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        StorageUnavailableException? failure = null;
        int read = 0, failedInARow = 0;
        foreach (var topic in topics.OrderBy(t => t.Code, StringComparer.Ordinal))
        {
            if (!finals.TryGetValue(topic.Id, out var final)) continue;
            byte[]? bytes;
            try
            {
                bytes = await storage.ReadAsync(final.ObjectKey, ct);
                failedInARow = 0;
            }
            catch (StorageUnavailableException error)
            {
                // QA-15: lỗi riêng một tệp thì ghi lại và đi tiếp; yêu cầu bị hủy không rơi vào đây.
                if (++failedInARow >= OutageAfter) throw;
                failure = error;
                bytes = null;
            }
            if (bytes is null)
            {
                unreadable.Add($"{topic.Code}\t{final.FileName}");
                continue;
            }
            var folder = ExportNames.SafeFileName(topic.Code, folders, "de-tai");
            var name = ExportNames.SafeFileName(final.FileName, new HashSet<string>(), "khoa-luan.pdf");
            await using var entry = zip.CreateEntry($"tep/{folder}/{name}", CompressionLevel.Optimal).Open();
            await entry.WriteAsync(bytes, ct);
            read++;
        }
        if (failure is not null && read == 0) throw failure;
        if (unreadable.Count == 0) return;
        await using var list = zip.CreateEntry(UnreadableList).Open();
        var text = "Không đọc được tệp của các đề tài sau (mã đề tài, tên tệp):\n" + string.Join('\n', unreadable) + "\n";
        await list.WriteAsync(new UTF8Encoding(false).GetBytes(text), ct);
    }

    // yyyy-MM-dd → dd/MM/yyyy (DESIGN/02); chuỗi lạ giữ nguyên.
    private static string Day(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var d) ? CouncilRules.FormatDay(d) : value;

    private static string Score(decimal? value) => value is { } v ? ResultRules.Format(v) : string.Empty;
    private static string Total(decimal? value) => value is { } v ? ResultRules.FormatTotal(v) : string.Empty;

    // Sheet Đề tài: mỗi dòng một đề tài, thành viên SV1..SVn; Điểm KL và xếp loại chỉ khi đợt đã xác nhận hết.
    private static XlsxSheet TopicSheet(List<TopicDto> topics, Dictionary<Guid, TopicSubmission> finals, bool withScores)
    {
        var members = Math.Max(1, topics.Select(t => t.Group.Count).DefaultIfEmpty(0).Max());
        var header = new List<string> { "Mã đề tài", "Tên đề tài" };
        for (var i = 1; i <= members; i++)
        {
            header.AddRange([$"Mã SV{i}", $"Họ tên SV{i}"]);
            if (withScores) header.AddRange([$"Điểm KL SV{i}", $"Xếp loại SV{i}"]);
        }
        header.AddRange(["GV hướng dẫn", "GV phản biện", "Hội đồng", "Trạng thái", "Tệp bản cuối"]);
        var rows = new List<IReadOnlyList<string>> { header };
        foreach (var t in topics.OrderBy(t => t.Code, StringComparer.Ordinal))
        {
            var row = new List<string> { t.Code, t.Title };
            for (var i = 0; i < members; i++)
            {
                var m = i < t.Group.Count ? t.Group[i] : null;
                row.AddRange([m?.Code ?? string.Empty, m?.Name ?? string.Empty]);
                if (!withScores) continue;
                var s = m is null ? null : t.Scores?.FirstOrDefault(x => x.StudentId == m.Id);
                row.AddRange([Total(s?.Total), s?.Grade ?? string.Empty]);
            }
            row.AddRange([t.Supervisor.Name, t.Reviewer?.Name ?? string.Empty, t.Council ?? string.Empty, t.Status,
                finals.TryGetValue(t.Id, out var f) ? f.FileName : string.Empty]);
            rows.Add(row);
        }
        return new XlsxSheet("Đề tài", rows);
    }

    // Sheet Điểm chi tiết: mỗi dòng một sinh viên của đề tài Đã xác nhận/Đã hoàn tất (PDR-078).
    private static XlsxSheet ScoreSheet(List<GradeRowDto> grades)
    {
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Mã đề tài", "MSSV", "Họ tên", "CBHD", "CBPB", "CTHĐ", "TKHĐ", "Điểm KL", "Xếp loại", "Đã công bố" }
        };
        rows.AddRange(grades.Select(g => (IReadOnlyList<string>)new[]
        {
            g.TopicCode, g.StudentCode, g.StudentName, Score(g.SupervisorScore), Score(g.ReviewerScore), Score(g.Chair),
            Score(g.Secretary), Total(g.Total), g.Grade, g.PublishedAt is null ? "Chưa" : "Đã công bố"
        }));
        return new XlsxSheet("Điểm chi tiết", rows);
    }

    // Sheet Hội đồng: hội đồng còn hiệu lực; giờ từ lượt đầu đến lượt cuối.
    private static XlsxSheet CouncilSheet(List<CouncilDto> councils)
    {
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Tên hội đồng", "Chủ tịch", "Thư ký", "Ngày", "Giờ", "Phòng", "Số đề tài", "Mã đề tài", "Đính chính" }
        };
        foreach (var c in councils)
        {
            var slots = c.Slots.OrderBy(s => s.Order).ToList();
            var timed = slots.Where(s => s.Start.Length > 0 && s.End.Length > 0).ToList();
            var time = timed.Count == 0 ? string.Empty : $"{timed[0].Start}–{timed[^1].End}";
            rows.Add([c.Name, c.Chair.Name, c.Secretary.Name, Day(c.Date), time, c.Room, slots.Count.ToString(),
                string.Join(", ", slots.Select(s => s.Code)),
                // PDR-018: lịch gốc giữ nguyên, đính chính đi kèm.
                string.Join("; ", c.Corrections.Select(x => $"{x.Content} (Lý do: {x.Reason})"))]);
        }
        return new XlsxSheet("Hội đồng", rows);
    }

    // Đề tài không tính là đang hướng dẫn: chưa/không còn nhóm thật.
    private static readonly string[] NoSupervision =
    [
        TopicRules.Label(TopicStatus.NoGroup), TopicRules.Label(TopicStatus.Rejected),
        TopicRules.Label(TopicStatus.Cancelled), TopicRules.Label(TopicStatus.PendingApproval)
    ];

    // Sheet Giảng viên: giảng viên của đợt, vai trò dạng tick, số đề tài hướng dẫn/phản biện, hội đồng tham gia.
    private static XlsxSheet LecturerSheet(List<RoundLecturerRoleDto> roles, List<TopicDto> topics, List<CouncilDto> councils)
    {
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Mã GV", "Họ tên", "HD", "PB", "HĐ", "Số đề tài hướng dẫn", "Số đề tài phản biện", "Hội đồng tham gia" }
        };
        static string Tick(bool on) => on ? "✓" : string.Empty;
        foreach (var l in roles.OrderBy(r => r.Name, StringComparer.Ordinal))
        {
            var joined = councils.Where(c => c.Chair.Id == l.UserId || c.Secretary.Id == l.UserId)
                .Select(c => c.Chair.Id == l.UserId ? $"{c.Name} (Chủ tịch)" : $"{c.Name} (Thư ký)");
            rows.Add([l.Code, l.Name, Tick(l.IsSupervisor), Tick(l.IsReviewer), Tick(l.IsCommittee),
                topics.Count(t => t.Supervisor.Id == l.UserId && t.Group.Count > 0 && !NoSupervision.Contains(t.Status)).ToString(),
                topics.Count(t => t.Reviewer?.Id == l.UserId).ToString(),
                string.Join(", ", joined)]);
        }
        return new XlsxSheet("Giảng viên", rows);
    }
}
