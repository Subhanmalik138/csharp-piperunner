using System.Globalization;
using System.Text;

namespace PipeRunner.Expressions;

/// <summary>
/// Recursive-descent parser for the PipeRunner expression language:
/// field references, literals, arithmetic, comparisons, logic and built-in
/// function calls. Precedence: || &lt; &amp;&amp; &lt; comparison &lt; additive
/// &lt; multiplicative &lt; unary &lt; primary.
/// </summary>
public static class ExpressionParser
{
    public static Expr Parse(string text)
    {
        var parser = new Parser(Tokenize(text));
        var expr = parser.ParseOr();
        if (parser.Peek().Kind != TokenKind.End)
            throw new PipelineException($"Unexpected token '{parser.Peek().Text}' in expression '{text}'.");
        return expr;
    }

    private enum TokenKind { Number, Text, Ident, Op, LParen, RParen, Comma, End }

    private sealed record Token(TokenKind Kind, string Text, object? Value);

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < text.Length)
        {
            var ch = text[i];
            if (char.IsWhiteSpace(ch)) { i++; continue; }

            if (char.IsDigit(ch) || (ch == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1])))
            {
                var start = i;
                while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.'))
                    i++;
                var raw = text[start..i];
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    throw new PipelineException($"Invalid number '{raw}' in expression '{text}'.");
                // NOTE: no ternary here — `cond ? longValue : doubleValue` widens
                // the long to double. Keep the integer type when the literal is integral.
                object value;
                if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
                    value = integer;
                else
                    value = number;
                tokens.Add(new Token(TokenKind.Number, raw, value));
                continue;
            }

            if (ch == '\'')
            {
                var sb = new StringBuilder();
                i++;
                var closed = false;
                while (i < text.Length)
                {
                    if (text[i] == '\'')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '\'')
                        {
                            sb.Append('\'');
                            i += 2;
                        }
                        else
                        {
                            i++;
                            closed = true;
                            break;
                        }
                    }
                    else
                    {
                        sb.Append(text[i]);
                        i++;
                    }
                }
                if (!closed)
                    throw new PipelineException($"Unterminated string in expression '{text}'.");
                tokens.Add(new Token(TokenKind.Text, sb.ToString(), sb.ToString()));
                continue;
            }

            if (char.IsLetter(ch) || ch == '_')
            {
                var start = i;
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
                    i++;
                tokens.Add(new Token(TokenKind.Ident, text[start..i], null));
                continue;
            }

            if (ch == '(') { tokens.Add(new Token(TokenKind.LParen, "(", null)); i++; continue; }
            if (ch == ')') { tokens.Add(new Token(TokenKind.RParen, ")", null)); i++; continue; }
            if (ch == ',') { tokens.Add(new Token(TokenKind.Comma, ",", null)); i++; continue; }

            var two = i + 1 < text.Length ? text.Substring(i, 2) : "";
            if (two is "==" or "!=" or "<=" or ">=" or "&&" or "||")
            {
                tokens.Add(new Token(TokenKind.Op, two, null));
                i += 2;
                continue;
            }
            if (ch is '+' or '-' or '*' or '/' or '%' or '<' or '>' or '!')
            {
                tokens.Add(new Token(TokenKind.Op, ch.ToString(), null));
                i++;
                continue;
            }

            throw new PipelineException($"Unexpected character '{ch}' in expression '{text}'.");
        }
        tokens.Add(new Token(TokenKind.End, "", null));
        return tokens;
    }

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private int _pos;

        public Parser(List<Token> tokens) => _tokens = tokens;

        public Token Peek() => _tokens[_pos];

        private Token Next() => _tokens[_pos++];

        private bool MatchOp(string op)
        {
            if (Peek() is { Kind: TokenKind.Op, Text: var text } && text == op)
            {
                _pos++;
                return true;
            }
            return false;
        }

        private void Expect(TokenKind kind, string what)
        {
            if (Peek().Kind != kind)
                throw new PipelineException($"Expected {what} but found '{Peek().Text}'.");
            _pos++;
        }

        public Expr ParseOr()
        {
            var left = ParseAnd();
            while (MatchOp("||"))
                left = new BinaryExpr("||", left, ParseAnd());
            return left;
        }

        private Expr ParseAnd()
        {
            var left = ParseComparison();
            while (MatchOp("&&"))
                left = new BinaryExpr("&&", left, ParseComparison());
            return left;
        }

        private Expr ParseComparison()
        {
            var left = ParseAdditive();
            if (Peek() is { Kind: TokenKind.Op, Text: var op } && op is "==" or "!=" or "<" or "<=" or ">" or ">=")
            {
                _pos++;
                return new BinaryExpr(op, left, ParseAdditive());
            }
            return left;
        }

        private Expr ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (Peek() is { Kind: TokenKind.Op, Text: var op } && op is "+" or "-")
            {
                _pos++;
                left = new BinaryExpr(op, left, ParseMultiplicative());
            }
            return left;
        }

        private Expr ParseMultiplicative()
        {
            var left = ParseUnary();
            while (Peek() is { Kind: TokenKind.Op, Text: var op } && op is "*" or "/" or "%")
            {
                _pos++;
                left = new BinaryExpr(op, left, ParseUnary());
            }
            return left;
        }

        private Expr ParseUnary()
        {
            if (MatchOp("!")) return new UnaryExpr("!", ParseUnary());
            if (MatchOp("-")) return new UnaryExpr("-", ParseUnary());
            return ParsePrimary();
        }

        private Expr ParsePrimary()
        {
            var token = Next();
            return token.Kind switch
            {
                TokenKind.Number => new LiteralExpr(token.Value),
                TokenKind.Text => new LiteralExpr(token.Value),
                TokenKind.LParen => ParseParenthesized(),
                TokenKind.Ident => ParseIdent(token.Text),
                _ => throw new PipelineException($"Unexpected token '{token.Text}' in expression."),
            };
        }

        private Expr ParseParenthesized()
        {
            var inner = ParseOr();
            Expect(TokenKind.RParen, "')'");
            return inner;
        }

        private Expr ParseIdent(string name)
        {
            if (name.Equals("true", StringComparison.OrdinalIgnoreCase)) return new LiteralExpr(true);
            if (name.Equals("false", StringComparison.OrdinalIgnoreCase)) return new LiteralExpr(false);
            if (name.Equals("null", StringComparison.OrdinalIgnoreCase)) return new LiteralExpr(null);

            if (Peek().Kind == TokenKind.LParen)
            {
                if (!Functions.Exists(name))
                    throw new PipelineException($"Unknown function '{name}'.");
                _pos++;
                var args = new List<Expr>();
                if (Peek().Kind != TokenKind.RParen)
                {
                    args.Add(ParseOr());
                    while (Peek().Kind == TokenKind.Comma)
                    {
                        _pos++;
                        args.Add(ParseOr());
                    }
                }
                Expect(TokenKind.RParen, "')' after function arguments");
                return new CallExpr(name, args);
            }

            return new FieldExpr(name);
        }
    }
}
