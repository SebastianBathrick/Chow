using System;
using System.Collections.Generic;
using Chow.Interpreter.Compilation;
using Chow.Interpreter.Exceptions;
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
    /// <see cref="SemanticException"/> on any violation. Each function scope is processed in two phases:
    /// a pre-scan that collects bindings, uses, and declarations; followed by an annotation pass
    /// that stamps <see cref="ScopeType"/> values and recursively analyzes nested function bodies.
    /// Each <see cref="FunctionNode"/> is also given the list of names local to it.
    /// </para>
    /// </summary>
    sealed class SemanticAnalyzer
    {
        readonly ModuleNode _root;
        readonly Stack<ScopeFrame> _scopes;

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
            AnalyzeModule(_root);
        }

        #endregion

        #region Per-Scope Analysis

        void AnalyzeModule(ModuleNode root)
        {
            var frame = ScopeFrame.NewModule();
            _scopes.Push(frame);

            var block = (BlockNode)root.Block;

            foreach (var stmt in block.Statements)
            {
                PreScan(stmt);
            }

            ValidateScope();

            foreach (var stmt in block.Statements)
            {
                Annotate(stmt);
            }

            _scopes.Pop();
        }

        void AnalyzeFunction(FunctionNode funcNode)
        {
            var frame = ScopeFrame.NewFunction(funcNode);
            _scopes.Push(frame);

            PreScan(funcNode.Block);
            ValidateScope();
            funcNode.LocalNames = CollectLocalNames(funcNode, frame);
            Annotate(funcNode.Block);

            _scopes.Pop();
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
        // top scope frame. Nested function bodies are NOT recursed into here (their def-name
        // binding is recorded as a binding of the current scope, but their interior is opaque).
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
                    // The def-name binding belongs to the current scope; the body is opaque to this pre-scan.
                    RecordBinding(funcNode.Name, funcNode.LineNumber);
                    break;

                case ClassNode classNode:
                    // Class-variable initializers are evaluated in this scope, so their expressions
                    // take part in its name resolution. The variable names themselves are class
                    // attributes, not bindings here. Method bodies are opaque, as with FunctionNode.
                    foreach (var classVariable in classNode.ClassVariables)
                    {
                        PreScan(classVariable.Expression);
                    }

                    RecordBinding(classNode.ClassName, classNode.LineNumber);
                    break;

                case NameNode nameNode:
                    RecordUse(nameNode.Name, nameNode.LineNumber);
                    break;

                case GlobalNode globalNode:
                    foreach (var name in globalNode.VariableNames)
                    {
                        RecordGlobalDecl(name, globalNode.LineNumber);
                    }

                    break;

                case NonLocalNode nonlocalNode:
                    foreach (var name in nonlocalNode.VariableNames)
                    {
                        RecordNonlocalDecl(name, nonlocalNode.LineNumber);
                    }

                    break;

                case ImportStatementNode importNode:
                    RecordImportedNames(importNode.Modules);
                    break;

                case FromImportStatementNode fromImportNode:
                    RecordImportedNames(fromImportNode.Names);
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
        // node. Recurses into nested function bodies (each gets its own analyze cycle).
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
                        funcNode.Resolution = ResolveName(funcNode.Name);
                        AnalyzeFunction(funcNode);
                        break;

                    case ClassNode classNode:
                        foreach (var classVariable in classNode.ClassVariables)
                        {
                            Annotate(classVariable.Expression);
                        }

                        classNode.Resolution = ResolveName(classNode.ClassName);

                        // Methods are analyzed as ordinary nested functions of this scope, which is
                        // what makes their bodies resolve names against the scope the class was
                        // declared in. They get no Resolution of their own — the class holds them,
                        // so no enclosing-scope name is bound to a method.
                        foreach (var method in classNode.Methods)
                        {
                            AnalyzeFunction(method);
                        }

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

        // An import assigns its names as an assignment statement does.
        void RecordImportedNames(List<ImportedName> importedNames)
        {
            // An import binds a name, but CPython lets a global or nonlocal declaration of the name come
            // after it. That is an error only after an assignment or a use, so an import counts as
            // coming after every declaration.
            const int afterAnyDeclaration = int.MaxValue;

            foreach (var importedName in importedNames)
            {
                RecordBinding(importedName.VariableName, afterAnyDeclaration);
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

        void RecordGlobalDecl(string name, int line)
        {
            if (!Current.GlobalDeclarations.ContainsKey(name))
            {
                Current.GlobalDeclarations[name] = line;
            }
        }

        void RecordNonlocalDecl(string name, int line)
        {
            if (!Current.NonlocalDeclarations.ContainsKey(name))
            {
                Current.NonlocalDeclarations[name] = line;
            }
        }

        #endregion

        #region Validation

        void ValidateScope()
        {
            var frame = Current;

            foreach (var pair in frame.GlobalDeclarations)
            {
                ValidateGlobalDeclaration(frame, pair.Key, pair.Value);
            }

            foreach (var pair in frame.NonlocalDeclarations)
            {
                ValidateNonlocalDeclaration(frame, pair.Key, pair.Value);
            }
        }

        void ValidateGlobalDeclaration(ScopeFrame frame, string name, int declareLine)
        {
            if (frame.Parameters.Contains(name))
            {
                throw new SemanticException($"name '{name}' is parameter and global", declareLine);
            }

            if (frame.NonlocalDeclarations.ContainsKey(name))
            {
                throw new SemanticException($"name '{name}' is nonlocal and global", declareLine);
            }

            if (frame.Bindings.TryGetValue(name, out var bindLine) && bindLine < declareLine)
            {
                throw new SemanticException($"name '{name}' is assigned to before global declaration", declareLine);
            }

            if (frame.Uses.TryGetValue(name, out var useLine) && useLine < declareLine)
            {
                throw new SemanticException($"name '{name}' is used prior to global declaration", declareLine);
            }
        }

        void ValidateNonlocalDeclaration(ScopeFrame frame, string name, int declareLine)
        {
            if (frame.IsModule)
            {
                throw new SemanticException("nonlocal declaration not allowed at module level", declareLine);
            }

            if (frame.Parameters.Contains(name))
            {
                throw new SemanticException($"name '{name}' is parameter and nonlocal", declareLine);
            }

            if (frame.GlobalDeclarations.ContainsKey(name))
            {
                throw new SemanticException($"name '{name}' is nonlocal and global", declareLine);
            }

            if (frame.Bindings.TryGetValue(name, out var bindLine) && bindLine < declareLine)
            {
                throw new SemanticException($"name '{name}' is assigned to before nonlocal declaration", declareLine);
            }

            if (frame.Uses.TryGetValue(name, out var useLine) && useLine < declareLine)
            {
                throw new SemanticException($"name '{name}' is used prior to nonlocal declaration", declareLine);
            }

            if (!HasEnclosingFunctionBinding(name))
            {
                throw new SemanticException($"no binding for nonlocal '{name}' found", declareLine);
            }
        }

        // Walks the scope stack, skipping the current scope and the module scope, and returns true
        // iff some enclosing function scope binds the name (param, assignment/def, or its own nonlocal).
        // A `global` declaration in an enclosing scope removes that scope from consideration.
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

                if (scope.GlobalDeclarations.ContainsKey(name))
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
            public HashSet<string> Parameters { get; }
            public Dictionary<string, int> Bindings { get; }
            public Dictionary<string, int> Uses { get; }
            public Dictionary<string, int> GlobalDeclarations { get; }
            public Dictionary<string, int> NonlocalDeclarations { get; }

            ScopeFrame(bool isModule, HashSet<string> parameters)
            {
                IsModule = isModule;
                Parameters = parameters;
                Bindings = new Dictionary<string, int>();
                Uses = new Dictionary<string, int>();
                GlobalDeclarations = new Dictionary<string, int>();
                NonlocalDeclarations = new Dictionary<string, int>();
            }

            public static ScopeFrame NewModule()
            {
                return new ScopeFrame(true, new HashSet<string>());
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

                return new ScopeFrame(false, parameters);
            }
        }
    }
}
