using System.Globalization;
using System.Text;
using Backend.Application.Rounds;
using Backend.Application.Topics;
using Backend.Domain.Entities;

namespace Backend.Application.Submissions;

// PDR-039/040: bản nộp học thuật chỉ là PDF, tối đa 20 MB mỗi tệp; xét nội dung tệp,
// không tin phần mở rộng hay Content-Type do trình duyệt khai báo.
public static class SubmissionPolicy
{
    public const long MaxBytes = 20 * 1024 * 1024;
    public const int MaxNoteLength = 500;
    public const int MaxFileNameLength = 200;
    public const string ContentType = "application/pdf";

    public const string MissingFileMessage = "Chọn tệp PDF để nộp (trường 'file').";
    public const string TooLargeMessage = "Tệp vượt quá 20 MB. Giảm dung lượng tệp PDF rồi nộp lại.";
    public const string NotPdfMessage = "Tệp không phải PDF hợp lệ. Chỉ nhận tệp PDF.";
    public const string NoteRequiredMessage = "Nhập ghi chú thay đổi cho bản báo cáo cuối kỳ.";
    public static readonly string NoteTooLongMessage = $"Ghi chú thay đổi tối đa {MaxNoteLength} ký tự.";
    public const string InvalidKindMessage = "Loại bài nộp phải là midterm hoặc final.";

    // Đặc tả PDF cho phép phần đầu tệp lệch vài byte và phần kết nằm trong 1024 byte cuối.
    private const int HeaderWindow = 1024;
    private const int TrailerWindow = 1024;

    // PDF thật có chữ ký "%PDF-" ở đầu và phần kết "startxref <độ lệch> %%EOF" trong 1024 byte cuối, độ lệch nằm trong tệp.
    // Tệp đổi đuôi (docx, ảnh, exe), tệp bị cắt cụt hoặc chỉ ghép "%PDF-" với "%%EOF" không qua được; không giải mã
    // nội dung PDF vì cần thêm thư viện (PDR-056). Đường nộp đề cương và báo cáo dùng chung hàm này.
    public static bool IsPdf(ReadOnlySpan<byte> content)
    {
        if (content.Length < 16) return false;
        var head = content[..Math.Min(HeaderWindow, content.Length)];
        var tail = content[Math.Max(0, content.Length - TrailerWindow)..];
        if (head.IndexOf("%PDF-"u8) < 0) return false;
        var eof = tail.LastIndexOf("%%EOF"u8);
        if (eof < 0) return false;
        var before = tail[..eof];
        var marker = before.LastIndexOf("startxref"u8);
        if (marker < 0) return false;
        long offset = 0;
        var digits = 0;
        foreach (var b in before[(marker + "startxref"u8.Length)..])
        {
            if (b is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t')
            {
                if (digits > 0) break;
                continue;
            }
            if (b is < (byte)'0' or > (byte)'9' || ++digits > 12) return false;
            offset = offset * 10 + (b - '0');
        }
        return digits > 0 && offset < content.Length;
    }

    // Khóa ngẫu nhiên, không chứa tên tệp hay dữ liệu người dùng.
    public static string NewObjectKey(Guid topicId, SubmissionKind kind) =>
        $"submissions/{topicId:N}/{SubmissionRules.KindName(kind)}/{Guid.NewGuid():N}.pdf";

    // Chỉ giữ tên tệp (bỏ đường dẫn), bỏ ký tự điều khiển và ký tự phá header; luôn kết thúc bằng .pdf.
    public static string CleanFileName(string? raw)
    {
        var name = (raw ?? string.Empty).Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        var builder = new StringBuilder(name.Length);
        foreach (var c in name.Normalize(NormalizationForm.FormC))
            if (!char.IsControl(c) && c is not ('"' or '<' or '>' or ':' or '|' or '?' or '*' or ';'))
                builder.Append(c);
        name = builder.ToString().Trim().Trim('.').Trim();
        if (name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) name = name[..^4].TrimEnd().TrimEnd('.');
        if (name.Length == 0) name = "bao-cao";
        if (name.Length > MaxFileNameLength - 4) name = name[..(MaxFileNameLength - 4)];
        return name + ".pdf";
    }
}

// NotConfigured: mốc thiếu ngày bắt đầu hoặc kết thúc nên chưa nhận bài (PDR-067 mục 4), không coi là đúng hạn.
public enum SubmissionWindow { OnTime, Late, Closed, NotConfigured }

// Nối cấu hình mốc của đợt với việc nhận/từ chối nộp (PDR-041). Hạn tính đến 23:59 giờ Việt Nam
// của ngày kết thúc, cùng quy ước với các mốc khác của đợt.
public static class SubmissionRules
{
    public const string NotFoundMessage = "Không tìm thấy đề tài.";
    public const string SubmissionNotFoundMessage = "Không tìm thấy bài nộp.";
    public const string FileMissingMessage = "Tệp của bài nộp không còn trong kho lưu trữ. Báo Giáo vụ để kiểm tra.";
    public const string OnlyMembersMessage = "Chỉ thành viên nhóm thực hiện đề tài được nộp báo cáo.";
    public const string OnlySupervisorMessage = "Chỉ GVHD của đề tài mới được thực hiện thao tác này.";
    public const string RoundNotRunningMessage = "Đợt không còn diễn ra nên không nộp được báo cáo.";
    public const string RoundFinishedMessage = "Đợt đã kết thúc nên không thao tác được.";
    public const string NotInProgressMessage = "Chỉ nộp báo cáo khi đề tài đang thực hiện (sau khi hết thời gian đăng ký).";
    public const string OutlineNotApprovedMessage = "Chỉ nộp báo cáo sau khi GVHD duyệt đề cương.";
    public const string TopicClosedMessage = "Đề tài đã kết thúc nên không nộp được báo cáo.";
    public const string RequestNotFoundMessage = "Không tìm thấy yêu cầu chỉnh sửa.";
    public const string ResolvedMessage = "Yêu cầu đã được xác nhận hoàn tất.";
    public const string NotAddressedMessage = "Nhóm chưa nộp lại phiên bản xử lý yêu cầu này.";
    public const string EmptyContentMessage = "Nội dung yêu cầu chỉnh sửa không được để trống.";
    public const string ContentTooLongMessage = "Nội dung yêu cầu tối đa 2000 ký tự.";
    public const string CommentTooLongMessage = "Nhận xét tối đa 2000 ký tự.";

    // Chốt bản cuối chỉ được khi GVHD đã xác nhận hoàn tất mọi yêu cầu chỉnh sửa của Báo cáo cuối kỳ (PDR-060).
    public static string OpenFinalRequestsMessage(int count) =>
        $"Còn {count} yêu cầu chỉnh sửa của báo cáo cuối kỳ chưa được GVHD xác nhận hoàn tất nên chưa chốt được bản cuối.";

    public static string NoSubmissionOfKindMessage(SubmissionKind kind) =>
        $"Nhóm chưa nộp phiên bản {KindLabel(kind).ToLowerInvariant()} nào.";

    // Bản cuối là một phiên bản Báo cáo cuối kỳ (PDR-090); loại Thesis cũ không còn nhận bài.
    public static readonly IReadOnlyList<SubmissionKind> Kinds = [SubmissionKind.Midterm, SubmissionKind.Final];

    public static string KindName(SubmissionKind kind) => kind switch { SubmissionKind.Midterm => "midterm", SubmissionKind.Final => "final", _ => "thesis" };
    public static string KindLabel(SubmissionKind kind) => kind switch { SubmissionKind.Midterm => "Báo cáo giữa kỳ", SubmissionKind.Final => "Báo cáo cuối kỳ", _ => "Bản khóa luận" };
    public static MilestoneKey MilestoneOf(SubmissionKind kind) => kind switch { SubmissionKind.Midterm => MilestoneKey.Midterm, SubmissionKind.Final => MilestoneKey.Final, _ => MilestoneKey.Finalize };
    // Mỗi bản báo cáo cuối kỳ kèm ghi chú thay đổi bắt buộc (DESIGN · Không gian đề tài).
    public static bool NoteRequired(SubmissionKind kind) => kind == SubmissionKind.Final;

    public static bool TryParseKind(string? value, out SubmissionKind kind)
    {
        kind = value == "final" ? SubmissionKind.Final : SubmissionKind.Midterm;
        return value is "midterm" or "final";
    }

    // Hạn trễ chỉ có hiệu lực khi công tắc bật và hạn nằm sau hạn thường.
    public static DateOnly? LateDeadline(RoundMilestone? milestone) =>
        milestone is { AllowLate: true, EndDate: { } end, LateEndDate: { } late } && late > end ? late : null;

    public static SubmissionWindow Window(RoundMilestone? milestone, DateOnly today)
    {
        if (milestone is not { StartDate: not null, EndDate: { } end }) return SubmissionWindow.NotConfigured;
        if (today <= end) return SubmissionWindow.OnTime;
        return LateDeadline(milestone) is { } late && today <= late ? SubmissionWindow.Late : SubmissionWindow.Closed;
    }

    public static SubmissionWindow Window(ThesisTopic topic, RoundMilestone? milestone, SubmissionKind kind, DateOnly today)
    {
        if (kind != SubmissionKind.Final || topic.ThesisExtensionEnd is not { } extension) return Window(milestone, today);
        if (milestone is not { StartDate: not null, EndDate: { } end }) return SubmissionWindow.NotConfigured;
        if (today <= end) return SubmissionWindow.OnTime;
        return today <= extension ? SubmissionWindow.Late : SubmissionWindow.Closed;
    }

    public static string NotConfiguredMessage(SubmissionKind kind) =>
        $"Mốc {KindLabel(kind).ToLowerInvariant()} của đợt chưa có đủ ngày bắt đầu và kết thúc nên chưa nộp được. Báo Giáo vụ cấu hình mốc.";

    public static string ClosedMessage(SubmissionKind kind, RoundMilestone? milestone)
    {
        var label = KindLabel(kind).ToLowerInvariant();
        return LateDeadline(milestone) is { } late
            ? $"Đã hết hạn nộp trễ {label} (hết ngày {Format(late)})."
            : $"Đã hết hạn nộp {label} (hết ngày {Format(milestone?.EndDate)}); mốc này không cho nộp trễ.";
    }

    // Lý do nhóm không nộp được loại báo cáo này; null = nộp được.
    public static string? Blocker(ThesisTopic topic, ThesisRound round, SubmissionKind kind, DateOnly today)
    {
        if (round.Status != RoundStatus.Running) return RoundNotRunningMessage;
        var status = TopicRules.Effective(topic, round, today);
        if (status is TopicStatus.Completed or TopicStatus.Ineligible) return TopicClosedMessage;
        if (kind == SubmissionKind.Final && topic.FinalThesisSubmissionId is not null) return "Bản cuối đã chốt nên không nộp thêm báo cáo cuối kỳ được.";
        if (status is not (TopicStatus.InProgress or TopicStatus.Grading or TopicStatus.Graded or TopicStatus.Deviation or TopicStatus.Confirmed))
            return NotInProgressMessage;
        // BUSINESS_RULES: duyệt đề cương là điều kiện mở báo cáo giữa kỳ/cuối kỳ.
        if (topic.OutlineApprovedAt is null) return OutlineNotApprovedMessage;
        var milestone = round.Milestones.FirstOrDefault(m => m.Key == MilestoneOf(kind));
        return Window(topic, milestone, kind, today) switch
        {
            SubmissionWindow.NotConfigured => NotConfiguredMessage(kind),
            SubmissionWindow.Closed => kind == SubmissionKind.Final && topic.ThesisExtensionEnd is { } extension
                ? $"Đã hết hạn bổ sung báo cáo cuối kỳ (hết ngày {Format(extension)})."
                : ClosedMessage(kind, milestone),
            _ => null
        };
    }

    private static string Format(DateOnly? date) => date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "chưa đặt";
}
