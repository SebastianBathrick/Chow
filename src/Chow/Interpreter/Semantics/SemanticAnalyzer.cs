using System;
using System.Collections.Generic;
using Chow.Interpreter.Compilation;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;
using Chow.Syntax;

namespace Chow.Interpreter.Semantics
{
    /// <summary>
    /// Performs name-resolution between parsing and compilation. Walks the AST and stamps every
    /// name-bearing node (<see cref="NameNode"/>, <see cref="AssignStatementNode"/>,
    /// <see cref="FunctionNode"/>) with a <see cref="ScopeType"/> so the
    /// <see cref="Compiler"/> can emit the correct opcode without performing scope analysis itself.
    /// <para>
    /// Validates Python-compatible <c>global</c>/<c>nonlocal</c> rules and raises
    /// <see cref="SemanticException"/> on any violation. The work is done in two phases, as in
    /// CPython's symbol table: a pre-scan of every scope in the program that collects bindings, uses
    /// and declarations; followed, scope by scope from the module inwards, by the rest of the
    /// validation and an annotation pass that stamps <see cref="ScopeType"/> values.
    /// Each <see cref="FunctionNode"/> is also given the list of names local to it, and each
    /// <see cref="ClassNode"/> the names its body binds.
    /// </para>
    /// </summary>
    sealed class SemanticAnalyzer
    {
        // What a class body reads and assigns before its own statements run.
        static readonly string[] ImplicitClassNames =
        {
            SourceObjectConsts.ModuleNameVariable,
            SourceObjectConsts.ClassModuleAttribute,
            SourceObjectConsts.QualifiedNameAttribute,
            SourceObjectConsts.ModuleDocVariable
        };

        readonly ModuleNode _root;
        readonly Stack<ScopeFrame> _scopes;

        // The first declaration in the program that follows an assignment or use of its name, or
        // names a parameter. No message when every declaration is in order.
        string _declarationOrderMessage;
        int _declarationOrderLine;

        #region Primary Methods

        public SemanticAnalyzer(Node root)
        {
            if (!(root is ModuleNode treeRoot))
            {
                throw new InvalidOperationException("SemanticAnalyzer expects a ModuleNode.");
            }

            _root = treeRoot;
            _scopes = new Stack<ScopeFrame>();
        }

        public void Analyze()
        {
            var block = (BlockNode)_root.Block;
            var frame = ScopeFrame.NewModule();

            // (CPython: symtable_visit_stmt, then symtable_analyze) Every scope is scanned before
            // any is checked further: CPython reports a declaration that follows an assignment or a
            // use ahead of every other declaration error, wherever in the program each one is.
            Scan(frame, block);

            if (_declarationOrderMessage != null)
            {
                throw new SemanticException(_declarationOrderMessage, _declarationOrderLine);
            }

            AnalyzeModule(frame, block);
        }

        #endregion

        #region Per-Scope Analysis

        // Scans one scope and, as it meets them, the scopes declared inside it. Each of those
        // frames is kept by the frame around it, where the analysis that follows finds it again.
        void Scan(ScopeFrame frame, Node body)
        {
            _scopes.Push(frame);
            PreScan(body);
            _scopes.Pop();

            NoteDeclarationOrderError(frame);
        }

        void AnalyzeModule(ScopeFrame frame, BlockNode block)
        {
            _scopes.Push(frame);

            ValidateScope();
            Annotate(block);

            _scopes.Pop();
        }

        void AnalyzeFunction(FunctionNode funcNode)
        {
            var frame = Current.TakeNestedScope(funcNode);
            _scopes.Push(frame);

            ValidateScope();
            funcNode.LocalNames = CollectLocalNames(funcNode, frame);
            Annotate(funcNode.Block);

            _scopes.Pop();
        }

        // A class body is a scope of its own. Its names become the class's attributes, and no
        // function or class inside it can see them.
        void AnalyzeClass(ClassNode classNode)
        {
            var frame = Current.TakeNestedScope(classNode);
            _scopes.Push(frame);

            ValidateScope();
            classNode.LocalNames = CollectClassLocalNames(frame);
            classNode.ImplicitNameScopes = ResolveImplicitClassNames(frame);
            Annotate(classNode.Body);

            _scopes.Pop();
        }

        // (CPython: compiler_class, compiler_nameop) A class body reads __name__ and assigns
        // __module__, __qualname__ and __doc__ without the source saying so, and each goes where the
        // body's own mention of that name would go. Call with the class's scope current.
        Dictionary<string, ScopeType> ResolveImplicitClassNames(ScopeFrame frame)
        {
            Dictionary<string, ScopeType> scopes = null;

            foreach (var name in ImplicitClassNames)
            {
                ScopeType scope;

                if (frame.GlobalDeclarations.ContainsKey(name))
                {
                    scope = ScopeType.Global;
                }
                else if (frame.NonlocalDeclarations.ContainsKey(name) || IsFreeInClass(frame, name))
                {
                    scope = ScopeType.NonLocal;
                }
                else
                {
                    continue;
                }

                if (scopes == null)
                {
                    scopes = new Dictionary<string, ScopeType>();
                }

                scopes.Add(name, scope);
            }

            return scopes;
        }

        // (CPython: analyze_block) True for a name that belongs to a function around the class and
        // is read in the class body or in a function or class inside it. Call with the class's scope
        // current. The enclosing function is asked first: it hardly ever has a variable of one of
        // these names, and then the scopes inside the class needn't be looked at.
        bool IsFreeInClass(ScopeFrame frame, string name)
        {
            return !frame.Bindings.ContainsKey(name)
                && HasEnclosingFunctionBinding(name)
                && (frame.Uses.ContainsKey(name) || IsFreeInNestedScope(frame, name));
        }

        static bool IsFreeInNestedScope(ScopeFrame frame, string name)
        {
            if (frame.NestedScopes == null)
            {
                return false;
            }

            foreach (var nested in frame.NestedScopes)
            {
                if (IsFreeIn(nested, name))
                {
                    return true;
                }
            }

            return false;
        }

        // True if `name` in this scope, or in a scope inside it, stands for a variable of a function
        // further out.
        static bool IsFreeIn(ScopeFrame frame, string name)
        {
            if (frame.NonlocalDeclarations.ContainsKey(name))
            {
                return true;
            }

            var isDeclaredGlobal = frame.GlobalDeclarations.ContainsKey(name);

            if (frame.IsClass)
            {
                // What a class binds or declares global is its own business: the scopes inside it
                // still look past it.
                var isReadHere = !isDeclaredGlobal && !frame.Bindings.ContainsKey(name) && frame.Uses.ContainsKey(name);

                return isReadHere || IsFreeInNestedScope(frame, name);
            }

            if (isDeclaredGlobal || frame.Parameters.Contains(name) || frame.Bindings.ContainsKey(name))
            {
                return false;
            }

            return frame.Uses.ContainsKey(name) || IsFreeInNestedScope(frame, name);
        }

        static HashSet<string> CollectClassLocalNames(ScopeFrame frame)
        {
            var localNames = new HashSet<string>();

            foreach (var name in frame.Bindings.Keys)
            {
                if (!frame.GlobalDeclarations.ContainsKey(name) && !frame.NonlocalDeclarations.ContainsKey(name))
                {
                    localNames.Add(name);
                }
            }

            return localNames;
        }

        // A name is local to the function that binds it, unless that function declares it global or
        // nonlocal.
        static List<string> CollectLocalNames(FunctionNode funcNode, ScopeFrame frame)
        {
            var localNames = new List<string>(frame.Parameters.Count + frame.Bindings.Count);

            // Taken from the node because the frame's set of parameters has no order.
            foreach (var param in funcNode.Params)
            {
                if (param is NameNode nameNode && !localNames.Contains(nameNode.Name))
                {
                    localNames.Add(nameNode.Name);
                }
            }

            foreach (var name in frame.Bindings.Keys)
            {
                if (!frame.Parameters.Contains(name)
                    && !frame.GlobalDeclarations.ContainsKey(name)
                    && !frame.NonlocalDeclarations.ContainsKey(name))
                {
                    localNames.Add(name);
                }
            }

            return localNames;
        }

        #endregion

        #region Pre-Scan Pass

        // Walks the current scope's AST and collects bindings, uses, and declarations into the
        // top scope frame. The name of a nested function or class is recorded as a binding of the
        // current scope, and its body is scanned into a frame of its own.
        void PreScan(Node node)
        {
            if (node == null)
            {
                return;
            }

            switch (node)
            {
                case BlockNode blockNode:
                    foreach (var stmt in blockNode.Statements)
                    {
                        PreScan(stmt);
                    }

                    break;

                case AssignStatementNode varAssignNode:
                    PreScan(varAssignNode.Expression);
                    RecordBinding(varAssignNode.Name, varAssignNode.LineNumber);
                    break;

                case AugmentedAssignNode augmentedNode:
                    // CPython counts the name as assigned and not as used.
                    if (augmentedNode.Target is NameNode augmentedName)
                    {
                        RecordBinding(augmentedName.Name, augmentedName.LineNumber);
                    }
                    else
                    {
                        PreScan(augmentedNode.Target);
                    }

                    PreScan(augmentedNode.Expression);
                    break;

                case FunctionNode funcNode:
                    // The def-name binding belongs to the current scope; the body is a scope of its own.
                    RecordBinding(funcNode.BindingName, funcNode.LineNumber);
                    ScanNestedScope(ScopeFrame.NewFunction(funcNode), funcNode.Block);
                    break;

                case ClassNode classNode:
                    // As with FunctionNode.
                    RecordBinding(classNode.BindingName, classNode.LineNumber);
                    ScanNestedScope(ScopeFrame.NewClass(classNode), classNode.Body);
                    break;

                case NameNode nameNode:
                    RecordUse(nameNode.Name, nameNode.LineNumber);
                    break;

                case GlobalNode globalNode:
                    RecordDeclarations(globalNode.VariableNames, globalNode.WrittenNames, globalNode.LineNumber, true);
                    break;

                case NonLocalNode nonlocalNode:
                    RecordDeclarations(
                        nonlocalNode.VariableNames, nonlocalNode.WrittenNames, nonlocalNode.LineNumber, false);
                    break;

                case ImportStatementNode importNode:
                    RecordImportedNames(importNode.Modules, importNode.LineNumber);
                    break;

                case FromImportStatementNode fromImportNode:
                    RecordImportedNames(fromImportNode.Names, fromImportNode.LineNumber);
                    break;

                case IfStatementNode ifNode:
                    PreScan(ifNode.Expression);
                    PreScan(ifNode.Block);
                    PreScan(ifNode.Branch);
                    break;

                case BranchStatementNode branchNode:
                    PreScan(branchNode.Expression);
                    PreScan(branchNode.Block);
                    PreScan(branchNode.Branch);
                    break;

                case WhileStatementNode whileNode:
                    PreScan(whileNode.Expression);
                    PreScan(whileNode.Block);
                    break;

                case ForStatementNode forNode:
                    PreScan(forNode.Iterable);
                    // Loop variable is an assignment target; record it as a binding in this scope.
                    RecordBinding(forNode.Target.Name, forNode.Target.LineNumber);
                    PreScan(forNode.Block);
                    PreScan(forNode.ElseBranch);
                    break;

                case ReturnStatementNode returnNode:
                    PreScan(returnNode.Expression);
                    break;

                case ExpressionStatementNode exprStmtNode:
                    PreScan(exprStmtNode.Expression);
                    break;

                case ExpressionNode exprNode:
                    PreScan(exprNode.Left);
                    PreScan(exprNode.Right);
                    break;

                case CallNode callNode:
                    PreScan(callNode.FunctionName);

                    foreach (var arg in callNode.Args)
                    {
                        PreScan(arg);
                    }

                    break;

                case ListNode listNode:
                    foreach (var element in listNode.Elements)
                    {
                        PreScan(element);
                    }

                    break;

                case DictionaryNode dictNode:
                    for (var i = 0; i < dictNode.Keys.Count; i++)
                    {
                        PreScan(dictNode.Keys[i]);
                        PreScan(dictNode.Values[i]);
                    }

                    break;

                case SetNode setNode:
                    foreach (var element in setNode.Elements)
                    {
                        PreScan(element);
                    }

                    break;

                case SubscriptNode subscriptNode:
                    PreScan(subscriptNode.Target);
                    PreScan(subscriptNode.Index);
                    break;

                case SubscriptSliceNode sliceNode:
                    PreScan(sliceNode.Start);
                    PreScan(sliceNode.Stop);
                    PreScan(sliceNode.Step);
                    break;

                case AttributeAccessNode attrAccessNode:
                    PreScan(attrAccessNode.Target);
                    break;

                case SubscriptAssignNode subscriptAssignNode:
                    PreScan(subscriptAssignNode.Target);
                    PreScan(subscriptAssignNode.Index);
                    PreScan(subscriptAssignNode.Expression);
                    break;

                case AttributeAssignNode attrAssignNode:
                    PreScan(attrAssignNode.Target);
                    PreScan(attrAssignNode.Expression);
                    break;

                case LiteralNode _:
                case BreakStatementNode _:
                case ContinueStatementNode _:
                case PassStatementNode _:
                    break;
            }
        }

        #endregion

        #region Annotation Pass

        // Walks the current scope's AST a second time and stamps Resolution on every name-bearing
        // node. Recurses into nested function and class bodies (each gets its own analyze cycle).
        void Annotate(Node node)
        {
            while (true)
            {
                if (node == null)
                {
                    return;
                }

                switch (node)
                {
                    case BlockNode blockNode:
                        foreach (var stmt in blockNode.Statements)
                        {
                            Annotate(stmt);
                        }

                        break;

                    case AssignStatementNode varAssignNode:
                        Annotate(varAssignNode.Expression);
                        varAssignNode.Resolution = ResolveName(varAssignNode.Name);
                        break;

                    case AugmentedAssignNode augmentedNode:
                        Annotate(augmentedNode.Target);
                        node = augmentedNode.Expression;
                        continue;

                    case FunctionNode funcNode:
                        funcNode.Resolution = ResolveName(funcNode.BindingName);
                        AnalyzeFunction(funcNode);
                        break;

                    case ClassNode classNode:
                        classNode.Resolution = ResolveName(classNode.BindingName);
                        AnalyzeClass(classNode);
                        break;

                    case NameNode nameNode:
                        nameNode.Resolution = ResolveName(nameNode.Name);
                        break;

                    case GlobalNode _:
                    case NonLocalNode _:
                        break;

                    case ImportStatementNode importNode:
                        ResolveImportedNames(importNode.Modules);
                        break;

                    case FromImportStatementNode fromImportNode:
                        ResolveImportedNames(fromImportNode.Names);
                        break;

                    case IfStatementNode ifNode:
                        Annotate(ifNode.Expression);
                        Annotate(ifNode.Block);
                        node = ifNode.Branch;
                        continue;

                    case BranchStatementNode branchNode:
                        Annotate(branchNode.Expression);
                        Annotate(branchNode.Block);
                        node = branchNode.Branch;
                        continue;

                    case WhileStatementNode whileNode:
                        Annotate(whileNode.Expression);
                        node = whileNode.Block;
                        continue;

                    case ForStatementNode forNode:
                        Annotate(forNode.Iterable);
                        forNode.Target.Resolution = ResolveName(forNode.Target.Name);
                        Annotate(forNode.Block);
                        node = forNode.ElseBranch;
                        continue;

                    case ReturnStatementNode returnNode:
                        node = returnNode.Expression;
                        continue;

                    case ExpressionStatementNode exprStmtNode:
                        node = exprStmtNode.Expression;
                        continue;

                    case ExpressionNode exprNode:
                        Annotate(exprNode.Left);
                        node = exprNode.Right;
                        continue;

                    case CallNode callNode:
                        Annotate(callNode.FunctionName);

                        foreach (var arg in callNode.Args)
                        {
                            Annotate(arg);
                        }
                        break;

                    case ListNode listNode:
                        foreach (var element in listNode.Elements)
                        {
                            Annotate(element);
                        }
                        break;

                    case DictionaryNode dictNode:
                        for (var i = 0; i < dictNode.Keys.Count; i++)
                        {
                            Annotate(dictNode.Keys[i]);
                            Annotate(dictNode.Values[i]);
                        }
                        break;

                    case SetNode setNode:
                        foreach (var element in setNode.Elements)
                        {
                            Annotate(element);
                        }
                        break;

                    case SubscriptNode subscriptNode:
                        Annotate(subscriptNode.Target);
                        node = subscriptNode.Index;
                        continue;

                    case SubscriptSliceNode sliceNode:
                        Annotate(sliceNode.Start);
                        Annotate(sliceNode.Stop);
                        node = sliceNode.Step;
                        continue;

                    case AttributeAccessNode attrAccessNode:
                        node = attrAccessNode.Target;
                        continue;

                    case SubscriptAssignNode subscriptAssignNode:
                        Annotate(subscriptAssignNode.Target);
                        Annotate(subscriptAssignNode.Index);
                        node = subscriptAssignNode.Expression;
                        continue;

                    case AttributeAssignNode attrAssignNode:
                        Annotate(attrAssignNode.Target);
                        node = attrAssignNode.Expression;
                        continue;

                    case LiteralNode _:
                    case BreakStatementNode _:
                    case ContinueStatementNode _:
                    case PassStatementNode _:
                        break;
                }

                break;
            }
        }

        #endregion

        #region Bookkeeping

        ScopeFrame Current => _scopes.Peek();

        void ScanNestedScope(ScopeFrame frame, Node body)
        {
            Current.AddNestedScope(frame);
            Scan(frame, body);
        }

        // An import assigns its names as an assignment statement does.
        void RecordImportedNames(List<ImportedName> importedNames, int line)
        {
            // An import binds a name, but CPython lets a global or nonlocal declaration of the name come
            // after it. That is an error only after an assignment or a use, so an import counts as
            // coming after every declaration.
            const int afterAnyDeclaration = int.MaxValue;

            foreach (var importedName in importedNames)
            {
                RecordBinding(importedName.VariableName, afterAnyDeclaration);
                Current.RecordImport(importedName.VariableName, line);
            }
        }

        void ResolveImportedNames(List<ImportedName> importedNames)
        {
            foreach (var importedName in importedNames)
            {
                importedName.Resolution = ResolveName(importedName.VariableName);
            }
        }

        void RecordBinding(string name, int line)
        {
            if (!Current.Bindings.TryGetValue(name, out var firstLine) || line < firstLine)
            {
                Current.Bindings[name] = line;
            }
        }

        void RecordUse(string name, int line)
        {
            if (!Current.Uses.ContainsKey(name))
            {
                Current.Uses[name] = line;
            }
        }

        void RecordDeclarations(List<string> names, List<string> writtenNames, int line, bool isGlobal)
        {
            var frame = Current;

            for (var i = 0; i < names.Count; i++)
            {
                frame.AddDeclaration(new Declaration(names[i], writtenNames[i], line, isGlobal));
            }
        }

        #endregion

        #region Validation

        const string GlobalKeyword = "global";
        const string NonlocalKeyword = "nonlocal";

        // The name as the source spells it, then the keyword.
        const string ParameterErrorFormat = "name '{0}' is parameter and {1}";
        const string UsedBeforeErrorFormat = "name '{0}' is used prior to {1} declaration";
        const string AssignedBeforeErrorFormat = "name '{0}' is assigned to before {1} declaration";

        // (CPython: symtable_visit_stmt, Global_kind and Nonlocal_kind) A declaration may not name a
        // parameter and must come before the scope uses or assigns the name. CPython finds these as
        // it reads the program, so the one reported is the first in the source, whichever scope it
        // is in. Each declaration is asked and not each name: in `global x`, `x = 1`, `global x` the
        // second declaration is the error. The message spells a private name as the source does.
        void NoteDeclarationOrderError(ScopeFrame frame)
        {
            if (frame.Declarations == null)
            {
                return;
            }

            // In source order, so the first one found is the scope's earliest.
            foreach (var declaration in frame.Declarations)
            {
                if (_declarationOrderMessage != null && declaration.Line >= _declarationOrderLine)
                {
                    return;
                }

                var format = FindOrderErrorFormat(frame, declaration);

                if (format != null)
                {
                    _declarationOrderMessage = string.Format(
                        format, declaration.WrittenName, declaration.IsGlobal ? GlobalKeyword : NonlocalKeyword);
                    _declarationOrderLine = declaration.Line;
                    return;
                }
            }
        }

        // Null when the declaration is in order. Of a use and an assignment that both come first,
        // CPython names the use.
        static string FindOrderErrorFormat(ScopeFrame frame, Declaration declaration)
        {
            if (frame.Parameters.Contains(declaration.Name))
            {
                return ParameterErrorFormat;
            }

            if (frame.Uses.TryGetValue(declaration.Name, out var useLine) && useLine < declaration.Line)
            {
                return UsedBeforeErrorFormat;
            }

            return frame.Bindings.TryGetValue(declaration.Name, out var bindLine) && bindLine < declaration.Line
                ? AssignedBeforeErrorFormat
                : null;
        }

        // (CPython: analyze_name) What is left once every declaration in the program is in order: a
        // name declared both ways, `nonlocal` in a module, and `nonlocal` of a name that no enclosing
        // function has. CPython asks the names in the order the scope first mentions them and
        // reports the first, at the line of its first declaration. What first mentions a name here
        // is that declaration or an import before it: anything else before it was reported above.
        // A name with an error has it at each of its declarations, and the first of them is the
        // one that can be the earliest mention. Call with the scope current.
        void ValidateScope()
        {
            var frame = Current;

            if (frame.Declarations == null)
            {
                return;
            }

            string firstMessage = null;
            var firstMention = int.MaxValue;
            var firstDeclarationLine = 0;

            foreach (var declaration in frame.Declarations)
            {
                var message = FindDeclarationError(frame, declaration.Name);

                if (message == null)
                {
                    continue;
                }

                var mention = Math.Min(declaration.Line, frame.GetFirstImportLine(declaration.Name));

                if (mention < firstMention)
                {
                    firstMessage = message;
                    firstMention = mention;
                    firstDeclarationLine = declaration.Line;
                }
            }

            if (firstMessage != null)
            {
                throw new SemanticException(firstMessage, firstDeclarationLine);
            }
        }

        // Null when the name's declarations are valid. These messages show a private name as it is
        // stored, which is how CPython shows it here.
        string FindDeclarationError(ScopeFrame frame, string name)
        {
            if (frame.GlobalDeclarations.ContainsKey(name))
            {
                return frame.NonlocalDeclarations.ContainsKey(name) ? $"name '{name}' is nonlocal and global" : null;
            }

            if (frame.IsModule)
            {
                return "nonlocal declaration not allowed at module level";
            }

            return HasEnclosingFunctionBinding(name) ? null : $"no binding for nonlocal '{name}' found";
        }

        // Walks the scope stack, skipping the current scope and the module scope, and returns true
        // iff some enclosing function scope binds the name (param, assignment/def, or its own nonlocal).
        // A `global` declaration in an enclosing scope removes that scope from consideration. A class
        // body is passed over: `nonlocal` never names a class's variable.
        bool HasEnclosingFunctionBinding(string name)
        {
            var skippedCurrent = false;

            foreach (var scope in _scopes)
            {
                if (!skippedCurrent)
                {
                    skippedCurrent = true;
                    continue;
                }

                if (scope.IsModule)
                {
                    return false;
                }

                if (scope.IsClass || scope.GlobalDeclarations.ContainsKey(name))
                {
                    continue;
                }

                if (scope.Parameters.Contains(name)
                    || scope.Bindings.ContainsKey(name)
                    || scope.NonlocalDeclarations.ContainsKey(name))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Resolution

        ScopeType ResolveName(string name)
        {
            var frame = Current;

            // A module's own names are the globals.
            if (frame.IsModule || frame.GlobalDeclarations.ContainsKey(name))
            {
                return ScopeType.Global;
            }

            return frame.NonlocalDeclarations.ContainsKey(name)
                ? ScopeType.NonLocal : ScopeType.Local;

        }

        #endregion

        sealed class ScopeFrame
        {
            public bool IsModule { get; }
            public bool IsClass { get; }
            public HashSet<string> Parameters { get; }
            public Dictionary<string, int> Bindings { get; }
            public Dictionary<string, int> Uses { get; }

            /// <summary>The line of the first <c>global</c> declaration of each name.</summary>
            public Dictionary<string, int> GlobalDeclarations { get; private set; }

            /// <summary>The line of the first <c>nonlocal</c> declaration of each name.</summary>
            public Dictionary<string, int> NonlocalDeclarations { get; private set; }

            /// <summary>
            /// The frames of the functions and classes declared directly in this scope, in source
            /// order, or <see langword="null"/> when there are none.
            /// </summary>
            public List<ScopeFrame> NestedScopes { get; private set; }

            /// <summary>
            /// Every name of every <c>global</c> and <c>nonlocal</c> statement in the scope, in
            /// source order, or <see langword="null"/> when there are none.
            /// </summary>
            public List<Declaration> Declarations { get; private set; }

            // What a scope that declares nothing has for both kinds of declaration, which is nearly
            // every scope. Never written to, so every analysis on every thread can share it.
            static readonly Dictionary<string, int> NoDeclarations = new Dictionary<string, int>();

            // The function or class the scope belongs to. Null for the module.
            readonly Node _node;

            // The line of the first import of each name. Null until the scope imports something.
            Dictionary<string, int> _importLines;

            int _analyzedNestedScopeCount;

            ScopeFrame(bool isModule, bool isClass, HashSet<string> parameters, Node node)
            {
                IsModule = isModule;
                IsClass = isClass;
                Parameters = parameters;
                _node = node;
                Bindings = new Dictionary<string, int>();
                Uses = new Dictionary<string, int>();
                GlobalDeclarations = NoDeclarations;
                NonlocalDeclarations = NoDeclarations;
            }

            public void AddNestedScope(ScopeFrame frame)
            {
                if (NestedScopes == null)
                {
                    NestedScopes = new List<ScopeFrame>();
                }

                NestedScopes.Add(frame);
            }

            /// <summary>
            /// Gives the frame the scan made for a function or class declared in this scope. The
            /// analysis asks for them in the order the scan met them: both walk the statements in
            /// source order.
            /// </summary>
            public ScopeFrame TakeNestedScope(Node scopeNode)
            {
                if (NestedScopes == null
                    || _analyzedNestedScopeCount == NestedScopes.Count
                    || !ReferenceEquals(NestedScopes[_analyzedNestedScopeCount]._node, scopeNode))
                {
                    throw new InvalidOperationException("The scan did not record this scope.");
                }

                return NestedScopes[_analyzedNestedScopeCount++];
            }

            public void AddDeclaration(Declaration declaration)
            {
                if (Declarations == null)
                {
                    Declarations = new List<Declaration>();
                }

                Declarations.Add(declaration);

                var firstLines = declaration.IsGlobal ? GlobalDeclarations : NonlocalDeclarations;

                if (ReferenceEquals(firstLines, NoDeclarations))
                {
                    firstLines = new Dictionary<string, int>();

                    if (declaration.IsGlobal)
                    {
                        GlobalDeclarations = firstLines;
                    }
                    else
                    {
                        NonlocalDeclarations = firstLines;
                    }
                }

                if (!firstLines.ContainsKey(declaration.Name))
                {
                    firstLines[declaration.Name] = declaration.Line;
                }
            }

            public void RecordImport(string name, int line)
            {
                if (_importLines == null)
                {
                    _importLines = new Dictionary<string, int>();
                }

                if (!_importLines.TryGetValue(name, out var firstLine) || line < firstLine)
                {
                    _importLines[name] = line;
                }
            }

            /// <summary>The line of the scope's first import of the name, or a line past every other.</summary>
            public int GetFirstImportLine(string name)
            {
                return _importLines != null && _importLines.TryGetValue(name, out var line) ? line : int.MaxValue;
            }

            public static ScopeFrame NewModule()
            {
                return new ScopeFrame(true, false, new HashSet<string>(), null);
            }

            public static ScopeFrame NewClass(ClassNode classNode)
            {
                return new ScopeFrame(false, true, new HashSet<string>(), classNode);
            }

            public static ScopeFrame NewFunction(FunctionNode funcNode)
            {
                var parameters = new HashSet<string>();

                foreach (var param in funcNode.Params)
                {
                    if (param is NameNode nameNode)
                    {
                        parameters.Add(nameNode.Name);
                    }
                }

                return new ScopeFrame(false, false, parameters, funcNode);
            }
        }

        // One name of a `global` or `nonlocal` statement.
        readonly struct Declaration
        {
            /// <summary>The name the declaration stands for: mangled, if it is private to a class.</summary>
            public readonly string Name;

            /// <summary>The name as the source spells it.</summary>
            public readonly string WrittenName;

            public readonly int Line;
            public readonly bool IsGlobal;

            public Declaration(string name, string writtenName, int line, bool isGlobal)
            {
                Name = name;
                WrittenName = writtenName;
                Line = line;
                IsGlobal = isGlobal;
            }
        }
    }
}
