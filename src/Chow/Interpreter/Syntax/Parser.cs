using System;
using System.Collections.Generic;
using Chow.Code;
using Chow.Interpreter.Lexing;
using Chow.Syntax;
using Chow.Tokens;

namespace Chow.Interpreter.Syntax
{
    /// <summary>
    /// A recursive-descent parser that builds an abstract syntax tree from a stream of scanner
    /// tokens.
    /// </summary>
    sealed class Parser
    {
        const int ModuleNodeLineNumber = 1;

        // SyntaxException renders this as "expected '<text>'", so it reads as the thing the parser
        // wanted to find in place of what it got.
        const string ClassInheritanceUnsupported = "a colon; class inheritance is not supported";

        const string InvalidSyntax = "invalid syntax";
        const string BlockColonExpected = "expected ':'";
        const string DictColonExpected = "':' expected after dictionary key";
        const string IllegalAugmentedTargetFormat = "'{0}' is an illegal expression for augmented assignment";
        const string ImportAllUnsupported = "'import *' is not supported";
        const string RelativeImportUnsupported = "relative imports are not supported";
        const string UnbracketedTrailingComma = "trailing comma not allowed without surrounding parentheses";

        // Joins the names of a dotted module name, such as game.player.
        const char ModuleNameSeparator = '.';

        // What a private name starts with, and what a name ends with to be left as it is.
        const string PrivatePrefix = "__";

        readonly ITokenStream _tokens;
        readonly HashSet<string> _names;

        // The name of the class whose body is being parsed, at any depth: the innermost one. Null
        // outside a class.
        string _privateName;

        // The parser of the code an f-string is in, for the parser of one of its expressions.
        readonly Parser _owner;

        HashSet<string> _privateNames;

        // A list, because every program with a class adds to it and few read it.
        List<string> _constantNames;
        bool _hasSetDisplay;

        /// <summary>Initializes a new instance with the tokens it will analyze.</summary>
        /// <param name="tokens">
        /// The stream of tokens used to build an AST upon calling
        /// <see cref="BuildAst"/>.
        /// </param>
        /// <param name="names">
        /// Receives the identifiers in f-string expressions, which are scanned during parsing.
        /// </param>
        public Parser(ITokenStream tokens, HashSet<string> names)
        {
            _tokens = tokens;
            _names = names;
        }

        // For an expression inside an f-string, which belongs to the class the string is in.
        Parser(ITokenStream tokens, Parser owner) : this(tokens, owner._names)
        {
            _privateName = owner._privateName;
            _owner = owner;
        }

        /// <summary>
        /// The names made by mangling, such as <c>_A__x</c>, or <see langword="null"/> if there are
        /// none. No source text holds them, so CPython interns one only when it has compiled code that
        /// uses it, which decides how it builds some constant sets.
        /// </summary>
        public HashSet<string> PrivateNames => _privateNames;

        /// <summary>
        /// The names CPython's compiler also stores as constants: the name of each class, and each
        /// name a <c>from</c> statement imports. <see langword="null"/> if there are none.
        /// </summary>
        public HashSet<string> CreateConstantNames()
        {
            return _constantNames == null ? null : new HashSet<string>(_constantNames, StringComparer.Ordinal);
        }

        /// <summary>
        /// Whether the program has a set display, such as <c>{1, 2, 3}</c>. Only a set display can be
        /// compiled to a constant set, the one place where <see cref="PrivateNames"/> and
        /// <see cref="CreateConstantNames"/> matter.
        /// </summary>
        public bool HasSetDisplay => _hasSetDisplay;

        /// <summary>
        /// Builds an abstract syntax tree by parsing top-level statements until the end of the
        /// token stream is reached.
        /// </summary>
        /// <returns>A module node whose block contains the parsed top-level statements.</returns>
        /// <exception cref="SyntaxException">
        /// An exception containing the expected token type and
        /// the line of the token that did not match it.
        /// </exception>
        public Node BuildAst()
        {
            // Elements represent top-level statements
            var statementList = new List<Node>();

            // Parse until reaching the 'end of code' token, which is assumed to be the final token
            while (!_tokens.TryConsumeMatch(TokenType.EndOfCode))
            {
                if (!_tokens.TryConsumeMatch(TokenType.Newline))
                {
                    statementList.Add(ParseStatement());
                }
            }

            var block = new BlockNode(statementList, ModuleNodeLineNumber);
            return new ModuleNode(block);
        }

        /// <param name="isOnlyColonAllowed">See <see cref="ConsumeBlockColon"/>.</param>
        Node ParseBlock(bool isOnlyColonAllowed = false)
        {
            ConsumeBlockColon(isOnlyColonAllowed);
            _tokens.ConsumeMatch(TokenType.Newline);
            var lineNum = _tokens.ConsumeMatch(TokenType.Indent).LineNumber;

            var statements = new List<Node>();

            while (!_tokens.TryConsumeMatch(TokenType.Dedent))
            {
                if (!_tokens.TryConsumeMatch(TokenType.Newline))
                {
                    statements.Add(ParseStatement());
                }
            }

            return new BlockNode(statements, lineNum);
        }

        // Takes the colon that starts a block. Without one, CPython asks for it if the line ends there,
        // and also where nothing else could have come next: after `else` and a function's parameters.
        // Anywhere else, as in `if x y:`, the colon may not be what is wrong.
        void ConsumeBlockColon(bool isOnlyColonAllowed)
        {
            if (_tokens.TryConsumeMatch(TokenType.SymbolColon))
            {
                return;
            }

            var isColonMissing = isOnlyColonAllowed || _tokens.IsMatch(TokenType.Newline, TokenType.EndOfCode);

            throw SyntaxException.FromMessage(
                isColonMissing ? BlockColonExpected : InvalidSyntax,
                _tokens.LineNumber);
        }

        #region Statement Methods

        Node ParseStatement()
        {
            var lineNum = _tokens.LineNumber;

            switch (_tokens.PeekType())
            {
                case TokenType.KeywordReturn:
                    return ParseReturnStatement(lineNum);
                case TokenType.KeywordIf:
                    return ParseIfStatement(lineNum);
                case TokenType.KeywordDef:
                    return ParseFunctionDefinition(lineNum);
                case TokenType.KeywordWhile:
                    return ParseWhileStatement(lineNum);
                case TokenType.KeywordFor:
                    return ParseForStatement(lineNum);
                case TokenType.KeywordBreak:
                    return ParseBreakStatement(lineNum);
                case TokenType.KeywordContinue:
                    return ParseContinueStatement(lineNum);
                case TokenType.KeywordPass:
                    return ParsePassStatement(lineNum);
                case TokenType.KeywordGlobal:
                    return ParseGlobalDeclaration(lineNum);
                case TokenType.KeywordNonlocal:
                    return ParseNonlocalDeclaration(lineNum);
                case TokenType.KeywordImport:
                    return ParseImportStatement(lineNum);
                case TokenType.KeywordFrom:
                    return ParseFromImportStatement(lineNum);
                case TokenType.Name:
                    return ParseAssignStatement(lineNum);
                case TokenType.KeywordClass:
                    return ParseClassDeclaration(lineNum);
                default:
                    return ParseExpressionStatement(lineNum);
            }
        }

        Node ParseClassDeclaration(int lineNum)
        {
            _tokens.Consume();

            var className = _tokens.ConsumeMatch(TokenType.Name).Lexeme;

            // `class Dog():` names no base class. One that does is rejected by name, so that
            // `class Dog(Animal):` reports the unsupported feature and not an unexpected token.
            if (_tokens.TryConsumeMatch(TokenType.SymbolLeftParen)
                && !_tokens.TryConsumeMatch(TokenType.SymbolRightParen))
            {
                throw new SyntaxException(ClassInheritanceUnsupported, lineNum);
            }

            // The class's own name belongs to the code around it, so the class around this one
            // decides how it is mangled.
            var bindingName = Mangle(className);
            var outerPrivateName = _privateName;

            AddConstantName(className);

            _privateName = className;
            var body = (BlockNode)ParseBlock();
            _privateName = outerPrivateName;

            return new ClassNode(className, bindingName, body, lineNum);
        }

        // (CPython: _Py_Mangle) Inside a class, a name that starts with two underscores and doesn't
        // end with two is private to the class: `__x` in class A stands for `_A__x` wherever it is
        // written, as a variable, an attribute, a parameter or an imported name.
        string Mangle(string name)
        {
            if (_privateName == null
                || !name.StartsWith(PrivatePrefix, StringComparison.Ordinal)
                || name.EndsWith(PrivatePrefix, StringComparison.Ordinal)
                || name.IndexOf(ModuleNameSeparator) >= 0)
            {
                return name;
            }

            var classNameStart = 0;

            while (classNameStart < _privateName.Length && _privateName[classNameStart] == '_')
            {
                classNameStart++;
            }

            // A class whose name is only underscores mangles nothing.
            if (classNameStart == _privateName.Length)
            {
                return name;
            }

            var mangledName = "_" + _privateName.Substring(classNameStart) + name;

            AddPrivateName(mangledName);
            return mangledName;
        }

        void AddPrivateName(string mangledName)
        {
            if (_owner != null)
            {
                _owner.AddPrivateName(mangledName);
                return;
            }

            if (_privateNames == null)
            {
                _privateNames = new HashSet<string>(StringComparer.Ordinal);
            }

            _privateNames.Add(mangledName);
        }

        void NoteSetDisplay()
        {
            _hasSetDisplay = true;

            // One in an f-string's expression is a set display of the program around it.
            if (_owner != null)
            {
                _owner.NoteSetDisplay();
            }
        }

        void AddConstantName(string name)
        {
            if (_constantNames == null)
            {
                _constantNames = new List<string>();
            }

            _constantNames.Add(name);
        }

        Node ParseAssignStatement(int lineNum)
        {
            var targetNode = ParseExpression();

            // Targets like subscripts and attribute accesses span an arbitrary number of tokens,
            // so '=' can only be checked for after parsing the target expression.
            if (!_tokens.TryConsumeMatch(TokenType.SymbolAssign))
            {
                return ParseAfterExpression(targetNode, lineNum);
            }

            var expr = ParseExpression();

            switch (targetNode)
            {
                case NameNode nameNode:
                    return new AssignStatementNode(nameNode.Name, expr, lineNum);

                case AttributeAccessNode attrAccess:
                    return new AttributeAssignNode(attrAccess.Target, attrAccess.Name, expr, lineNum);

                case SubscriptNode subscript:
                    return new SubscriptAssignNode(subscript.Target, subscript.Index, expr, lineNum);

                default:
                    throw new SyntaxException("assignment", lineNum);
            }

        }

        Node ParseExpressionStatement(int lineNum)
        {
            return ParseAfterExpression(ParseExpression(), lineNum);
        }

        // Makes a statement of an expression that no '=' follows: an augmented assignment if one of
        // its operators comes next, or else the expression by itself.
        Node ParseAfterExpression(Node expr, int lineNum)
        {
            if (!SyntaxMaps.TryGetAugmentedOperator(_tokens.PeekType(), out var op))
            {
                return new ExpressionStatementNode(expr, lineNum);
            }

            if (!(expr is NameNode || expr is AttributeAccessNode || expr is SubscriptNode))
            {
                throw SyntaxException.FromMessage(
                    string.Format(IllegalAugmentedTargetFormat, DescribeExpression(expr)),
                    lineNum);
            }

            _tokens.Consume();
            return new AugmentedAssignNode(expr, op, ParseExpression(), lineNum);
        }

        // (CPython: _PyPegen_get_expr_name) What a syntax error calls a kind of expression.
        static string DescribeExpression(Node node)
        {
            switch (node)
            {
                case LiteralNode literal when literal.Value == null:
                    return "None";
                case LiteralNode literal when literal.Value is bool value:
                    return value ? "True" : "False";
                case LiteralNode _:
                    return "literal";
                case ListNode _:
                    return "list";
                case DictionaryNode _:
                    return "dict literal";
                case SetNode _:
                    return "set display";
                case CallNode _:
                    return "function call";
                case FStringNode _:
                    return "f-string expression";
                case ExpressionNode expression when IsComparison(expression.Operator):
                    return "comparison";
                default:
                    return "expression";
            }
        }

        static bool IsComparison(Operator op)
        {
            switch (op)
            {
                case Operator.Equal:
                case Operator.NotEqual:
                case Operator.Less:
                case Operator.Greater:
                case Operator.LessEqual:
                case Operator.GreaterEqual:
                case Operator.In:
                case Operator.NotIn:
                case Operator.Is:
                case Operator.IsNot:
                    return true;
                default:
                    return false;
            }
        }

        Node ParseFunctionDefinition(int lineNum)
        {
            _tokens.Consume();

            var functionName = _tokens.ConsumeMatch(TokenType.Name).Lexeme;
            _tokens.ConsumeMatch(TokenType.SymbolLeftParen);

            var paramList = new List<Node>();

            if (!_tokens.IsMatch(TokenType.SymbolRightParen))
            {
                // TODO: Refactor to not use an action
                ParseCommaSeparatedElements(() =>
                {
                    var paramToken = _tokens.ConsumeMatch(TokenType.Name);
                    paramList.Add(new NameNode(Mangle(paramToken.Lexeme), paramToken.LineNumber));
                });
            }

            _tokens.ConsumeMatch(TokenType.SymbolRightParen);
            return new FunctionNode(
                functionName,
                Mangle(functionName),
                paramList,
                ParseBlock(isOnlyColonAllowed: true),
                lineNum);
        }

        Node ParseIfStatement(int lineNum)
        {
            _tokens.Consume();

            var expr = ParseExpression();
            var block = ParseBlock();
            var branch = ParseBranchStatement();
            return new IfStatementNode(expr, block, branch, lineNum);
        }

        Node ParseBranchStatement()
        {
            var lineNum = _tokens.LineNumber;

            if (!_tokens.TryConsumeMatch(TokenType.KeywordElif))
            {
                return _tokens.TryConsumeMatch(TokenType.KeywordElse)
                    ? new BranchStatementNode(null, ParseBlock(isOnlyColonAllowed: true), null, lineNum)
                    : null;
            }

            var expr = ParseExpression();
            var block = ParseBlock();
            var branch = ParseBranchStatement();
            return new BranchStatementNode(expr, block, branch, lineNum);
        }

        Node ParseWhileStatement(int lineNum)
        {
            _tokens.Consume();
            return new WhileStatementNode(ParseExpression(), ParseBlock(), lineNum);
        }

        Node ParseForStatement(int lineNum)
        {
            _tokens.Consume();

            var targetName = _tokens.ConsumeMatch(TokenType.Name).Lexeme;
            var target = new NameNode(Mangle(targetName), lineNum);

            _tokens.ConsumeMatch(TokenType.KeywordIn);

            var iterable = ParseExpression();
            var block = ParseBlock();

            Node elseBranch = null;

            if (!_tokens.IsMatch(TokenType.KeywordElse))
            {
                return new ForStatementNode(target, iterable, block, elseBranch, lineNum);
            }

            var elseLineNum = _tokens.Consume().LineNumber;
            elseBranch = new BranchStatementNode(
                null,
                ParseBlock(isOnlyColonAllowed: true),
                null,
                elseLineNum);

            return new ForStatementNode(target, iterable, block, elseBranch, lineNum);
        }

        Node ParseBreakStatement(int lineNum)
        {
            _tokens.Consume();
            return new BreakStatementNode(lineNum);
        }

        Node ParseContinueStatement(int lineNum)
        {
            _tokens.Consume();
            return new ContinueStatementNode(lineNum);
        }

        Node ParsePassStatement(int lineNum)
        {
            _tokens.Consume();
            return new PassStatementNode(lineNum);
        }

        Node ParseReturnStatement(int lineNum)
        {
            _tokens.Consume();

            // Void functions always return None, and their calls inside expressions will not cause
            // an error
            var expr = SyntaxMaps.IsExpressionStart(_tokens.PeekType()) ? ParseExpression() : null;
            return new ReturnStatementNode(expr, lineNum);
        }

        Node ParseGlobalDeclaration(int lineNum)
        {
            _tokens.Consume();
            var writtenNames = ParseDeclarationNameList();
            return new GlobalNode(MangleNames(writtenNames), writtenNames, lineNum);
        }

        Node ParseNonlocalDeclaration(int lineNum)
        {
            _tokens.Consume();
            var writtenNames = ParseDeclarationNameList();
            return new NonLocalNode(MangleNames(writtenNames), writtenNames, lineNum);
        }

        Node ParseImportStatement(int lineNum)
        {
            _tokens.Consume();

            var modules = new List<ImportedName>();

            do
            {
                var moduleName = ParseModuleName(out var firstName);
                var alias = ParseImportAlias();

                // `import a.b` assigns the outermost module, so the rest is reached as a.b, while
                // `import a.b as c` assigns the module that was asked for.
                modules.Add(new ImportedName(moduleName, moduleName, alias, Mangle(alias ?? firstName)));
            } while (_tokens.TryConsumeMatch(TokenType.SymbolComma));

            ThrowIfNotAtEndOfStatement();
            return new ImportStatementNode(modules, lineNum);
        }

        Node ParseFromImportStatement(int lineNum)
        {
            _tokens.Consume();

            if (_tokens.IsMatch(TokenType.SymbolDot))
            {
                throw SyntaxException.FromMessage(RelativeImportUnsupported, _tokens.LineNumber);
            }

            var moduleName = ParseModuleName(out _);
            ConsumeImportToken(TokenType.KeywordImport);

            if (_tokens.IsMatch(TokenType.SymbolMultiply))
            {
                throw SyntaxException.FromMessage(ImportAllUnsupported, _tokens.LineNumber);
            }

            var isBracketed = _tokens.TryConsumeMatch(TokenType.SymbolLeftParen);
            var names = new List<ImportedName>();

            do
            {
                // Only brackets allow a comma after the last name.
                if (names.Count != 0 && isBracketed && _tokens.IsMatch(TokenType.SymbolRightParen))
                {
                    break;
                }

                if (names.Count != 0 && !isBracketed && IsAtEndOfStatement())
                {
                    throw SyntaxException.FromMessage(UnbracketedTrailingComma, lineNum);
                }

                var name = ConsumeImportToken(TokenType.Name).Lexeme;
                var alias = ParseImportAlias();
                // (CPython: compiler_from_import) The attribute's name is mangled. The name in the
                // list that decides which modules to load isn't.
                names.Add(new ImportedName(name, Mangle(name), alias, Mangle(alias ?? name)));
                AddConstantName(name);
            } while (_tokens.TryConsumeMatch(TokenType.SymbolComma));

            if (isBracketed)
            {
                ConsumeImportToken(TokenType.SymbolRightParen);
            }

            ThrowIfNotAtEndOfStatement();
            return new FromImportStatementNode(moduleName, names, lineNum);
        }

        // Reads a module's full name, such as game.player.
        string ParseModuleName(out string firstName)
        {
            firstName = ConsumeImportToken(TokenType.Name).Lexeme;
            var moduleName = firstName;

            while (_tokens.TryConsumeMatch(TokenType.SymbolDot))
            {
                moduleName += ModuleNameSeparator + ConsumeImportToken(TokenType.Name).Lexeme;
            }

            // A private name with no package in front of it is mangled, here as anywhere.
            return Mangle(moduleName);
        }

        string ParseImportAlias()
        {
            return _tokens.TryConsumeMatch(TokenType.KeywordAs) ? ConsumeImportToken(TokenType.Name).Lexeme : null;
        }

        // As ConsumeMatch, with the message CPython gives anywhere in an import statement.
        Token ConsumeImportToken(TokenType expectedType)
        {
            return _tokens.IsMatch(expectedType)
                ? _tokens.Consume()
                : throw SyntaxException.FromMessage(InvalidSyntax, _tokens.LineNumber);
        }

        bool IsAtEndOfStatement()
        {
            return _tokens.IsMatch(TokenType.Newline)
                || _tokens.IsMatch(TokenType.EndOfCode)
                || _tokens.IsMatch(TokenType.Dedent);
        }

        // Other statements let whatever is left on the line start a new one, which would turn a form of
        // import that Chow doesn't know into something else without an error.
        void ThrowIfNotAtEndOfStatement()
        {
            if (!IsAtEndOfStatement())
            {
                throw SyntaxException.FromMessage(InvalidSyntax, _tokens.LineNumber);
            }
        }

        #endregion

        #region Expression Methods

        Node ParseExpression()
        {
            return ParseOr();
        }

        /// <summary>Parses a left-associative binary operator precedence level.</summary>
        /// <param name="parseOperand">
        /// Parses an operand at the next-higher precedence
        /// level.
        /// </param>
        /// <param name="operatorTypes">The operator token types belonging to this level.</param>
        Node ParseBinaryLevel(Func<Node> parseOperand, params TokenType[] operatorTypes)
        {
            var leftNode = parseOperand();

            while (_tokens.IsMatch(operatorTypes))
            {
                var opToken = _tokens.Consume();
                var rightNode = parseOperand();
                var binaryOp = SyntaxMaps.ToBinaryOperator(opToken.Type);

                leftNode = new ExpressionNode(binaryOp, leftNode, rightNode, opToken.LineNumber);
            }

            return leftNode;
        }

        Node ParsePrimary()
        {
            // Note: After adding a new primary token type, remember to add it to
            // SyntaxMaps.ExpressionStartTypes.
            switch (_tokens.PeekType())
            {
                case TokenType.Name:
                    var idToken = _tokens.Consume();
                    return new NameNode(Mangle(idToken.Lexeme), idToken.LineNumber);

                case TokenType.LiteralInt:
                case TokenType.LiteralFloat:
                case TokenType.LiteralStr:
                    var numToken = _tokens.Consume();
                    return new LiteralNode(numToken.Literal, numToken.LineNumber);

                case TokenType.LiteralFString:
                    var fstrToken = _tokens.Consume();
                    return ParseFString((FStringTokenPayload)fstrToken.Literal, fstrToken.LineNumber);

                case TokenType.KeywordNone:
                    var noneToken = _tokens.ConsumeMatch(TokenType.KeywordNone);
                    return new LiteralNode(null, noneToken.LineNumber);

                case TokenType.KeywordTrue:
                    var trueToken = _tokens.ConsumeMatch(TokenType.KeywordTrue);
                    return new LiteralNode(true, trueToken.LineNumber);

                case TokenType.KeywordFalse:
                    var falseToken = _tokens.ConsumeMatch(TokenType.KeywordFalse);
                    return new LiteralNode(false, falseToken.LineNumber);

                case TokenType.SymbolLeftParen:
                    _tokens.Consume();
                    var inner = ParseExpression();
                    _tokens.ConsumeMatch(TokenType.SymbolRightParen);
                    return inner;

                case TokenType.SymbolLeftBracket:
                    return ParseListLiteral();

                case TokenType.SymbolLeftCurly:
                    return ParseDictOrSetLiteral();

                default:
                    _tokens.ConsumeMatch(TokenType.Name);
                    return null;
            }
        }

        #region Arithmetic Methods

        Node ParseAddOrSubtract()
        {
            return ParseBinaryLevel(
                ParseDivision,
                TokenType.SymbolPlus,
                TokenType.SymbolMinus);
        }

        Node ParseDivision()
        {
            return ParseBinaryLevel(
                ParseNegation,
                TokenType.SymbolMultiply,
                TokenType.SymbolDivide,
                TokenType.SymbolFloorDivide,
                TokenType.SymbolPercent);
        }

        Node ParseNegation()
        {
            if (!_tokens.TryConsumeMatch(TokenType.SymbolMinus, out var opToken))
            {
                return ParseExponent();
            }

            return new ExpressionNode(Operator.Negate, ParseNegation(), opToken.LineNumber);
        }

        Node ParseExponent()
        {
            var leftNode = ParsePostfix();

            if (!_tokens.IsMatch(TokenType.SymbolExponent))
            {
                return leftNode;
            }

            var lineNum = _tokens.Consume().LineNumber;
            var rightNode = ParseNegation();
            return new ExpressionNode(Operator.Exponentiate, leftNode, rightNode, lineNum);

        }

        #endregion

        #region Comparison & Logic Methods

        Node ParseComparison()
        {
            var leftNode = ParseBitOr();
            Node result = null;

            // TODO: Refactor ParseComparison
            while (true)
            {
                Operator op;
                int opLine;

                if (SyntaxMaps.IsComparisonOperator(_tokens.PeekType()))
                {
                    var opToken = _tokens.Consume();
                    op = SyntaxMaps.ToBinaryOperator(opToken.Type);
                    opLine = opToken.LineNumber;
                }
                else if (IsNotInOperatorNext())
                {
                    opLine = _tokens.Consume().LineNumber;
                    _tokens.ConsumeMatch(TokenType.KeywordIn);
                    op = Operator.NotIn;
                }
                else if (_tokens.IsMatch(TokenType.KeywordIs))
                {
                    // Consumed here rather than via SyntaxMaps because 'is not' spans two tokens
                    opLine = _tokens.Consume().LineNumber;
                    op = _tokens.TryConsumeMatch(TokenType.KeywordNot) ? Operator.IsNot : Operator.Is;
                }
                else
                {
                    break;
                }

                var rightNode = ParseBitOr();
                Node comparison = new ExpressionNode(op, leftNode, rightNode, opLine);

                if (result == null)
                {
                    result = comparison;
                }
                else
                {
                    result = new ExpressionNode(Operator.And, result, comparison, opLine);
                }

                leftNode = rightNode;
            }

            return result ?? leftNode;
        }

        Node ParseAnd()
        {
            return ParseBinaryLevel(ParseNot, TokenType.KeywordAnd);
        }

        Node ParseOr()
        {
            return ParseBinaryLevel(ParseAnd, TokenType.KeywordOr);
        }

        // Python binds & tighter than ^, and ^ tighter than |; all three bind looser than + and -.
        Node ParseBitOr()
        {
            return ParseBinaryLevel(ParseBitXor, TokenType.SymbolPipe);
        }

        Node ParseBitXor()
        {
            return ParseBinaryLevel(ParseBitAnd, TokenType.SymbolCaret);
        }

        Node ParseBitAnd()
        {
            return ParseBinaryLevel(ParseAddOrSubtract, TokenType.SymbolAmpersand);
        }

        Node ParseNot()
        {
            if (!_tokens.IsMatch(TokenType.KeywordNot))
            {
                return ParseComparison();
            }

            var opToken = _tokens.Consume();
            return new ExpressionNode(Operator.Not, ParseNot(), opToken.LineNumber);
        }

        #endregion

        #region Attribute & Subscript Methods

        Node ParsePostfix()
        {
            // Accounts for dot notation, indexers, and function calls (e.g., parenthesis, arguments, etc.)
            var node = ParsePrimary();
            var isDone = false;

            do
            {
                switch (_tokens.PeekType())
                {
                    case TokenType.SymbolDot:
                        node = ParseAttributeAccessTail(node);
                        break;
                    case TokenType.SymbolLeftBracket:
                        node = ParseSubscriptTail(node);
                        break;
                    case TokenType.SymbolLeftParen:
                        node = ParseInvokeTail(node);
                        break;
                    default:
                        isDone = true;
                        break;
                }
            }
            while (!isDone);

            return node;
        }

        Node ParseAttributeAccessTail(Node target)
        {
            var lineNum = _tokens.ConsumeMatch(TokenType.SymbolDot).LineNumber;
            var nameToken = _tokens.ConsumeMatch(TokenType.Name);

            return new AttributeAccessNode(target, Mangle(nameToken.Lexeme), lineNum);
        }

        Node ParseInvokeTail(Node callNameNode)
        {
            var lineNum = _tokens.ConsumeMatch(TokenType.SymbolLeftParen).LineNumber;
            var args = new List<Node>();

            if (!_tokens.IsMatch(TokenType.SymbolRightParen))
            {
                ParseCommaSeparatedElements(() => args.Add(ParseExpression()));
            }

            _tokens.ConsumeMatch(TokenType.SymbolRightParen);
            return new CallNode(callNameNode, args, lineNum);
        }

        Node ParseSubscriptTail(Node target)
        {
            var linNum = _tokens.ConsumeMatch(TokenType.SymbolLeftBracket).LineNumber;
            var index = ParseSubscriptBody();

            _tokens.ConsumeMatch(TokenType.SymbolRightBracket);
            return new SubscriptNode(target, index, linNum);
        }

        Node ParseSubscriptBody()
        {
            Node start = null;
            Node stop = null;
            Node step = null;

            if (!_tokens.IsMatch(TokenType.SymbolColon))
            {
                var first = ParseExpression();

                if (!_tokens.IsMatch(TokenType.SymbolColon))
                {
                    // Plain index a[i]
                    return first;
                }

                start = first;
            }

            // Positioned on first ':'
            var sliceLine = _tokens.ConsumeMatch(TokenType.SymbolColon).LineNumber;

            if (!_tokens.IsMatch(TokenType.SymbolColon, TokenType.SymbolRightBracket))
            {
                stop = ParseExpression();
            }

            if (_tokens.TryConsumeMatch(TokenType.SymbolColon) && !_tokens.IsMatch(TokenType.SymbolRightBracket))
            {
                step = ParseExpression();
            }

            return new SubscriptSliceNode(start, stop, step, sliceLine);
        }

        #endregion

        #region FString Methods

        // TODO: Entirely refactor FString parsing
        Node ParseFString(FStringTokenPayload payload, int lineNum)
        {
            var exprParts = new List<Node>();

            foreach (var exprSource in payload.ExprSourceParts)
            {
                var subTokens = new Scanner(
                        exprSource,
                        TokenStreamFactory.Create(),
                        _names)
                    .TokenizeSourceCode();

                var subParser = new Parser(subTokens, this);
                var exprNode = subParser.ParseSingleExpression();

                exprParts.Add(exprNode);
            }

            return new FStringNode(payload.StringParts, exprParts, lineNum);
        }

        Node ParseSingleExpression()
        {
            var node = ParseExpression();

            if (!_tokens.IsMatch(TokenType.EndOfCode))
            {
                _tokens.ConsumeMatch(TokenType.EndOfCode);
            }

            return node;
        }

        #endregion

        #region Collection Methods

        Node ParseListLiteral()
        {
            var lineNum = _tokens.ConsumeMatch(TokenType.SymbolLeftBracket).LineNumber;
            var elements = new List<Node>();

            if (!_tokens.IsMatch(TokenType.SymbolRightBracket))
            {
                // Allow trailing comma: `[1, 2,]`
                ParseCommaSeparatedElements(
                    () => elements.Add(ParseExpression()),
                    TokenType.SymbolRightBracket);
            }

            _tokens.ConsumeMatch(TokenType.SymbolRightBracket);
            return new ListNode(elements, lineNum);
        }

        Node ParseDictOrSetLiteral()
        {
            var lineNum = _tokens.ConsumeMatch(TokenType.SymbolLeftCurly).LineNumber;

            // {} is an empty dict, not a set.
            if (_tokens.TryConsumeMatch(TokenType.SymbolRightCurly))
            {
                return new DictionaryNode(new List<Node>(), new List<Node>(), lineNum);
            }

            var first = ParseExpression();

            // The first element decides: `key: value` makes a dict, a bare expression a set.
            return _tokens.TryConsumeMatch(TokenType.SymbolColon)
                ? ParseDictLiteralRest(first, lineNum)
                : ParseSetLiteralRest(first, lineNum);
        }

        Node ParseDictLiteralRest(Node firstKey, int lineNum)
        {
            var keys = new List<Node> { firstKey };
            var values = new List<Node> { ParseExpression() };

            // Allow trailing comma: `{1: 2,}`
            while (_tokens.TryConsumeMatch(TokenType.SymbolComma) && !_tokens.IsMatch(TokenType.SymbolRightCurly))
            {
                ParseDictEntry(keys, values);
            }

            _tokens.ConsumeMatch(TokenType.SymbolRightCurly);
            return new DictionaryNode(keys, values, lineNum);
        }

        Node ParseSetLiteralRest(Node first, int lineNum)
        {
            var elements = new List<Node> { first };

            // Allow trailing comma: `{1, 2,}`
            while (_tokens.TryConsumeMatch(TokenType.SymbolComma) && !_tokens.IsMatch(TokenType.SymbolRightCurly))
            {
                elements.Add(ParseExpression());
            }

            _tokens.ConsumeMatch(TokenType.SymbolRightCurly);
            NoteSetDisplay();
            return new SetNode(elements, lineNum);
        }

        void ParseDictEntry(List<Node> keys, List<Node> values)
        {
            var key = ParseExpression();

            if (!_tokens.TryConsumeMatch(TokenType.SymbolColon))
            {
                throw SyntaxException.FromMessage(DictColonExpected, key.LineNumber);
            }

            var value = ParseExpression();

            keys.Add(key);
            values.Add(value);
        }

        bool IsNotInOperatorNext()
        {
            return _tokens.IsMatch(TokenType.KeywordNot) && _tokens.IsNextMatch(TokenType.KeywordIn);
        }

        #endregion

        #endregion

        #region Helper Methods

        List<string> ParseDeclarationNameList()
        {
            var names = new List<string>();

            // TODO: Refactor to remove Action
            ParseCommaSeparatedElements(() =>
                names.Add(_tokens.ConsumeMatch(TokenType.Name).Lexeme));

            return names;
        }

        // The names a declaration stands for. The same list unless one of them is private.
        List<string> MangleNames(List<string> writtenNames)
        {
            List<string> names = null;

            for (var i = 0; i < writtenNames.Count; i++)
            {
                var name = Mangle(writtenNames[i]);

                if (names == null)
                {
                    if (name == writtenNames[i])
                    {
                        continue;
                    }

                    names = new List<string>(writtenNames);
                }

                names[i] = name;
            }

            return names ?? writtenNames;
        }

        /// <summary>Parses one or more comma-separated elements.</summary>
        /// <param name="parseElement">Parses a single element and stores it.</param>
        /// <param name="closingType">
        /// The token type that may follow a trailing comma to end the
        /// list, or <c>null</c> if a trailing comma is not allowed.
        /// </param>
        void ParseCommaSeparatedElements(Action parseElement, TokenType? closingType = null)
        {
            parseElement();

            while (_tokens.TryConsumeMatch(TokenType.SymbolComma)
                && !(closingType.HasValue && _tokens.IsMatch(closingType.Value)))
            {
                parseElement();
            }
        }

        #endregion
    }
}
