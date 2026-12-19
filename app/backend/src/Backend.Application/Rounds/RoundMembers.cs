using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Rounds;

// Tab Thành viên ở trang đợt của Sinh viên (PDR-089): Giảng viên và Sinh viên cùng đợt.
// Không trả email, số điện thoại hay trạng thái nhóm (OQ-045(c)).
public sealed class RoundMemberLecturerDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string AcademicTitle { get; set; } = string.Empty;
    public bool IsSupervisor { get; set; }
    public bool IsReviewer { get; set; }
    public bool IsCommittee { get; set; }
}

public sealed class RoundMemberStudentDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
}

public sealed class RoundMembersDto
{
    public List<RoundMemberLecturerDto> Lecturers { get; set; } = [];
    public List<RoundMemberStudentDto> Students { get; set; } = [];
}

public sealed record GetRoundMembersQuery(Guid RoundId, Guid StudentId) : IRequest<RoundResult<RoundMembersDto>>;

public sealed class GetRoundMembersHandler(IRoundRepository rounds) : IRequestHandler<GetRoundMembersQuery, RoundResult<RoundMembersDto>>
{
    public async Task<RoundResult<RoundMembersDto>> Handle(GetRoundMembersQuery request, CancellationToken ct)
    {
        var round = await rounds.GetByIdAsync(request.RoundId, ct);
        if (round is null || !RoundMapping.CanView(round, request.StudentId)
            || !round.Participants.Any(p => p.UserId == request.StudentId && p.Kind == ParticipantKind.Student))
            return RoundResult<RoundMembersDto>.Fail(RoundResultStatus.NotFound, RoundRules.NotFoundMessage);

        var lecturers = round.Participants.Where(p => p.Kind == ParticipantKind.Lecturer && p.User is not null)
            .OrderBy(p => p.User!.FullName, StringComparer.CurrentCulture)
            .Select(p => new RoundMemberLecturerDto
            {
                Id = p.User!.Id, Code = p.User.UserCode, Name = p.User.FullName,
                Department = p.User.Department ?? string.Empty, AcademicTitle = p.User.AcademicTitle ?? string.Empty,
                IsSupervisor = p.IsSupervisor, IsReviewer = p.IsReviewer, IsCommittee = p.IsCommittee
            }).ToList();
        var students = round.Participants.Where(p => p.Kind == ParticipantKind.Student && p.User is not null)
            .OrderBy(p => p.User!.UserCode, StringComparer.Ordinal)
            .Select(p => new RoundMemberStudentDto
            {
                Id = p.User!.Id, Code = p.User.UserCode, Name = p.User.FullName, ClassName = p.User.ClassName ?? string.Empty
            }).ToList();
        return RoundResult<RoundMembersDto>.Ok(new RoundMembersDto { Lecturers = lecturers, Students = students });
    }
}
