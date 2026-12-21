namespace BangerClips.Web.Interop;

public sealed class EditorInteropException : Exception
{
    public EditorInteropException()
    {
    }

    public EditorInteropException(string message)
        : base(message)
    {
    }

    public EditorInteropException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
