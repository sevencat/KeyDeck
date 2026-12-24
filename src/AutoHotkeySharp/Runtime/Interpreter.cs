using System.Diagnostics;
using AHK.Parsing;
using AHK.Values;

namespace AHK.Runtime;

internal sealed class Interpreter
{
    readonly BlockStmt _program;
    readonly BuiltinFunctionRegistry _builtins;
    readonly CancellationToken _cancellationToken;
    readonly Scope _globalScope;
    readonly ScriptRuntimeContext _context;
    readonly AutomationState _automation;
    readonly ScriptGuiManager _gui;
    readonly Dictionary<string, ScriptFunction> _functions = new(StringComparer.OrdinalIgnoreCase);
    Scope _scope;
    int _currentLine;
    int _currentColumn;

    public Interpreter(
        BlockStmt program,
        ScriptOptions options,
        BuiltinFunctionRegistry builtins,
        CancellationToken cancellationToken)
    {
        _program = program;
        Options = options;
        _builtins = builtins;
        _cancellationToken = cancellationToken;
        _automation = new AutomationState(options);
        _globalScope = new Scope(parent: null, isFunctionBoundary: true);
        _scope = _globalScope;
        _context = new ScriptRuntimeContext(this);
        _gui = new ScriptGuiManager(this, options.GuiHost);
    }

    public ScriptOptions Options { get; }

    public CancellationToken CancellationToken => _cancellationToken;

    internal AutomationState Automation => _automation;

    internal ScriptGuiManager Gui => _gui;

    public int CurrentLine => _currentLine;

    public int CurrentColumn => _currentColumn;

    public ScriptResult Run()
    {
        var stopwatch = Stopwatch.StartNew();
        object? returnValue = string.Empty;
        int exitCode = 0;

        HoistFunctions(_program.Statements);

        try
        {
            try
            {
                ExecuteStatements(_program.Statements);
            }
            catch (ReturnSignal signal)
            {
                returnValue = signal.Value;
            }

            _gui.RunEventLoop();
        }
        catch (ExitAppSignal signal)
        {
            exitCode = signal.ExitCode;
        }
        catch (BreakSignal)
        {
            throw new AhkException("'break' can only be used inside a loop.", _currentLine, _currentColumn);
        }
        catch (ContinueSignal)
        {
            throw new AhkException("'continue' can only be used inside a loop.", _currentLine, _currentColumn);
        }
        finally
        {
            _gui.CloseAll();
        }

        stopwatch.Stop();
        return new ScriptResult(exitCode, returnValue, stopwatch.Elapsed);
    }

    void HoistFunctions(IReadOnlyList<Stmt> statements)
    {
        foreach (Stmt statement in statements)
        {
            if (statement is FunctionDefStmt definition)
                RegisterFunction(definition);
        }
    }

    void RegisterFunction(FunctionDefStmt definition)
    {
        _functions[definition.Name] = new ScriptFunction(
            definition.Name,
            definition.Parameters,
            definition.Body,
            closure: null,
            isLambda: false);
    }

    void ExecuteStatements(IReadOnlyList<Stmt> statements)
    {
        foreach (Stmt statement in statements)
            ExecuteStatement(statement);
    }

    void ExecuteStatement(Stmt statement)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        if (statement.Line > 0)
        {
            _currentLine = statement.Line;
            _currentColumn = statement.Column;
        }

        switch (statement)
        {
            case BlockStmt block:
                ExecuteStatements(block.Statements);
                break;

            case ExprStmt expressionStatement:
                Evaluate(expressionStatement.Expression);
                break;

            case IfStmt ifStatement:
                if (AhkValueOps.IsTruthy(Evaluate(ifStatement.Condition)))
                    ExecuteStatement(ifStatement.ThenBranch);
                else if (ifStatement.ElseBranch is not null)
                    ExecuteStatement(ifStatement.ElseBranch);
                break;

            case WhileStmt whileStatement:
                while (AhkValueOps.IsTruthy(Evaluate(whileStatement.Condition)))
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        ExecuteStatement(whileStatement.Body);
                    }
                    catch (BreakSignal)
                    {
                        break;
                    }
                    catch (ContinueSignal)
                    {
                        continue;
                    }
                }
                break;

            case LoopStmt loopStatement:
                if (loopStatement.Count is null)
                {
                    while (true)
                    {
                        _cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            ExecuteStatement(loopStatement.Body);
                        }
                        catch (BreakSignal)
                        {
                            break;
                        }
                        catch (ContinueSignal)
                        {
                            continue;
                        }
                    }
                }
                else
                {
                    long count = AhkValueOps.ToInteger(Evaluate(loopStatement.Count), loopStatement.Line, loopStatement.Column);
                    for (long i = 0; i < count; i++)
                    {
                        _cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            ExecuteStatement(loopStatement.Body);
                        }
                        catch (BreakSignal)
                        {
                            break;
                        }
                        catch (ContinueSignal)
                        {
                            continue;
                        }
                    }
                }
                break;

            case ForStmt forStatement:
                ExecuteFor(forStatement);
                break;

            case ReturnStmt returnStatement:
                throw new ReturnSignal(returnStatement.Value is null ? string.Empty : Evaluate(returnStatement.Value));

            case BreakStmt:
                throw new BreakSignal();

            case ContinueStmt:
                throw new ContinueSignal();

            case ThrowStmt throwStatement:
            {
                object? value = Evaluate(throwStatement.Value);
                string message = value is string text ? text : AhkValueOps.ToDisplayString(value);
                throw new AhkException(
                    message,
                    throwStatement.Line > 0 ? throwStatement.Line : _currentLine,
                    throwStatement.Column > 0 ? throwStatement.Column : _currentColumn);
            }

            case FunctionDefStmt definition:
                RegisterFunction(definition);
                break;

            case DeclarationStmt declaration:
                ExecuteDeclaration(declaration);
                break;

            default:
                throw new AhkException("Unsupported statement.", statement.Line, statement.Column);
        }
    }

    void ExecuteFor(ForStmt statement)
    {
        if (statement.Variables.Count is < 1 or > 2)
            throw new AhkException("for loop supports one or two variables.", statement.Line, statement.Column);

        object? enumerable = Evaluate(statement.Enumerable);
        var items = new List<(object? Key, object? Value)>();

        switch (enumerable)
        {
            case AhkArray array:
                for (int i = 0; i < array.Length; i++)
                    items.Add((i + 1L, array.Get(i + 1L)));
                break;

            case AhkMap map:
                foreach (KeyValuePair<object?, object?> entry in map.Entries)
                    items.Add((entry.Key, entry.Value));
                break;

            case AhkObject obj:
                foreach (KeyValuePair<string, object?> property in obj.EnumerateOwnProperties())
                    items.Add((property.Key, property.Value));
                break;

            default:
                throw new AhkException(
                    $"Value of type {AhkValueOps.TypeName(enumerable)} is not enumerable.",
                    statement.Enumerable.Line,
                    statement.Enumerable.Column);
        }

        foreach ((object? key, object? value) in items)
        {
            _cancellationToken.ThrowIfCancellationRequested();

            if (statement.Variables.Count == 1)
                _scope.Assign(statement.Variables[0], enumerable is AhkArray ? value : key);
            else
            {
                _scope.Assign(statement.Variables[0], key);
                _scope.Assign(statement.Variables[1], value);
            }

            try
            {
                ExecuteStatement(statement.Body);
            }
            catch (BreakSignal)
            {
                break;
            }
            catch (ContinueSignal)
            {
                continue;
            }
        }
    }

    void ExecuteDeclaration(DeclarationStmt declaration)
    {
        foreach (VariableDeclaration variable in declaration.Variables)
        {
            if (declaration.Kind == DeclarationKind.Global)
            {
                _scope.DeclareGlobal(variable.Name);
                if (variable.Initializer is not null)
                    _scope.Assign(variable.Name, Evaluate(variable.Initializer));
                continue;
            }

            object? value = variable.Initializer is not null ? Evaluate(variable.Initializer) : null;
            _scope.SetLocal(variable.Name, value);
        }
    }

    object? Evaluate(Expr expression)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        if (expression.Line > 0)
        {
            _currentLine = expression.Line;
            _currentColumn = expression.Column;
        }

        switch (expression)
        {
            case LiteralExpr literal:
                return literal.Value;

            case VariableExpr variable:
                return ReadVariable(variable);

            case UnaryExpr unary:
                return EvaluateUnary(unary);

            case PostfixExpr postfix:
                return EvaluatePostfix(postfix);

            case BinaryExpr binary:
                return EvaluateBinary(binary);

            case TernaryExpr ternary:
                return AhkValueOps.IsTruthy(Evaluate(ternary.Condition))
                    ? Evaluate(ternary.WhenTrue)
                    : Evaluate(ternary.WhenFalse);

            case AssignExpr assignment:
                return EvaluateAssignment(assignment);

            case CallExpr call:
                return EvaluateCall(call);

            case SpreadExpr spread:
                throw new AhkException("Spread operator is only valid in call arguments.", spread.Line, spread.Column);

            case MemberExpr member:
                return EvaluateMember(member);

            case IndexExpr index:
                return EvaluateIndex(index);

            case ArrayLiteralExpr arrayLiteral:
                return EvaluateArrayLiteral(arrayLiteral);

            case ObjectLiteralExpr objectLiteral:
                return EvaluateObjectLiteral(objectLiteral);

            case LambdaExpr lambda:
                return EvaluateLambda(lambda);

            default:
                throw new AhkException("Unsupported expression.", expression.Line, expression.Column);
        }
    }

    object? ReadVariable(VariableExpr expression)
    {
        if (_scope.TryGet(expression.Name, out object? value))
            return value;

        if (TryGetBuiltinVariable(expression.Name, out value))
            return value;

        if (TryGetFunctionValue(expression.Name, out value))
            return value;

        throw new AhkException(
            $"Variable '{expression.Name}' has not been assigned a value.",
            expression.Line,
            expression.Column);
    }

    bool TryGetBuiltinVariable(string name, out object? value) =>
        AutomationVariables.TryGet(this, name, out value);

    bool TryGetFunctionValue(string name, out object? value)
    {
        if (_functions.TryGetValue(name, out ScriptFunction? function))
        {
            value = AhkFunction.ForUser(name, function);
            return true;
        }

        if (_builtins.Contains(name))
        {
            value = AhkFunction.ForBuiltin(name);
            return true;
        }

        value = null;
        return false;
    }

    internal object ResolveFunction(string name)
    {
        if (TryGetFunctionValue(name, out object? value) && value is not null)
            return value;

        throw new AhkException($"Function '{name}' not found.", _currentLine, _currentColumn);
    }

    internal AhkFunction ResolveCallback(object? value)
    {
        if (value is AhkFunction function)
            return function;
        if (value is string name && !string.IsNullOrWhiteSpace(name))
        {
            object resolved = ResolveFunction(name.Trim());
            if (resolved is AhkFunction resolvedFunction)
                return resolvedFunction;
        }
        throw new AhkException("Expected a function or function name for the event callback.");
    }

    internal void SleepWithPump(int milliseconds) => _gui.Sleep(milliseconds);

    internal object? InvokeCallback(AhkFunction function, object?[] arguments)
    {
        ArgumentNullException.ThrowIfNull(function);
        object?[] effective = AdaptCallbackArguments(function, arguments);
        try
        {
            return InvokeFunction(function, effective, 0, 0);
        }
        catch (AhkException exception) when (exception.Line == 0)
        {
            throw exception.WithPosition(_currentLine, _currentColumn);
        }
    }

    static object?[] AdaptCallbackArguments(AhkFunction function, object?[] arguments)
    {
        if (function.UserFunction is { } userFunction && arguments.Length > 0)
        {
            bool hasVariadic = false;
            foreach (Parameter parameter in userFunction.Parameters)
            {
                if (parameter.IsVariadic)
                {
                    hasVariadic = true;
                    break;
                }
            }

            if (!hasVariadic)
            {
                int max = userFunction.Parameters.Count;
                if (arguments.Length > max)
                    return max == 0 ? [] : arguments[..max];
            }
        }
        return arguments;
    }

    object? EvaluateUnary(UnaryExpr unary)
    {
        switch (unary.Operator)
        {
            case TokenKind.Increment:
            case TokenKind.Decrement:
            {
                object? current = ReadTarget(unary.Operand);
                object? updated = ApplyBinary(
                    unary.Operator == TokenKind.Increment ? TokenKind.Plus : TokenKind.Minus,
                    current,
                    1L,
                    unary.Line,
                    unary.Column);
                WriteTarget(unary.Operand, updated, unary.Line, unary.Column);
                return updated;
            }

            case TokenKind.Plus:
                return AhkValueOps.ToNumberValue(Evaluate(unary.Operand), unary.Line, unary.Column);

            case TokenKind.Minus:
            {
                object number = AhkValueOps.ToNumberValue(Evaluate(unary.Operand), unary.Line, unary.Column);
                return number switch
                {
                    long integer => -integer,
                    double floating => -floating,
                    _ => throw new AhkException("Expected a Number.", unary.Line, unary.Column),
                };
            }

            case TokenKind.BitNot:
                return ~AhkValueOps.ToInteger(Evaluate(unary.Operand), unary.Line, unary.Column);

            case TokenKind.LogicalNot:
                return AhkValueOps.IsTruthy(Evaluate(unary.Operand)) ? 0L : 1L;

            default:
                throw new AhkException(
                    $"Unsupported unary operator '{unary.Operator}'.",
                    unary.Line,
                    unary.Column);
        }
    }

    object? EvaluatePostfix(PostfixExpr postfix)
    {
        object? current = ReadTarget(postfix.Target);
        object? updated = ApplyBinary(
            postfix.Operator == TokenKind.Increment ? TokenKind.Plus : TokenKind.Minus,
            current,
            1L,
            postfix.Line,
            postfix.Column);
        WriteTarget(postfix.Target, updated, postfix.Line, postfix.Column);
        return current;
    }

    object? EvaluateBinary(BinaryExpr binary)
    {
        if (binary.Operator == TokenKind.LogicalAnd)
        {
            if (!AhkValueOps.IsTruthy(Evaluate(binary.Left)))
                return 0L;
            return AhkValueOps.IsTruthy(Evaluate(binary.Right)) ? 1L : 0L;
        }

        if (binary.Operator == TokenKind.LogicalOr)
        {
            if (AhkValueOps.IsTruthy(Evaluate(binary.Left)))
                return 1L;
            return AhkValueOps.IsTruthy(Evaluate(binary.Right)) ? 1L : 0L;
        }

        object? left = Evaluate(binary.Left);
        object? right = Evaluate(binary.Right);
        return ApplyBinary(binary.Operator, left, right, binary.Line, binary.Column);
    }

    object? ApplyBinary(TokenKind op, object? left, object? right, int line, int column)
    {
        switch (op)
        {
            case TokenKind.Plus:
            case TokenKind.Minus:
            case TokenKind.Star:
            case TokenKind.Slash:
            case TokenKind.IntDiv:
            case TokenKind.Power:
            {
                object leftNumber = AhkValueOps.ToNumberValue(left, line, column);
                object rightNumber = AhkValueOps.ToNumberValue(right, line, column);
                double leftDouble = AhkValueOps.AsDouble(leftNumber);
                double rightDouble = AhkValueOps.AsDouble(rightNumber);
                bool bothIntegers = leftNumber is long && rightNumber is long;
                long leftInteger = leftNumber is long leftLong ? leftLong : 0;
                long rightInteger = rightNumber is long rightLong ? rightLong : 0;

                return op switch
                {
                    TokenKind.Plus => bothIntegers ? leftInteger + rightInteger : leftDouble + rightDouble,
                    TokenKind.Minus => bothIntegers ? leftInteger - rightInteger : leftDouble - rightDouble,
                    TokenKind.Star => bothIntegers ? leftInteger * rightInteger : leftDouble * rightDouble,
                    TokenKind.Slash => rightDouble == 0
                        ? throw new AhkException("Division by zero.", line, column)
                        : leftDouble / rightDouble,
                    TokenKind.IntDiv => rightDouble == 0
                        ? throw new AhkException("Division by zero.", line, column)
                        : (long)Math.Floor(leftDouble / rightDouble),
                    _ => Power(leftDouble, rightDouble, bothIntegers, rightInteger, line, column),
                };
            }

            case TokenKind.BitAnd:
                return AhkValueOps.ToInteger(left, line, column) & AhkValueOps.ToInteger(right, line, column);

            case TokenKind.BitOr:
                return AhkValueOps.ToInteger(left, line, column) | AhkValueOps.ToInteger(right, line, column);

            case TokenKind.BitXor:
                return AhkValueOps.ToInteger(left, line, column) ^ AhkValueOps.ToInteger(right, line, column);

            case TokenKind.ShiftLeft:
                return AhkValueOps.ToInteger(left, line, column) <<
                       (int)(AhkValueOps.ToInteger(right, line, column) & 63);

            case TokenKind.ShiftRight:
                return AhkValueOps.ToInteger(left, line, column) >>
                       (int)(AhkValueOps.ToInteger(right, line, column) & 63);

            case TokenKind.Dot:
                return AhkValueOps.ToStringValue(left, line, column) +
                       AhkValueOps.ToStringValue(right, line, column);

            case TokenKind.Equal:
                return AhkValueOps.ValuesEqual(left, right, caseSensitive: false) ? 1L : 0L;

            case TokenKind.CaseEqual:
                return AhkValueOps.ValuesEqual(left, right, caseSensitive: true) ? 1L : 0L;

            case TokenKind.NotEqual:
            case TokenKind.NotEqualAlt:
                return AhkValueOps.ValuesEqual(left, right, caseSensitive: false) ? 0L : 1L;

            case TokenKind.Less:
                return AhkValueOps.CompareValues(left, right, line, column) < 0 ? 1L : 0L;

            case TokenKind.LessEqual:
                return AhkValueOps.CompareValues(left, right, line, column) <= 0 ? 1L : 0L;

            case TokenKind.Greater:
                return AhkValueOps.CompareValues(left, right, line, column) > 0 ? 1L : 0L;

            case TokenKind.GreaterEqual:
                return AhkValueOps.CompareValues(left, right, line, column) >= 0 ? 1L : 0L;

            default:
                throw new AhkException($"Unsupported binary operator '{op}'.", line, column);
        }
    }

    static object Power(double left, double right, bool bothIntegers, long rightInteger, int line, int column)
    {
        double result = Math.Pow(left, right);
        if (double.IsNaN(result) || double.IsInfinity(result))
            return result;
        if (bothIntegers && rightInteger >= 0 &&
            result >= long.MinValue && result <= long.MaxValue &&
            Math.Truncate(result) == result)
        {
            return (long)result;
        }
        return result;
    }

    object? EvaluateAssignment(AssignExpr assignment)
    {
        if (assignment.Operator == TokenKind.Assign)
        {
            object? value = Evaluate(assignment.Value);
            WriteTarget(assignment.Target, value, assignment.Line, assignment.Column);
            return value;
        }

        object? current = ReadTarget(assignment.Target);
        object? right = Evaluate(assignment.Value);
        TokenKind binaryOperator = assignment.Operator switch
        {
            TokenKind.PlusAssign => TokenKind.Plus,
            TokenKind.MinusAssign => TokenKind.Minus,
            TokenKind.StarAssign => TokenKind.Star,
            TokenKind.SlashAssign => TokenKind.Slash,
            TokenKind.IntDivAssign => TokenKind.IntDiv,
            TokenKind.ConcatAssign => TokenKind.Dot,
            TokenKind.BitOrAssign => TokenKind.BitOr,
            TokenKind.BitAndAssign => TokenKind.BitAnd,
            TokenKind.BitXorAssign => TokenKind.BitXor,
            TokenKind.ShiftLeftAssign => TokenKind.ShiftLeft,
            TokenKind.ShiftRightAssign => TokenKind.ShiftRight,
            _ => throw new AhkException("Invalid assignment operator.", assignment.Line, assignment.Column),
        };
        object? result = ApplyBinary(binaryOperator, current, right, assignment.Line, assignment.Column);
        WriteTarget(assignment.Target, result, assignment.Line, assignment.Column);
        return result;
    }

    object? ReadTarget(Expr target)
    {
        return target switch
        {
            VariableExpr variable => ReadVariable(variable),
            MemberExpr member => EvaluateMember(member),
            IndexExpr index => EvaluateIndex(index),
            _ => throw new AhkException("Invalid assignment target.", target.Line, target.Column),
        };
    }

    void WriteTarget(Expr target, object? value, int line, int column)
    {
        switch (target)
        {
            case VariableExpr variable:
                if (AutomationVariables.TrySet(this, variable.Name, value, line, column))
                    break;
                _scope.Assign(variable.Name, value);
                break;

            case MemberExpr member:
            {
                object? container = Evaluate(member.Target);
                switch (container)
                {
                    case IAhkDynamicObject dynamicObject:
                        try
                        {
                            dynamicObject.SetMember(member.Member, value);
                        }
                        catch (AhkException exception) when (exception.Line == 0)
                        {
                            throw exception.WithPosition(line, column);
                        }
                        break;

                    case AhkObject obj:
                        obj.SetProperty(member.Member, value);
                        break;

                    case AhkArray array when member.Member.Equals("Length", StringComparison.OrdinalIgnoreCase):
                        array.Resize((int)AhkValueOps.ToInteger(value, line, column));
                        break;

                    case AhkMap map when member.Member.Equals("CaseSense", StringComparison.OrdinalIgnoreCase):
                        map.CaseSensitive = ParseCaseSense(value);
                        break;

                    default:
                        throw new AhkException(
                            $"Cannot set property '{member.Member}' on a {AhkValueOps.TypeName(container)}.",
                            line,
                            column);
                }
                break;
            }

            case IndexExpr index:
            {
                object? container = Evaluate(index.Target);
                object? key = Evaluate(index.Index);
                switch (container)
                {
                    case AhkArray array:
                        array.Set(AhkValueOps.ToInteger(key, line, column), value, line, column);
                        break;

                    case AhkMap map:
                        map.Set(key, value);
                        break;

                    case IAhkDynamicObject dynamicObject:
                        try
                        {
                            dynamicObject.SetIndex(key, value);
                        }
                        catch (AhkException exception) when (exception.Line == 0)
                        {
                            throw exception.WithPosition(line, column);
                        }
                        break;

                    case AhkObject obj:
                        obj.SetProperty(AhkValueOps.ToStringValue(key, line, column), value);
                        break;

                    default:
                        throw new AhkException(
                            $"Cannot assign to an index of a {AhkValueOps.TypeName(container)}.",
                            line,
                            column);
                }
                break;
            }

            default:
                throw new AhkException("Invalid assignment target.", line, column);
        }
    }

    static bool ParseCaseSense(object? value)
    {
        if (value is string text)
        {
            if (text.Equals("On", StringComparison.OrdinalIgnoreCase) || text == "1")
                return true;
            if (text.Equals("Off", StringComparison.OrdinalIgnoreCase) || text == "0")
                return false;
        }
        return AhkValueOps.IsTruthy(value);
    }

    object? EvaluateCall(CallExpr call)
    {
        if (call.Callee is VariableExpr variable)
        {
            object?[] arguments = EvaluateArguments(call.Arguments);
            if (_scope.TryGet(variable.Name, out object? variableValue) ||
                TryGetBuiltinVariable(variable.Name, out variableValue))
            {
                return InvokeValue(variableValue, arguments, variable.Line, variable.Column);
            }

            if (TryGetFunctionValue(variable.Name, out object? functionValue) && functionValue is not null)
                return InvokeFunction((AhkFunction)functionValue, arguments, call.Line, call.Column);

            throw new AhkException(
                $"Call to nonexistent function '{variable.Name}'.",
                call.Line,
                call.Column);
        }

        if (call.Callee is MemberExpr member)
            return InvokeMember(member, call.Arguments, call.Line, call.Column);

        object? target = Evaluate(call.Callee);
        return InvokeValue(target, EvaluateArguments(call.Arguments), call.Line, call.Column);
    }

    object?[] EvaluateArguments(IReadOnlyList<Expr> expressions)
    {
        if (expressions.Count == 0)
            return [];

        var values = new List<object?>(expressions.Count);
        foreach (Expr expression in expressions)
        {
            if (expression is SpreadExpr spread)
            {
                object? spreadValue = Evaluate(spread.Value);
                if (spreadValue is AhkArray array)
                {
                    for (int i = 1; i <= array.Length; i++)
                        values.Add(array.Get(i));
                }
                else
                {
                    values.Add(spreadValue);
                }
            }
            else
            {
                values.Add(Evaluate(expression));
            }
        }

        return values.ToArray();
    }

    object? InvokeValue(object? value, object?[] arguments, int line, int column)
    {
        if (value is AhkFunction function)
            return InvokeFunction(function, arguments, line, column);

        throw new AhkException(
            $"Value of type {AhkValueOps.TypeName(value)} is not callable.",
            line,
            column);
    }

    object? InvokeFunction(AhkFunction function, object?[] arguments, int line, int column)
    {
        try
        {
            if (function.UserFunction is not null)
                return InvokeUserFunction(function.UserFunction, arguments, line, column);

            if (function.BuiltinName is not null)
            {
                if (!_builtins.TryGet(function.BuiltinName, out AhkBuiltinFunction? handler, out int minArgs, out int maxArgs) ||
                    handler is null)
                {
                    throw new AhkException($"Function '{function.Name}' not found.", line, column);
                }

                if (arguments.Length < minArgs || arguments.Length > maxArgs)
                {
                    throw new AhkException(
                        FormatArgumentCountError(function.Name, arguments.Length, minArgs, maxArgs),
                        line,
                        column);
                }

                return handler(_context, arguments);
            }

            throw new AhkException($"Function '{function.Name}' is not callable.", line, column);
        }
        catch (AhkException exception) when (exception.Line == 0)
        {
            throw exception.WithPosition(line, column);
        }
    }

    static string FormatArgumentCountError(string name, int supplied, int minArgs, int maxArgs)
    {
        string expected;
        if (minArgs == maxArgs)
            expected = $"exactly {minArgs}";
        else if (maxArgs == int.MaxValue)
            expected = $"at least {minArgs}";
        else
            expected = $"between {minArgs} and {maxArgs}";

        return $"Function '{name}' was called with {supplied} argument(s); expected {expected}.";
    }

    object? InvokeUserFunction(ScriptFunction function, object?[] arguments, int line, int column)
    {
        int minRequired = 0;
        bool hasVariadic = false;
        foreach (Parameter parameter in function.Parameters)
        {
            if (parameter.IsVariadic)
            {
                hasVariadic = true;
                break;
            }
            if (parameter.DefaultValue is null)
                minRequired++;
        }

        if (arguments.Length < minRequired)
        {
            throw new AhkException(
                $"Too few arguments passed to function '{function.Name}' (got {arguments.Length}, expected at least {minRequired}).",
                line,
                column);
        }

        if (!hasVariadic && arguments.Length > function.Parameters.Count)
        {
            throw new AhkException(
                $"Too many arguments passed to function '{function.Name}' (got {arguments.Length}, expected at most {function.Parameters.Count}).",
                line,
                column);
        }

        Scope callScope = function.IsLambda
            ? new Scope(function.Closure ?? _globalScope, isFunctionBoundary: false)
            : new Scope(_globalScope, isFunctionBoundary: true);

        Scope previousScope = _scope;
        int previousLine = _currentLine;
        int previousColumn = _currentColumn;
        _scope = callScope;

        try
        {
            BindParameters(function, arguments, callScope);
            ExecuteStatement(function.Body);
            return string.Empty;
        }
        catch (ReturnSignal signal)
        {
            return signal.Value;
        }
        catch (BreakSignal)
        {
            throw new AhkException("'break' can only be used inside a loop.", line, column);
        }
        catch (ContinueSignal)
        {
            throw new AhkException("'continue' can only be used inside a loop.", line, column);
        }
        finally
        {
            _scope = previousScope;
            _currentLine = previousLine;
            _currentColumn = previousColumn;
        }
    }

    void BindParameters(ScriptFunction function, object?[] arguments, Scope callScope)
    {
        for (int i = 0; i < function.Parameters.Count; i++)
        {
            Parameter parameter = function.Parameters[i];
            if (parameter.IsVariadic)
            {
                var rest = new AhkArray();
                for (int j = i; j < arguments.Length; j++)
                    rest.Push(arguments[j]);
                if (parameter.Name != "*")
                    callScope.SetLocal(parameter.Name, rest);
                break;
            }

            object? value;
            if (i < arguments.Length)
                value = arguments[i];
            else if (parameter.DefaultValue is not null)
                value = Evaluate(parameter.DefaultValue);
            else
                value = null;

            callScope.SetLocal(parameter.Name, value);
        }
    }

    object? EvaluateMember(MemberExpr member)
    {
        object? target = Evaluate(member.Target);
        switch (target)
        {
            case IAhkDynamicObject dynamicObject:
                try
                {
                    return dynamicObject.GetMember(member.Member);
                }
                catch (AhkException exception) when (exception.Line == 0)
                {
                    throw exception.WithPosition(member.Line, member.Column);
                }

            case AhkObject obj:
                if (obj.TryGetProperty(member.Member, out object? property))
                    return property;
                break;

            case AhkArray array:
                if (member.Member.Equals("Length", StringComparison.OrdinalIgnoreCase))
                    return (long)array.Length;
                if (member.Member.Equals("Count", StringComparison.OrdinalIgnoreCase))
                    return (long)array.Length;
                break;

            case AhkMap map:
                if (member.Member.Equals("Count", StringComparison.OrdinalIgnoreCase))
                    return (long)map.Count;
                if (member.Member.Equals("CaseSense", StringComparison.OrdinalIgnoreCase))
                    return map.CaseSensitive ? "On" : "Off";
                break;

            case AhkFunction function:
                if (member.Member.Equals("Name", StringComparison.OrdinalIgnoreCase))
                    return function.Name;
                break;
        }

        throw new AhkException(
            $"No property '{member.Member}' exists on a {AhkValueOps.TypeName(target)}.",
            member.Line,
            member.Column);
    }

    object? EvaluateIndex(IndexExpr index)
    {
        object? target = Evaluate(index.Target);
        object? key = Evaluate(index.Index);

        switch (target)
        {
            case IAhkDynamicObject dynamicObject:
                try
                {
                    return dynamicObject.GetIndex(key);
                }
                catch (AhkException exception) when (exception.Line == 0)
                {
                    throw exception.WithPosition(index.Line, index.Column);
                }

            case AhkArray array:
                return array.Get(AhkValueOps.ToInteger(key, index.Line, index.Column), index.Line, index.Column);

            case AhkMap map:
                return map.TryGet(key, out object? mapValue) ? mapValue : string.Empty;

            case AhkObject obj:
                return obj.TryGetProperty(AhkValueOps.ToStringValue(key, index.Line, index.Column), out object? property)
                    ? property
                    : string.Empty;

            default:
                throw new AhkException(
                    $"Cannot index a {AhkValueOps.TypeName(target)}.",
                    index.Line,
                    index.Column);
        }
    }

    object? EvaluateArrayLiteral(ArrayLiteralExpr literal)
    {
        var array = new AhkArray();
        foreach (Expr item in literal.Items)
            array.Push(Evaluate(item));
        return array;
    }

    object? EvaluateObjectLiteral(ObjectLiteralExpr literal)
    {
        var obj = new AhkObject();
        foreach (ObjectProperty property in literal.Properties)
            obj.SetProperty(property.Name, Evaluate(property.Value));
        return obj;
    }

    object? EvaluateLambda(LambdaExpr lambda)
    {
        var body = new ReturnStmt(lambda.Body, lambda.Body.Line, lambda.Body.Column);
        var function = new ScriptFunction("<lambda>", lambda.Parameters, body, _scope, isLambda: true);
        return AhkFunction.ForUser("<lambda>", function);
    }

    object? InvokeMember(MemberExpr member, IReadOnlyList<Expr> argumentExpressions, int line, int column)
    {
        object? target = Evaluate(member.Target);
        object?[] arguments = EvaluateArguments(argumentExpressions);

        switch (target)
        {
            case IAhkDynamicObject dynamicObject:
                try
                {
                    return dynamicObject.InvokeMember(member.Member, arguments);
                }
                catch (AhkException exception) when (exception.Line == 0)
                {
                    throw exception.WithPosition(member.Line, member.Column);
                }

            case AhkArray array:
                return InvokeArrayMethod(array, member.Member, arguments, member.Line, member.Column);

            case AhkMap map:
                return InvokeMapMethod(map, member.Member, arguments, member.Line, member.Column);

            case AhkObject obj:
                if (obj.TryGetProperty(member.Member, out object? property))
                    return InvokeValue(property, arguments, member.Line, member.Column);
                return InvokeObjectMethod(obj, member.Member, arguments, member.Line, member.Column);

            case AhkFunction function:
                if (member.Member.Equals("Call", StringComparison.OrdinalIgnoreCase))
                    return InvokeFunction(function, arguments, member.Line, member.Column);
                break;
        }

        throw new AhkException(
            $"Method '{member.Member}' is not supported on a {AhkValueOps.TypeName(target)}.",
            member.Line,
            member.Column);
    }

    object? InvokeArrayMethod(AhkArray array, string method, object?[] arguments, int line, int column)
    {
        if (method.Equals("Push", StringComparison.OrdinalIgnoreCase))
        {
            foreach (object? argument in arguments)
                array.Push(argument);
            return array;
        }

        if (method.Equals("Pop", StringComparison.OrdinalIgnoreCase))
            return array.Pop();

        if (method.Equals("InsertAt", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("InsertAt requires an index.", line, column);
            long index = AhkValueOps.ToInteger(arguments[0], line, column);
            var values = new List<object?>();
            for (int i = 1; i < arguments.Length; i++)
                values.Add(arguments[i]);
            array.InsertAt(index, values);
            return array;
        }

        if (method.Equals("RemoveAt", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("RemoveAt requires an index.", line, column);
            long index = AhkValueOps.ToInteger(arguments[0], line, column);
            long count = arguments.Length >= 2 ? AhkValueOps.ToInteger(arguments[1], line, column) : 1;
            array.RemoveAt(index, count);
            return array;
        }

        if (method.Equals("Has", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Has requires an index.", line, column);
            return array.Has(AhkValueOps.ToInteger(arguments[0], line, column)) ? 1L : 0L;
        }

        if (method.Equals("Get", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Get requires an index.", line, column);
            long index = AhkValueOps.ToInteger(arguments[0], line, column);
            if (arguments.Length >= 2 && !array.Has(index))
                return arguments[1];
            return array.Get(index, line, column);
        }

        if (method.Equals("Clone", StringComparison.OrdinalIgnoreCase))
            return array.Clone();

        if (method.Equals("Clear", StringComparison.OrdinalIgnoreCase))
        {
            array.Clear();
            return array;
        }

        throw new AhkException($"Method '{method}' is not supported on an Array.", line, column);
    }

    object? InvokeMapMethod(AhkMap map, string method, object?[] arguments, int line, int column)
    {
        if (method.Equals("Has", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Has requires a key.", line, column);
            return map.Has(arguments[0]) ? 1L : 0L;
        }

        if (method.Equals("Get", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Get requires a key.", line, column);
            if (map.TryGet(arguments[0], out object? value))
                return value;
            return arguments.Length >= 2 ? arguments[1] : string.Empty;
        }

        if (method.Equals("Set", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 2)
                throw new AhkException("Set requires a key and a value.", line, column);
            map.Set(arguments[0], arguments[1]);
            return map;
        }

        if (method.Equals("Delete", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Delete requires a key.", line, column);
            return map.Delete(arguments[0]);
        }

        if (method.Equals("Clear", StringComparison.OrdinalIgnoreCase))
        {
            map.Clear();
            return map;
        }

        if (method.Equals("Clone", StringComparison.OrdinalIgnoreCase))
            return map.Clone();

        throw new AhkException($"Method '{method}' is not supported on a Map.", line, column);
    }

    object? InvokeObjectMethod(AhkObject obj, string method, object?[] arguments, int line, int column)
    {
        if (method.Equals("HasProp", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("HasProp requires a property name.", line, column);
            return obj.HasProperty(AhkValueOps.ToStringValue(arguments[0], line, column)) ? 1L : 0L;
        }

        if (method.Equals("DeleteProp", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("DeleteProp requires a property name.", line, column);
            obj.DeleteProperty(AhkValueOps.ToStringValue(arguments[0], line, column));
            return obj;
        }

        if (method.Equals("GetOwnProp", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("GetOwnProp requires a property name.", line, column);
            return obj.TryGetProperty(AhkValueOps.ToStringValue(arguments[0], line, column), out object? value)
                ? value
                : string.Empty;
        }

        if (method.Equals("Clone", StringComparison.OrdinalIgnoreCase))
            return obj.Clone();

        if (method.Equals("Clear", StringComparison.OrdinalIgnoreCase))
        {
            obj.Clear();
            return obj;
        }

        throw new AhkException($"Method '{method}' is not supported on an Object.", line, column);
    }
}

internal sealed class ReturnSignal : Exception
{
    public ReturnSignal(object? value)
    {
        Value = value;
    }

    public object? Value { get; }
}

internal sealed class ExitAppSignal : Exception
{
    public ExitAppSignal(int exitCode)
    {
        ExitCode = exitCode;
    }

    public int ExitCode { get; }
}

internal sealed class BreakSignal : Exception
{
}

internal sealed class ContinueSignal : Exception
{
}
