namespace AHK;

public sealed class AhkException : Exception
{
    public int Line { get; }

    public int Column { get; }

    public AhkException(string message, int line = 0, int column = 0, Exception? innerException = null)
        : base(message, innerException)
    {
        Line = line;
        Column = column;
    }

    internal AhkException WithPosition(int line, int column)
    {
        if (Line != 0 || (line == 0 && column == 0))
            return this;
        return new AhkException(Message, line, column, this);
    }
}
