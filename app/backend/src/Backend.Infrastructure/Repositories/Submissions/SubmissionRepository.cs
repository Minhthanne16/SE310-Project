using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Submissions;

public class SubmissionRepository(ApplicationDbContext context) : ISubmissionRepository
{
    private const int MaxVersionAttempts = 3;

    private IQueryable<TopicSubmission> Reports(Guid topicId) =>
        context.TopicSubmissions.AsNoTracking()
            .Where(s => s.TopicId == topicId && (s.Kind == SubmissionKind.Midterm || s.Kind == SubmissionKind.Final || s.Kind == SubmissionKind.Thesis));

    public async Task<IReadOnlyList<TopicSubmission>> ListReportsAsync(Guid topicId, CancellationToken cancellationToken = default) =>
        await Reports(topicId).OrderBy(s => s.Kind).ThenByDescending(s => s.VersionNo).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TopicSubmission>> ListThesesForTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default) =>
        topicIds.Count == 0 ? [] : await context.TopicSubmissions.AsNoTracking()
            .Where(s => topicIds.Contains(s.TopicId) && s.Kind == SubmissionKind.Thesis)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TopicSubmission>> ListForTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default) =>
        topicIds.Count == 0 ? [] : await context.TopicSubmissions.AsNoTracking()
            .Where(s => topicIds.Contains(s.TopicId))
            .ToListAsync(cancellationToken);

    public Task<TopicSubmission?> GetReportAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.TopicSubmissions.AsNoTracking().FirstOrDefaultAsync(
            s => s.Id == id && (s.Kind == SubmissionKind.Midterm || s.Kind == SubmissionKind.Final || s.Kind == SubmissionKind.Thesis), cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, SubmitterInfo>> GetSubmittersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0) return new Dictionary<Guid, SubmitterInfo>();
        return await context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new SubmitterInfo(u.UserCode, u.FullName), cancellationToken);
    }

    public async Task AddReportAsync(TopicSubmission submission, TopicHistoryEntry history, CancellationToken cancellationToken = default)
    {
        await using var tx = submission.Kind == SubmissionKind.Thesis
            ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
        if (submission.Kind == SubmissionKind.Thesis)
        {
            // Cùng khóa hàng đề tài với thao tác chốt/kết thúc để không lọt bản nộp đến sau.
            var writable = await context.ThesisTopics.Where(t => t.Id == submission.TopicId && t.FinalThesisSubmissionId == null &&
                t.Status != TopicStatus.Ineligible && t.Status != TopicStatus.Completed)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.UpdatedAt, submission.CreatedAt), cancellationToken);
            if (writable == 0) throw new ThesisSubmissionClosedException();
        }
        // Phiên bản = lớn nhất của (đề tài, loại) + 1; hai thành viên nộp cùng lúc có thể lấy trùng số
        // nên dựa vào chỉ mục duy nhất (TopicId, Kind, VersionNo) và thử lại với số mới.
        for (var attempt = 1; ; attempt++)
        {
            // Bản Thesis đã chạy trong giao dịch ngoài (tx); các loại khác dùng giao dịch riêng cho mỗi lần thử.
            await using var transaction = tx is null ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            submission.VersionNo = (await context.TopicSubmissions
                .Where(s => s.TopicId == submission.TopicId && s.Kind == submission.Kind)
                .MaxAsync(s => (int?)s.VersionNo, cancellationToken) ?? 0) + 1;
            var detail = $"Bản {submission.VersionNo} · {submission.FileName}";
            if (submission.Late) detail += " · Nộp trễ";
            if (submission.Note is not null) detail += $" · {submission.Note}";
            history.Detail = detail;

            // Một lần nộp cho cả lần sửa: liên kết mọi yêu cầu đang mở của loại này (PDR-013, PDR-060).
            var open = await context.RevisionRequests
                .Where(r => r.TopicId == submission.TopicId && r.Kind == submission.Kind && r.ResolvedAt == null)
                .Select(r => r.Id).ToListAsync(cancellationToken);
            context.TopicSubmissions.Add(submission);
            context.RevisionRequestLinks.AddRange(open.Select(id => new RevisionRequestLink { SubmissionId = submission.Id, RequestId = id }));
            context.TopicHistoryEntries.Add(history);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
                if (tx is not null) await tx.CommitAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException) when (attempt < MaxVersionAttempts)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    context.ChangeTracker.Clear();
                }
                else
                {
                    context.Entry(submission).State = EntityState.Detached;
                    context.Entry(history).State = EntityState.Detached;
                }
            }
        }
    }

    public async Task<IReadOnlyList<RevisionRequest>> ListRequestsAsync(Guid topicId, CancellationToken cancellationToken = default) =>
        await context.RevisionRequests.AsNoTracking()
            .Where(r => r.TopicId == topicId && (r.Kind == SubmissionKind.Midterm || r.Kind == SubmissionKind.Final))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RevisionRequestLink>> ListLinksAsync(Guid topicId, CancellationToken cancellationToken = default) =>
        await context.RevisionRequestLinks.AsNoTracking()
            .Where(l => context.RevisionRequests.Any(r => r.Id == l.RequestId && r.TopicId == topicId && (r.Kind == SubmissionKind.Midterm || r.Kind == SubmissionKind.Final)))
            .ToListAsync(cancellationToken);

    public Task<RevisionRequest?> GetRequestAsync(Guid requestId, CancellationToken cancellationToken = default) =>
        context.RevisionRequests.AsNoTracking().FirstOrDefaultAsync(
            r => r.Id == requestId && (r.Kind == SubmissionKind.Midterm || r.Kind == SubmissionKind.Final), cancellationToken);

    // Khóa dòng đề tài để chốt bản cuối và yêu cầu chỉnh sửa cuối kỳ tuần tự hóa với nhau (R05/R06); điều kiện đánh giá ở câu lệnh sau.
    private async Task LockTopicAsync(Guid topicId, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisTopics\" WHERE \"Id\" = {topicId} FOR UPDATE", cancellationToken);
    }

    public async Task<bool> AddRequestAsync(RevisionRequest request, TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockTopicAsync(request.TopicId, cancellationToken);
        if (request.Kind == SubmissionKind.Final &&
            !await context.ThesisTopics.AnyAsync(t => t.Id == request.TopicId && t.FinalThesisSubmissionId == null, cancellationToken))
            return false;
        context.RevisionRequests.Add(request);
        context.TopicHistoryEntries.Add(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ResolveRequestAsync(Guid requestId, Guid actorId, DateTime now, TopicHistoryEntry history, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var resolved = await context.RevisionRequests
            .Where(r => r.Id == requestId && r.ResolvedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ResolvedAt, now).SetProperty(r => r.ResolvedById, actorId), cancellationToken);
        if (resolved == 0) return false;
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task SaveCommentAsync(Guid submissionId, string? comment, Guid actorId, DateTime now, TopicHistoryEntry history,
        IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.TopicSubmissions
            .Where(s => s.Id == submissionId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ReviewComment, comment)
                .SetProperty(x => x.ReviewedById, actorId)
                .SetProperty(x => x.ReviewedAt, now), cancellationToken);
        context.TopicHistoryEntries.Add(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
    public async Task<bool> GrantThesisExtensionAsync(Guid topicId, DateOnly end, string reason, Guid actorId, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default)
    {
        await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await context.ThesisTopics.Where(t => t.Id == topicId && t.GroupId != null &&
            t.ThesisExtensionEnd == null && t.FinalThesisSubmissionId == null && t.Status != TopicStatus.Ineligible && t.Status != TopicStatus.Completed &&
            !context.TopicSubmissions.Any(s => s.TopicId == t.Id && s.Kind == SubmissionKind.Thesis))
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.ThesisExtensionEnd, end)
                .SetProperty(t => t.ThesisExtensionReason, reason).SetProperty(t => t.ThesisExtensionGrantedById, actorId)
                .SetProperty(t => t.ThesisExtensionGrantedAt, now), cancellationToken);
        if (changed == 0) return false;
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> LockThesisAsync(Guid topicId, Guid submissionId, Guid? actorId, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default)
    {
        await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockTopicAsync(topicId, cancellationToken);
        // Chốt thủ công bị chặn khi còn yêu cầu chỉnh sửa cuối kỳ chưa xử lý; hệ thống tự chốt (actorId null) theo hạn thì không.
        var changed = await context.ThesisTopics.Where(t => t.Id == topicId && t.FinalThesisSubmissionId == null &&
            t.Status != TopicStatus.Ineligible && t.Status != TopicStatus.Completed &&
            (actorId == null || !context.RevisionRequests.Any(r => r.TopicId == t.Id && r.Kind == SubmissionKind.Final && r.ResolvedAt == null)) &&
            context.TopicSubmissions.Any(s => s.Id == submissionId && s.TopicId == t.Id && s.Kind == SubmissionKind.Thesis) &&
            (actorId != null || context.TopicSubmissions.Where(s => s.TopicId == t.Id && s.Kind == SubmissionKind.Thesis)
                .OrderByDescending(s => s.VersionNo).Select(s => s.Id).FirstOrDefault() == submissionId))
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.FinalThesisSubmissionId, submissionId)
                .SetProperty(t => t.FinalThesisLockedAt, now).SetProperty(t => t.FinalThesisLockedById, actorId), cancellationToken);
        if (changed == 0) return false;
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> MarkIneligibleAsync(Guid topicId, string reason, Guid actorId, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default)
    {
        await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await context.ThesisTopics.Where(t => t.Id == topicId && t.ThesisExtensionEnd != null &&
            t.FinalThesisSubmissionId == null &&
            // PDR-011: chỉ từ các trạng thái nguồn đang thực hiện đến Đã xác nhận (không cần hủy xác nhận).
            (t.Status == TopicStatus.InProgress || t.Status == TopicStatus.Grading || t.Status == TopicStatus.Graded ||
             t.Status == TopicStatus.Deviation || t.Status == TopicStatus.Confirmed) &&
            !context.TopicSubmissions.Any(s => s.TopicId == t.Id && s.Kind == SubmissionKind.Thesis))
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Status, TopicStatus.Ineligible)
                .SetProperty(t => t.IneligibleReason, reason).SetProperty(t => t.IneligibleAt, now)
                .SetProperty(t => t.IneligibleById, actorId), cancellationToken);
        if (changed == 0) return false;
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<Guid>> GetExpiredThesisTopicsAsync(DateOnly today, CancellationToken cancellationToken = default) =>
        await context.ThesisTopics.AsNoTracking().Where(t => t.GroupId != null && t.FinalThesisSubmissionId == null &&
            t.Status != TopicStatus.Ineligible && t.Status != TopicStatus.Completed &&
            context.TopicSubmissions.Any(s => s.TopicId == t.Id && s.Kind == SubmissionKind.Thesis) &&
            context.ThesisRounds.Any(r => r.Id == t.RoundId && r.Milestones.Any(m => m.Key == MilestoneKey.Finalize &&
                (t.ThesisExtensionEnd != null ? t.ThesisExtensionEnd < today :
                    m.AllowLate == true && m.LateEndDate != null ? m.LateEndDate < today : m.EndDate != null && m.EndDate < today))))
            .Select(t => t.Id).ToListAsync(cancellationToken);
}
