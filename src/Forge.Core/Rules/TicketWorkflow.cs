using Forge.Core.Enums;

namespace Forge.Core.Rules;

/// <summary>Allowed ticket transitions: Todo → InProgress → InReview → Done, and InReview → InProgress.</summary>
public static class TicketWorkflow
{
    private static readonly HashSet<(TicketStatus From, TicketStatus To)> Allowed =
    [
        (TicketStatus.Todo, TicketStatus.InProgress),
        (TicketStatus.InProgress, TicketStatus.InReview),
        (TicketStatus.InReview, TicketStatus.Done),
        (TicketStatus.InReview, TicketStatus.InProgress), // changes requested
    ];

    public static bool CanMove(TicketStatus from, TicketStatus to) => Allowed.Contains((from, to));
}
