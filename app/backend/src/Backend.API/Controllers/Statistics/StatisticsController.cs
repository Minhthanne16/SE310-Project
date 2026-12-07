using Backend.Application.Auth;
using Backend.Application.Statistics;
using Backend.Application.Topics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.API.Controllers.Statistics;

[ApiController]
[Route("api/statistics")]
[Authorize(Roles = AppRoles.AcademicAffairs)]
public sealed class StatisticsController(ISender sender) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<IActionResult> Overview(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOverviewStatisticsQuery(), cancellationToken);
        return result.Status == TopicResultStatus.Ok ? Ok(result.Response) : BadRequest(result.Response);
    }

    [HttpGet("{roundId:guid}")]
    public async Task<IActionResult> Get(Guid roundId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRoundStatisticsQuery(roundId), cancellationToken);
        return result.Status == TopicResultStatus.Ok ? Ok(result.Response) : NotFound(result.Response);
    }
}
