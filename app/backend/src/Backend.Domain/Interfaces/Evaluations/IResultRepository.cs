using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

// Dữ liệu chấm điểm của một đề tài để tính kết quả, đọc không theo dõi thay đổi.
public sealed class TopicScores
{
    // Thành viên nhóm theo mã tăng dần.
    public IReadOnlyList<User> Students { get; init; } = [];
    public IReadOnlyList<ScoreSheet> Sheets { get; init; } = [];
    // Hội đồng đã công bố đang có lượt bảo vệ hiệu lực của đề tài (PDR-016).
    public DefenseCouncil? Council { get; init; }
    public User? Chair { get; init; }
    public User? Secretary { get; init; }
    public bool HasThesis { get; init; }
}

public sealed record ResultContext(ThesisTopic Topic, ThesisRound Round, TopicScores Scores);

public interface IResultRepository
{
    Task<ResultContext?> LoadAsync(Guid topicId, CancellationToken cancellationToken = default);
    // Mỗi đề tài một mục, kể cả đề tài chưa có phiếu.
    Task<IReadOnlyDictionary<Guid, TopicScores>> LoadScoresAsync(IReadOnlyCollection<ThesisTopic> topics, CancellationToken cancellationToken = default);
    // Trong một transaction: khóa dòng đề tài (cùng dòng mà lưu phiếu cập nhật), đọc lại phiếu và chỉ xác nhận khi isGraded
    // vẫn đúng. false = đề tài hoặc phiếu vừa đổi, không ghi gì.
    Task<bool> ConfirmAsync(Guid topicId, Func<TopicScores, bool> isGraded, TopicHistoryEntry history, CancellationToken cancellationToken = default);
    // Chỉ khi đề tài còn Đã xác nhận.
    Task<bool> UnconfirmAsync(Guid topicId, TopicHistoryEntry history, CancellationToken cancellationToken = default);
    // Chỉ khi còn Đã xác nhận, có bản khóa luận, và đã chốt bản cuối hoặc đã hết hạn chốt. Hết hạn mà chưa chốt thì chốt
    // bản mới nhất trong cùng transaction (PDR-059) rồi mới công bố.
    Task<bool> PublishAsync(Guid topicId, bool deadlinePassed, DateTime now, TopicHistoryEntry history,
        Func<TopicSubmission, TopicHistoryEntry> lockHistory, IReadOnlyList<Notification> notifications, CancellationToken cancellationToken = default);
    // Ghi dấu đã nhắc, lịch sử và thông báo trong cùng một lần lưu; false nghĩa là yêu cầu khác vừa gửi trước.
    Task<bool> AddReminderAsync(IReadOnlyList<ReminderDispatch> dispatches, TopicHistoryEntry history,
        IReadOnlyList<Notification> notifications, CancellationToken cancellationToken = default);
}
