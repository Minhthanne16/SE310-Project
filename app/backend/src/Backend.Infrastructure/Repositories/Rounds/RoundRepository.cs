using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backend.Infrastructure.Repositories.Rounds;

public class RoundRepository(ApplicationDbContext context) : IRoundRepository
{
    private IQueryable<ThesisRound> WithChildren() =>
        context.ThesisRounds.Include(r => r.Milestones).Include(r => r.Participants).ThenInclude(p => p.User).Include(r => r.Topics).Include(r => r.GroupMembers).AsSplitQuery();

    public async Task<IReadOnlyList<ThesisRound>> ListAsync(RoundStatus? status, string? program, string? normalizedSearch, CancellationToken cancellationToken = default)
    {
        var query = WithChildren().AsNoTracking();
        if (status is { } s) query = query.Where(r => r.Status == s);
        if (!string.IsNullOrEmpty(program)) query = query.Where(r => r.Program == program);
        if (!string.IsNullOrEmpty(normalizedSearch)) query = query.Where(r => r.NormalizedName.Contains(normalizedSearch));
        return await query.OrderByDescending(r => r.CreatedAt).ToListAsync(cancellationToken);
    }

    public Task<ThesisRound?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        WithChildren().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<RoundMilestone?> GetMilestoneAsync(Guid roundId, MilestoneKey key, CancellationToken cancellationToken = default) =>
        context.Set<RoundMilestone>().AsNoTracking()
            .FirstOrDefaultAsync(m => m.RoundId == roundId && m.Key == key, cancellationToken);

    public Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var query = context.ThesisRounds.Where(r => r.NormalizedName == normalizedName);
        if (exceptId is { } id) query = query.Where(r => r.Id != id);
        return query.AnyAsync(cancellationToken);
    }

    public async Task AddAsync(ThesisRound round, CancellationToken cancellationToken = default)
    {
        context.ThesisRounds.Add(round);
        await SaveAsync(cancellationToken);
    }

    // shortcut: một khóa cho mọi đợt; chuyển sang khóa theo sinh viên nếu nhập danh sách gây nghẽn.
    private async Task LockParticipationAsync(CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(73100029)", cancellationToken);
    }

    private void Audit(Guid roundId, Guid? actorId, string action, DateTime now, Guid? target = null, string? details = null) =>
        context.RoundAuditEntries.Add(new RoundAuditEntry
        {
            RoundId = roundId, ActorUserId = actorId, Action = action, TargetUserId = target, Details = details, CreatedAt = now
        });

    private static string RoleChanges(bool oldSupervisor, bool oldReviewer, bool oldCommittee,
        bool newSupervisor, bool newReviewer, bool newCommittee) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            before = new { isSupervisor = oldSupervisor, isReviewer = oldReviewer, isCommittee = oldCommittee },
            after = new { isSupervisor = newSupervisor, isReviewer = newReviewer, isCommittee = newCommittee }
        });

    public void AddNotifications(IEnumerable<Notification> notifications) => context.Notifications.AddRange(notifications);

    public void AuditMilestones(Guid roundId, Guid? actorId, DateTime now, string details) =>
        Audit(roundId, actorId, "MilestonesUpdated", now, details: details);

    public async Task StageCouncilDateShiftAsync(Guid roundId, int days, CancellationToken cancellationToken = default)
    {
        foreach (var council in await context.DefenseCouncils.Where(c => c.RoundId == roundId && c.DefenseDate != null).ToListAsync(cancellationToken))
            council.DefenseDate = council.DefenseDate!.Value.AddDays(days);
    }

    public void AuditRegistrationExtended(Guid roundId, Guid? actorId, DateTime now, string details) =>
        Audit(roundId, actorId, "RegistrationExtended", now, details: details);

    public async Task AuditExportAsync(Guid roundId, Guid actorId, DateTime now, string sections, CancellationToken cancellationToken = default)
    {
        Audit(roundId, actorId, "DossierExported", now, details: sections);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> SaveDraftConfigAsync(ThesisRound round, Action<ThesisRound> apply,
        Func<Task>? stageDefaults = null, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockParticipationAsync(cancellationToken);
        var status = await context.ThesisRounds.AsNoTracking()
            .Where(r => r.Id == round.Id)
            .Select(r => (RoundStatus?)r.Status)
            .SingleOrDefaultAsync(cancellationToken);
        if (status != RoundStatus.Draft) return false;

        apply(round);
        if (stageDefaults is not null) await stageDefaults();
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<OpenRoundOutcome> OpenAsync(ThesisRound round, DateTime now, Guid? actorId,
        Func<IReadOnlyList<RoundParticipant>, IReadOnlyList<Notification>> notifications, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockParticipationAsync(cancellationToken);
        if (await context.ThesisRounds.AsNoTracking().Where(r => r.Id == round.Id)
            .Select(r => r.Status).SingleAsync(cancellationToken) != RoundStatus.Draft)
            return new(false, []);
        round.Participants = await context.RoundParticipants.Where(p => p.RoundId == round.Id).ToListAsync(cancellationToken);
        var conflicts = await FindRunningRoundConflictsAsync(round.Id,
            round.Participants.Where(p => p.Kind == ParticipantKind.Student).Select(p => p.UserId).ToList(), cancellationToken);
        if (conflicts.Count > 0) return new(false, conflicts);
        round.Status = RoundStatus.Running;
        round.OpenedAt = now;
        round.UpdatedAt = now;
        context.Notifications.AddRange(notifications(round.Participants));
        Audit(round.Id, actorId, "Opened", now);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(true, []);
    }

    public async Task<PublishTopicsOutcome> PublishTopicsAsync(Guid roundId, Guid? actorId, DateTime now, Func<ThesisRound, bool> inWindow, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Cùng khóa dòng đợt với thêm/sửa/xóa đề tài (TopicRepository): đề tài vừa gửi xong được tính và ghi lịch sử công bố.
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisRounds\" WHERE \"Id\" = {roundId} FOR UPDATE", cancellationToken);
        // Kiểm cửa sổ công bố trên dữ liệu đọc sau khi có khóa: request chờ khóa có thể đã qua hạn.
        if (!inWindow(await WithChildren().AsNoTracking().SingleAsync(r => r.Id == roundId, cancellationToken)))
            return PublishTopicsOutcome.OutsideWindow;
        var topicIds = await context.ThesisTopics.AsNoTracking().Where(t => t.RoundId == roundId).Select(t => t.Id).ToListAsync(cancellationToken);
        if (topicIds.Count == 0) return PublishTopicsOutcome.NoTopics;
        var changed = await context.ThesisRounds.Where(r => r.Id == roundId && r.Status == RoundStatus.Running && r.TopicsPublishedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.TopicsPublishedAt, now).SetProperty(r => r.UpdatedAt, now), cancellationToken);
        if (changed != 1) return PublishTopicsOutcome.NotAvailable;
        context.TopicHistoryEntries.AddRange(topicIds.Select(id => new TopicHistoryEntry
        {
            TopicId = id, ActorUserId = actorId, Category = TopicHistoryCategories.Status, Action = "Công bố danh sách đề tài", CreatedAt = now
        }));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PublishTopicsOutcome.Published;
    }

    public async Task<FinishRoundOutcome> FinishAsync(Guid roundId, DateTime now, Guid? actorId,
        Func<ThesisRound, IReadOnlyList<string>> pendingTopics, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockParticipationAsync(cancellationToken);
        var current = await WithChildren().AsNoTracking().SingleAsync(r => r.Id == roundId, cancellationToken);
        if (current.Status != RoundStatus.Running) return new(false, []);
        var pending = pendingTopics(current);
        if (pending.Count > 0) return new(false, pending);
        var changed = await context.ThesisRounds.Where(r => r.Id == roundId && r.Status == RoundStatus.Running)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Status, RoundStatus.Finished)
                .SetProperty(r => r.FinishedAt, now).SetProperty(r => r.UpdatedAt, now), cancellationToken);
        if (changed != 1) return new(false, []);
        Audit(roundId, actorId, "Finished", now);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(true, []);
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateName(ex))
        {
            // Một yêu cầu khác vừa tạo trùng tên đợt sau bước kiểm tra.
            context.ChangeTracker.Clear();
            throw new DuplicateRoundNameException(ex);
        }
        catch (DbUpdateException) when (_newDefaults is not null)
        {
            // Yêu cầu khác vừa tạo dòng mặc định đầu tiên của chương trình: cập nhật dòng đó rồi lưu lại.
            if (!await AdoptExistingDefaultsAsync(cancellationToken)) throw;
            await SaveAsync(cancellationToken);
        }
        _newDefaults = null;
    }

    // Dòng mặc định đang chờ thêm và cách chép giá trị của yêu cầu này sang dòng đã có.
    private (ProgramRoundDefaults Row, Action<ProgramRoundDefaults> ApplyTo)? _newDefaults;

    private async Task<bool> AdoptExistingDefaultsAsync(CancellationToken cancellationToken)
    {
        var (row, applyTo) = _newDefaults!.Value;
        _newDefaults = null;
        var existing = await context.ProgramRoundDefaults.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Program == row.Program, cancellationToken);
        if (existing is null) return false;
        context.Entry(row).State = EntityState.Detached;
        context.ProgramRoundDefaults.Attach(existing);
        applyTo(existing);
        return true;
    }

    public async Task DeleteAsync(ThesisRound round, CancellationToken cancellationToken = default)
    {
        var roundId = round.Id.ToString();
        var assignments = await context.EvaluationTemplateAssignments
            .Where(a => a.RoundId == roundId).ToListAsync(cancellationToken);
        var history = await context.EvaluationTemplateAssignmentHistory
            .Where(h => h.RoundId == roundId && h.EndedAt == null && !h.IsLegacyUncertain)
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var entry in history) entry.EndedAt = now;
        context.EvaluationTemplateAssignments.RemoveRange(assignments);
        context.ThesisRounds.Remove(round);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AddParticipantsOutcome> AddParticipantsAsync(IReadOnlyList<RoundParticipant> participants, Guid? actorId, DateTime now, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockParticipationAsync(cancellationToken);
        var round = await context.ThesisRounds.AsNoTracking().SingleAsync(r => r.Id == participants[0].RoundId, cancellationToken);
        if (round.Status == RoundStatus.Finished) return new([], [], new HashSet<Guid>(), true);
        var conflicts = round.Status == RoundStatus.Running
            ? await FindRunningRoundConflictsAsync(round.Id,
                participants.Where(p => p.Kind == ParticipantKind.Student).Select(p => p.UserId).ToList(), cancellationToken)
            : [];
        var blocked = conflicts.Select(c => c.UserId).ToHashSet();
        var ids = participants.Select(p => p.UserId).ToList();
        var existing = (await context.RoundParticipants.Where(p => p.RoundId == round.Id && ids.Contains(p.UserId))
            .Select(p => p.UserId).ToListAsync(cancellationToken)).ToHashSet();
        var added = participants.Where(p => !blocked.Contains(p.UserId) && !existing.Contains(p.UserId)).ToList();
        context.RoundParticipants.AddRange(added);
        foreach (var participant in added) Audit(round.Id, actorId, "ParticipantAdded", now, participant.UserId);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(added, conflicts, existing, false);
    }

    public async Task<string?> RemoveParticipantAsync(RoundParticipant participant, Guid? actorId, DateTime now, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockParticipationAsync(cancellationToken);
        var roundStatus = await context.ThesisRounds.AsNoTracking().Where(r => r.Id == participant.RoundId)
            .Select(r => r.Status).SingleAsync(cancellationToken);
        if (roundStatus == RoundStatus.Finished) return "Đợt đã kết thúc nên không sửa được nữa.";
        if (!await context.RoundParticipants.AnyAsync(p => p.Id == participant.Id, cancellationToken))
            return "Người này không còn trong đợt.";
        var blockers = await GetRemovalBlockersAsync(participant.RoundId, [participant], cancellationToken);
        if (blockers.TryGetValue(participant.UserId, out var blocker)) return blocker;
        context.RoundParticipants.Remove(participant);
        Audit(participant.RoundId, actorId, "ParticipantRemoved", now, participant.UserId);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return null;
    }

    public async Task<Dictionary<Guid, string>> GetRemovalBlockersAsync(Guid roundId, IReadOnlyCollection<RoundParticipant> participants, CancellationToken ct = default)
    {
        var ids = participants.Select(p => p.UserId).ToHashSet();
        var studentIds = participants.Where(p => p.Kind == ParticipantKind.Student).Select(p => p.UserId).ToHashSet();
        var blockers = new Dictionary<Guid, string>();
        if (ids.Count == 0) return blockers;

        void Block(Guid? userId, string reason)
        {
            if (userId is { } id && ids.Contains(id)) blockers.TryAdd(id, reason);
        }

        const string groupReason = "Sinh viên đã có bản ghi nhóm trong đợt nên không gỡ được.";
        foreach (var id in await context.GroupMembers.AsNoTracking()
            .Where(m => m.RoundId == roundId && studentIds.Contains(m.StudentId))
            .Select(m => m.StudentId).Distinct().ToListAsync(ct)) Block(id, groupReason);
        foreach (var id in await context.ThesisGroups.AsNoTracking()
            .Where(g => g.RoundId == roundId && studentIds.Contains(g.RepresentativeId))
            .Select(g => g.RepresentativeId).Distinct().ToListAsync(ct)) Block(id, groupReason);

        var topics = await context.ThesisTopics.AsNoTracking().Where(t => t.RoundId == roundId)
            .Select(t => new { t.Title, t.SupervisorId, t.ReviewerId, t.OutlineApprovedById, t.ThesisExtensionGrantedById, t.FinalThesisLockedById, t.IneligibleById })
            .ToListAsync(ct);
        foreach (var topic in topics)
        {
            var reason = $"Người này có dữ liệu ở đề tài “{topic.Title}” nên không gỡ được.";
            Block(topic.SupervisorId, reason);
            Block(topic.ReviewerId, $"Giảng viên đang phản biện đề tài “{topic.Title}” nên không gỡ được khỏi đợt.");
            Block(topic.OutlineApprovedById, reason);
            Block(topic.ThesisExtensionGrantedById, reason);
            Block(topic.FinalThesisLockedById, reason);
            Block(topic.IneligibleById, reason);
        }

        var councils = await context.DefenseCouncils.AsNoTracking()
            .Where(c => c.RoundId == roundId && c.Status != CouncilStatus.Cancelled
                && (ids.Contains(c.ChairId) || ids.Contains(c.SecretaryId)))
            .Select(c => new { c.ChairId, c.SecretaryId }).ToListAsync(ct);
        foreach (var council in councils)
        {
            const string reason = "Giảng viên đang thuộc hội đồng bảo vệ trong đợt nên không gỡ được khỏi đợt.";
            Block(council.ChairId, reason);
            Block(council.SecretaryId, reason);
        }

        var registrations = await (from r in context.TopicRegistrations.AsNoTracking()
            join t in context.ThesisTopics on r.TopicId equals t.Id
            where t.RoundId == roundId
            select new { t.Title, r.RegisteredById, r.CancelledById }).ToListAsync(ct);
        foreach (var registration in registrations)
        {
            var reason = $"Người này có bản ghi đăng ký đề tài “{registration.Title}” nên không gỡ được.";
            Block(registration.RegisteredById, reason);
            Block(registration.CancelledById, reason);
        }

        var submissions = await (from s in context.TopicSubmissions.AsNoTracking()
            join t in context.ThesisTopics on s.TopicId equals t.Id
            where t.RoundId == roundId
            select new { t.Title, s.SubmittedById, s.ReviewedById }).ToListAsync(ct);
        foreach (var submission in submissions)
        {
            var reason = $"Người này có bài nộp/nhận xét của đề tài “{submission.Title}” nên không gỡ được.";
            Block(submission.SubmittedById, reason);
            Block(submission.ReviewedById, reason);
        }

        var revisions = await (from r in context.RevisionRequests.AsNoTracking()
            join t in context.ThesisTopics on r.TopicId equals t.Id
            where t.RoundId == roundId
            select new { t.Title, r.CreatedById, r.ResolvedById }).ToListAsync(ct);
        foreach (var revision in revisions)
        {
            var reason = $"Người này có yêu cầu chỉnh sửa của đề tài “{revision.Title}” nên không gỡ được.";
            Block(revision.CreatedById, reason);
            Block(revision.ResolvedById, reason);
        }

        var histories = await (from h in context.TopicHistoryEntries.AsNoTracking()
            join t in context.ThesisTopics on h.TopicId equals t.Id
            where t.RoundId == roundId
            select new { t.Title, h.ActorUserId }).ToListAsync(ct);
        foreach (var history in histories)
            Block(history.ActorUserId, $"Người này có lịch sử thao tác đề tài “{history.Title}” nên không gỡ được.");

        return blockers;
    }

    public async Task<IReadOnlyList<User>> GetActiveUsersAsync(UserRole role, CancellationToken cancellationToken = default) =>
        await context.Users.AsNoTracking().Where(u => u.Role == role && u.IsActive)
            .OrderBy(u => u.UserCode).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> GetActiveUsersByCodesOrEmailsAsync(UserRole role, IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default)
    {
        var lowered = codes.Select(c => c.ToLowerInvariant()).ToList();
        return await context.Users.AsNoTracking()
            .Where(u => u.Role == role && u.IsActive && (lowered.Contains(u.UserCode.ToLower()) || lowered.Contains(u.Email.ToLower())))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoundConflict>> FindRunningRoundConflictsAsync(Guid exceptRoundId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default)
    {
        if (studentIds.Count == 0) return [];
        return await context.RoundParticipants.AsNoTracking()
            .Where(p => p.Kind == ParticipantKind.Student && studentIds.Contains(p.UserId)
                && p.RoundId != exceptRoundId && p.Round!.Status == RoundStatus.Running)
            .OrderBy(p => p.User!.UserCode)
            .Select(p => new RoundConflict(p.UserId, p.User!.UserCode, p.User.FullName, p.RoundId, p.Round!.Name))
            .ToListAsync(cancellationToken);
    }

    public Task<ProgramRoundDefaults?> GetProgramDefaultsAsync(string program, CancellationToken cancellationToken = default) =>
        context.ProgramRoundDefaults.FirstOrDefaultAsync(d => d.Program == program, cancellationToken);

    public async Task StageProgramGroupSizeAsync(string program, int maxGroupSize, Guid? actorId, DateTime now,
        CancellationToken cancellationToken = default)
    {
        void Apply(ProgramRoundDefaults target)
        {
            target.MaxGroupSize = maxGroupSize;
            target.UpdatedAt = now;
            target.UpdatedById = actorId;
        }

        var defaults = await context.ProgramRoundDefaults.FirstOrDefaultAsync(d => d.Program == program, cancellationToken);
        if (defaults is null)
        {
            defaults = new ProgramRoundDefaults { Program = program };
            context.ProgramRoundDefaults.Add(defaults);
            _newDefaults = (defaults, Apply);
        }
        Apply(defaults);
    }

    public async Task StageProgramGradingDefaultsAsync(ProgramRoundDefaults defaults, CancellationToken cancellationToken = default)
    {
        // Chỉ chép cấu hình điểm; số sinh viên mỗi nhóm có đường lưu riêng (PDR-077).
        void ApplyGrading(ProgramRoundDefaults target)
        {
            target.WeightChair = defaults.WeightChair;
            target.WeightSecretary = defaults.WeightSecretary;
            target.WeightSupervisor = defaults.WeightSupervisor;
            target.WeightReviewer = defaults.WeightReviewer;
            target.DeviationThreshold = defaults.DeviationThreshold;
            target.ExcellentMin = defaults.ExcellentMin;
            target.GoodMin = defaults.GoodMin;
            target.FairMin = defaults.FairMin;
            target.AverageMin = defaults.AverageMin;
            target.UpdatedAt = defaults.UpdatedAt;
            target.UpdatedById = defaults.UpdatedById;
        }

        var existing = await context.ProgramRoundDefaults.FirstOrDefaultAsync(d => d.Program == defaults.Program, cancellationToken);
        if (existing is null)
        {
            context.ProgramRoundDefaults.Add(defaults);
            _newDefaults = (defaults, ApplyGrading);
        }
        else
        {
            ApplyGrading(existing);
        }
    }

    public async Task SaveProgramDefaultsAsync(ProgramRoundDefaults defaults, CancellationToken cancellationToken = default)
    {
        await StageProgramGradingDefaultsAsync(defaults, cancellationToken);
        await SaveAsync(cancellationToken);
    }

    public async Task<LecturerRoleBlockers> GetLecturerRoleBlockersAsync(Guid roundId, CancellationToken cancellationToken = default)
    {
        var supervisors = await context.ThesisTopics.AsNoTracking()
            .Where(t => t.RoundId == roundId)
            .Select(t => t.SupervisorId).Distinct().ToListAsync(cancellationToken);

        var reviewers = await context.ThesisTopics.AsNoTracking()
            .Where(t => t.RoundId == roundId && t.ReviewerId != null)
            .Select(t => t.ReviewerId!.Value).Distinct().ToListAsync(cancellationToken);

        var councils = await context.DefenseCouncils.AsNoTracking()
            .Where(c => c.RoundId == roundId && c.Status != CouncilStatus.Cancelled)
            .Select(c => new { c.ChairId, c.SecretaryId }).ToListAsync(cancellationToken);

        var committees = councils.Select(c => c.ChairId).Concat(councils.Select(c => c.SecretaryId)).ToHashSet();

        return new LecturerRoleBlockers(supervisors.ToHashSet(), reviewers.ToHashSet(), committees);
    }

    public async Task<string?> UpdateLecturerRolesAsync(Guid roundId, Guid userId, bool isSupervisor, bool isReviewer, bool isCommittee, DateTime now, Guid? actorId, CancellationToken cancellationToken = default)
    {
        var participant = await context.RoundParticipants
            .FirstOrDefaultAsync(p => p.RoundId == roundId && p.UserId == userId && p.Kind == ParticipantKind.Lecturer, cancellationToken);
        if (participant is null) return "Giảng viên không có trong đợt.";

        var blockers = await GetLecturerRoleBlockersAsync(roundId, cancellationToken);
        if (!isSupervisor && blockers.SupervisorIds.Contains(userId))
            return "Giảng viên đang hướng dẫn đề tài trong đợt, không thể bỏ vai trò Hướng dẫn.";
        if (!isReviewer && blockers.ReviewerIds.Contains(userId))
            return "Giảng viên đang phản biện đề tài trong đợt, không thể bỏ vai trò Phản biện.";
        if (!isCommittee && blockers.CommitteeIds.Contains(userId))
            return "Giảng viên đang thuộc hội đồng bảo vệ trong đợt, không thể bỏ vai trò Hội đồng.";

        var details = RoleChanges(participant.IsSupervisor, participant.IsReviewer, participant.IsCommittee,
            isSupervisor, isReviewer, isCommittee);
        participant.IsSupervisor = isSupervisor;
        participant.IsReviewer = isReviewer;
        participant.IsCommittee = isCommittee;
        participant.UpdatedAt = now;

        Audit(roundId, actorId, "LecturerRolesUpdated", now, userId, details);
        await context.SaveChangesAsync(cancellationToken);
        return null;
    }

    public async Task SaveLecturerRolesBatchAsync(Guid roundId,
        IReadOnlyList<(Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee)> updates,
        IReadOnlyList<(Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee)> adds,
        DateTime now, Guid? actorId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (updates.Count > 0)
        {
            var userIds = updates.Select(u => u.UserId).ToList();
            var participants = await context.RoundParticipants
                .Where(p => p.RoundId == roundId && p.Kind == ParticipantKind.Lecturer && userIds.Contains(p.UserId))
                .ToListAsync(cancellationToken);
            var updateMap = updates.ToDictionary(u => u.UserId);
            foreach (var p in participants)
            {
                if (updateMap.TryGetValue(p.UserId, out var u))
                {
                    var details = RoleChanges(p.IsSupervisor, p.IsReviewer, p.IsCommittee,
                        u.IsSupervisor, u.IsReviewer, u.IsCommittee);
                    p.IsSupervisor = u.IsSupervisor;
                    p.IsReviewer = u.IsReviewer;
                    p.IsCommittee = u.IsCommittee;
                    p.UpdatedAt = now;
                    Audit(roundId, actorId, "LecturerRolesImported", now, p.UserId, details);
                }
            }
        }

        if (adds.Count > 0)
        {
            var newParticipants = adds.Select(a => new RoundParticipant
            {
                RoundId = roundId,
                UserId = a.UserId,
                Kind = ParticipantKind.Lecturer,
                IsSupervisor = a.IsSupervisor,
                IsReviewer = a.IsReviewer,
                IsCommittee = a.IsCommittee,
                CreatedAt = now,
                UpdatedAt = now
            }).ToList();
            context.RoundParticipants.AddRange(newParticipants);
            foreach (var a in adds)
                Audit(roundId, actorId, "LecturerRolesImported", now, a.UserId,
                    RoleChanges(false, false, false, a.IsSupervisor, a.IsReviewer, a.IsCommittee));
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static bool IsDuplicateName(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } name }
        && name.Contains("NormalizedName", StringComparison.Ordinal);
}
