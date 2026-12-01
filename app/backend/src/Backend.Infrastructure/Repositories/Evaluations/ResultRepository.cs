using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Evaluations;

public class ResultRepository(ApplicationDbContext context) : IResultRepository
{
    // Giai đoạn còn xác nhận được; cùng tập mà lưu phiếu chấp nhận.
    private static readonly TopicStatus[] ScoringStatuses =
        [TopicStatus.Registered, TopicStatus.InProgress, TopicStatus.Grading, TopicStatus.Graded, TopicStatus.Deviation];

    public async Task<ResultContext?> LoadAsync(Guid topicId, CancellationToken cancellationToken = default)
    {
        var topic = await context.ThesisTopics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == topicId, cancellationToken);
        if (topic is null) return null;
        var round = await context.ThesisRounds.AsNoTracking().Include(r => r.Milestones)
            .SingleAsync(r => r.Id == topic.RoundId, cancellationToken);
        var scores = await LoadScoresAsync([topic], cancellationToken);
        return new ResultContext(topic, round, scores[topic.Id]);
    }

    public async Task<IReadOnlyDictionary<Guid, TopicScores>> LoadScoresAsync(IReadOnlyCollection<ThesisTopic> topics,
        CancellationToken cancellationToken = default)
    {
        if (topics.Count == 0) return new Dictionary<Guid, TopicScores>();
        var topicIds = topics.Select(t => t.Id).ToList();
        var groupIds = topics.Where(t => t.GroupId is not null).Select(t => t.GroupId!.Value).Distinct().ToList();

        var members = (await context.GroupMembers.AsNoTracking().Where(m => groupIds.Contains(m.GroupId))
            .Select(m => new { m.GroupId, Student = m.Student! }).ToListAsync(cancellationToken))
            .ToLookup(m => m.GroupId, m => m.Student);
        var sheets = (await context.ScoreSheets.AsNoTracking().Where(s => topicIds.Contains(s.TopicId))
            .ToListAsync(cancellationToken)).ToLookup(s => s.TopicId);
        var slots = await context.DefenseSlots.AsNoTracking()
            .Where(s => topicIds.Contains(s.TopicId) && s.Status == DefenseSlotStatus.Active && s.Council!.Status == CouncilStatus.Published)
            .Select(s => new { s.TopicId, Council = s.Council! }).ToListAsync(cancellationToken);
        var councils = slots.GroupBy(s => s.TopicId).ToDictionary(g => g.Key, g => g.First().Council);
        var userIds = councils.Values.SelectMany(c => new[] { c.ChairId, c.SecretaryId }).Distinct().ToList();
        var users = await context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, cancellationToken);
        var theses = (await context.TopicSubmissions.AsNoTracking()
            .Where(s => topicIds.Contains(s.TopicId) && s.Kind == SubmissionKind.Thesis)
            .Select(s => s.TopicId).Distinct().ToListAsync(cancellationToken)).ToHashSet();

        return topics.ToDictionary(t => t.Id, t =>
        {
            var council = councils.GetValueOrDefault(t.Id);
            return new TopicScores
            {
                Students = t.GroupId is { } groupId ? members[groupId].OrderBy(u => u.UserCode).ToList() : [],
                Sheets = sheets[t.Id].ToList(),
                Council = council,
                Chair = council is null ? null : users.GetValueOrDefault(council.ChairId),
                Secretary = council is null ? null : users.GetValueOrDefault(council.SecretaryId),
                HasThesis = theses.Contains(t.Id)
            };
        });
    }

    private IQueryable<ThesisTopic> RunningTopic(Guid topicId) =>
        context.ThesisTopics.Where(t => t.Id == topicId
            && context.ThesisRounds.Any(r => r.Id == t.RoundId && r.Status == RoundStatus.Running));

    public async Task<bool> ConfirmAsync(Guid topicId, Func<TopicScores, bool> isGraded, TopicHistoryEntry history,
        CancellationToken cancellationToken = default)
    {
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Câu UPDATE giữ khóa dòng đề tài: phiếu đang lưu song song phải xong trước (đọc lại thấy), phiếu đến sau thì thấy
        // đề tài đã xác nhận và bị từ chối.
        var locked = await RunningTopic(topicId).Where(t => ScoringStatuses.Contains(t.Status))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UpdatedAt, history.CreatedAt), cancellationToken);
        if (locked == 0) return false;
        var topic = await context.ThesisTopics.AsNoTracking().SingleAsync(t => t.Id == topicId, cancellationToken);
        var scores = await LoadScoresAsync([topic], cancellationToken);
        if (!isGraded(scores[topicId])) return false;
        await context.ThesisTopics.Where(t => t.Id == topicId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TopicStatus.Confirmed), cancellationToken);
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UnconfirmAsync(Guid topicId, TopicHistoryEntry history, CancellationToken cancellationToken = default)
    {
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await RunningTopic(topicId).Where(t => t.Status == TopicStatus.Confirmed)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, TopicStatus.Graded)
                .SetProperty(t => t.UpdatedAt, history.CreatedAt), cancellationToken);
        if (changed == 0) return false;
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> PublishAsync(Guid topicId, bool deadlinePassed, DateTime now, TopicHistoryEntry history,
        Func<TopicSubmission, TopicHistoryEntry> lockHistory, IReadOnlyList<Notification> notifications,
        CancellationToken cancellationToken = default)
    {
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await RunningTopic(topicId)
            .Where(t => t.Status == TopicStatus.Confirmed
                && (t.FinalThesisSubmissionId != null || deadlinePassed)
                && context.TopicSubmissions.Any(s => s.TopicId == t.Id && s.Kind == SubmissionKind.Thesis))
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, TopicStatus.Completed)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken);
        if (changed == 0) return false;

        var latest = await context.TopicSubmissions.AsNoTracking()
            .Where(s => s.TopicId == topicId && s.Kind == SubmissionKind.Thesis)
            .OrderByDescending(s => s.VersionNo).FirstAsync(cancellationToken);
        var autoLocked = await context.ThesisTopics.Where(t => t.Id == topicId && t.FinalThesisSubmissionId == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.FinalThesisSubmissionId, latest.Id)
                .SetProperty(t => t.FinalThesisLockedAt, now), cancellationToken);
        if (autoLocked > 0) context.TopicHistoryEntries.Add(lockHistory(latest));

        context.TopicHistoryEntries.Add(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> AddReminderAsync(IReadOnlyList<ReminderDispatch> dispatches, TopicHistoryEntry history,
        IReadOnlyList<Notification> notifications, CancellationToken cancellationToken = default)
    {
        context.ChangeTracker.Clear();
        context.ReminderDispatches.AddRange(dispatches);
        context.TopicHistoryEntries.Add(history);
        context.Notifications.AddRange(notifications);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // SaveChanges là một transaction; chỉ mục duy nhất của ReminderDispatches chặn hai yêu cầu cùng lúc.
            context.ChangeTracker.Clear();
            var first = dispatches[0];
            var recipients = dispatches.Select(d => d.RecipientUserId).ToList();
            if (await context.ReminderDispatches.AsNoTracking().AnyAsync(d => d.RoundId == first.RoundId
                    && d.Key == first.Key && d.DueDate == first.DueDate && recipients.Contains(d.RecipientUserId), cancellationToken))
                return false;
            throw;
        }
    }
}
