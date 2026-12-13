using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Broadcasting;

public static class BroadcastErrors
{
    public static readonly Error EmptyProgram =
        Error.Validation("broadcast.empty_program", "A broadcast needs at least one track.");

    public static readonly Error TooManyItems = Error.Validation(
        "broadcast.too_many_items", $"A broadcast can hold at most {BroadcastProgram.MaxItems} tracks.");

    public static readonly Error InvalidItem =
        Error.Validation("broadcast.invalid_item", "Every broadcast item needs a track and a positive duration.");

    public static readonly Error InvalidStartPosition =
        Error.Validation("broadcast.invalid_start_position", "The start position is outside the program.");

    public static readonly Error NothingOnAir =
        Error.Conflict("broadcast.nothing_on_air", "Nothing has been published to this station yet.");

    public static readonly Error AlreadyPaused =
        Error.Conflict("broadcast.already_paused", "The broadcast is already paused.");

    public static readonly Error NotPaused =
        Error.Conflict("broadcast.not_paused", "The broadcast is not paused.");

    public static readonly Error Paused =
        Error.Conflict("broadcast.paused", "The broadcast is paused. Resume it first.");

    public static readonly Error NeverOpen =
        Error.Validation("broadcast.never_open", "The operating hours must open at least once a week.");
}
