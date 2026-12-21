namespace BangerClips.Core.Cleanup;

/// <param name="Range">The footage to keep.</param>
/// <param name="Reason">What was found, worded for the user.</param>
public sealed record TrimAdvice(TrimRange Range, string Reason);
