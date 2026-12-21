namespace BangerClips.Core.Jobs;

/// <param name="Id">The runner's handle for the file, which stays with the runner until it is saved or released.</param>
public sealed record JobOutputFile(string Name, string Id, long Bytes);
