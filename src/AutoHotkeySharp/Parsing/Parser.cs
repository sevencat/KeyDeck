namespace AHK.Parsing;

internal sealed class Parser
{
    readonly List<Token> _tokens;
    int _position;

    Parser(List<Token> tokens)
    {
        _tokens = tokens;
    }

    Token Current => _tokens[_position];

    Token Peek(int offset)
    {
        int index = Math.Min(_position + offset, _tokens.Count - 1);
        return _tokens[index];
    }

    Token Advance()
    {
        Token token = Current;
        if (token.Kind != TokenKind.EndOfFile)
            _position++;
        return token;
    }

    bool Check(TokenKind kind) => Current.Kind == kind;

    bool Match(TokenKind kind)
    {
        if (!Check(kind))
            return false;
        Advance();
        return true;
    }

    Token Expect(TokenKind kind, string message)
    {
        if (Current.Kind != kind)
            throw Error(Current, message);
        return Advance();
    }

    static bool IsKeyword(Token token, string keyword) =>
        token.Kind == TokenKind.Identifier &&
        token.Text.Equals(keyword, StringComparison.OrdinalIgnoreCase);

    static bool IsReservedWord(string text) => text.ToLowerInvariant() switch
    {
        "if" or "else" or "while" or "loop" or "for" or "in" or "return" or "break" or
        "continue" or "throw" or "global" or "local" or "static" or "and" or "or" or
        "not" or "true" or "false" or "unset" => true,
        _ => false,
    };

    static AhkException Error(Token token, string message) => new(message, token.Line, token.Column);

    void SkipNewLines()
    {
        while (Check(TokenKind.NewLine))
            Advance();
    }

    public static BlockStmt Parse(string source)
    {
        var tokens = new Lexer(source).Tokenize();
        var parser = new Parser(tokens);
        return parser.ParseProgram();
    }

    BlockStmt ParseProgram()
    {
        var statements = ParseStatements(expectClosingBrace: false);
        if (!Check(TokenKind.EndOfFile))
            throw Error(Current, $"Unexpected token '{Current.Text}'.");
        return new BlockStmt(statements, 1, 1);
    }

    List<Stmt> ParseStatements(bool expectClosingBrace)
    {
        var statements = new List<Stmt>();
        while (true)
        {
            SkipNewLines();
            if (Check(TokenKind.EndOfFile) || (expectClosingBrace && Check(TokenKind.RBrace)))
                break;
            if (!expectClosingBrace && Check(TokenKind.RBrace))
                throw Error(Current, "Unexpected '}'.");

            statements.Add(ParseStatement());

            if (Check(TokenKind.NewLine))
            {
                SkipNewLines();
                continue;
            }

            if (Check(TokenKind.EndOfFile) || (expectClosingBrace && Check(TokenKind.RBrace)))
                break;

            throw Error(Current, $"Unexpected token '{Current.Text}' after statement.");
        }

        return statements;
    }

    Stmt ParseStatement()
    {
        SkipNewLines();
        Token first = Current;

        if (Check(TokenKind.LBrace))
            return ParseBlock();
        if (IsKeyword(first, "if"))
            return ParseIfStatement();
        if (IsKeyword(first, "while"))
            return ParseWhileStatement();
        if (IsKeyword(first, "loop"))
            return ParseLoopStatement();
        if (IsKeyword(first, "for"))
            return ParseForStatement();
        if (IsKeyword(first, "return"))
            return ParseReturnStatement();
        if (IsKeyword(first, "break"))
        {
            Advance();
            return new BreakStmt(first.Line, first.Column);
        }
        if (IsKeyword(first, "continue"))
        {
            Advance();
            return new ContinueStmt(first.Line, first.Column);
        }
        if (IsKeyword(first, "throw"))
            return ParseThrowStatement();
        if (IsKeyword(first, "global") || IsKeyword(first, "local") || IsKeyword(first, "static"))
            return ParseDeclarationStatement();

        if (first.Kind == TokenKind.Identifier)
        {
            FunctionDefStmt? function = TryParseFunctionDefinition();
            if (function is not null)
                return function;
        }

        if (Check(TokenKind.EndOfFile) || Check(TokenKind.RBrace))
            throw Error(first, $"Unexpected token '{first.Text}'.");

        Expr expression = ParseExpression();
        return new ExprStmt(expression, expression.Line, expression.Column);
    }

    BlockStmt ParseBlock()
    {
        Token open = Expect(TokenKind.LBrace, "Expected '{'.");
        var statements = ParseStatements(expectClosingBrace: true);
        Expect(TokenKind.RBrace, "Expected '}'.");
        return new BlockStmt(statements, open.Line, open.Column);
    }

    Stmt ParseBodyStatement()
    {
        SkipNewLines();
        return ParseStatement();
    }

    IfStmt ParseIfStatement()
    {
        Token keyword = Advance();
        Expr condition = ParseExpression();
        Stmt thenBranch = ParseBodyStatement();

        int savedPosition = _position;
        SkipNewLines();
        Stmt? elseBranch = null;
        if (IsKeyword(Current, "else"))
        {
            Advance();
            elseBranch = ParseBodyStatement();
        }
        else
        {
            _position = savedPosition;
        }

        return new IfStmt(condition, thenBranch, elseBranch, keyword.Line, keyword.Column);
    }

    WhileStmt ParseWhileStatement()
    {
        Token keyword = Advance();
        Expr condition = ParseExpression();
        Stmt body = ParseBodyStatement();
        return new WhileStmt(condition, body, keyword.Line, keyword.Column);
    }

    LoopStmt ParseLoopStatement()
    {
        Token keyword = Advance();
        Expr? count = null;
        if (!Check(TokenKind.NewLine) && !Check(TokenKind.LBrace) && !Check(TokenKind.EndOfFile))
            count = ParseExpression();
        Stmt body = ParseBodyStatement();
        return new LoopStmt(count, body, keyword.Line, keyword.Column);
    }

    ForStmt ParseForStatement()
    {
        Token keyword = Advance();
        var variables = new List<string>
        {
            Expect(TokenKind.Identifier, "Expected a loop variable name.").Text,
        };
        while (Match(TokenKind.Comma))
            variables.Add(Expect(TokenKind.Identifier, "Expected a loop variable name.").Text);

        if (!IsKeyword(Current, "in"))
            throw Error(Current, "Expected 'in' in for loop.");

        Advance();
        Expr enumerable = ParseExpression();
        Stmt body = ParseBodyStatement();
        return new ForStmt(variables, enumerable, body, keyword.Line, keyword.Column);
    }

    ReturnStmt ParseReturnStatement()
    {
        Token keyword = Advance();
        Expr? value = null;
        if (!Check(TokenKind.NewLine) && !Check(TokenKind.RBrace) && !Check(TokenKind.EndOfFile))
            value = ParseExpression();
        return new ReturnStmt(value, keyword.Line, keyword.Column);
    }

    ThrowStmt ParseThrowStatement()
    {
        Token keyword = Advance();
        Expr value = ParseExpression();
        return new ThrowStmt(value, keyword.Line, keyword.Column);
    }

    DeclarationStmt ParseDeclarationStatement()
    {
        Token keyword = Advance();
        DeclarationKind kind = IsKeyword(keyword, "global")
            ? DeclarationKind.Global
            : IsKeyword(keyword, "local")
                ? DeclarationKind.Local
                : DeclarationKind.Static;

        var variables = new List<VariableDeclaration>();
        while (true)
        {
            Token nameToken = Expect(TokenKind.Identifier, "Expected a variable name.");
            Expr? initializer = null;
            if (Match(TokenKind.Assign))
                initializer = ParseExpression();
            variables.Add(new VariableDeclaration(nameToken.Text, initializer));
            if (!Match(TokenKind.Comma))
                break;
        }

        return new DeclarationStmt(kind, variables, keyword.Line, keyword.Column);
    }

    FunctionDefStmt? TryParseFunctionDefinition()
    {
        if (Current.Kind != TokenKind.Identifier || Peek(1).Kind != TokenKind.LParen)
            return null;
        if (IsReservedWord(Current.Text))
            return null;

        int depth = 0;
        int closeIndex = -1;
        for (int i = _position + 1; i < _tokens.Count; i++)
        {
            TokenKind kind = _tokens[i].Kind;
            if (kind == TokenKind.LParen)
            {
                depth++;
            }
            else if (kind == TokenKind.RParen)
            {
                depth--;
                if (depth == 0)
                {
                    closeIndex = i;
                    break;
                }
            }
            else if (kind == TokenKind.EndOfFile)
            {
                break;
            }
        }

        if (closeIndex < 0 || closeIndex + 1 >= _tokens.Count)
            return null;

        TokenKind after = _tokens[closeIndex + 1].Kind;
        if (after != TokenKind.LBrace && after != TokenKind.Arrow)
            return null;

        Token nameToken = Advance();
        Expect(TokenKind.LParen, "Expected '('.");
        List<Parameter> parameters = ParseParameterList();

        Stmt body;
        if (Match(TokenKind.Arrow))
        {
            Expr expression = ParseExpression();
            body = new ReturnStmt(expression, expression.Line, expression.Column);
        }
        else
        {
            body = ParseBlock();
        }

        return new FunctionDefStmt(nameToken.Text, parameters, body, nameToken.Line, nameToken.Column);
    }

    List<Parameter> ParseParameterList()
    {
        var parameters = new List<Parameter>();
        SkipNewLines();
        if (Match(TokenKind.RParen))
            return parameters;

        while (true)
        {
            SkipNewLines();
            if (Match(TokenKind.Star))
            {
                parameters.Add(new Parameter("*", null, true));
            }
            else
            {
                Token nameToken = Expect(TokenKind.Identifier, "Expected a parameter name.");
                bool variadic = Match(TokenKind.Star);
                Expr? defaultValue = null;
                if (Match(TokenKind.Assign))
                    defaultValue = ParseExpression();
                parameters.Add(new Parameter(nameToken.Text, defaultValue, variadic));
            }

            SkipNewLines();
            if (Match(TokenKind.Comma))
                continue;
            break;
        }

        Expect(TokenKind.RParen, "Expected ')' after parameters.");
        return parameters;
    }

    Expr ParseExpression() => ParseAssignmentLevel();

    Expr ParseAssignmentLevel()
    {
        Expr left = ParseTernaryLevel();
        if (IsAssignmentOperator(Current.Kind))
        {
            Token op = Advance();
            Expr right = ParseAssignmentLevel();
            return new AssignExpr(left, op.Kind, right, op.Line, op.Column);
        }
        return left;
    }

    static bool IsAssignmentOperator(TokenKind kind) => kind is
        TokenKind.Assign or TokenKind.PlusAssign or TokenKind.MinusAssign or
        TokenKind.StarAssign or TokenKind.SlashAssign or TokenKind.IntDivAssign or
        TokenKind.ConcatAssign or TokenKind.BitOrAssign or TokenKind.BitAndAssign or
        TokenKind.BitXorAssign or TokenKind.ShiftLeftAssign or TokenKind.ShiftRightAssign;

    Expr ParseTernaryLevel()
    {
        Expr condition = ParseOrLevel();
        if (Match(TokenKind.Question))
        {
            Expr whenTrue = ParseExpression();
            Expect(TokenKind.Colon, "Expected ':' in ternary expression.");
            Expr whenFalse = ParseExpression();
            return new TernaryExpr(condition, whenTrue, whenFalse, condition.Line, condition.Column);
        }
        return condition;
    }

    Expr ParseOrLevel()
    {
        Expr left = ParseAndLevel();
        while (true)
        {
            Token op;
            if (Check(TokenKind.LogicalOr) || IsKeyword(Current, "or"))
                op = Advance();
            else
                break;

            Expr right = ParseAndLevel();
            left = new BinaryExpr(left, TokenKind.LogicalOr, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseAndLevel()
    {
        Expr left = ParseBitOrLevel();
        while (true)
        {
            Token op;
            if (Check(TokenKind.LogicalAnd) || IsKeyword(Current, "and"))
                op = Advance();
            else
                break;

            Expr right = ParseBitOrLevel();
            left = new BinaryExpr(left, TokenKind.LogicalAnd, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseBitOrLevel()
    {
        Expr left = ParseBitXorLevel();
        while (Check(TokenKind.BitOr))
        {
            Token op = Advance();
            Expr right = ParseBitXorLevel();
            left = new BinaryExpr(left, TokenKind.BitOr, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseBitXorLevel()
    {
        Expr left = ParseBitAndLevel();
        while (Check(TokenKind.BitXor))
        {
            Token op = Advance();
            Expr right = ParseBitAndLevel();
            left = new BinaryExpr(left, TokenKind.BitXor, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseBitAndLevel()
    {
        Expr left = ParseEqualityLevel();
        while (Check(TokenKind.BitAnd))
        {
            Token op = Advance();
            Expr right = ParseEqualityLevel();
            left = new BinaryExpr(left, TokenKind.BitAnd, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseEqualityLevel()
    {
        Expr left = ParseRelationalLevel();
        while (Check(TokenKind.Equal) || Check(TokenKind.CaseEqual) ||
               Check(TokenKind.NotEqual) || Check(TokenKind.NotEqualAlt))
        {
            Token op = Advance();
            Expr right = ParseRelationalLevel();
            left = new BinaryExpr(left, op.Kind, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseRelationalLevel()
    {
        Expr left = ParseConcatLevel();
        while (Check(TokenKind.Less) || Check(TokenKind.LessEqual) ||
               Check(TokenKind.Greater) || Check(TokenKind.GreaterEqual))
        {
            Token op = Advance();
            Expr right = ParseConcatLevel();
            left = new BinaryExpr(left, op.Kind, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseConcatLevel()
    {
        Expr left = ParseShiftLevel();
        while (Check(TokenKind.Dot))
        {
            Token op = Advance();
            Expr right = ParseShiftLevel();
            left = new BinaryExpr(left, TokenKind.Dot, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseShiftLevel()
    {
        Expr left = ParseAdditiveLevel();
        while (Check(TokenKind.ShiftLeft) || Check(TokenKind.ShiftRight))
        {
            Token op = Advance();
            Expr right = ParseAdditiveLevel();
            left = new BinaryExpr(left, op.Kind, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseAdditiveLevel()
    {
        Expr left = ParseMultiplicativeLevel();
        while (Check(TokenKind.Plus) || Check(TokenKind.Minus))
        {
            Token op = Advance();
            Expr right = ParseMultiplicativeLevel();
            left = new BinaryExpr(left, op.Kind, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParseMultiplicativeLevel()
    {
        Expr left = ParseUnaryLevel();
        while (true)
        {
            if (Check(TokenKind.Star) && IsSpreadStar())
                break;

            if (Check(TokenKind.Star) || Check(TokenKind.Slash) || Check(TokenKind.IntDiv))
            {
                Token op = Advance();
                Expr right = ParseUnaryLevel();
                left = new BinaryExpr(left, op.Kind, right, op.Line, op.Column);
                continue;
            }

            break;
        }
        return left;
    }

    bool IsSpreadStar()
    {
        if (!Check(TokenKind.Star))
            return false;
        TokenKind next = Peek(1).Kind;
        return next is TokenKind.Comma or TokenKind.RParen or TokenKind.NewLine or TokenKind.RBracket;
    }

    Expr ParseUnaryLevel()
    {
        if (Check(TokenKind.Plus) || Check(TokenKind.Minus) || Check(TokenKind.LogicalNot) ||
            Check(TokenKind.BitNot) || Check(TokenKind.Increment) || Check(TokenKind.Decrement) ||
            IsKeyword(Current, "not"))
        {
            Token op = Advance();
            TokenKind kind = IsKeyword(op, "not") ? TokenKind.LogicalNot : op.Kind;
            Expr operand = ParseUnaryLevel();
            return new UnaryExpr(kind, operand, op.Line, op.Column);
        }

        return ParsePowerLevel();
    }

    Expr ParsePowerLevel()
    {
        Expr left = ParsePostfixLevel();
        if (Check(TokenKind.Power))
        {
            Token op = Advance();
            Expr right = ParseUnaryLevel();
            return new BinaryExpr(left, TokenKind.Power, right, op.Line, op.Column);
        }
        return left;
    }

    Expr ParsePostfixLevel()
    {
        Expr expression = ParsePrimary();

        while (true)
        {
            if (Check(TokenKind.LParen))
            {
                Token open = Advance();
                List<Expr> arguments = ParseCallArguments();
                expression = new CallExpr(expression, arguments, open.Line, open.Column);
                continue;
            }

            if (Check(TokenKind.LBracket))
            {
                Token open = Advance();
                SkipNewLines();
                Expr index = ParseExpression();
                SkipNewLines();
                Expect(TokenKind.RBracket, "Expected ']' after index.");
                expression = new IndexExpr(expression, index, open.Line, open.Column);
                continue;
            }

            if (IsMemberDot())
            {
                Advance();
                Token member = Expect(TokenKind.Identifier, "Expected a property name after '.'.");
                expression = new MemberExpr(expression, member.Text, member.Line, member.Column);
                continue;
            }

            if (Check(TokenKind.Increment) || Check(TokenKind.Decrement))
            {
                Token op = Advance();
                expression = new PostfixExpr(expression, op.Kind, op.Line, op.Column);
                continue;
            }

            break;
        }

        return expression;
    }

    bool IsMemberDot()
    {
        if (Current.Kind != TokenKind.Dot)
            return false;
        Token next = Peek(1);
        return !Current.LeadingWhitespace &&
               !next.LeadingWhitespace &&
               next.Kind == TokenKind.Identifier;
    }

    Expr ParsePrimary()
    {
        Token token = Current;

        switch (token.Kind)
        {
            case TokenKind.Number:
            case TokenKind.String:
                Advance();
                return new LiteralExpr(token.Literal, token.Line, token.Column);

            case TokenKind.Identifier:
                if (IsKeyword(token, "true"))
                {
                    Advance();
                    return new LiteralExpr(1L, token.Line, token.Column);
                }
                if (IsKeyword(token, "false"))
                {
                    Advance();
                    return new LiteralExpr(0L, token.Line, token.Column);
                }
                if (IsKeyword(token, "unset"))
                {
                    Advance();
                    return new LiteralExpr(null, token.Line, token.Column);
                }
                if (Peek(1).Kind == TokenKind.Arrow)
                {
                    Advance();
                    Advance();
                    Expr body = ParseExpression();
                    return new LambdaExpr(
                        [new Parameter(token.Text, null, false)],
                        body,
                        token.Line,
                        token.Column);
                }
                Advance();
                return new VariableExpr(token.Text, token.Line, token.Column);

            case TokenKind.LParen:
                return ParseParenthesizedOrLambda();

            case TokenKind.LBracket:
                return ParseArrayLiteral();

            case TokenKind.LBrace:
                return ParseObjectLiteral();

            default:
                throw Error(token, $"Unexpected token '{token.Text}'.");
        }
    }

    Expr ParseParenthesizedOrLambda()
    {
        Token open = Current;
        if (IsLambdaParenthesis())
        {
            Advance();
            List<Parameter> parameters = ParseParameterList();
            Expect(TokenKind.Arrow, "Expected '=>' after lambda parameters.");
            Expr body = ParseExpression();
            return new LambdaExpr(parameters, body, open.Line, open.Column);
        }

        Advance();
        SkipNewLines();
        Expr expression = ParseExpression();
        SkipNewLines();
        Expect(TokenKind.RParen, "Expected ')' after expression.");
        return expression;
    }

    bool IsLambdaParenthesis()
    {
        int depth = 0;
        for (int i = _position; i < _tokens.Count; i++)
        {
            TokenKind kind = _tokens[i].Kind;
            if (kind == TokenKind.LParen)
            {
                depth++;
            }
            else if (kind == TokenKind.RParen)
            {
                depth--;
                if (depth == 0)
                    return i + 1 < _tokens.Count && _tokens[i + 1].Kind == TokenKind.Arrow;
            }
            else if (kind == TokenKind.EndOfFile)
            {
                break;
            }
        }
        return false;
    }

    List<Expr> ParseCallArguments()
    {
        var arguments = new List<Expr>();
        SkipNewLines();
        if (Match(TokenKind.RParen))
            return arguments;

        while (true)
        {
            SkipNewLines();
            Expr argument = ParseExpression();
            if (Check(TokenKind.Star) && IsSpreadStar())
            {
                Token star = Advance();
                argument = new SpreadExpr(argument, star.Line, star.Column);
            }
            arguments.Add(argument);

            SkipNewLines();
            if (Match(TokenKind.Comma))
            {
                SkipNewLines();
                if (Match(TokenKind.RParen))
                    break;
                continue;
            }

            Expect(TokenKind.RParen, "Expected ')' after arguments.");
            break;
        }

        return arguments;
    }

    ArrayLiteralExpr ParseArrayLiteral()
    {
        Token open = Expect(TokenKind.LBracket, "Expected '['.");
        var items = new List<Expr>();
        SkipNewLines();
        if (Match(TokenKind.RBracket))
            return new ArrayLiteralExpr(items, open.Line, open.Column);

        while (true)
        {
            SkipNewLines();
            items.Add(ParseExpression());
            SkipNewLines();
            if (Match(TokenKind.Comma))
            {
                SkipNewLines();
                if (Match(TokenKind.RBracket))
                    break;
                continue;
            }

            Expect(TokenKind.RBracket, "Expected ']' after array literal.");
            break;
        }

        return new ArrayLiteralExpr(items, open.Line, open.Column);
    }

    ObjectLiteralExpr ParseObjectLiteral()
    {
        Token open = Expect(TokenKind.LBrace, "Expected '{'.");
        var properties = new List<ObjectProperty>();
        SkipNewLines();
        if (Match(TokenKind.RBrace))
            return new ObjectLiteralExpr(properties, open.Line, open.Column);

        while (true)
        {
            SkipNewLines();
            Token keyToken = Current;
            string name;
            if (keyToken.Kind == TokenKind.Identifier)
            {
                name = Advance().Text;
            }
            else if (keyToken.Kind == TokenKind.String)
            {
                Advance();
                name = keyToken.Literal as string ?? string.Empty;
            }
            else if (keyToken.Kind == TokenKind.Number)
            {
                Advance();
                name = keyToken.Text;
            }
            else
            {
                throw Error(keyToken, "Expected a property name.");
            }

            Expect(TokenKind.Colon, "Expected ':' after property name.");
            Expr value = ParseExpression();
            properties.Add(new ObjectProperty(name, value));

            SkipNewLines();
            if (Match(TokenKind.Comma))
            {
                SkipNewLines();
                if (Match(TokenKind.RBrace))
                    break;
                continue;
            }

            Expect(TokenKind.RBrace, "Expected '}' after object literal.");
            break;
        }

        return new ObjectLiteralExpr(properties, open.Line, open.Column);
    }
}
