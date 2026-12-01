using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backend.Infrastructure.Repositories.Evaluations;

public class ScoreSheetRepository(ApplicationDbContext context) : IScoreSheetRepository
{
    private static readonly TopicStatus[] ScoringStatuses =
        [TopicStatus.Registered, TopicStatus.InProgress, TopicStatus.Grading, TopicStatus.Graded, TopicStatus.Deviation];

    public async Task<ScoreContext?> LoadAsync(Guid topicId, CancellationToken cancellationToken = default)
    {
        var topic = await context.ThesisTopics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == topicId, cancellationToken);
        if (topic is null) return null;
        var round = await context.ThesisRounds.AsNoTracking().Include(r => r.Milestones)
            .SingleAsync(r => r.Id == topic.RoundId, cancellationToken);

        var students = topic.GroupId is { } groupId
            ? await context.GroupMembers.AsNoTracking().Where(m => m.GroupId == groupId)
                .Select(m => m.Student!).OrderBy(u => u.UserCode).ToListAsync(cancellationToken)
            : [];
        var hasFinal = await context.TopicSubmissions.AsNoTracking()
            .AnyAsync(s => s.TopicId == topicId && s.Kind == SubmissionKind.Final, cancellationToken);
        // Lượt có hiệu lực trong hội đồng đã công bố (PDR-016); hội đồng Nháp chưa cho Giảng viên thấy.
        var council = await context.DefenseSlots.AsNoTracking()
            .Where(s => s.TopicId == topicId && s.Status == DefenseSlotStatus.Active && s.Council!.Status == CouncilStatus.Published)
            .Select(s => s.Council!).FirstOrDefaultAsync(cancellationToken);

        var roundKey = round.Id.ToString();
        var assignments = await context.EvaluationTemplateAssignments.AsNoTracking()
            .Where(a => a.RoundId == roundKey).ToListAsync(cancellationToken);
        var sheets = await context.ScoreSheets.AsNoTracking().Include(s => s.Items)
            .Where(s => s.TopicId == topicId).ToListAsync(cancellationToken);
        var sheetIds = sheets.Select(s => s.Id).ToList();
        var logs = sheetIds.Count == 0 ? [] : await context.ScoreSheetLogs.AsNoTracking()
            .Where(l => sheetIds.Contains(l.SheetId)).ToListAsync(cancellationToken);

        var templateIds = assignments.Select(a => a.TemplateId).Concat(sheets.Select(s => s.TemplateId)).Distinct().ToList();
        var templates = await context.EvaluationTemplates.AsNoTracking()
            .Include(t => t.Criteria).ThenInclude(c => c.SubCriteria).AsSplitQuery()
            .Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);

        var userIds = new HashSet<Guid> { topic.SupervisorId };
        if (topic.ReviewerId is { } reviewerId) userIds.Add(reviewerId);
        if (council is not null)
        {
            userIds.Add(council.ChairId);
            userIds.Add(council.SecretaryId);
        }
        foreach (var sheet in sheets)
        {
            userIds.Add(sheet.GraderId);
            userIds.Add(sheet.EnteredById);
        }
        foreach (var log in logs) userIds.Add(log.ActorUserId);
        var users = await context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, cancellationToken);

        return new ScoreContext
        {
            Topic = topic,
            Round = round,
            Students = students,
            HasFinal = hasFinal,
            Council = council,
            AssignedTemplates = assignments.Where(a => templates.ContainsKey(a.TemplateId))
                .ToDictionary(a => a.Role, a => templates[a.TemplateId]),
            Templates = templates,
            Sheets = sheets,
            Logs = logs,
            Users = users
        };
    }

    public async Task<ScoreWriteOutcome> SaveAsync(ScoreSheetWrite write, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var outcome = await WriteAsync(write, cancellationToken);
        if (outcome != ScoreWriteOutcome.Saved)
        {
            context.ChangeTracker.Clear();
            await transaction.RollbackAsync(CancellationToken.None);
            return outcome;
        }
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await UpdateGradingStatusAsync(write, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            || ex.InnerException?.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal) == true)
        {
            // Phiếu cùng (đề tài, SV, vai trò) vừa được tạo song song: chỉ mục duy nhất chặn bản thứ hai.
            context.ChangeTracker.Clear();
            await transaction.RollbackAsync(CancellationToken.None);
            return ScoreWriteOutcome.VersionConflict;
        }
        await transaction.CommitAsync(cancellationToken);
        return ScoreWriteOutcome.Saved;
    }

    // PDR-049: đủ bốn điểm cho mọi SV thì Đã cho điểm hoặc Có lệch điểm. Chạy sau câu UPDATE giữ khóa dòng đề tài nên hai
    // phiếu lưu song song không cùng bỏ sót phiếu của nhau.
    private async Task UpdateGradingStatusAsync(ScoreSheetWrite write, CancellationToken cancellationToken)
    {
        var sheets = await context.ScoreSheets.AsNoTracking().Where(s => s.TopicId == write.TopicId).ToListAsync(cancellationToken);
        var next = write.GradingStatus(sheets);
        var current = await context.ThesisTopics.AsNoTracking().Where(t => t.Id == write.TopicId)
            .Select(t => t.Status).SingleAsync(cancellationToken);
        if (current == next || current is not (TopicStatus.Grading or TopicStatus.Graded or TopicStatus.Deviation)) return;
        await context.ThesisTopics.Where(t => t.Id == write.TopicId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, next).SetProperty(t => t.UpdatedAt, write.Now), cancellationToken);
        context.TopicHistoryEntries.Add(new TopicHistoryEntry
        {
            TopicId = write.TopicId,
            ActorUserId = write.ActorId,
            Category = TopicHistoryCategories.Status,
            Action = "Cập nhật trạng thái chấm điểm",
            Detail = $"{GradingLabel(current)} → {GradingLabel(next)}",
            CreatedAt = write.Now
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string GradingLabel(TopicStatus status) => status switch
    {
        TopicStatus.Graded => "Đã cho điểm",
        TopicStatus.Deviation => "Có lệch điểm",
        _ => "Đang cho điểm"
    };

    private async Task<ScoreWriteOutcome> WriteAsync(ScoreSheetWrite write, CancellationToken cancellationToken)
    {
        var templateRole = write.Role switch
        {
            ScoreRole.Supervisor => GradingRole.Supervisor,
            ScoreRole.Reviewer => GradingRole.Reviewer,
            _ => GradingRole.Committee
        };
        if (context.Database.IsNpgsql())
        {
            // Khóa chia sẻ cùng khóa mà đổi/gỡ gán mẫu giữ độc quyền (EvaluationTemplateRepository.WithAssignmentLockAsync):
            // lưu phiếu và đổi mẫu không chen nhau (PDR-026); nhiều phiếu vẫn lưu song song.
            var lockKey = $"evaluation-assignment:{(int)templateRole}:{write.RoundKey}";
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({lockKey}, 0))", cancellationToken);
        }
        if (write.ExpectedVersion is null)
        {
            var assigned = await context.EvaluationTemplateAssignments.AsNoTracking()
                .Where(a => a.RoundId == write.RoundKey && a.Role == templateRole)
                .Select(a => (Guid?)a.TemplateId).FirstOrDefaultAsync(cancellationToken);
            if (assigned != write.TemplateId) return ScoreWriteOutcome.TemplateChanged;
        }

        // Một câu UPDATE có điều kiện trên đề tài: còn ở giai đoạn chấm, người nhập đúng là GVHD/GVPB hiện tại. Với phiếu
        // phản biện, đặt dấu khóa PDR-023 trong cùng transaction (PDR-062 mục 7); đổi GVPB song song chỉ một bên thắng.
        var topics = context.ThesisTopics.Where(t => t.Id == write.TopicId && ScoringStatuses.Contains(t.Status));
        var updated = write.Role switch
        {
            ScoreRole.Reviewer => await topics.Where(t => t.ReviewerId == write.ActorId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReviewerFirstScoredAt, t => t.ReviewerFirstScoredAt ?? write.Now), cancellationToken),
            ScoreRole.Supervisor => await topics.Where(t => t.SupervisorId == write.ActorId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UpdatedAt, t => t.UpdatedAt), cancellationToken),
            _ => await topics.ExecuteUpdateAsync(s => s.SetProperty(t => t.UpdatedAt, t => t.UpdatedAt), cancellationToken)
        };
        if (updated == 0)
        {
            var stillScoring = await context.ThesisTopics.AnyAsync(t => t.Id == write.TopicId && ScoringStatuses.Contains(t.Status), cancellationToken);
            return stillScoring ? ScoreWriteOutcome.NotAssigned : ScoreWriteOutcome.TopicLocked;
        }

        if (write.CouncilId is { } councilId)
        {
            // Dấu khóa PDR-018/019/020 của hội đồng đặt ở phiếu hội đồng đầu tiên; điều kiện kiểm lại người nhập, người chấm
            // và lượt bảo vệ còn hiệu lực trong cùng câu lệnh.
            var graderIsChair = write.Role == ScoreRole.Chair;
            var councilUpdated = await context.DefenseCouncils
                .Where(c => c.Id == councilId && c.Status == CouncilStatus.Published
                    && (write.ChairEditing ? c.ChairId == write.ActorId : c.SecretaryId == write.ActorId)
                    && (graderIsChair ? c.ChairId == write.GraderId : c.SecretaryId == write.GraderId)
                    && context.DefenseSlots.Any(s => s.CouncilId == c.Id && s.TopicId == write.TopicId && s.Status == DefenseSlotStatus.Active))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.FirstScoredAt, c => c.FirstScoredAt ?? write.Now), cancellationToken);
            if (councilUpdated == 0) return ScoreWriteOutcome.CouncilChanged;
        }

        // PDR-049: điểm đầu tiên chuyển đề tài sang `Đang cho điểm`.
        var started = await context.ThesisTopics
            .Where(t => t.Id == write.TopicId && (t.Status == TopicStatus.Registered || t.Status == TopicStatus.InProgress))
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, TopicStatus.Grading)
                .SetProperty(t => t.UpdatedAt, write.Now), cancellationToken);
        if (started > 0)
        {
            context.TopicHistoryEntries.Add(new TopicHistoryEntry
            {
                TopicId = write.TopicId,
                ActorUserId = write.ActorId,
                Category = TopicHistoryCategories.Status,
                Action = "Bắt đầu cho điểm",
                Detail = "Đang thực hiện → Đang cho điểm",
                CreatedAt = write.Now
            });
        }

        Guid sheetId;
        if (write.ExpectedVersion is not { } expected)
        {
            var sheet = new ScoreSheet
            {
                TopicId = write.TopicId,
                StudentId = write.StudentId,
                Role = write.Role,
                GraderId = write.GraderId,
                EnteredById = write.ActorId,
                CouncilId = write.CouncilId,
                TemplateId = write.TemplateId,
                Total = write.Total,
                MaxScore = write.MaxScore,
                Score = write.Score,
                CreatedAt = write.Now,
                Items = write.Items.Select(i => new ScoreSheetItem { SubCriterionId = i.SubCriterionId, Score = i.Score }).ToList()
            };
            foreach (var item in sheet.Items) item.SheetId = sheet.Id;
            context.ScoreSheets.Add(sheet);
            sheetId = sheet.Id;
        }
        else
        {
            sheetId = await context.ScoreSheets.Where(s => s.TopicId == write.TopicId && s.StudentId == write.StudentId && s.Role == write.Role)
                .Select(s => s.Id).SingleAsync(cancellationToken);
            // Sửa có điều kiện theo phiên bản: hai người sửa cùng lúc chỉ một bên thắng.
            var changed = await context.ScoreSheets.Where(s => s.Id == sheetId && s.Version == expected)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Version, x => x.Version + 1)
                    .SetProperty(x => x.Total, write.Total)
                    .SetProperty(x => x.Score, write.Score)
                    .SetProperty(x => x.EnteredById, write.ActorId)
                    .SetProperty(x => x.UpdatedAt, write.Now), cancellationToken);
            if (changed == 0) return ScoreWriteOutcome.VersionConflict;
            await context.ScoreSheetItems.Where(i => i.SheetId == sheetId).ExecuteDeleteAsync(cancellationToken);
            context.ScoreSheetItems.AddRange(write.Items.Select(i => new ScoreSheetItem { SheetId = sheetId, SubCriterionId = i.SubCriterionId, Score = i.Score }));
        }

        context.ScoreSheetLogs.Add(new ScoreSheetLog
        {
            SheetId = sheetId,
            ActorUserId = write.ActorId,
            Action = write.ExpectedVersion is null ? ScoreSheetActions.Created : ScoreSheetActions.Updated,
            PreviousScore = write.PreviousScore,
            NewScore = write.Score,
            Detail = write.LogDetail,
            CreatedAt = write.Now
        });
        return ScoreWriteOutcome.Saved;
    }
}
