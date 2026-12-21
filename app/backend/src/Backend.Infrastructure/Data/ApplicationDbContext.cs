using Backend.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<EvaluationTemplate> EvaluationTemplates => Set<EvaluationTemplate>();
    public DbSet<EvaluationCriterion> EvaluationCriteria => Set<EvaluationCriterion>();
    public DbSet<EvaluationSubCriterion> EvaluationSubCriteria => Set<EvaluationSubCriterion>();
    public DbSet<EvaluationTemplateAssignment> EvaluationTemplateAssignments => Set<EvaluationTemplateAssignment>();
    public DbSet<EvaluationTemplateAssignmentHistory> EvaluationTemplateAssignmentHistory => Set<EvaluationTemplateAssignmentHistory>();
    public DbSet<EvaluationTemplateStatusChange> EvaluationTemplateStatusChanges => Set<EvaluationTemplateStatusChange>();
    public DbSet<ThesisRound> ThesisRounds => Set<ThesisRound>();
    public DbSet<RoundMilestone> RoundMilestones => Set<RoundMilestone>();
    public DbSet<RoundParticipant> RoundParticipants => Set<RoundParticipant>();
    public DbSet<RoundAuditEntry> RoundAuditEntries => Set<RoundAuditEntry>();
    public DbSet<UserAuditEntry> UserAuditEntries => Set<UserAuditEntry>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<ThesisTopic> ThesisTopics => Set<ThesisTopic>();
    public DbSet<TopicHistoryEntry> TopicHistoryEntries => Set<TopicHistoryEntry>();
    public DbSet<TopicSeenMarker> TopicSeenMarkers => Set<TopicSeenMarker>();
    public DbSet<TopicReservation> TopicReservations => Set<TopicReservation>();
    public DbSet<ProposalInvitation> ProposalInvitations => Set<ProposalInvitation>();
    public DbSet<ThesisGroup> ThesisGroups => Set<ThesisGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<TopicRegistration> TopicRegistrations => Set<TopicRegistration>();
    public DbSet<TopicSubmission> TopicSubmissions => Set<TopicSubmission>();
    public DbSet<RevisionRequest> RevisionRequests => Set<RevisionRequest>();
    public DbSet<RevisionRequestLink> RevisionRequestLinks => Set<RevisionRequestLink>();
    public DbSet<PasswordResetRequest> PasswordResetRequests => Set<PasswordResetRequest>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ReminderDispatch> ReminderDispatches => Set<ReminderDispatch>();
    public DbSet<DefenseCouncil> DefenseCouncils => Set<DefenseCouncil>();
    public DbSet<DefenseSlot> DefenseSlots => Set<DefenseSlot>();
    public DbSet<DefenseCouncilLog> DefenseCouncilLogs => Set<DefenseCouncilLog>();
    public DbSet<ProgramRoundDefaults> ProgramRoundDefaults => Set<ProgramRoundDefaults>();
    public DbSet<ScoreSheet> ScoreSheets => Set<ScoreSheet>();
    public DbSet<NotificationPost> NotificationPosts => Set<NotificationPost>();
    public DbSet<ScoreSheetItem> ScoreSheetItems => Set<ScoreSheetItem>();
    public DbSet<ScoreSheetLog> ScoreSheetLogs => Set<ScoreSheetLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserCode).IsRequired().HasMaxLength(50);
            entity.Property(e => e.FullName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
            entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Role).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.SecurityStamp).IsRequired().HasMaxLength(64);
            entity.Property(e => e.ActivationCodeHash).HasMaxLength(100);
            entity.Property(e => e.ClassName).HasMaxLength(100);
            entity.Property(e => e.Department).HasMaxLength(100);
            entity.Property(e => e.AcademicTitle).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(32);
            entity.Property(e => e.SecondaryEmail).HasMaxLength(256);
            entity.Property(e => e.AvatarObjectKey).HasMaxLength(512);
            entity.HasIndex(e => e.UserCode).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<EvaluationTemplate>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.NormalizedName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Description).HasMaxLength(1000);
            entity.Property(e => e.MaxScore).HasPrecision(5, 2);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(e => e.NormalizedName).IsUnique();
            entity.HasMany(e => e.Criteria).WithOne().HasForeignKey(c => c.TemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<EvaluationTemplate>().WithMany().HasForeignKey(e => e.SourceTemplateId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EvaluationTemplateAssignmentHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RoundId).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Role).HasConversion<string>().HasMaxLength(16);
            entity.HasOne<EvaluationTemplate>().WithMany().HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EvaluationCriterion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.MaxScore).HasPrecision(5, 2);
            entity.Property(e => e.Description).HasMaxLength(1000);
            entity.HasIndex(e => new { e.TemplateId, e.SortOrder });
            entity.HasMany(e => e.SubCriteria).WithOne().HasForeignKey(s => s.CriterionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EvaluationSubCriterion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.MaxScore).HasPrecision(5, 2);
            entity.HasIndex(e => new { e.CriterionId, e.SortOrder });
        });

        modelBuilder.Entity<EvaluationTemplateStatusChange>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.HasIndex(e => e.TemplateId);
            // Mẫu Nháp chưa từng gán vẫn xóa được (PDR-027), lịch sử trạng thái đi theo mẫu.
            entity.HasOne<EvaluationTemplate>().WithMany().HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Actor).WithMany().HasForeignKey(e => e.ActorUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<EvaluationTemplateAssignment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RoundId).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Role).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(e => new { e.RoundId, e.Role }).IsUnique();
            // Mẫu đang gán không được xóa (kiểm tra ở Application, chặn thêm ở database).
            entity.HasOne(e => e.Template).WithMany().HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ThesisRound>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.NormalizedName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Program).IsRequired().HasMaxLength(32);
            entity.Property(e => e.PeriodLabel).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.MaxGroupSize).HasDefaultValue(2);
            entity.OwnsOne(e => e.GradingConfig, cfg =>
            {
                // ValueGeneratedNever: hệ số 0 hợp lệ theo PDR-065/082, không để EF thay bằng mặc định của cột khi thêm mới.
                cfg.Property(p => p.WeightChair).HasPrecision(5, 2).HasDefaultValue(1m).ValueGeneratedNever();
                cfg.Property(p => p.WeightSecretary).HasPrecision(5, 2).HasDefaultValue(1m).ValueGeneratedNever();
                cfg.Property(p => p.WeightSupervisor).HasPrecision(5, 2).HasDefaultValue(2m).ValueGeneratedNever();
                cfg.Property(p => p.WeightReviewer).HasPrecision(5, 2).HasDefaultValue(2m).ValueGeneratedNever();
                cfg.Property(p => p.DeviationThreshold).HasPrecision(5, 2).HasDefaultValue(2m);
                // ValueGeneratedNever: cận 0 hợp lệ, không để EF thay bằng mặc định của cột khi thêm mới.
                cfg.Property(p => p.ExcellentMin).HasPrecision(5, 2).HasDefaultValue(9m).ValueGeneratedNever();
                cfg.Property(p => p.GoodMin).HasPrecision(5, 2).HasDefaultValue(8m).ValueGeneratedNever();
                cfg.Property(p => p.FairMin).HasPrecision(5, 2).HasDefaultValue(7m).ValueGeneratedNever();
                cfg.Property(p => p.AverageMin).HasPrecision(5, 2).HasDefaultValue(5m).ValueGeneratedNever();
            });
            entity.HasIndex(e => e.NormalizedName).IsUnique();
            entity.HasIndex(e => e.Status);
            // Đợt nguồn bị xóa thì chỉ mất dấu truy vết, không xóa đợt sao chép.
            entity.HasOne<ThesisRound>().WithMany().HasForeignKey(e => e.CopiedFromId).OnDelete(DeleteBehavior.SetNull);
            entity.HasMany(e => e.Milestones).WithOne().HasForeignKey(m => m.RoundId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Participants).WithOne(p => p.Round).HasForeignKey(p => p.RoundId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoundMilestone>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Key).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.NotifyAudience).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(e => new { e.RoundId, e.Key }).IsUnique();
        });

        modelBuilder.Entity<RoundParticipant>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.IsSupervisor).HasDefaultValue(true);
            entity.Property(e => e.IsReviewer).HasDefaultValue(false);
            entity.Property(e => e.IsCommittee).HasDefaultValue(false);
            entity.HasIndex(e => new { e.RoundId, e.UserId }).IsUnique();
            entity.HasIndex(e => e.UserId);
            // Không xóa được người dùng đang thuộc đợt.
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProgramRoundDefaults>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Program).IsRequired().HasMaxLength(32);
            entity.HasIndex(e => e.Program).IsUnique();
            entity.Property(e => e.MaxGroupSize).HasDefaultValue(2);
            entity.Property(e => e.WeightChair).HasPrecision(5, 2).HasDefaultValue(1m).ValueGeneratedNever();
            entity.Property(e => e.WeightSecretary).HasPrecision(5, 2).HasDefaultValue(1m).ValueGeneratedNever();
            entity.Property(e => e.WeightSupervisor).HasPrecision(5, 2).HasDefaultValue(2m).ValueGeneratedNever();
            entity.Property(e => e.WeightReviewer).HasPrecision(5, 2).HasDefaultValue(2m).ValueGeneratedNever();
            entity.Property(e => e.DeviationThreshold).HasPrecision(5, 2).HasDefaultValue(2m);
            entity.Property(e => e.ExcellentMin).HasPrecision(5, 2).HasDefaultValue(9m).ValueGeneratedNever();
            entity.Property(e => e.GoodMin).HasPrecision(5, 2).HasDefaultValue(8m).ValueGeneratedNever();
            entity.Property(e => e.FairMin).HasPrecision(5, 2).HasDefaultValue(7m).ValueGeneratedNever();
            entity.Property(e => e.AverageMin).HasPrecision(5, 2).HasDefaultValue(5m).ValueGeneratedNever();
            entity.HasOne(e => e.UpdatedBy).WithMany().HasForeignKey(e => e.UpdatedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<TopicReservation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            // Một lời mời đang chờ cho mỗi cặp (đề tài, sinh viên); chốt "một SV một nhóm" là chỉ mục của GroupMembers.
            entity.HasIndex(e => new { e.TopicId, e.StudentId }).HasDatabaseName("IX_TopicReservations_PendingTopicStudent")
                .HasFilter("\"Status\" = 'Pending'").IsUnique();
            entity.HasIndex(e => new { e.RoundId, e.StudentId, e.Status });
            entity.HasOne<ThesisTopic>().WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProposalInvitation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.Reason).HasMaxLength(8000);
            entity.HasIndex(e => new { e.TopicId, e.LecturerId }).IsUnique();
            entity.HasIndex(e => new { e.LecturerId, e.Status });
            entity.HasOne<ThesisTopic>().WithMany(t => t.Invitations).HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Lecturer).WithMany().HasForeignKey(e => e.LecturerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TopicSeenMarker>(entity =>
        {
            entity.HasKey(e => new { e.TopicId, e.UserId });
            entity.HasOne<ThesisTopic>().WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoundAuditEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Details).HasColumnType("text");
            entity.HasIndex(e => new { e.RoundId, e.CreatedAt });
            entity.HasOne<ThesisRound>().WithMany().HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReminderDispatch>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Key).IsRequired().HasMaxLength(64);
            entity.HasIndex(e => new { e.RoundId, e.Key, e.DueDate, e.RecipientUserId }).IsUnique();
            entity.HasIndex(e => e.RecipientUserId);
            entity.HasOne<ThesisRound>().WithMany().HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(16);
            entity.Property(e => e.Text).IsRequired().HasMaxLength(2000);
            entity.Property(e => e.Href).IsRequired().HasMaxLength(512);
            entity.HasIndex(e => new { e.RecipientUserId, e.CreatedAt });
            entity.HasIndex(e => e.BatchId);
            entity.HasIndex(e => e.SenderUserId);
            entity.HasIndex(e => e.TopicId);
            // Tài khoản đã có thông báo là "đã có dữ liệu": chỉ vô hiệu hóa, không xóa (BUSINESS_RULES).
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Sender).WithMany().HasForeignKey(e => e.SenderUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // Bài gửi thủ công (P08-S01, PDR-038): Id do máy khách sinh để gửi lặp không tạo bản trùng.
        modelBuilder.Entity<NotificationPost>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.SenderRole).IsRequired().HasMaxLength(16);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Body).IsRequired().HasMaxLength(4000);
            entity.Property(e => e.Audience).IsRequired().HasMaxLength(500);
            entity.HasIndex(e => new { e.RoundId, e.CreatedAt });
            entity.HasIndex(e => e.SenderId);
            entity.HasOne<ThesisRound>().WithMany().HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Sender).WithMany().HasForeignKey(e => e.SenderId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ThesisTopic>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Ignore(e => e.Code);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(300);
            entity.Property(e => e.Field).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Description).IsRequired().HasMaxLength(4000);
            entity.Property(e => e.Requirements).HasMaxLength(2000);
            entity.Property(e => e.ThesisExtensionReason).HasMaxLength(800);
            entity.Property(e => e.IneligibleReason).HasMaxLength(800);
            entity.Property(e => e.Source).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasIndex(e => new { e.RoundId, e.Number }).IsUnique();
            entity.HasIndex(e => e.SupervisorId);
            entity.HasIndex(e => new { e.RoundId, e.ReviewerId });
            // GVPB là tài khoản có phân công nên chỉ được vô hiệu hóa, không xóa; GVHD không phản biện đề tài mình (PDR-021).
            entity.HasOne(e => e.Reviewer).WithMany().HasForeignKey(e => e.ReviewerId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("CK_ThesisTopics_ReviewerNotSupervisor", "\"ReviewerId\" IS NULL OR \"ReviewerId\" <> \"SupervisorId\""));
            // Một nhóm chỉ có một đơn/đề tài đang hoạt động. Đề xuất Đã hủy hoặc Bị từ chối vẫn giữ GroupId để truy vết
            // nhưng không được chặn đề xuất lại hay ghi danh bằng chính nhóm đó (PDR-012, PDR-093).
            entity.HasIndex(e => e.GroupId).HasDatabaseName("IX_ThesisTopics_ActiveGroupId")
                .HasFilter("\"GroupId\" IS NOT NULL AND \"Status\" IN ('PendingApproval', 'Registered')").IsUnique();
            entity.HasOne<ThesisGroup>().WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<ThesisRound>().WithMany(r => r.Topics).HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
            // Tài khoản có đề tài chỉ được vô hiệu hóa, không xóa (BUSINESS_RULES); chặn thêm ở database.
            entity.HasOne(e => e.Supervisor).WithMany().HasForeignKey(e => e.SupervisorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.History).WithOne().HasForeignKey(h => h.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ThesisGroup>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.HasIndex(e => e.RoundId);
            entity.HasOne<ThesisRound>().WithMany().HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.RepresentativeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.Members).WithOne().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GroupMember>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            // Mỗi sinh viên chỉ thuộc một nhóm trong cùng đợt (BUSINESS_RULES), kể cả khi tạo đồng thời.
            entity.HasIndex(e => new { e.RoundId, e.StudentId }).IsUnique();
            entity.HasOne(e => e.Student).WithMany().HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Restrict);
            // Xóa đợt xóa luôn thành viên nhóm (PostgreSQL kiểm NO ACTION trước khi cascade từ nhóm chạy xong).
            entity.HasOne<ThesisRound>().WithMany(r => r.GroupMembers).HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TopicRegistration>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.GroupId, e.CreatedAt });
            entity.HasIndex(e => e.TopicId);
            entity.HasOne<ThesisTopic>().WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ThesisGroup>().WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TopicSubmission>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.ObjectKey).IsRequired().HasMaxLength(200);
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Note).HasMaxLength(2000);
            entity.Property(e => e.ReviewComment).HasMaxLength(2000);
            // Số phiên bản duy nhất trong đề tài và loại bài nộp; chặn hai lần nộp đồng thời cùng số.
            entity.HasIndex(e => new { e.TopicId, e.Kind, e.VersionNo }).IsUnique();
            entity.HasOne<ThesisTopic>().WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.SubmittedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RevisionRequest>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Content).IsRequired().HasMaxLength(2000);
            entity.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16).HasDefaultValue(SubmissionKind.Outline);
            entity.HasIndex(e => new { e.TopicId, e.ResolvedAt });
            entity.HasIndex(e => new { e.TopicId, e.Kind, e.ResolvedAt });
            entity.HasOne<ThesisTopic>().WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            // NO ACTION (kiểm cuối câu lệnh): xóa đề tài cascade cả bài nộp lẫn yêu cầu mà không vướng thứ tự.
            entity.HasOne<TopicSubmission>().WithMany().HasForeignKey(e => e.RaisedOnSubmissionId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RevisionRequestLink>(entity =>
        {
            entity.HasKey(e => new { e.SubmissionId, e.RequestId });
            entity.HasIndex(e => e.RequestId);
            entity.HasOne<TopicSubmission>().WithMany().HasForeignKey(e => e.SubmissionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<RevisionRequest>().WithMany().HasForeignKey(e => e.RequestId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TopicHistoryEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            // Id sinh ở ứng dụng: mục mới thêm qua navigation History được chèn (không hiểu nhầm là UPDATE).
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Category).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Detail).HasMaxLength(8000);
            entity.HasIndex(e => new { e.TopicId, e.CreatedAt });
        });

        // Hội đồng và lịch bảo vệ (P06, PDR-014–020, PDR-063).
        modelBuilder.Entity<DefenseCouncil>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Room).HasMaxLength(50);
            entity.Property(e => e.NormalizedRoom).HasMaxLength(50);
            entity.Property(e => e.CancelReason).HasMaxLength(800);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(e => e.RoundId);
            // Kiểm trùng phòng/giảng viên theo ngày, kể cả giữa các đợt (PDR-014/015).
            entity.HasIndex(e => e.DefenseDate);
            entity.HasOne<ThesisRound>().WithMany().HasForeignKey(e => e.RoundId).OnDelete(DeleteBehavior.Cascade);
            // Thành viên hội đồng là tài khoản có phân công nên chỉ được vô hiệu hóa, không xóa.
            entity.HasOne(e => e.Chair).WithMany().HasForeignKey(e => e.ChairId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Secretary).WithMany().HasForeignKey(e => e.SecretaryId).OnDelete(DeleteBehavior.Restrict);
            // Một giảng viên chỉ giữ một vai trò trong cùng hội đồng (ROLES).
            entity.ToTable(t => t.HasCheckConstraint("CK_DefenseCouncils_ChairNotSecretary", "\"ChairId\" <> \"SecretaryId\""));
            entity.HasMany(e => e.Slots).WithOne(s => s.Council).HasForeignKey(s => s.CouncilId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DefenseSlot>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            // PDR-016: mỗi đề tài tối đa một lượt có hiệu lực, kể cả khi hai Giáo vụ xếp đồng thời.
            entity.HasIndex(e => e.TopicId).HasDatabaseName("IX_DefenseSlots_ActiveTopic")
                .HasFilter("\"Status\" = 'Active'").IsUnique();
            entity.HasIndex(e => new { e.CouncilId, e.Order });
            entity.HasOne(e => e.Topic).WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Cascade);
            // Giờ kết thúc phải sau giờ bắt đầu (PDR-017); hội đồng Nháp được phép để trống cả hai (PDR-085).
            entity.ToTable(t => t.HasCheckConstraint("CK_DefenseSlots_EndAfterStart",
                "(\"StartTime\" IS NULL AND \"EndTime\" IS NULL) OR (\"StartTime\" IS NOT NULL AND \"EndTime\" IS NOT NULL AND \"EndTime\" > \"StartTime\")"));
        });

        modelBuilder.Entity<DefenseCouncilLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Action).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Reason).HasMaxLength(800);
            entity.Property(e => e.Detail).HasMaxLength(8000);
            entity.HasIndex(e => new { e.CouncilId, e.CreatedAt });
            entity.HasOne<DefenseCouncil>().WithMany().HasForeignKey(e => e.CouncilId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(64);
            entity.Property(e => e.SecurityStamp).IsRequired().HasMaxLength(64);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetRequest>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EmailHash).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Source).IsRequired().HasMaxLength(64);
            entity.HasIndex(e => new { e.EmailHash, e.CreatedAt });
            entity.HasIndex(e => new { e.Source, e.CreatedAt });
            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<UserAuditEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TargetUserCode).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Details).HasColumnType("jsonb");
            entity.HasIndex(e => new { e.TargetUserId, e.CreatedAt });
        });

        // Phiếu điểm (P07-S01): một phiếu mỗi (đề tài, SV, vai trò chấm); không xóa phiếu hay nhật ký.
        modelBuilder.Entity<ScoreSheet>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Role).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.Total).HasPrecision(6, 2);
            entity.Property(e => e.MaxScore).HasPrecision(5, 2);
            entity.Property(e => e.Score).HasPrecision(7, 4);
            entity.HasIndex(e => new { e.TopicId, e.StudentId, e.Role }).IsUnique();
            entity.HasIndex(e => e.TemplateId);
            entity.HasOne<ThesisTopic>().WithMany().HasForeignKey(e => e.TopicId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.GraderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.EnteredById).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<DefenseCouncil>().WithMany().HasForeignKey(e => e.CouncilId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<EvaluationTemplate>().WithMany().HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.Items).WithOne().HasForeignKey(i => i.SheetId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(t =>
            {
                // CAST để SQLite (lưu decimal dạng chữ trong test) so sánh như số, giống PostgreSQL.
                t.HasCheckConstraint("CK_ScoreSheets_Score", "CAST(\"Score\" AS REAL) >= 0 AND CAST(\"Score\" AS REAL) <= 10");
                t.HasCheckConstraint("CK_ScoreSheets_Total",
                    "CAST(\"Total\" AS REAL) >= 0 AND CAST(\"Total\" AS REAL) <= CAST(\"MaxScore\" AS REAL)");
                // Phiếu hội đồng luôn gắn hội đồng; phiếu HD/PB thì không.
                t.HasCheckConstraint("CK_ScoreSheets_Council",
                    "(\"Role\" IN ('Chair', 'Secretary')) = (\"CouncilId\" IS NOT NULL)");
            });
        });

        modelBuilder.Entity<ScoreSheetItem>(entity =>
        {
            entity.HasKey(e => new { e.SheetId, e.SubCriterionId });
            entity.Property(e => e.Score).HasPrecision(5, 2);
            entity.HasOne<EvaluationSubCriterion>().WithMany().HasForeignKey(e => e.SubCriterionId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("CK_ScoreSheetItems_Score", "CAST(\"Score\" AS REAL) >= 0"));
        });

        modelBuilder.Entity<ScoreSheetLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Action).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Detail).HasMaxLength(8000);
            entity.Property(e => e.PreviousScore).HasPrecision(7, 4);
            entity.Property(e => e.NewScore).HasPrecision(7, 4);
            entity.HasIndex(e => new { e.SheetId, e.CreatedAt });
            entity.HasOne<ScoreSheet>().WithMany().HasForeignKey(e => e.SheetId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
