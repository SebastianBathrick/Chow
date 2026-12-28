using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.Tokens;

namespace Chow.Interpreter.Lexing
{
    /// <summary>Classifies token types by their syntactic role.</summary>
    static class SyntaxMaps
    {
        static readonly TokenType[] ComparisonOperatorTypes =
        {
            TokenType.SymbolEqualTo,
            TokenType.SymbolNotEqual,
            TokenType.SymbolLess,
            TokenType.SymbolGreater,
            TokenType.SymbolLessEqual,
            TokenType.SymbolGreaterEqual,
            TokenType.KeywordIn
        };

        static readonly TokenType[] ExpressionStartTypes =
        {
            TokenType.Name,
            TokenType.LiteralInt,
            TokenType.LiteralFloat,
            TokenType.LiteralStr,
            TokenType.LiteralFString,
            TokenType.KeywordNone,
            TokenType.KeywordTrue,
            TokenType.KeywordFalse,
            TokenType.KeywordNot,
            TokenType.SymbolLeftParen,
            TokenType.SymbolLeftBracket,
            TokenType.SymbolMinus,
            TokenType.SymbolLeftCurly
        };

        /// <summary>
        /// Determines whether <paramref name="checkType"/> can begin an expression.
        /// </summary>
        /// <param name="checkType">The token type to classify.</param>
        /// <returns>
        /// <c>true</c> if a token of <paramref name="checkType"/> can begin an
        /// expression; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsExpressionStart(TokenType checkType)
        {
            foreach (var type in ExpressionStartTypes)
            {
                if (type == checkType)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether <paramref name="checkType"/> is a comparison operator.
        /// </summary>
        /// <param name="checkType">The token type to classify.</param>
        /// <returns>
        /// <c>true</c> if <paramref name="checkType"/> is a comparison operator;
        /// otherwise, <c>false</c>.
        /// </returns>
        public static bool IsComparisonOperator(TokenType checkType)
        {
            foreach (var type in ComparisonOperatorTypes)
            {
                if (type == checkType)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Maps <paramref name="operatorType"/> to the binary operator it represents.
        /// </summary>
        /// <param name="operatorType">The token type to map.</param>
        /// <returns>The binary operator represented by <paramref name="operatorType"/>.</returns>
        /// <exception cref="UnreachableException">
        /// <paramref name="operatorType"/> does not
        /// represent a binary operator.
        /// </exception>
        public static Operator ToBinaryOperator(TokenType operatorType)
        {
            switch (operatorType)
            {
                case TokenType.SymbolPlus:
                    return Operator.Add;
                case TokenType.SymbolMinus:
                    return Operator.Subtract;
                case TokenType.SymbolMultiply:
                    return Operator.Multiply;
                case TokenType.SymbolDivide:
                    return Operator.Divide;
                case TokenType.SymbolPercent:
                    return Operator.Modulus;
                case TokenType.SymbolExponent:
                    return Operator.Exponentiate;
                case TokenType.SymbolFloorDivide:
                    return Operator.FloorDivide;
                case TokenType.SymbolEqualTo:
                    return Operator.Equal;
                case TokenType.SymbolNotEqual:
                    return Operator.NotEqual;
                case TokenType.SymbolLess:
                    return Operator.Less;
                case TokenType.SymbolGreater:
                    return Operator.Greater;
                case TokenType.SymbolLessEqual:
                    return Operator.LessEqual;
                case TokenType.SymbolGreaterEqual:
                    return Operator.GreaterEqual;
                case TokenType.KeywordAnd:
                    return Operator.And;
                case TokenType.KeywordOr:
                    return Operator.Or;
                case TokenType.SymbolPipe:
                    return Operator.BinaryOr;
                case TokenType.SymbolAmpersand:
                    return Operator.BinaryAnd;
                case TokenType.SymbolCaret:
                    return Operator.BinaryXor;
                case TokenType.KeywordIn:
                    return Operator.In;
                default:
                    throw new UnreachableException(nameof(ToBinaryOperator));
            }
        }

        /// <summary>
        /// Gives the operator that an augmented assignment such as <c>+=</c> applies.
        /// </summary>
        /// <returns>False if <paramref name="type"/> isn't an augmented assignment.</returns>
        public static bool TryGetAugmentedOperator(TokenType type, out Operator op)
        {
            switch (type)
            {
                case TokenType.SymbolPlusAssign:
                    op = Operator.Add;
                    return true;
                case TokenType.SymbolMinusAssign:
                    op = Operator.Subtract;
                    return true;
                case TokenType.SymbolMultiplyAssign:
                    op = Operator.Multiply;
                    return true;
                case TokenType.SymbolExponentAssign:
                    op = Operator.Exponentiate;
                    return true;
                case TokenType.SymbolDivideAssign:
                    op = Operator.Divide;
                    return true;
                case TokenType.SymbolFloorDivideAssign:
                    op = Operator.FloorDivide;
                    return true;
                case TokenType.SymbolPercentAssign:
                    op = Operator.Modulus;
                    return true;
                case TokenType.SymbolPipeAssign:
                    op = Operator.BinaryOr;
                    return true;
                case TokenType.SymbolAmpersandAssign:
                    op = Operator.BinaryAnd;
                    return true;
                case TokenType.SymbolCaretAssign:
                    op = Operator.BinaryXor;
                    return true;
                default:
                    op = default;
                    return false;
            }
        }
    }
}
