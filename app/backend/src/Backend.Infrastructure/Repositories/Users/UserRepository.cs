using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backend.Infrastructure.Repositories.Users;

public class UserRepository : IUserRepository
{
    private readonly ApplicationDbContext _context;

    public UserRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Users.FindAsync([id], cancellationToken);
    }

    public async Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);
    }

    public async Task<T> WithLockedUserAsync<T>(Guid id, Func<User?, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        if (_context.Database.IsNpgsql())
            await _context.Database.ExecuteSqlAsync($"SELECT 1 FROM \"Users\" WHERE \"Id\" = {id} FOR UPDATE", cancellationToken);

        // JWT validation may already have tracked a snapshot before the lock was acquired.
        var tracked = _context.Users.Local.FirstOrDefault(u => u.Id == id);
        if (tracked is not null)
            await _context.Entry(tracked).ReloadAsync(cancellationToken);
        var user = await GetByIdAsync(id, cancellationToken);
        var result = await operation(user);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Users.AsNoTracking().OrderBy(u => u.UserCode).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<Guid>> GetUserIdsWithRelatedDataAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        // Thông báo, đề tài (GVHD), nhóm và bài nộp. Phiếu điểm, phân công... chưa được xây; khi thêm bảng đó, bổ sung truy vấn tại đây.
        var recipients = await _context.Notifications
            .Where(n => userIds.Contains(n.RecipientUserId))
            .Select(n => n.RecipientUserId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var senders = await _context.Notifications
            .Where(n => n.SenderUserId != null && userIds.Contains(n.SenderUserId.Value))
            .Select(n => n.SenderUserId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        var supervisors = await _context.ThesisTopics
            .Where(t => userIds.Contains(t.SupervisorId))
            .Select(t => t.SupervisorId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var members = await _context.GroupMembers
            .Where(m => userIds.Contains(m.StudentId))
            .Select(m => m.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var submitters = await _context.TopicSubmissions
            .Where(s => userIds.Contains(s.SubmittedById))
            .Select(s => s.SubmittedById)
            .Distinct()
            .ToListAsync(cancellationToken);
        // Phân công phản biện (PDR-062) và thành viên hội đồng (P06): tài khoản có phân công chỉ bị vô hiệu hóa.
        var reviewers = await _context.ThesisTopics
            .Where(t => t.ReviewerId != null && userIds.Contains(t.ReviewerId.Value))
            .Select(t => t.ReviewerId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        var chairs = await _context.DefenseCouncils.Where(c => userIds.Contains(c.ChairId))
            .Select(c => c.ChairId).Distinct().ToListAsync(cancellationToken);
        var secretaries = await _context.DefenseCouncils.Where(c => userIds.Contains(c.SecretaryId))
            .Select(c => c.SecretaryId).Distinct().ToListAsync(cancellationToken);
        var participants = await _context.RoundParticipants.Where(p => userIds.Contains(p.UserId))
            .Select(p => p.UserId).Distinct().ToListAsync(cancellationToken);
        var representatives = await _context.ThesisGroups.Where(g => userIds.Contains(g.RepresentativeId))
            .Select(g => g.RepresentativeId).Distinct().ToListAsync(cancellationToken);
        var revisionAuthors = await _context.RevisionRequests.Where(r => userIds.Contains(r.CreatedById))
            .Select(r => r.CreatedById).Distinct().ToListAsync(cancellationToken);
        // Phiếu điểm (P07): người chấm và người nhập.
        var graders = await _context.ScoreSheets.Where(s => userIds.Contains(s.GraderId) || userIds.Contains(s.EnteredById))
            .Select(s => new[] { s.GraderId, s.EnteredById }).ToListAsync(cancellationToken);
        // Giữ chỗ (PDR-068), bảng thông báo (P08) và lịch sử thao tác (PDR-082 / A06).
        var reservations = await _context.TopicReservations.Where(r => userIds.Contains(r.StudentId) || userIds.Contains(r.CreatedById))
            .Select(r => new[] { r.StudentId, r.CreatedById }).ToListAsync(cancellationToken);
        var postSenders = await _context.NotificationPosts.Where(p => userIds.Contains(p.SenderId))
            .Select(p => p.SenderId).Distinct().ToListAsync(cancellationToken);
        var topicActors = await _context.TopicHistoryEntries.Where(h => h.ActorUserId != null && userIds.Contains(h.ActorUserId.Value))
            .Select(h => h.ActorUserId!.Value).Distinct().ToListAsync(cancellationToken);
        var roundAudits = await _context.RoundAuditEntries
            .Where(a => (a.ActorUserId != null && userIds.Contains(a.ActorUserId.Value)) || (a.TargetUserId != null && userIds.Contains(a.TargetUserId.Value)))
            .Select(a => new[] { a.ActorUserId, a.TargetUserId }).ToListAsync(cancellationToken);
        // PDR-082: Created chỉ miễn cho tài khoản được tạo; actor vẫn đã có hoạt động quản trị.
        var userAudits = await _context.UserAuditEntries
            .Where(a => userIds.Contains(a.ActorUserId) || (a.Action != UserAuditActions.Created && userIds.Contains(a.TargetUserId)))
            .Select(a => new { a.ActorUserId, a.TargetUserId, a.Action }).ToListAsync(cancellationToken);

        return recipients.Concat(senders).Concat(supervisors).Concat(members).Concat(submitters).Concat(reviewers)
            .Concat(chairs).Concat(secretaries).Concat(participants).Concat(representatives).Concat(revisionAuthors)
            .Concat(graders.SelectMany(g => g).Where(userIds.Contains))
            .Concat(reservations.SelectMany(r => r).Where(userIds.Contains))
            .Concat(postSenders).Concat(topicActors)
            .Concat(roundAudits.SelectMany(a => a).Where(id => id.HasValue && userIds.Contains(id.Value)).Select(id => id!.Value))
            .Concat(userAudits.Select(a => a.ActorUserId).Where(userIds.Contains))
            .Concat(userAudits.Where(a => a.Action != UserAuditActions.Created).Select(a => a.TargetUserId).Where(userIds.Contains))
            .ToHashSet();
    }

    public async Task<IReadOnlySet<string>> GetExistingUserCodesAsync(IReadOnlyCollection<string> userCodes, CancellationToken cancellationToken = default)
    {
        if (userCodes.Count == 0) return new HashSet<string>();
        return (await _context.Users
            .Where(u => userCodes.Contains(u.UserCode))
            .Select(u => u.UserCode)
            .ToListAsync(cancellationToken)).ToHashSet();
    }

    public async Task<IReadOnlySet<string>> GetExistingEmailsAsync(IReadOnlyCollection<string> normalizedEmails, CancellationToken cancellationToken = default)
    {
        if (normalizedEmails.Count == 0) return new HashSet<string>();
        return (await _context.Users
            .Where(u => normalizedEmails.Contains(u.Email))
            .Select(u => u.Email)
            .ToListAsync(cancellationToken)).ToHashSet();
    }

    public async Task AddRangeAsync(IReadOnlyCollection<User> users, IReadOnlyCollection<UserAuditEntry> audits, CancellationToken cancellationToken = default)
    {
        await _context.Users.AddRangeAsync(users, cancellationToken);
        await _context.UserAuditEntries.AddRangeAsync(audits, cancellationToken);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Một yêu cầu khác vừa tạo trùng mã/email sau bước kiểm tra; không lưu dòng nào.
            _context.ChangeTracker.Clear();
            throw new DuplicateUserException(ex);
        }
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        EnsureTracked(user);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task AddAsync(User user, UserAuditEntry audit, CancellationToken cancellationToken = default)
    {
        _context.Users.Add(user);
        _context.UserAuditEntries.Add(audit);
        await SaveCheckingDuplicatesAsync(cancellationToken);
    }

    public async Task UpdateAsync(User user, UserAuditEntry audit, CancellationToken cancellationToken = default)
    {
        EnsureTracked(user);
        _context.UserAuditEntries.Add(audit);
        await SaveCheckingDuplicatesAsync(cancellationToken);
    }

    public async Task DeleteAsync(User user, UserAuditEntry audit, CancellationToken cancellationToken = default)
    {
        _context.Users.Remove(user);
        _context.UserAuditEntries.Add(audit);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserAuditEntry>> GetAuditAsync(Guid targetUserId, CancellationToken cancellationToken = default)
    {
        return await _context.UserAuditEntries.AsNoTracking()
            .Where(a => a.TargetUserId == targetUserId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0) return new Dictionary<Guid, string>();
        var ids = userIds.Distinct().ToList();
        return await _context.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
    }

    private void EnsureTracked(User user)
    {
        if (_context.Entry(user).State == EntityState.Detached)
            throw new InvalidOperationException("Load the user from the current repository before updating it.");
    }

    private async Task SaveCheckingDuplicatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Một yêu cầu khác vừa dùng mã/email này sau bước kiểm tra; không lưu gì.
            _context.ChangeTracker.Clear();
            throw new DuplicateUserException(ex);
        }
    }
}
