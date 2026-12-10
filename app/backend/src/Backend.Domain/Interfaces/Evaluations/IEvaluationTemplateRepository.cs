using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

public interface IEvaluationTemplateRepository
{
    // Mẫu kèm tiêu chí chung và hạng mục con, đã sắp theo thứ tự.
    Task<IReadOnlyList<EvaluationTemplate>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<EvaluationTemplate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<T> WithTemplateLockAsync<T>(Guid templateId, Func<Task<T>> action, CancellationToken cancellationToken = default);
    Task<T> WithAssignmentLockAsync<T>(string roundId, GradingRole role, Guid? targetTemplateId, Func<Task<T>> action, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvaluationTemplateAssignmentHistory>> GetAssignmentHistoryAsync(Guid? templateId, CancellationToken cancellationToken = default);
    Task<bool> RoundExistsAsync(string roundId, CancellationToken cancellationToken = default);
    // Chỉ đưa vào ngữ cảnh; lưu cùng lần UpdateAsync kế tiếp.
    void AddStatusChange(EvaluationTemplateStatusChange change);
    Task<IReadOnlyList<EvaluationTemplateStatusChange>> GetStatusHistoryAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken = default);
    // Ném DuplicateEvaluationTemplateNameException khi vi phạm tên mẫu duy nhất.
    Task AddAsync(EvaluationTemplate template, CancellationToken cancellationToken = default);
    // Thay toàn bộ tiêu chí của mẫu bằng danh sách mới trong một lần lưu.
    Task UpdateAsync(EvaluationTemplate template, IReadOnlyList<EvaluationCriterion>? criteria, CancellationToken cancellationToken = default);
    // Chỉ xóa mẫu nháp chưa từng gán.
    Task DeleteAsync(EvaluationTemplate template, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EvaluationTemplateAssignment>> GetAssignmentsAsync(string? roundId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvaluationTemplateAssignment>> GetAssignmentsOfTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<EvaluationTemplateAssignment?> GetAssignmentAsync(string roundId, GradingRole role, CancellationToken cancellationToken = default);
    Task SaveAssignmentAsync(EvaluationTemplateAssignment assignment, DateTime now, CancellationToken cancellationToken = default);
    Task DeleteAssignmentAsync(EvaluationTemplateAssignment assignment, DateTime now, CancellationToken cancellationToken = default);
    // Đợt đã có phiếu điểm dùng mẫu của vai trò này chưa (PDR-026). Gọi trong WithAssignmentLockAsync: phiếu điểm giữ khóa
    // chia sẻ cùng khóa này khi lưu nên không chen vào giữa lúc kiểm tra và đổi mẫu.
    Task<bool> HasScoreSheetsAsync(string roundId, GradingRole role, CancellationToken cancellationToken = default);
    // Đợt đã kết thúc chưa. Gọi trong WithAssignmentLockAsync: giữ khóa chia sẻ trên dòng đợt tới khi giao dịch xong
    // nên thao tác kết thúc đợt không chen vào giữa lúc kiểm tra và đổi mẫu.
    Task<bool> IsRoundFinishedAsync(string roundId, CancellationToken cancellationToken = default);
}

public sealed class DuplicateEvaluationTemplateNameException(Exception? inner = null)
    : Exception("An evaluation template with the same name already exists.", inner);
