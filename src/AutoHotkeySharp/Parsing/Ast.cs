namespace AHK.Parsing;

internal abstract class Expr
{
    protected Expr(int line, int column)
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }

    public int Column { get; }
}

internal sealed class LiteralExpr : Expr
{
    public LiteralExpr(object? value, int line, int column)
        : base(line, column)
    {
        Value = value;
    }

    public object? Value { get; }
}

internal sealed class VariableExpr : Expr
{
    public VariableExpr(string name, int line, int column)
        : base(line, column)
    {
        Name = name;
    }

    public string Name { get; }
}

internal sealed class UnaryExpr : Expr
{
    public UnaryExpr(TokenKind op, Expr operand, int line, int column)
        : base(line, column)
    {
        Operator = op;
        Operand = operand;
    }

    public TokenKind Operator { get; }

    public Expr Operand { get; }
}

internal sealed class PostfixExpr : Expr
{
    public PostfixExpr(Expr target, TokenKind op, int line, int column)
        : base(line, column)
    {
        Target = target;
        Operator = op;
    }

    public Expr Target { get; }

    public TokenKind Operator { get; }
}

internal sealed class BinaryExpr : Expr
{
    public BinaryExpr(Expr left, TokenKind op, Expr right, int line, int column)
        : base(line, column)
    {
        Left = left;
        Operator = op;
        Right = right;
    }

    public Expr Left { get; }

    public TokenKind Operator { get; }

    public Expr Right { get; }
}

internal sealed class TernaryExpr : Expr
{
    public TernaryExpr(Expr condition, Expr whenTrue, Expr whenFalse, int line, int column)
        : base(line, column)
    {
        Condition = condition;
        WhenTrue = whenTrue;
        WhenFalse = whenFalse;
    }

    public Expr Condition { get; }

    public Expr WhenTrue { get; }

    public Expr WhenFalse { get; }
}

internal sealed class AssignExpr : Expr
{
    public AssignExpr(Expr target, TokenKind op, Expr value, int line, int column)
        : base(line, column)
    {
        Target = target;
        Operator = op;
        Value = value;
    }

    public Expr Target { get; }

    public TokenKind Operator { get; }

    public Expr Value { get; }
}

internal sealed class CallExpr : Expr
{
    public CallExpr(Expr callee, IReadOnlyList<Expr> arguments, int line, int column)
        : base(line, column)
    {
        Callee = callee;
        Arguments = arguments;
    }

    public Expr Callee { get; }

    public IReadOnlyList<Expr> Arguments { get; }
}

internal sealed class SpreadExpr : Expr
{
    public SpreadExpr(Expr value, int line, int column)
        : base(line, column)
    {
        Value = value;
    }

    public Expr Value { get; }
}

internal sealed class MemberExpr : Expr
{
    public MemberExpr(Expr target, string member, int line, int column)
        : base(line, column)
    {
        Target = target;
        Member = member;
    }

    public Expr Target { get; }

    public string Member { get; }
}

internal sealed class IndexExpr : Expr
{
    public IndexExpr(Expr target, Expr index, int line, int column)
        : base(line, column)
    {
        Target = target;
        Index = index;
    }

    public Expr Target { get; }

    public Expr Index { get; }
}

internal sealed class ArrayLiteralExpr : Expr
{
    public ArrayLiteralExpr(IReadOnlyList<Expr> items, int line, int column)
        : base(line, column)
    {
        Items = items;
    }

    public IReadOnlyList<Expr> Items { get; }
}

internal sealed class ObjectProperty
{
    public ObjectProperty(string name, Expr value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; }

    public Expr Value { get; }
}

internal sealed class ObjectLiteralExpr : Expr
{
    public ObjectLiteralExpr(IReadOnlyList<ObjectProperty> properties, int line, int column)
        : base(line, column)
    {
        Properties = properties;
    }

    public IReadOnlyList<ObjectProperty> Properties { get; }
}

internal sealed class Parameter
{
    public Parameter(string name, Expr? defaultValue, bool isVariadic)
    {
        Name = name;
        DefaultValue = defaultValue;
        IsVariadic = isVariadic;
    }

    public string Name { get; }

    public Expr? DefaultValue { get; }

    public bool IsVariadic { get; }
}

internal sealed class LambdaExpr : Expr
{
    public LambdaExpr(IReadOnlyList<Parameter> parameters, Expr body, int line, int column)
        : base(line, column)
    {
        Parameters = parameters;
        Body = body;
    }

    public IReadOnlyList<Parameter> Parameters { get; }

    public Expr Body { get; }
}

internal abstract class Stmt
{
    protected Stmt(int line, int column)
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }

    public int Column { get; }
}

internal sealed class BlockStmt : Stmt
{
    public BlockStmt(IReadOnlyList<Stmt> statements, int line, int column)
        : base(line, column)
    {
        Statements = statements;
    }

    public IReadOnlyList<Stmt> Statements { get; }
}

internal sealed class ExprStmt : Stmt
{
    public ExprStmt(Expr expression, int line, int column)
        : base(line, column)
    {
        Expression = expression;
    }

    public Expr Expression { get; }
}

internal sealed class IfStmt : Stmt
{
    public IfStmt(Expr condition, Stmt thenBranch, Stmt? elseBranch, int line, int column)
        : base(line, column)
    {
        Condition = condition;
        ThenBranch = thenBranch;
        ElseBranch = elseBranch;
    }

    public Expr Condition { get; }

    public Stmt ThenBranch { get; }

    public Stmt? ElseBranch { get; }
}

internal sealed class WhileStmt : Stmt
{
    public WhileStmt(Expr condition, Stmt body, int line, int column)
        : base(line, column)
    {
        Condition = condition;
        Body = body;
    }

    public Expr Condition { get; }

    public Stmt Body { get; }
}

internal sealed class LoopStmt : Stmt
{
    public LoopStmt(Expr? count, Stmt body, int line, int column)
        : base(line, column)
    {
        Count = count;
        Body = body;
    }

    public Expr? Count { get; }

    public Stmt Body { get; }
}

internal sealed class ForStmt : Stmt
{
    public ForStmt(IReadOnlyList<string> variables, Expr enumerable, Stmt body, int line, int column)
        : base(line, column)
    {
        Variables = variables;
        Enumerable = enumerable;
        Body = body;
    }

    public IReadOnlyList<string> Variables { get; }

    public Expr Enumerable { get; }

    public Stmt Body { get; }
}

internal sealed class ReturnStmt : Stmt
{
    public ReturnStmt(Expr? value, int line, int column)
        : base(line, column)
    {
        Value = value;
    }

    public Expr? Value { get; }
}

internal sealed class BreakStmt : Stmt
{
    public BreakStmt(int line, int column)
        : base(line, column)
    {
    }
}

internal sealed class ContinueStmt : Stmt
{
    public ContinueStmt(int line, int column)
        : base(line, column)
    {
    }
}

internal sealed class ThrowStmt : Stmt
{
    public ThrowStmt(Expr value, int line, int column)
        : base(line, column)
    {
        Value = value;
    }

    public Expr Value { get; }
}

internal sealed class FunctionDefStmt : Stmt
{
    public FunctionDefStmt(string name, IReadOnlyList<Parameter> parameters, Stmt body, int line, int column)
        : base(line, column)
    {
        Name = name;
        Parameters = parameters;
        Body = body;
    }

    public string Name { get; }

    public IReadOnlyList<Parameter> Parameters { get; }

    public Stmt Body { get; }
}

internal enum DeclarationKind
{
    Global,
    Local,
    Static,
}

internal sealed class VariableDeclaration
{
    public VariableDeclaration(string name, Expr? initializer)
    {
        Name = name;
        Initializer = initializer;
    }

    public string Name { get; }

    public Expr? Initializer { get; }
}

internal sealed class DeclarationStmt : Stmt
{
    public DeclarationStmt(DeclarationKind kind, IReadOnlyList<VariableDeclaration> variables, int line, int column)
        : base(line, column)
    {
        Kind = kind;
        Variables = variables;
    }

    public DeclarationKind Kind { get; }

    public IReadOnlyList<VariableDeclaration> Variables { get; }
}
