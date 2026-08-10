namespace CyberTranslator.Core.Models;

public sealed record PagedUsersResponse(
    IReadOnlyList<UserListItem> Items,
    int Page,
    int PageSize,
    int Total);
