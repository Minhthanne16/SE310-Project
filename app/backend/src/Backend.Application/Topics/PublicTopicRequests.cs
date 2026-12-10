using Backend.Domain.Interfaces;
using MediatR;

namespace Backend.Application.Topics;

public record SearchCompletedTopicsQuery(string Search) : IRequest<IReadOnlyList<PublicTopicSummary>>;

public sealed class SearchCompletedTopicsHandler(ITopicRepository topics)
    : IRequestHandler<SearchCompletedTopicsQuery, IReadOnlyList<PublicTopicSummary>>
{
    public Task<IReadOnlyList<PublicTopicSummary>> Handle(SearchCompletedTopicsQuery request, CancellationToken cancellationToken) =>
        topics.SearchCompletedAsync(request.Search, cancellationToken);
}
