namespace BangerClips.Core.Agents;

/// <summary>A tool call the editor refused, with a message worded for the agent.</summary>
public sealed class AgentToolException : Exception
{
    public AgentToolException()
    {
    }

    public AgentToolException(string message)
        : base(message)
    {
    }

    public AgentToolException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
