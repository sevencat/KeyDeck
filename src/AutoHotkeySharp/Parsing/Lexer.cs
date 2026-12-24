using System.Globalization;
using System.Text;

namespace AHK.Parsing;

internal sealed class Lexer
{
    readonly string _source;
    int _position;
    int _line = 1;
    int _column = 1;
    int _groupDepth;

    public Lexer(string source)
    {
        _source = source ?? string.Empty;
    }

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (true)
        {
            bool leadingWhitespace = SkipTrivia();

            if (_position >= _source.Length)
            {
                tokens.Add(new Token(TokenKind.EndOfFile, string.Empty, _line, _column, null, leadingWhitespace));
                break;
            }

            char c = _source[_position];
            int startLine = _line;
            int startColumn = _column;

            if (c is '\r' or '\n')
            {
                ConsumeNewLine();
                if (_groupDepth > 0)
                    continue;
                tokens.Add(new Token(TokenKind.NewLine, "\n", startLine, startColumn, null, leadingWhitespace));
                continue;
            }

            if (IsIdentifierStart(c))
            {
                int start = _position;
                Advance();
                while (_position < _source.Length && IsIdentifierPart(_source[_position]))
                    Advance();
                string text = _source[start.._position];
                tokens.Add(new Token(TokenKind.Identifier, text, startLine, startColumn, null, leadingWhitespace));
                continue;
            }

            if (char.IsDigit(c) ||
                (c == '.' && _position + 1 < _source.Length && char.IsDigit(_source[_position + 1])))
            {
                tokens.Add(ReadNumber(startLine, startColumn, leadingWhitespace));
                continue;
            }

            if (c is '"' or '\'')
            {
                tokens.Add(ReadString(startLine, startColumn, leadingWhitespace));
                continue;
            }

            Token operatorToken = ReadOperator(startLine, startColumn, leadingWhitespace);
            tokens.Add(operatorToken);
            if (operatorToken.Kind is TokenKind.LParen or TokenKind.LBracket)
                _groupDepth++;
            else if (operatorToken.Kind is TokenKind.RParen or TokenKind.RBracket)
                _groupDepth = Math.Max(0, _groupDepth - 1);
        }

        return tokens;
    }

    static bool IsIdentifierStart(char c) => c == '_' || char.IsLetter(c);

    static bool IsIdentifierPart(char c) => c == '_' || char.IsLetterOrDigit(c);

    bool SkipTrivia()
    {
        bool skipped = false;
        while (_position < _source.Length)
        {
            char c = _source[_position];
            if (c is ' ' or '\t' or '\f' or '\v' or '\u00A0')
            {
                Advance();
                skipped = true;
                continue;
            }

            if (c == ';')
            {
                while (_position < _source.Length && _source[_position] is not ('\r' or '\n'))
                    Advance();
                skipped = true;
                continue;
            }

            if (c == '#')
            {
                while (_position < _source.Length && _source[_position] is not ('\r' or '\n'))
                    Advance();
                skipped = true;
                continue;
            }

            if (c == '/' && Peek(1) == '*')
            {
                int startLine = _line;
                int startColumn = _column;
                Advance();
                Advance();

                bool closed = false;
                while (_position < _source.Length)
                {
                    if (_source[_position] == '*' && Peek(1) == '/')
                    {
                        Advance();
                        Advance();
                        closed = true;
                        break;
                    }

                    if (_source[_position] is '\r' or '\n')
                        ConsumeNewLine();
                    else
                        Advance();
                }

                if (!closed)
                    throw new AhkException("Unterminated block comment.", startLine, startColumn);

                skipped = true;
                continue;
            }

            break;
        }

        return skipped;
    }

    char Peek(int offset)
    {
        int index = _position + offset;
        return index >= 0 && index < _source.Length ? _source[index] : '\0';
    }

    void Advance()
    {
        _position++;
        _column++;
    }

    void ConsumeNewLine()
    {
        if (_source[_position] == '\r')
        {
            _position++;
            if (_position < _source.Length && _source[_position] == '\n')
                _position++;
        }
        else
        {
            _position++;
        }

        _line++;
        _column = 1;
    }

    Token ReadNumber(int startLine, int startColumn, bool leadingWhitespace)
    {
        int start = _position;

        if (_source[_position] == '0' &&
            _position + 1 < _source.Length &&
            (_source[_position + 1] is 'x' or 'X'))
        {
            Advance();
            Advance();
            int digitsStart = _position;
            while (_position < _source.Length && IsHexDigit(_source[_position]))
                Advance();

            if (_position == digitsStart)
                throw new AhkException("Invalid hexadecimal number.", startLine, startColumn);

            string hexText = _source[start.._position];
            string digits = hexText[2..];
            if (!long.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hexValue))
                throw new AhkException($"Invalid hexadecimal number '{hexText}'.", startLine, startColumn);

            return new Token(TokenKind.Number, hexText, startLine, startColumn, hexValue, leadingWhitespace);
        }

        bool isFloat = false;

        if (_source[_position] == '.')
        {
            isFloat = true;
            Advance();
            while (_position < _source.Length && char.IsDigit(_source[_position]))
                Advance();
        }
        else
        {
            while (_position < _source.Length && char.IsDigit(_source[_position]))
                Advance();

            if (_position < _source.Length &&
                _source[_position] == '.' &&
                _position + 1 < _source.Length &&
                char.IsDigit(_source[_position + 1]))
            {
                isFloat = true;
                Advance();
                while (_position < _source.Length && char.IsDigit(_source[_position]))
                    Advance();
            }
        }

        if (_position < _source.Length && (_source[_position] is 'e' or 'E'))
        {
            int savePosition = _position;
            int saveLine = _line;
            int saveColumn = _column;
            Advance();

            if (_position < _source.Length && (_source[_position] is '+' or '-'))
                Advance();

            int exponentStart = _position;
            while (_position < _source.Length && char.IsDigit(_source[_position]))
                Advance();

            if (_position == exponentStart)
            {
                _position = savePosition;
                _line = saveLine;
                _column = saveColumn;
            }
            else
            {
                isFloat = true;
            }
        }

        string text = _source[start.._position];
        if (!isFloat && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integerValue))
            return new Token(TokenKind.Number, text, startLine, startColumn, integerValue, leadingWhitespace);

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double floatValue))
            return new Token(TokenKind.Number, text, startLine, startColumn, floatValue, leadingWhitespace);

        throw new AhkException($"Invalid number '{text}'.", startLine, startColumn);
    }

    static bool IsHexDigit(char c) =>
        c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    Token ReadString(int startLine, int startColumn, bool leadingWhitespace)
    {
        char quote = _source[_position];
        Advance();

        var builder = new StringBuilder();
        while (_position < _source.Length)
        {
            char c = _source[_position];

            if (c == quote)
            {
                Advance();
                return new Token(TokenKind.String, builder.ToString(), startLine, startColumn, builder.ToString(), leadingWhitespace);
            }

            if (c == '`')
            {
                Advance();
                if (_position >= _source.Length)
                    break;

                char escaped = _source[_position];
                if (escaped is '\r' or '\n')
                {
                    ConsumeNewLine();
                    continue;
                }

                Advance();
                builder.Append(escaped switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'b' => '\b',
                    'v' => '\v',
                    'a' => '\a',
                    'f' => '\f',
                    's' => ' ',
                    _ => escaped,
                });
                continue;
            }

            if (c is '\r' or '\n')
            {
                ConsumeNewLine();
                builder.Append('\n');
                continue;
            }

            builder.Append(c);
            Advance();
        }

        throw new AhkException("Unterminated string literal.", startLine, startColumn);
    }

    Token ReadOperator(int startLine, int startColumn, bool leadingWhitespace)
    {
        TokenKind kind;
        int length;

        if (Matches("<<="))
        {
            kind = TokenKind.ShiftLeftAssign;
            length = 3;
        }
        else if (Matches(">>="))
        {
            kind = TokenKind.ShiftRightAssign;
            length = 3;
        }
        else if (Matches("//="))
        {
            kind = TokenKind.IntDivAssign;
            length = 3;
        }
        else if (Matches(":="))
        {
            kind = TokenKind.Assign;
            length = 2;
        }
        else if (Matches("+="))
        {
            kind = TokenKind.PlusAssign;
            length = 2;
        }
        else if (Matches("-="))
        {
            kind = TokenKind.MinusAssign;
            length = 2;
        }
        else if (Matches("*="))
        {
            kind = TokenKind.StarAssign;
            length = 2;
        }
        else if (Matches("/="))
        {
            kind = TokenKind.SlashAssign;
            length = 2;
        }
        else if (Matches(".="))
        {
            kind = TokenKind.ConcatAssign;
            length = 2;
        }
        else if (Matches("|="))
        {
            kind = TokenKind.BitOrAssign;
            length = 2;
        }
        else if (Matches("&="))
        {
            kind = TokenKind.BitAndAssign;
            length = 2;
        }
        else if (Matches("^="))
        {
            kind = TokenKind.BitXorAssign;
            length = 2;
        }
        else if (Matches("=="))
        {
            kind = TokenKind.CaseEqual;
            length = 2;
        }
        else if (Matches("!="))
        {
            kind = TokenKind.NotEqual;
            length = 2;
        }
        else if (Matches("<>"))
        {
            kind = TokenKind.NotEqualAlt;
            length = 2;
        }
        else if (Matches("<="))
        {
            kind = TokenKind.LessEqual;
            length = 2;
        }
        else if (Matches(">="))
        {
            kind = TokenKind.GreaterEqual;
            length = 2;
        }
        else if (Matches("&&"))
        {
            kind = TokenKind.LogicalAnd;
            length = 2;
        }
        else if (Matches("||"))
        {
            kind = TokenKind.LogicalOr;
            length = 2;
        }
        else if (Matches("<<"))
        {
            kind = TokenKind.ShiftLeft;
            length = 2;
        }
        else if (Matches(">>"))
        {
            kind = TokenKind.ShiftRight;
            length = 2;
        }
        else if (Matches("++"))
        {
            kind = TokenKind.Increment;
            length = 2;
        }
        else if (Matches("--"))
        {
            kind = TokenKind.Decrement;
            length = 2;
        }
        else if (Matches("**"))
        {
            kind = TokenKind.Power;
            length = 2;
        }
        else if (Matches("//"))
        {
            kind = TokenKind.IntDiv;
            length = 2;
        }
        else if (Matches("=>"))
        {
            kind = TokenKind.Arrow;
            length = 2;
        }
        else
        {
            char c = _source[_position];
            kind = c switch
            {
                '(' => TokenKind.LParen,
                ')' => TokenKind.RParen,
                '[' => TokenKind.LBracket,
                ']' => TokenKind.RBracket,
                '{' => TokenKind.LBrace,
                '}' => TokenKind.RBrace,
                ',' => TokenKind.Comma,
                '.' => TokenKind.Dot,
                '?' => TokenKind.Question,
                ':' => TokenKind.Colon,
                '+' => TokenKind.Plus,
                '-' => TokenKind.Minus,
                '*' => TokenKind.Star,
                '/' => TokenKind.Slash,
                '=' => TokenKind.Equal,
                '<' => TokenKind.Less,
                '>' => TokenKind.Greater,
                '!' => TokenKind.LogicalNot,
                '&' => TokenKind.BitAnd,
                '|' => TokenKind.BitOr,
                '^' => TokenKind.BitXor,
                '~' => TokenKind.BitNot,
                _ => throw new AhkException($"Unexpected character '{c}'.", startLine, startColumn),
            };
            length = 1;
        }

        string text = _source.Substring(_position, length);
        for (int i = 0; i < length; i++)
            Advance();

        return new Token(kind, text, startLine, startColumn, null, leadingWhitespace);
    }

    bool Matches(string text)
    {
        if (_position + text.Length > _source.Length)
            return false;
        return string.CompareOrdinal(_source, _position, text, 0, text.Length) == 0;
    }
}
