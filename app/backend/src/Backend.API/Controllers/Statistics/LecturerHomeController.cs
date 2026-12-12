using Backend.Application.Auth;
using Backend.Application.Statistics;
using Backend.Application.Topics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Statistics;

[ApiController]
[Route("api/lecturer/home")]
[Authorize(Roles = AppRoles.Lecturer)]
public sealed class LecturerHomeController(ISender sender) : ControllerBase
{
    // Việc cần làm, thay đổi mới nhất và lịch hội đồng của chính Giảng viên đăng nhập (PDR-071).
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetLecturerHomeQuery(Guid.Parse(User.FindFirst(AppClaims.UserId)!.Value)), cancellationToken);
        return result.Status == TopicResultStatus.Ok ? Ok(result.Response) : BadRequest(result.Response);
    }
}
