using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Topics;

public class GroupRepository(ApplicationDbContext context) : IGroupRepository
{
    private IQueryable<ThesisGroup> WithMembers() =>
        context.ThesisGroups.AsNoTracking().Include(g => g.Members).ThenInclude(m => m.Student);

    public Task<ThesisGroup?> GetByStudentAsync(Guid roundId, Guid studentId, CancellationToken cancellationToken = default) =>
        WithMembers().FirstOrDefaultAsync(g => g.RoundId == roundId && g.Members.Any(m => m.StudentId == studentId), cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetGroupedStudentIdsAsync(Guid roundId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default)
    {
        if (studentIds.Count == 0) return new HashSet<Guid>();
        return (await context.GroupMembers
            .Where(m => m.RoundId == roundId && studentIds.Contains(m.StudentId))
            .Select(m => m.StudentId)
            .ToListAsync(cancellationToken)).ToHashSet();
    }

    public Task<ThesisTopic?> GetTopicOfGroupAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        context.ThesisTopics.AsNoTracking().Include(t => t.Supervisor)
            .FirstOrDefaultAsync(t => t.GroupId == groupId && t.Status != TopicStatus.Cancelled, cancellationToken);

    public async Task<IReadOnlyList<(TopicRegistration Registration, ThesisTopic Topic)>> ListRegistrationsAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        var rows = await context.TopicRegistrations.AsNoTracking()
            .Where(r => r.GroupId == groupId)
            .Join(context.ThesisTopics.AsNoTracking(), r => r.TopicId, t => t.Id, (r, t) => new { r, t })
            .ToListAsync(cancellationToken);
        return rows.OrderByDescending(x => x.r.CreatedAt).Select(x => (x.r, x.t)).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, ThesisGroup>> GetGroupsAsync(IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken = default)
    {
        if (groupIds.Count == 0) return new Dictionary<Guid, ThesisGroup>();
        return await WithMembers().Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, cancellationToken);
    }

    public async Task<ProposalCreateOutcome> CreateProposalAsync(ThesisGroup group, bool newGroup, ThesisTopic proposal,
        Func<bool>? registrationClosed = null, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                if (registrationClosed?.Invoke() == true)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    return ProposalCreateOutcome.RegistrationClosed;
                }
                // Lượt trước đã nối đề tài với User đang được theo dõi; gắn lại cả đồ thị sẽ chèn trùng tài khoản.
                proposal.Supervisor = null;
                if (newGroup)
                {
                    foreach (var member in group.Members) member.Student = null;
                    context.ThesisGroups.Add(group);
                }
                proposal.Number = (await context.ThesisTopics.Where(t => t.RoundId == proposal.RoundId)
                    .MaxAsync(t => (int?)t.Number, cancellationToken) ?? 0) + 1;
                context.ThesisTopics.Add(proposal);
                // EF graph fixup can attach the existing supervisor as Added when resubmitting into a detached group.
                if (proposal.Supervisor is { } supervisor && context.Entry(supervisor).State == EntityState.Added)
                    context.Entry(supervisor).State = EntityState.Unchanged;
                await context.SaveChangesAsync(cancellationToken);
                if (newGroup)
                {
                    await SupersedeInvitesAsync(proposal.RoundId, group.Members.Select(m => m.StudentId).ToList(), null, proposal.CreatedAt, cancellationToken);
                    await context.SaveChangesAsync(cancellationToken);
                }
                await transaction.CommitAsync(cancellationToken);
                return ProposalCreateOutcome.Created;
            }
            catch (DbUpdateException ex) when (UniqueViolation(ex, "IX_GroupMembers_RoundId_StudentId"))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Reset();
                return ProposalCreateOutcome.MemberTaken;
            }
            catch (Exception ex) when (Deadlock(ex))
            {
                // Hai giao dịch cùng chèn thành viên nhóm theo thứ tự khác nhau: PostgreSQL hủy một bên, bên kia giữ nhóm.
                await transaction.RollbackAsync(CancellationToken.None);
                Reset();
                return ProposalCreateOutcome.MemberTaken;
            }
            catch (DbUpdateException ex) when (UniqueViolation(ex, "IX_ThesisTopics_ActiveGroupId"))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Reset();
                return ProposalCreateOutcome.GroupHasTopic;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Reset();
            }
        }

        return ProposalCreateOutcome.GroupHasTopic;
    }

    public async Task<RegisterOutcome> RegisterAsync(ThesisGroup group, bool newGroup, Guid topicId, TopicRegistration registration,
        TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, Func<bool>? registrationClosed = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await LockTopicAsync(topicId, cancellationToken);
            if (registrationClosed?.Invoke() == true)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegisterOutcome.RegistrationClosed;
            }
            if (newGroup)
            {
                // Chỉ mục duy nhất (RoundId, StudentId) của GroupMembers chặn sinh viên vào hai nhóm.
                context.ThesisGroups.Add(group);
                await context.SaveChangesAsync(cancellationToken);
            }

            // Chỉ nhận khi đề tài còn trống: request thứ hai chờ khóa dòng rồi thấy 0 dòng.
            // Chỉ mục duy nhất GroupId của ThesisTopics chặn một nhóm giữ hai đề tài.
            var claimed = await context.ThesisTopics
                .Where(t => t.Id == topicId && t.GroupId == null && t.Status == TopicStatus.NotRegistered)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.GroupId, group.Id)
                    .SetProperty(t => t.Status, TopicStatus.Registered)
                    .SetProperty(t => t.UpdatedAt, registration.CreatedAt), cancellationToken);
            if (claimed == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                Reset();
                return RegisterOutcome.TopicTaken;
            }

            if (newGroup)
                await SupersedeInvitesAsync(group.RoundId, group.Members.Select(m => m.StudentId).ToList(), null, registration.CreatedAt, cancellationToken, topicId);
            context.TopicRegistrations.Add(registration);
            context.TopicHistoryEntries.Add(history);
            context.Notifications.AddRange(notifications);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RegisterOutcome.Registered;
        }
        catch (DbUpdateException ex) when (UniqueViolation(ex, "IX_GroupMembers_RoundId_StudentId"))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return RegisterOutcome.MemberTaken;
        }
        catch (Exception ex) when (Deadlock(ex))
        {
            // Hai lần ghi danh đồng thời cùng chèn thành viên nhóm (EF có thể xếp lệnh chèn theo thứ tự khác nhau):
            // PostgreSQL hủy một giao dịch do deadlock, giao dịch kia đã giữ nhóm. Trả như thành viên vừa vào nhóm khác.
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return RegisterOutcome.MemberTaken;
        }
        catch (DbUpdateException ex) when (UniqueViolation(ex, "IX_ThesisTopics_ActiveGroupId"))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return RegisterOutcome.GroupHasTopic;
        }
    }

    // Khóa dòng đề tài để các lần xác nhận/ghi danh vào cùng đề tài chạy lần lượt (PostgreSQL; SQLite tuần tự sẵn).
    private async Task LockTopicAsync(Guid topicId, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisTopics\" WHERE \"Id\" = {topicId} FOR UPDATE", cancellationToken);
    }

    public async Task<ReservationConfirmOutcome> ConfirmReservationAsync(TopicReservation reservation, int maxGroupSize, DateTime now,
        TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, Func<bool>? registrationClosed = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await LockTopicAsync(reservation.TopicId, cancellationToken);
            if (registrationClosed?.Invoke() == true)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ReservationConfirmOutcome.RegistrationClosed;
            }
            var confirmed = await context.TopicReservations
                .Where(r => r.Id == reservation.Id && r.StudentId == reservation.StudentId && r.Status == ReservationStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Confirmed).SetProperty(r => r.RespondedAt, now),
                    cancellationToken);
            if (confirmed == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ReservationConfirmOutcome.NotPending;
            }

            var topic = await context.ThesisTopics.AsNoTracking().Where(t => t.Id == reservation.TopicId)
                .Select(t => new { t.GroupId, t.Status }).SingleAsync(cancellationToken);
            if (topic.GroupId is null)
            {
                var group = new ThesisGroup { RoundId = reservation.RoundId, RepresentativeId = reservation.StudentId, CreatedAt = now };
                group.Members.Add(new GroupMember { GroupId = group.Id, RoundId = reservation.RoundId, StudentId = reservation.StudentId, CreatedAt = now });
                context.ThesisGroups.Add(group);
                await context.SaveChangesAsync(cancellationToken);
                var claimed = await context.ThesisTopics
                    .Where(t => t.Id == reservation.TopicId && t.GroupId == null && t.Status == TopicStatus.NotRegistered)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.GroupId, group.Id).SetProperty(t => t.Status, TopicStatus.Registered)
                        .SetProperty(t => t.UpdatedAt, now), cancellationToken);
                if (claimed == 0)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    Reset();
                    return ReservationConfirmOutcome.NoSeat;
                }
                context.TopicRegistrations.Add(new TopicRegistration
                {
                    TopicId = reservation.TopicId, GroupId = group.Id, RegisteredById = reservation.StudentId, CreatedAt = now
                });
            }
            else
            {
                var members = await context.GroupMembers.CountAsync(m => m.GroupId == topic.GroupId, cancellationToken);
                if (members >= maxGroupSize)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    Reset();
                    return ReservationConfirmOutcome.NoSeat;
                }
                context.GroupMembers.Add(new GroupMember
                {
                    GroupId = topic.GroupId.Value, RoundId = reservation.RoundId, StudentId = reservation.StudentId, CreatedAt = now
                });
            }

            await SupersedeInvitesAsync(reservation.RoundId, [reservation.StudentId], reservation.Id, now, cancellationToken);
            context.TopicHistoryEntries.Add(history);
            context.Notifications.AddRange(notifications);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ReservationConfirmOutcome.Confirmed;
        }
        catch (DbUpdateException ex) when (UniqueViolation(ex, "IX_GroupMembers_RoundId_StudentId"))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return ReservationConfirmOutcome.StudentHasGroup;
        }
        catch (Exception ex) when (Deadlock(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return ReservationConfirmOutcome.StudentHasGroup;
        }
    }

    public async Task<JoinGroupOutcome> JoinTopicGroupAsync(Guid topicId, Guid groupId, Guid roundId, IReadOnlyCollection<Guid> studentIds,
        int maxGroupSize, DateTime now, TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications,
        Func<bool>? registrationClosed = null, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await LockTopicAsync(topicId, cancellationToken);
            if (registrationClosed?.Invoke() == true)
            {
                await transaction.RollbackAsync(cancellationToken);
                return JoinGroupOutcome.RegistrationClosed;
            }
            var current = await context.ThesisTopics.AsNoTracking().Where(t => t.Id == topicId).Select(t => t.GroupId).SingleAsync(cancellationToken);
            if (current != groupId)
            {
                await transaction.RollbackAsync(cancellationToken);
                return JoinGroupOutcome.TopicChanged;
            }
            var members = await context.GroupMembers.CountAsync(m => m.GroupId == groupId, cancellationToken);
            var pending = await context.TopicReservations.CountAsync(r => r.TopicId == topicId && r.Status == ReservationStatus.Pending, cancellationToken);
            if (members + pending + studentIds.Count > maxGroupSize)
            {
                await transaction.RollbackAsync(cancellationToken);
                return JoinGroupOutcome.NoSeat;
            }
            context.GroupMembers.AddRange(studentIds.Select(id => new GroupMember { GroupId = groupId, RoundId = roundId, StudentId = id, CreatedAt = now }));
            await SupersedeInvitesAsync(roundId, studentIds, null, now, cancellationToken, topicId);
            context.TopicHistoryEntries.Add(history);
            context.Notifications.AddRange(notifications);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return JoinGroupOutcome.Joined;
        }
        catch (DbUpdateException ex) when (UniqueViolation(ex, "IX_GroupMembers_RoundId_StudentId"))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return JoinGroupOutcome.MemberTaken;
        }
        catch (Exception ex) when (Deadlock(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            Reset();
            return JoinGroupOutcome.MemberTaken;
        }
    }

    public async Task<bool> CancelAsync(Guid topicId, Guid groupId, Guid actorId, DateTime now, TopicHistoryEntry history,
        Func<bool>? registrationClosed = null, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Khóa hàng trước rồi đọc đề cương ở câu lệnh mới để thấy bản nộp vừa commit.
        var held = await context.ThesisTopics.Where(t => t.Id == topicId && t.GroupId == groupId && t.Status == TopicStatus.Registered)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UpdatedAt, now), cancellationToken);
        // Đọc hạn sau khi có khóa dòng: request chờ khóa qua nửa đêm không được hủy sau hạn.
        if (held == 0 || registrationClosed?.Invoke() == true || await context.TopicSubmissions.AnyAsync(s => s.TopicId == topicId && s.Kind == SubmissionKind.Outline, cancellationToken))
            return false;
        var released = await context.ThesisTopics
            .Where(t => t.Id == topicId && t.GroupId == groupId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.GroupId, (Guid?)null)
                .SetProperty(t => t.Status, TopicStatus.NotRegistered)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken);
        if (released == 0) return false;

        // Lần ghi danh cũ được giữ, chỉ ghi người/thời điểm hủy (PDR-047).
        await context.TopicRegistrations
            .Where(r => r.TopicId == topicId && r.GroupId == groupId && r.CancelledAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CancelledAt, now).SetProperty(r => r.CancelledById, actorId), cancellationToken);
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    // QA-10: sinh viên vừa vào nhóm (ghi danh thường, đề xuất, vào nhóm, xác nhận giữ chỗ) thì lời mời chờ ở đề tài khác
    // không còn xác nhận được nên chuyển Superseded để trả chỗ, ghi lịch sử (Hệ thống) và báo GV. Gọi trong transaction của việc vào nhóm.
    // Lời mời ở chính đề tài vừa vào (joinedTopicId) cũng hết chờ, nhưng không báo GV là "đề tài khác".
    private async Task SupersedeInvitesAsync(Guid roundId, IReadOnlyCollection<Guid> studentIds, Guid? exceptReservationId, DateTime now,
        CancellationToken cancellationToken, Guid? joinedTopicId = null)
    {
        var invites = await context.TopicReservations.AsNoTracking()
            .Where(r => r.RoundId == roundId && studentIds.Contains(r.StudentId) && r.Status == ReservationStatus.Pending && r.Id != exceptReservationId)
            .ToListAsync(cancellationToken);
        foreach (var invite in invites)
        {
            var updated = await context.TopicReservations.Where(r => r.Id == invite.Id && r.Status == ReservationStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Superseded).SetProperty(r => r.RespondedAt, now),
                    cancellationToken);
            if (updated == 0) continue;
            var sameTopic = invite.TopicId == joinedTopicId;
            var topic = await context.ThesisTopics.AsNoTracking().Where(t => t.Id == invite.TopicId)
                .Select(t => new { t.SupervisorId, t.Code, t.Title }).SingleAsync(cancellationToken);
            var student = await context.Users.AsNoTracking().Where(u => u.Id == invite.StudentId)
                .Select(u => u.FullName).SingleAsync(cancellationToken);
            context.TopicHistoryEntries.Add(new TopicHistoryEntry
            {
                TopicId = invite.TopicId, ActorUserId = null, Category = TopicHistoryCategories.Group, CreatedAt = now,
                Action = "Giữ chỗ được thay thế",
                Detail = sameTopic ? $"{student} đã vào nhóm của đề tài này bằng ghi danh." : $"{student} đã vào nhóm ở đề tài khác; chỗ đã trả lại."
            });
            if (sameTopic) continue;
            context.Notifications.Add(new Notification
            {
                BatchId = Guid.NewGuid(), RecipientUserId = topic.SupervisorId, Kind = NotificationKinds.Reservation, CreatedAt = now,
                Text = $"{student} đã vào nhóm ở đề tài khác nên lời mời giữ chỗ ở đề tài {topic.Code} “{topic.Title}” hết hiệu lực; chỗ đã trả lại.",
                Href = $"/gv/dot/{roundId}"
            });
        }
    }

    private void Reset() => context.ChangeTracker.Clear();

    // 40P01: Npgsql có thể bọc trong DbUpdateException hoặc InvalidOperationException ("transient failure").
    private static bool Deadlock(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.DeadlockDetected }) return true;
        return false;
    }

    // PostgreSQL trả tên ràng buộc; SQLite (test) chỉ nêu cột nên so thêm theo tên cột.
    private static bool UniqueViolation(DbUpdateException ex, string index)
    {
        var message = ex.InnerException?.Message ?? string.Empty;
        if (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation } pg)
            return pg.ConstraintName == index;
        return index switch
        {
            "IX_GroupMembers_RoundId_StudentId" => message.Contains("GroupMembers.RoundId"),
            _ => message.Contains("ThesisTopics.GroupId")
        };
    }
}
