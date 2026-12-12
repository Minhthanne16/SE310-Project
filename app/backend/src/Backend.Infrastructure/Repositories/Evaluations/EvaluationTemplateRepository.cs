using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backend.Infrastructure.Repositories.Evaluations;

public class EvaluationTemplateRepository(ApplicationDbContext context) : IEvaluationTemplateRepository
{
    private IQueryable<EvaluationTemplate> WithCriteria() =>
        context.EvaluationTemplates
            .Include(t => t.Criteria.OrderBy(c => c.SortOrder))
            .ThenInclude(c => c.SubCriteria.OrderBy(s => s.SortOrder))
            .AsSplitQuery();

    public async Task<IReadOnlyList<EvaluationTemplate>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await WithCriteria().AsNoTracking().OrderBy(t => t.CreatedAt).ToListAsync(cancellationToken);

    public Task<EvaluationTemplate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        WithCriteria().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<T> WithTemplateLockAsync<T>(Guid templateId, Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (context.Database.IsNpgsql())
        {
            await context.EvaluationTemplates.FromSqlInterpolated($"SELECT * FROM \"EvaluationTemplates\" WHERE \"Id\" = {templateId} FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken);
        }
        var result = await action();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<T> WithAssignmentLockAsync<T>(string roundId, GradingRole role, Guid? targetTemplateId, Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (context.Database.IsNpgsql())
        {
            // Always acquire the round/role lock before any template rows, in ID order.
            var lockKey = $"evaluation-assignment:{(int)role}:{roundId}";
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);
            var currentId = await context.EvaluationTemplateAssignments.AsNoTracking()
                .Where(a => a.RoundId == roundId && a.Role == role)
                .Select(a => (Guid?)a.TemplateId).SingleOrDefaultAsync(cancellationToken);
            foreach (var id in new[] { currentId, targetTemplateId }.OfType<Guid>().Distinct().Order())
            {
                await context.EvaluationTemplates.FromSqlInterpolated($"SELECT * FROM \"EvaluationTemplates\" WHERE \"Id\" = {id} FOR UPDATE")
                    .AsNoTracking().ToListAsync(cancellationToken);
            }
        }
        var result = await action();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<EvaluationTemplateAssignmentHistory>> GetAssignmentHistoryAsync(Guid? templateId, CancellationToken cancellationToken = default)
    {
        var query = context.EvaluationTemplateAssignmentHistory.AsNoTracking();
        if (templateId is { } id) query = query.Where(h => h.TemplateId == id);
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<bool> RoundExistsAsync(string roundId, CancellationToken cancellationToken = default) =>
        Guid.TryParse(roundId, out var roundGuid)
        && await context.ThesisRounds.AsNoTracking().AnyAsync(r => r.Id == roundGuid, cancellationToken);

    public void AddStatusChange(EvaluationTemplateStatusChange change) => context.EvaluationTemplateStatusChanges.Add(change);

    public async Task<IReadOnlyList<EvaluationTemplateStatusChange>> GetStatusHistoryAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        await context.EvaluationTemplateStatusChanges.AsNoTracking().Include(c => c.Actor)
            .Where(c => c.TemplateId == templateId).OrderByDescending(c => c.CreatedAt).ToListAsync(cancellationToken);

    public Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var query = context.EvaluationTemplates.Where(t => t.NormalizedName == normalizedName);
        if (exceptId is { } id) query = query.Where(t => t.Id != id);
        return query.AnyAsync(cancellationToken);
    }

    public async Task AddAsync(EvaluationTemplate template, CancellationToken cancellationToken = default)
    {
        context.EvaluationTemplates.Add(template);
        await SaveAsync(cancellationToken);
    }

    public async Task UpdateAsync(EvaluationTemplate template, IReadOnlyList<EvaluationCriterion>? criteria, CancellationToken cancellationToken = default)
    {
        if (criteria is not null)
        {
            // Đánh dấu rõ Added/Deleted: khóa Guid đã có giá trị nên EF không tự coi là bản ghi mới.
            context.EvaluationCriteria.RemoveRange(template.Criteria);
            context.EvaluationCriteria.AddRange(criteria);
            template.Criteria = criteria.ToList();
        }
        await SaveAsync(cancellationToken);
    }

    public async Task DeleteAsync(EvaluationTemplate template, CancellationToken cancellationToken = default)
    {
        context.EvaluationTemplates.Remove(template);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EvaluationTemplateAssignment>> GetAssignmentsAsync(string? roundId, CancellationToken cancellationToken = default)
    {
        var query = context.EvaluationTemplateAssignments.AsNoTracking().Include(a => a.Template).AsQueryable();
        if (roundId is not null) query = query.Where(a => a.RoundId == roundId);
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EvaluationTemplateAssignment>> GetAssignmentsOfTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        await context.EvaluationTemplateAssignments.AsNoTracking().Where(a => a.TemplateId == templateId).ToListAsync(cancellationToken);

    public Task<EvaluationTemplateAssignment?> GetAssignmentAsync(string roundId, GradingRole role, CancellationToken cancellationToken = default) =>
        context.EvaluationTemplateAssignments.FirstOrDefaultAsync(a => a.RoundId == roundId && a.Role == role, cancellationToken);

    public async Task SaveAssignmentAsync(EvaluationTemplateAssignment assignment, DateTime now, CancellationToken cancellationToken = default)
    {
        var template = await context.EvaluationTemplates.SingleAsync(t => t.Id == assignment.TemplateId, cancellationToken);
        template.IsVersionLocked = true;
        await EndAssignmentHistoryAsync(assignment, now, cancellationToken);
        context.EvaluationTemplateAssignmentHistory.Add(new EvaluationTemplateAssignmentHistory
        {
            TemplateId = assignment.TemplateId,
            RoundId = assignment.RoundId,
            Role = assignment.Role,
            CreatedAt = now
        });
        if (context.Entry(assignment).State == EntityState.Detached) context.EvaluationTemplateAssignments.Add(assignment);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAssignmentAsync(EvaluationTemplateAssignment assignment, DateTime now, CancellationToken cancellationToken = default)
    {
        await EndAssignmentHistoryAsync(assignment, now, cancellationToken);
        context.EvaluationTemplateAssignments.Remove(assignment);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> HasScoreSheetsAsync(string roundId, GradingRole role, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(roundId, out var roundGuid)) return false;
        var sheets = context.ScoreSheets.Where(s => context.ThesisTopics.Any(t => t.Id == s.TopicId && t.RoundId == roundGuid));
        sheets = role switch
        {
            GradingRole.Supervisor => sheets.Where(s => s.Role == ScoreRole.Supervisor),
            GradingRole.Reviewer => sheets.Where(s => s.Role == ScoreRole.Reviewer),
            _ => sheets.Where(s => s.Role == ScoreRole.Chair || s.Role == ScoreRole.Secretary)
        };
        return await sheets.AnyAsync(cancellationToken);
    }

    public async Task<bool> IsRoundFinishedAsync(string roundId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(roundId, out var roundGuid)) return false;
        if (context.Database.IsNpgsql())
        {
            await context.ThesisRounds.FromSqlInterpolated($"SELECT * FROM \"ThesisRounds\" WHERE \"Id\" = {roundGuid} FOR SHARE")
                .AsNoTracking().Select(r => r.Id).ToListAsync(cancellationToken);
        }
        return await context.ThesisRounds.AsNoTracking()
            .AnyAsync(r => r.Id == roundGuid && r.Status == RoundStatus.Finished, cancellationToken);
    }

    private async Task EndAssignmentHistoryAsync(EvaluationTemplateAssignment assignment, DateTime now, CancellationToken cancellationToken)
    {
        var history = await context.EvaluationTemplateAssignmentHistory.SingleOrDefaultAsync(h =>
            h.RoundId == assignment.RoundId && h.Role == assignment.Role &&
            h.EndedAt == null && !h.IsLegacyUncertain, cancellationToken);
        if (history is not null) history.EndedAt = now;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_EvaluationTemplates_NormalizedName"
        })
        {
            // Một yêu cầu khác vừa tạo trùng tên mẫu sau bước kiểm tra.
            context.ChangeTracker.Clear();
            throw new DuplicateEvaluationTemplateNameException(ex);
        }
    }
}
