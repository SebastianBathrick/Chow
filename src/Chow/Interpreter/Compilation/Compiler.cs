using System;
using System.Collections.Generic;
using Chow.Bytecode;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;
using Chow.StandardLibrary.BuiltIns;
using Chow.Syntax;

namespace Chow.Interpreter.Compilation
{
    sealed class Compiler
    {
        const string ReturnOutsideFunction = "'return' outside function";
        const string SliceAssignmentError = "slice assignment is not supported";

        // The chunk being built. It becomes a BytecodeChunk only once this compiler has finished.
        readonly BytecodeChunkBuilder _bytecodeChunk;
        readonly Stack<LoopContext> _loopContextStack;
        readonly Node _root;

        // Shared with the compilers of nested functions and methods, as CPython shares its constant cache.
        readonly ConstantSetCache _constantSets;

        // The slots of the function being compiled. Null when its variables are kept by name.
        readonly LocalSlotTable _localSlots;

        // The names local to a function that has too many for slots, and null for any other code.
        readonly HashSet<string> _unslottedLocals;

        // The names local to the functions around this one, or null if there are none. A function that
        // reads one never looks past them, whether or not it has been assigned yet.
        readonly HashSet<string> _enclosingLocals;

        // The names a class body binds, and null for any other code.
        readonly HashSet<string> _classLocals;

        // (CPython: __qualname__) The path to the function or class being compiled from the top of
        // its module, such as outer.<locals>.Point. Null for a module.
        readonly string _qualifiedName;

        List<int> _pendingEndJumps;

        sealed class LoopContext
        {
            public readonly List<int> PendingBreaks = new List<int>();
            // True for `for` loops; the iterator sits on the stack across iterations, so `break` must Pop before jumping.
            public bool HasIteratorOnStack;
            public int LoopStartIdx;
        }

        #region Primary Methods

        /// <param name="root">The module to compile.</param>
        /// <param name="programNames">Every identifier in the program; see <see cref="ConstantSetCache"/>.</param>
        public Compiler(Node root, HashSet<string> programNames)
            : this(root, new ConstantSetCache(programNames), null, null)
        {
        }

        Compiler(Node root, ConstantSetCache constantSets, HashSet<string> enclosingLocals, string qualifiedName)
        {
            _enclosingLocals = enclosingLocals;
            _classLocals = (root as ClassNode)?.LocalNames;
            _qualifiedName = qualifiedName;
            _localSlots = CreateLocalSlots(root);
            _unslottedLocals = root is FunctionNode function && _localSlots == null
                ? new HashSet<string>(function.LocalNames) : null;
            _bytecodeChunk = new BytecodeChunkBuilder(_localSlots);
            _root = root;
            _constantSets = constantSets;
            _pendingEndJumps = new List<int>();
            _loopContextStack = new Stack<LoopContext>();
        }

        public BytecodeChunk CompileRoot()
        {
            if (!(_root is ModuleNode treeRoot))
            {
                throw new InvalidOperationException();
            }

            var statements = ((BlockNode)treeRoot.Block).Statements;

            foreach (var statement in statements)
            {
                CompileTargetNode(statement);
            }

            _bytecodeChunk.Docstring = FindDocstring(statements);
            return _bytecodeChunk.Build();
        }

        // A string on its own as the first statement documents the module.
        static string FindDocstring(List<Node> statements)
        {
            return statements.Count != 0
                && statements[0] is ExpressionStatementNode firstStatement
                && firstStatement.Expression is LiteralNode literal
                    ? literal.Value as string
                    : null;
        }

        // (CPython: compiler_class) A class body sets __module__ and __qualname__ before anything
        // else, and __doc__ if it starts with a string. Its last instruction makes the class of
        // everything the body assigned.
        // __module__, __qualname__ and __doc__, which every class body assigns or is given.
        const int ImplicitClassVariableCount = 3;

        BytecodeChunk CompileClassBody()
        {
            if (!(_root is ClassNode classNode))
            {
                throw new InvalidOperationException();
            }

            var line = classNode.LineNumber;
            var statements = classNode.Body.Statements;

            AddImplicitClassRead(classNode, SourceObjectConsts.ModuleNameVariable, line);
            AddImplicitClassAssign(classNode, SourceObjectConsts.ClassModuleAttribute, line);

            AddConstantRead(new SourceValue(_qualifiedName), line);
            AddImplicitClassAssign(classNode, SourceObjectConsts.QualifiedNameAttribute, line);

            var docstring = FindDocstring(statements);
            var firstStatement = 0;

            // The string is assigned and not also evaluated as a statement.
            if (docstring != null)
            {
                AddConstantRead(new SourceValue(docstring), statements[0].LineNumber);
                AddImplicitClassAssign(classNode, SourceObjectConsts.ModuleDocVariable, statements[0].LineNumber);
                firstStatement = 1;
            }

            for (var i = firstStatement; i < statements.Count; i++)
            {
                CompileTargetNode(statements[i]);
            }

            var nameIdx = _bytecodeChunk.RegisterConstant(new SourceValue(classNode.ClassName));
            _bytecodeChunk.Add(OperationCode.BuildClass, line, nameIdx);

            return _bytecodeChunk.Build();
        }

        // A name the class body uses without the source saying so is a plain variable of the body,
        // unless the body declares it global or nonlocal or reads it from a function around the class.
        void AddImplicitClassRead(ClassNode classNode, string name, int line)
        {
            if (classNode.ImplicitNameScopes != null && classNode.ImplicitNameScopes.TryGetValue(name, out var scope))
            {
                AddNameOperation(GetScopeReadOpCode(scope), line, name);
                return;
            }

            AddNameOperation(OperationCode.PushClassBodyValue, line, name);
        }

        void AddImplicitClassAssign(ClassNode classNode, string name, int line)
        {
            var scope = ScopeType.Local;

            if (classNode.ImplicitNameScopes != null)
            {
                classNode.ImplicitNameScopes.TryGetValue(name, out scope);
            }

            AddNameOperation(GetScopeAssignOpCode(scope), line, name);
        }

        void AddConstantRead(SourceValue constant, int line)
        {
            _bytecodeChunk.Add(OperationCode.PushConstantValue, line, _bytecodeChunk.RegisterConstant(constant));
        }

        BytecodeChunk CompileFunctionBody()
        {
            if (!(_root is FunctionNode funcNode))
            {
                throw new InvalidOperationException();
            }

            // Caller pushes args left-to-right; bind in reverse so positional order matches when popping
            for (var i = funcNode.Params.Count - 1; i >= 0; i--)
            {
                var param = (NameNode)funcNode.Params[i];
                AddVariableAssign(param.Name, ScopeType.Local, param.LineNumber);
            }

            CompileTargetNode(funcNode.Block);

            // Implicit `return None` for funcs that fall off the end of the body
            var noneIdx = _bytecodeChunk.RegisterConstant(SourceValue.None);

            _bytecodeChunk.Add(OperationCode.PushConstantValue, funcNode.LineNumber, noneIdx);
            _bytecodeChunk.Add(OperationCode.PushReturnValue, funcNode.LineNumber);

            return _bytecodeChunk.Build();
        }

        void CompileTargetNode(Node targetNode)
        {
            switch (targetNode)
            {
                case BlockNode blockNode:
                    CompileBlockNode(blockNode);
                    break;
                case LiteralNode literalNode:
                    CompileLiteral(literalNode);
                    break;
                case FStringNode fStringNode:
                    CompileFString(fStringNode);
                    break;
                case ExpressionNode exprNode:
                    CompileExpression(exprNode);
                    break;
                case AssignStatementNode varAssignNode:
                    CompileVariableAssign(varAssignNode);
                    break;
                case NameNode varFactorNode:
                    CompileVariableFactor(varFactorNode);
                    break;
                case ReturnStatementNode returnNode:
                    // If it returns early, still parse the remaining code in the bytecodeChunk for debugging (subject to change)
                    CompileReturnStatement(returnNode);
                    break;
                case ExpressionStatementNode exprStmtNode:
                    CompileExpressionStatement(exprStmtNode);
                    break;
                case IfStatementNode ifNode:
                    CompileIfStatement(ifNode);
                    break;
                case BranchStatementNode branchNode:
                    CompileBranchStatement(branchNode);
                    break;
                case WhileStatementNode whileNode:
                    CompileWhileStatement(whileNode);
                    break;
                case ForStatementNode forNode:
                    CompileForStatement(forNode);
                    break;
                case BreakStatementNode breakNode:
                    CompileBreakStatement(breakNode);
                    break;
                case ContinueStatementNode continueNode:
                    CompileContinueStatement(continueNode);
                    break;
                case FunctionNode funcNode:
                    CompileFunctionDeclaration(funcNode);
                    break;
                case ClassNode classNode:
                    CompileClassDeclaration(classNode);
                    break;
                case CallNode callNode:
                    CompileCall(callNode);
                    break;
                case ListNode listLiteralNode:
                    // TODO: Check if CompileListLiteral & CompileDictLiteral should be grouped with all the other literals
                    CompileListLiteral(listLiteralNode);
                    break;
                case SetNode setLiteralNode:
                    CompileSetLiteral(setLiteralNode);
                    break;

                case DictionaryNode dictLiteralNode:
                    CompileDictLiteral(dictLiteralNode);
                    break;
                case SubscriptNode subscriptNode:
                    CompileSubscript(subscriptNode);
                    break;
                case SubscriptAssignNode subscriptAccessNode:
                    CompileSubscriptAssign(subscriptAccessNode);
                    break;
                case AugmentedAssignNode augmentedNode:
                    CompileAugmentedAssign(augmentedNode);
                    break;
                case AttributeAccessNode attributeAccessNode:
                    CompileAttributeAccess(attributeAccessNode);
                    break;
                case AttributeAssignNode attrAssignNode:
                    CompileAttributeAssign(attrAssignNode);
                    break;
                case GlobalNode _:
                case NonLocalNode _:
                    // Declarations are compile-time directives consumed by SemanticAnalysis;
                    // they emit no bytecode.
                    break;
                case PassStatementNode _:
                    // `pass` does nothing by definition.
                    break;
                case ImportStatementNode importNode:
                    CompileImport(importNode);
                    break;
                case FromImportStatementNode fromImportNode:
                    CompileFromImport(fromImportNode);
                    break;
                default:
                    throw new UnreachableException(nameof(CompileTargetNode));
            }
        }

        #endregion

        #region Statement Methods

        void CompileBlockNode(BlockNode blockNode)
        {
            // Python has no block scope: names assigned inside an `if`/`while` body
            // belong to the enclosing function or module scope.
            for (var i = 0; i < blockNode.Statements.Count; i++)
            {
                var statement = blockNode.Statements[i];
                CompileTargetNode(statement);
            }
        }

        void CompileFunctionDeclaration(FunctionNode funcNode)
        {
            var funcCompiler = new Compiler(
                funcNode,
                _constantSets,
                CollectEnclosingLocals(),
                GetQualifiedName(funcNode.Name, funcNode.Resolution));

            var funcChunk = funcCompiler.CompileFunctionBody();

            var def = new FunctionDefinition(funcChunk, funcNode.Name, funcNode.Params.Count);
            var defConstIdx = _bytecodeChunk.RegisterConstant(new SourceValue(def));

            // Push the funciton definition to act as a blueprint for a function object.
            _bytecodeChunk.Add(OperationCode.PushConstantValue, funcNode.LineNumber, defConstIdx);

            // Use the function definition to create a first-class function object.
            _bytecodeChunk.Add(OperationCode.PushNewSourceFunction, funcNode.LineNumber, GetDeclarationOperand());

            // Create a variable with the function's name and initialize it to the function object.
            // The global/nonlocal resolution is determined during semantic analysis.
            AddVariableAssign(funcNode.BindingName, funcNode.Resolution, funcNode.LineNumber);
        }

        // Tells the instruction that makes a function or class whether the statement is in a class
        // body, whose scope it then passes over.
        int GetDeclarationOperand()
        {
            return IsClassCode ? ClassDefinition.DeclaredInClassBody : Instruction.NoOperand;
        }

        // (CPython: compiler_set_qualname)
        string GetQualifiedName(string name, ScopeType resolution)
        {
            // Declared `global`, a name is the module's however deep the statement is.
            if (IsModuleCode || resolution == ScopeType.Global)
            {
                return name;
            }

            return _qualifiedName + (IsClassCode ? "." : ".<locals>.") + name;
        }

        void CompileClassDeclaration(ClassNode classNode)
        {
            var bodyCompiler = new Compiler(
                classNode,
                _constantSets,
                CollectEnclosingLocals(),
                GetQualifiedName(classNode.ClassName, classNode.Resolution));

            var def = new ClassDefinition(
                classNode.ClassName,
                bodyCompiler.CompileClassBody(),
                classNode.LocalNames.Count + ImplicitClassVariableCount);
            var defConstIdx = _bytecodeChunk.RegisterConstant(new SourceValue(def));

            // Push the class definition, whose body the next instruction runs. The body leaves the
            // class object on the stack.
            _bytecodeChunk.Add(OperationCode.PushConstantValue, classNode.LineNumber, defConstIdx);
            _bytecodeChunk.Add(OperationCode.BeginClass, classNode.LineNumber, GetDeclarationOperand());

            // Create a variable with the class's name and initialize it to the class object.
            // The global/nonlocal resolution is determined during semantic analysis.
            AddVariableAssign(classNode.BindingName, classNode.Resolution, classNode.LineNumber);
        }

        void CompileVariableAssign(AssignStatementNode assignStatementNode)
        {
            /* [NOTE]
             *
             * Variable semantics have been verified by SemanticAnalysis between parsing and
             * compilation. The Resolution stamp on this node selects which opcode is emitted:
             * Local → AssignLocalSlot when the name has a slot and AssignLocal when it doesn't,
             * Global → AssignGlobal in a function and AssignLocal in a module, NonLocal → AssignNonLocal.
             *
             * [HOW VARIABLE ASSIGNMENTS WORK]
             *
             * Assignments and declarations share syntax because the virtual machine handles them similarly due to
             * dynamic typing. Here is how the Processor runs an assignment operation:
             *
             * 1. Pop a value off the stack representing the new/initial value for the variable. The new/initial value
             *    is stored in a SourceValue and represents an expression evaluated at runtime. This can be of any type.
             *
             * 2. Use the current Operation.Operand to get the variable's name stored as a string inside BytecodeChunk during
             *    compile-time (i.e., the compilation logic code below). It's stored this way so Operations don't have
             *    to store the identifiers themselves. For AssignLocalSlot the operand is the variable's slot in the
             *    current frame's scope, so no name is involved and step 3 is a store into that slot.
             *
             * 3. Routes the assign through CallStack to the scope selected by the opcode: the current frame's scope
             *    for AssignLocal, the module scope the code was defined in for AssignGlobal, or the nearest enclosing
             *    function scope for AssignNonLocal.
             */

            CompileTargetNode(assignStatementNode.Expression);

            AddVariableAssign(
                assignStatementNode.Name,
                assignStatementNode.Resolution,
                assignStatementNode.LineNumber);
        }

        void CompileImport(ImportStatementNode importNode)
        {
            var line = importNode.LineNumber;

            foreach (var module in importNode.Modules)
            {
                AddNameOperation(OperationCode.ImportModule, line, module.Name);

                // The statement assigns the module it asked for if it has no package in its name, and
                // starts from the outermost one if it has.
                var names = module.Name.Split('.');

                if (names.Length > 1)
                {
                    _bytecodeChunk.Add(OperationCode.Pop, line);
                    AddNameOperation(OperationCode.ImportModule, line, names[0]);

                    // CPython reads `import a.b as c` as an attribute of a, not as the module a.b, which
                    // differs once a script has assigned something else to a.b.
                    for (var i = 1; module.Alias != null && i < names.Length; i++)
                    {
                        AddNameOperation(OperationCode.ImportFrom, line, names[i]);
                    }
                }

                AddVariableAssign(module.VariableName, module.Resolution, line);
            }
        }

        void CompileFromImport(FromImportStatementNode fromImportNode)
        {
            var line = fromImportNode.LineNumber;

            AddNameOperation(OperationCode.ImportModule, line, fromImportNode.ModuleName);

            // Every name that is a module is loaded before the first name is assigned.
            foreach (var importedName in fromImportNode.Names)
            {
                AddNameOperation(OperationCode.ImportSubmodule, line, importedName.Name);
            }

            for (var i = 0; i < fromImportNode.Names.Count; i++)
            {
                // ImportFrom takes the module off the stack. It is loaded by now, so this only pushes it.
                if (i != 0)
                {
                    AddNameOperation(OperationCode.ImportModule, line, fromImportNode.ModuleName);
                }

                var importedName = fromImportNode.Names[i];
                AddNameOperation(OperationCode.ImportFrom, line, importedName.AttributeName);
                AddVariableAssign(importedName.VariableName, importedName.Resolution, line);
            }
        }

        void AddNameOperation(OperationCode code, int line, string name)
        {
            _bytecodeChunk.Add(code, line, _bytecodeChunk.RegisterVariableName(name));
        }

        void CompileReturnStatement(ReturnStatementNode returnStatementNode)
        {
            if (!(_root is FunctionNode))
            {
                throw SyntaxException.FromMessage(ReturnOutsideFunction, returnStatementNode.LineNumber);
            }

            // `return` leaves every loop it is inside, so the iterator each enclosing `for` keeps on
            // the stack is discarded, or the caller would find it among its own values. This comes
            // before the returned value is compiled, which leaves that value on top.
            foreach (var loopContext in _loopContextStack)
            {
                if (loopContext.HasIteratorOnStack)
                {
                    _bytecodeChunk.Add(OperationCode.Pop, returnStatementNode.LineNumber);
                }
            }

            if (returnStatementNode.Expression != null)
            {
                CompileTargetNode(returnStatementNode.Expression);
            }
            else
            {
                // Bare `return` returns None; PushReturnValue always pops exactly one value off the stack.
                var noneIdx = _bytecodeChunk.RegisterConstant(SourceValue.None);
                _bytecodeChunk.Add(OperationCode.PushConstantValue, returnStatementNode.LineNumber, noneIdx);
            }

            _bytecodeChunk.Add(OperationCode.PushReturnValue, returnStatementNode.LineNumber);
        }

        void CompileExpressionStatement(ExpressionStatementNode expressionStmtNode)
        {
            CompileTargetNode(expressionStmtNode.Expression);

            // What a statement of a class body evaluates to is never what the run returns.
            _bytecodeChunk.Add(
                IsClassCode ? OperationCode.Pop : OperationCode.PopExpressionStatementResult,
                expressionStmtNode.LineNumber);
        }

        void CompileIfStatement(IfStatementNode ifStatementNode)
        {
            // Save outer chain's pending end-jumps so nested ifs don't corrupt it
            var saved = _pendingEndJumps;

            // TODO: Check if we can avoid using a new list here and just clear the existing one
            _pendingEndJumps = new List<int>();
            CompileTargetNode(ifStatementNode.Expression);

            _bytecodeChunk.Add(OperationCode.JumpIfFalse, ifStatementNode.LineNumber);
            var jumpFalseIdx = _bytecodeChunk.InstructionCount - 1;

            CompileTargetNode(ifStatementNode.Block);

            // Only emit a jump-past-branches if there's actually a branch to skip
            if (ifStatementNode.Branch != null)
            {
                _bytecodeChunk.Add(OperationCode.JumpPastElseBranches, ifStatementNode.LineNumber);
                _pendingEndJumps.Add(_bytecodeChunk.InstructionCount - 1);
            }

            // JumpIfFalse lands at the start of the next branch (or END if no branch)
            _bytecodeChunk.PatchOperand(jumpFalseIdx, _bytecodeChunk.InstructionCount);

            if (ifStatementNode.Branch != null)
            {
                CompileTargetNode(ifStatementNode.Branch);
            }

            // Patch every JumpPastElseBranches in this chain to land at END (current count)
            foreach (var jumpIdx in _pendingEndJumps)
            {
                _bytecodeChunk.PatchOperand(jumpIdx, _bytecodeChunk.InstructionCount);
            }

            _pendingEndJumps = saved;
        }

        void CompileBranchStatement(BranchStatementNode node)
        {
            if (node.IsElse)
            {
                CompileTargetNode(node.Block);
                return;
            }

            CompileTargetNode(node.Expression);
            _bytecodeChunk.Add(OperationCode.JumpIfFalse, node.LineNumber);

            var jumpFalseIdx = _bytecodeChunk.InstructionCount - 1;
            CompileTargetNode(node.Block);

            if (node.Branch != null)
            {
                _bytecodeChunk.Add(OperationCode.JumpPastElseBranches, node.LineNumber);
                _pendingEndJumps.Add(_bytecodeChunk.InstructionCount - 1);
            }

            _bytecodeChunk.PatchOperand(jumpFalseIdx, _bytecodeChunk.InstructionCount);

            if (node.Branch != null)
            {
                CompileTargetNode(node.Branch);
            }
        }

        void CompileWhileStatement(WhileStatementNode whileStatementNode)
        {
            // loopStart marks the start of the condition; both `continue` and the bottom-of-body JumpToLoopStart op target it.
            var loopStartIdx = _bytecodeChunk.InstructionCount;

            CompileTargetNode(whileStatementNode.Expression);

            _bytecodeChunk.Add(OperationCode.JumpIfFalse, whileStatementNode.LineNumber);
            var exitJumpIdx = _bytecodeChunk.InstructionCount - 1;

            var loopContext = new LoopContext
            {
                LoopStartIdx = loopStartIdx
            };

            _loopContextStack.Push(loopContext);

            CompileTargetNode(whileStatementNode.Block);

            _loopContextStack.Pop();

            _bytecodeChunk.Add(OperationCode.JumpToLoopStart, whileStatementNode.LineNumber, loopStartIdx);

            // Condition-false exit and any `break` jumps land here, after the backward JumpToLoopStart.
            var exitIdx = _bytecodeChunk.InstructionCount;
            _bytecodeChunk.PatchOperand(exitJumpIdx, exitIdx);

            foreach (var jumpIdx in loopContext.PendingBreaks)
            {
                _bytecodeChunk.PatchOperand(jumpIdx, exitIdx);
            }
        }

        void CompileForStatement(ForStatementNode forNode)
        {
            // 1. Push iterable, convert to iterator. Iterator stays on the stack for the loop's lifetime.
            //    CPython's fold_iter compiles a set display of constants to a frozenset constant that
            //    the loop iterates directly, so its order is the constant's, not a freshly built set's.
            if (forNode.Iterable is SetNode setNode && TryGetConstantSet(setNode, out var setConstIdx))
            {
                _bytecodeChunk.Add(OperationCode.PushConstantValue, setNode.LineNumber, setConstIdx);
            }
            else
            {
                CompileTargetNode(forNode.Iterable);
            }

            _bytecodeChunk.Add(OperationCode.PushNewIteratorWithValue, forNode.LineNumber);

            // 2. Loop head: JumpOrForIteratorNext peeks the iterator; on success pushes the next value, on exhaustion pops + jumps.
            var loopStartIdx = _bytecodeChunk.InstructionCount;
            _bytecodeChunk.Add(OperationCode.JumpOrForIteratorNext, forNode.LineNumber);
            var exitJumpIdx = _bytecodeChunk.InstructionCount - 1;

            // 3. Bind the freshly pushed value to the loop variable.
            AddVariableAssign(forNode.Target.Name, forNode.Target.Resolution, forNode.Target.LineNumber);

            var loopContext = new LoopContext
            {
                LoopStartIdx = loopStartIdx,
                HasIteratorOnStack = true
            };

            _loopContextStack.Push(loopContext);
            CompileTargetNode(forNode.Block);
            _loopContextStack.Pop();

            // 4. The bottom of the body jumps back to JumpOrForIteratorNext. Iterator is still on the stack.
            _bytecodeChunk.Add(OperationCode.JumpToLoopStart, forNode.LineNumber, loopStartIdx);

            // 5. Natural exhaustion lands here (JumpOrForIteratorNext already popped the iterator before jumping).
            //    The optional else-block runs only on natural exhaustion; `break` skips it.
            _bytecodeChunk.PatchOperand(exitJumpIdx, _bytecodeChunk.InstructionCount);

            if (forNode.ElseBranch != null)
            {
                CompileTargetNode(forNode.ElseBranch);
            }

            // 6. `break` jumps land here, past the else-block.
            var exitIdx = _bytecodeChunk.InstructionCount;

            foreach (var jumpIdx in loopContext.PendingBreaks)
            {
                _bytecodeChunk.PatchOperand(jumpIdx, exitIdx);
            }
        }

        void CompileBreakStatement(BreakStatementNode breakStatementNode)
        {
            if (_loopContextStack.Count == 0)
            {
                throw SyntaxException.FromMessage("'break' outside loop", breakStatementNode.LineNumber);
            }

            var loopContext = _loopContextStack.Peek();

            // For-loops keep the iterator on the stack across iterations; `break` must discard it before jumping.
            if (loopContext.HasIteratorOnStack)
            {
                _bytecodeChunk.Add(OperationCode.Pop, breakStatementNode.LineNumber);
            }

            _bytecodeChunk.Add(OperationCode.JumpPastElseBranches, breakStatementNode.LineNumber);
            loopContext.PendingBreaks.Add(_bytecodeChunk.InstructionCount - 1);
        }

        void CompileContinueStatement(ContinueStatementNode continueStatementNode)
        {
            if (_loopContextStack.Count == 0)
            {
                throw SyntaxException.FromMessage(
                    "'continue' not properly in loop",
                    continueStatementNode.LineNumber);
            }

            var loopContext = _loopContextStack.Peek();
            _bytecodeChunk.Add(
                OperationCode.JumpToLoopStart,
                continueStatementNode.LineNumber,
                loopContext.LoopStartIdx);
        }

        #endregion

        #region Expression Methods

        void CompileCall(CallNode callNode)
        {
            CompileTargetNode(callNode.FunctionName);

            foreach (var arg in callNode.Args)
            {
                CompileTargetNode(arg);
            }

            _bytecodeChunk.Add(OperationCode.CallFunction, callNode.LineNumber, callNode.Args.Count);
        }

        void CompileVariableFactor(NameNode varFactorNode)
        {
            AddVariableRead(varFactorNode.Name, varFactorNode.Resolution, varFactorNode.LineNumber);
        }

        void CompileExpression(ExpressionNode expressionNode)
        {
            // `and`/`or` short-circuit, so they cannot use the eager postfix layout used by all other binary operators
            if (expressionNode.Operator == Operator.And || expressionNode.Operator == Operator.Or)
            {
                CompileShortCircuit(expressionNode);
                return;
            }

            // Compile operands first so they are pushed onto the runtime stack before the operation consumes them
            CompileTargetNode(expressionNode.Left);

            if (expressionNode.Right != null)
            {
                CompileTargetNode(expressionNode.Right);
            }

            var opCode = GetExpressionOpCode(expressionNode);
            _bytecodeChunk.Add(opCode, expressionNode.LineNumber);
        }

        void CompileShortCircuit(ExpressionNode expressionNode)
        {
            CompileTargetNode(expressionNode.Left);

            var jumpCode = expressionNode.Operator == Operator.And
                ? OperationCode.JumpIfFalseOrPop
                : OperationCode.JumpIfTrueOrPop;

            // Emit jump with placeholder operand; the real target is unknown until the right side is compiled
            _bytecodeChunk.Add(jumpCode, expressionNode.LineNumber);
            var patchIdx = _bytecodeChunk.InstructionCount - 1;

            CompileTargetNode(expressionNode.Right);

            // Land just past the right-hand bytecode
            _bytecodeChunk.PatchOperand(patchIdx, _bytecodeChunk.InstructionCount);
        }

        void CompileLiteral(LiteralNode literalNode)
        {
            var constValue = ConstantFolder.LiteralValue(literalNode);

            // If a constant of the same value already exists in the bytecodeChunk, the operand of the existing constant will be returned.
            // Otherwise, the new constant will be added to the bytecodeChunk and its new operand will be returned.
            var constIdx = _bytecodeChunk.RegisterConstant(constValue);
            _bytecodeChunk.Add(OperationCode.PushConstantValue, literalNode.LineNumber, constIdx);
        }

        void CompileFString(FStringNode node)
        {
            var firstPartIdx = _bytecodeChunk.RegisterConstant(new SourceValue(node.StringParts[0]));
            _bytecodeChunk.Add(OperationCode.PushConstantValue, node.LineNumber, firstPartIdx);

            for (var i = 0; i < node.ExpressionParts.Count; i++)
            {
                CompileTargetNode(node.ExpressionParts[i]);
                _bytecodeChunk.Add(OperationCode.CoerceToStr, node.LineNumber);
                _bytecodeChunk.Add(OperationCode.BinaryAdd, node.LineNumber);

                var tailPartIdx = _bytecodeChunk.RegisterConstant(new SourceValue(node.StringParts[i + 1]));
                _bytecodeChunk.Add(OperationCode.PushConstantValue, node.LineNumber, tailPartIdx);
                _bytecodeChunk.Add(OperationCode.BinaryAdd, node.LineNumber);
            }
        }

        void CompileListLiteral(ListNode node)
        {
            foreach (var element in node.Elements)
            {
                CompileTargetNode(element);
            }

            _bytecodeChunk.Add(OperationCode.PushNewSourceList, node.LineNumber, node.Elements.Count);
        }

        void CompileDictLiteral(DictionaryNode node)
        {
            for (var i = 0; i < node.Keys.Count; i++)
            {
                CompileTargetNode(node.Keys[i]);
                CompileTargetNode(node.Values[i]);
            }

            _bytecodeChunk.Add(OperationCode.PushNewSourceDictionary, node.LineNumber, node.Keys.Count);
        }

        void CompileSetLiteral(SetNode node)
        {
            // CPython compiles three or more constant elements to a frozenset constant merged into a new
            // set (BUILD_SET 0, LOAD_CONST, SET_UPDATE), which can lay the set out differently than adding
            // the elements one at a time (BUILD_SET n).
            if (node.Elements.Count > 2 && TryGetConstantSet(node, out var constIdx))
            {
                _bytecodeChunk.Add(OperationCode.PushNewSourceSetFromConstant, node.LineNumber, constIdx);
                return;
            }

            foreach (var element in node.Elements)
            {
                CompileTargetNode(element);
            }

            _bytecodeChunk.Add(OperationCode.PushNewSourceSet, node.LineNumber, node.Elements.Count);
        }

        bool TryGetConstantSet(SetNode node, out int constIdx)
        {
            var values = new List<SourceValue>(node.Elements.Count);

            foreach (var element in node.Elements)
            {
                if (!ConstantFolder.TryFold(element, out var value))
                {
                    constIdx = -1;
                    return false;
                }

                values.Add(value);
            }

            constIdx = _bytecodeChunk.RegisterConstantByReference(new SourceValue(_constantSets.GetOrBuild(values)));
            return true;
        }

        void CompileSubscript(SubscriptNode node)
        {
            CompileTargetNode(node.Target);

            if (node.Index is SubscriptSliceNode sliceNode)
            {
                CompileSliceArgument(sliceNode.Start, sliceNode.LineNumber);
                CompileSliceArgument(sliceNode.Stop, sliceNode.LineNumber);
                CompileSliceArgument(sliceNode.Step, sliceNode.LineNumber);
                _bytecodeChunk.Add(OperationCode.PushSubscriptSliceValue, node.LineNumber);
            }
            else
            {
                CompileTargetNode(node.Index);
                _bytecodeChunk.Add(OperationCode.PushSubscriptValue, node.LineNumber);
            }
        }

        void CompileSliceArgument(Node argOrNull, int sliceLineNum)
        {
            if (argOrNull == null)
            {
                var noneIdx = _bytecodeChunk.RegisterConstant(SourceValue.None);
                _bytecodeChunk.Add(OperationCode.PushConstantValue, sliceLineNum, noneIdx);
            }
            else
            {
                CompileTargetNode(argOrNull);
            }
        }

        void CompileAttributeAccess(AttributeAccessNode node)
        {
            CompileTargetNode(node.Target);

            var varNameIdx = _bytecodeChunk.RegisterVariableName(node.Name);
            _bytecodeChunk.Add(OperationCode.PushAttributeValue, node.LineNumber, varNameIdx);
        }

        void CompileSubscriptAssign(SubscriptAssignNode node)
        {
            if (node.Index is SubscriptSliceNode)
            {
                throw SyntaxException.FromMessage(SliceAssignmentError, node.LineNumber);
            }

            CompileTargetNode(node.Target);
            CompileTargetNode(node.Index);
            CompileTargetNode(node.Expression);

            _bytecodeChunk.Add(OperationCode.AssignSubscript, node.LineNumber);
        }

        void CompileAttributeAssign(AttributeAssignNode node)
        {
            CompileTargetNode(node.Target);
            CompileTargetNode(node.Expression);

            var varNameIdx = _bytecodeChunk.RegisterVariableName(node.AttributeName);
            _bytecodeChunk.Add(OperationCode.AssignAttribute, node.LineNumber, varNameIdx);
        }

        // The object and index of a target are evaluated once and duplicated, so that
        // `a[f()] += 1` calls f once. The target is read before the right side is evaluated.
        void CompileAugmentedAssign(AugmentedAssignNode node)
        {
            var line = node.LineNumber;

            switch (node.Target)
            {
                case NameNode nameNode:
                    AddVariableRead(nameNode.Name, nameNode.Resolution, line);
                    AddInPlaceOperation(node);
                    AddVariableAssign(nameNode.Name, nameNode.Resolution, line);
                    break;

                case AttributeAccessNode attributeNode:
                    CompileTargetNode(attributeNode.Target);
                    var nameIdx = _bytecodeChunk.RegisterVariableName(attributeNode.Name);

                    _bytecodeChunk.Add(OperationCode.Duplicate, line, 1);
                    _bytecodeChunk.Add(OperationCode.PushAttributeValue, line, nameIdx);
                    AddInPlaceOperation(node);
                    _bytecodeChunk.Add(OperationCode.AssignAttribute, line, nameIdx);
                    break;

                case SubscriptNode subscriptNode:
                    if (subscriptNode.Index is SubscriptSliceNode)
                    {
                        throw SyntaxException.FromMessage(SliceAssignmentError, line);
                    }

                    CompileTargetNode(subscriptNode.Target);
                    CompileTargetNode(subscriptNode.Index);

                    _bytecodeChunk.Add(OperationCode.Duplicate, line, 2);
                    _bytecodeChunk.Add(OperationCode.PushSubscriptValue, line);
                    AddInPlaceOperation(node);
                    _bytecodeChunk.Add(OperationCode.AssignSubscript, line);
                    break;

                default:
                    throw new UnreachableException(nameof(CompileAugmentedAssign));
            }
        }

        void AddInPlaceOperation(AugmentedAssignNode node)
        {
            CompileTargetNode(node.Expression);

            switch (node.Operator)
            {
                case Operator.Add:
                    _bytecodeChunk.Add(OperationCode.InPlaceAdd, node.LineNumber);
                    break;
                case Operator.Subtract:
                    _bytecodeChunk.Add(OperationCode.InPlaceSubtract, node.LineNumber);
                    break;
                default:
                    _bytecodeChunk.Add(OperationCode.InPlaceOperation, node.LineNumber, (int)node.Operator);
                    break;
            }
        }

        #endregion

        #region Helper Methods

        static LocalSlotTable CreateLocalSlots(Node root)
        {
            // A module's variables are kept by name, because the host reads and sets them by name.
            return root is FunctionNode funcNode && funcNode.LocalNames.Count <= LocalSlotTable.MaxSlots
                ? new LocalSlotTable(funcNode.LocalNames)
                : null;
        }

        // The locals that a function declared in this code can read: this function's, and those of the
        // functions around it. Null for a module, whose names are looked up at run time. A class body
        // adds nothing: its names are attributes, which no function sees as variables.
        HashSet<string> CollectEnclosingLocals()
        {
            if (IsClassCode)
            {
                return _enclosingLocals;
            }

            if (!(_root is FunctionNode funcNode))
            {
                return null;
            }

            var names = new HashSet<string>(funcNode.LocalNames);

            if (_enclosingLocals != null)
            {
                names.UnionWith(_enclosingLocals);
            }

            return names;
        }

        // Emits the instruction that pops a value into the variable called `name`.
        void AddVariableAssign(string name, ScopeType resolution, int line)
        {
            if (TryGetLocalSlot(name, resolution, out var slot))
            {
                _bytecodeChunk.Add(OperationCode.AssignLocalSlot, line, slot);
                return;
            }

            // If the name is already registered in the chunk its existing index is returned.
            var nameIdx = _bytecodeChunk.RegisterVariableName(name);
            _bytecodeChunk.Add(GetScopeAssignOpCode(resolution), line, nameIdx);
        }

        // Emits the instruction that pushes the value of the variable called `name`.
        void AddVariableRead(string name, ScopeType resolution, int line)
        {
            if (IsClassCode && resolution == ScopeType.Local && !IsFreeInClassBody(name))
            {
                AddNameOperation(OperationCode.PushClassBodyValue, line, name);
                return;
            }

            if (TryGetLocalSlot(name, resolution, out var slot))
            {
                _bytecodeChunk.Add(OperationCode.PushLocalSlotValue, line, slot);
                return;
            }

            if (resolution == ScopeType.Local && _unslottedLocals != null && _unslottedLocals.Contains(name))
            {
                _bytecodeChunk.Add(
                    OperationCode.PushLocalValue,
                    line,
                    _bytecodeChunk.RegisterVariableName(name));

                return;
            }

            if (resolution == ScopeType.Local && _enclosingLocals != null && _enclosingLocals.Contains(name))
            {
                resolution = ScopeType.NonLocal;
            }

            // Most likely the built-in, so the instruction carries its index. A variable of that name
            // still comes first, and so does the scope's choice to go without built-ins: both are only
            // known at run time.
            if (IsReadFromEveryScope(resolution) && BuiltInFunctions.TryGetIndex(name, out var builtInIdx))
            {
                _bytecodeChunk.Add(OperationCode.PushBuiltInOrVariable, line, builtInIdx);
                return;
            }

            // Registered here too, in case the variable is declared in an enclosing scope.
            var nameIdx = _bytecodeChunk.RegisterVariableName(name);
            _bytecodeChunk.Add(GetScopeReadOpCode(resolution), line, nameIdx);
        }

        // (CPython: LOAD_CLASSDEREF) True for a name that a class body reads from a function around the
        // class. A name the body assigns anywhere is never one of them: it is read from the body,
        // then the module, then the built-ins.
        bool IsFreeInClassBody(string name)
        {
            return !_classLocals.Contains(name) && _enclosingLocals != null && _enclosingLocals.Contains(name);
        }

        // False for a name declared `global` or `nonlocal` in a function, which skips scopes. A module
        // only has the one scope, where every name is global.
        bool IsReadFromEveryScope(ScopeType resolution)
        {
            return resolution == ScopeType.Local || (IsModuleCode && resolution == ScopeType.Global);
        }

        // ScopeType.Local only means the name isn't declared global or nonlocal, so whether it is one
        // of the function's own locals is looked up. It is looked up by name, and not stamped on the
        // node, because semantic analysis doesn't visit the names inside an f-string.
        bool TryGetLocalSlot(string name, ScopeType resolution, out int slot)
        {
            slot = -1;
            return resolution == ScopeType.Local && _localSlots != null && _localSlots.TryGetSlot(name, out slot);
        }

        // A module's own names are its globals, and its code runs in the scope that holds them. So it
        // uses that scope directly, and only `global` in a function pays to find the module scope.
        // Without this, top-level loops were 5 to 9% slower on WebAssembly.
        bool IsModuleCode => _root is ModuleNode;

        // A class body keeps its variables by name too, in a scope that lasts until the class is made.
        // What it declares `global` is the module's, as in a function.
        bool IsClassCode => _root is ClassNode;

        OperationCode GetScopeAssignOpCode(ScopeType resolution)
        {
            switch (resolution)
            {
                case ScopeType.Global:
                    return IsModuleCode ? OperationCode.AssignLocal : OperationCode.AssignGlobal;
                case ScopeType.NonLocal:
                    return OperationCode.AssignNonLocal;
                default:
                    return OperationCode.AssignLocal;
            }

        }

        OperationCode GetScopeReadOpCode(ScopeType resolution)
        {
            switch (resolution)
            {
                case ScopeType.Global:
                    return IsModuleCode ? OperationCode.PushModuleValue : OperationCode.PushGlobalValue;
                case ScopeType.NonLocal:
                    return OperationCode.PushNonLocalValue;
                default:
                    return OperationCode.PushVariableValue;
            }

        }

        static OperationCode GetExpressionOpCode(ExpressionNode expressionNode)
        {
            switch (expressionNode.Operator)
            {
                case Operator.Add:
                    return OperationCode.BinaryAdd;

                case Operator.Subtract:
                    return OperationCode.BinarySubtract;

                case Operator.Multiply:
                    return OperationCode.BinaryMultiply;

                case Operator.Divide:
                    return OperationCode.BinaryDivide;

                case Operator.Modulus:
                    return OperationCode.BinaryModulus;

                case Operator.Exponentiate:
                    return OperationCode.BinaryPow;

                case Operator.FloorDivide:
                    return OperationCode.BinaryFloor;

                case Operator.Negate:
                    return OperationCode.UnaryNegate;

                case Operator.Equal:
                    return OperationCode.BinaryEqual;

                case Operator.NotEqual:
                    return OperationCode.BinaryNotEqual;

                case Operator.Less:
                    return OperationCode.BinaryLess;

                case Operator.Greater:
                    return OperationCode.BinaryGreater;

                case Operator.LessEqual:
                    return OperationCode.BinaryLessEqual;

                case Operator.GreaterEqual:
                    return OperationCode.BinaryGreaterEqual;

                case Operator.Not:
                    return OperationCode.UnaryNot;

                case Operator.BinaryOr:
                    return OperationCode.BinaryOr;

                case Operator.BinaryAnd:
                    return OperationCode.BinaryAnd;

                case Operator.BinaryXor:
                    return OperationCode.BinaryXor;

                case Operator.In:
                    return OperationCode.BinaryIn;

                case Operator.NotIn:
                    return OperationCode.BinaryNotIn;

                case Operator.Is:
                    return OperationCode.BinaryIs;

                case Operator.IsNot:
                    return OperationCode.BinaryIsNot;

                case Operator.And:
                case Operator.Or:
                case Operator.ToStr:
                default:
                    throw new NotImplementedException(nameof(expressionNode.Operator));
            }
        }

        #endregion
    }
}
