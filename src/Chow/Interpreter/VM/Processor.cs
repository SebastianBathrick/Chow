using System;
using System.Runtime.CompilerServices;
using Chow.Bytecode;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.Interpreter.VM
{
    sealed class Processor
    {
        const bool GoToNextInstruction = true;
        const bool StayAtInstruction = false;

        const string NoInitializerArityErrorFormat = "{0}() takes no arguments";
        const string InitializerReturnErrorFormat = "__init__() should return None, not '{0}'";

        readonly CallStack _callStack;
        readonly ValueStack _valStack;
        SourceValue _exprStmntVal = SourceValue.None;

        // Null until an import statement runs.
        ModuleImporter _moduleImporter;

        // BytecodeChunk is null when the client is exclusively calling a closure
        public Processor(Scope globalScope = null, BytecodeChunk bytecodeChunk = null)
        {
            _callStack = new CallStack(bytecodeChunk ?? BytecodeChunk.Empty, globalScope);
            _valStack = new ValueStack();
        }

        public SourceValue Execute()
        {
            try
            {
                ExecuteInstructions();

                // Running out of instructions ends either the run or the code of an imported module.
                // After a module, the import instruction that started it is executed again.
                while (_moduleImporter != null && _moduleImporter.TryFinishImport(ref _exprStmntVal))
                {
                    ExecuteInstructions();
                }
            }
            // Errors raised away from the VM (evaluators, built-ins, source objects) don't know which
            // line they came from. The instruction that raised them is still current, and since Chow
            // calls run as frames on this Processor, it belongs to the innermost call.
            catch (RuntimeException ex) when (!ex.IsLocated && _callStack.IsInstructionToExecute)
            {
                ex.LineNumber = ex.LineNumber ?? _callStack.CurrentLineNum;
                ex.ModuleName = _callStack.GlobalScope?.ModuleState?.FullName;
                ex.IsLocated = true;
                throw;
            }
            finally
            {
                _moduleImporter?.UndoUnfinishedImports();
            }

            return _exprStmntVal;
        }

        // The loop and the opcode switch share one method on purpose. The switch needs a frame of
        // SourceValue temporaries that is zeroed whenever its method is entered, which is a cost per
        // run here and was a cost per instruction while the switch had a method to itself.
        void ExecuteInstructions()
        {
            while (_callStack.IsInstructionToExecute)
            {
                // Read the instruction once; the property chain (CallStack -> frame -> instruction array)
                // is hot enough that re-deriving it per Operand access shows up in dispatch cost.
                var instr = _callStack.CurrentInstr;
                var advance = GoToNextInstruction;

                switch (instr.Code)
                {
                    case OperationCode.Pop:
                        _valStack.Pop();
                        break;
                    case OperationCode.PushConstantValue:
                        _valStack.Push(_callStack.CurrentBytecodeChunk.ReadConstant(instr.Operand));
                        break;

                    // -- Binary Operations------------------------------------------------------------
                    case OperationCode.BinaryAdd:
                        _valStack.Push(SourceValue.Add(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinarySubtract:
                        _valStack.Push(SourceValue.Subtract(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryMultiply:
                        _valStack.Push(SourceValue.Multiply(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryDivide:
                        _valStack.Push(SourceValue.Divide(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryModulus:
                        _valStack.Push(SourceValue.Mod(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryPow:
                        _valStack.Push(SourceValue.Pow(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryFloor:
                        _valStack.Push(SourceValue.Floor(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryEqual:
                        _valStack.Push(SourceValue.IsEqual(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryNotEqual:
                        _valStack.Push(SourceValue.IsNotEqual(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryLess:
                        _valStack.Push(SourceValue.IsLess(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryGreater:
                        _valStack.Push(SourceValue.IsGreater(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryLessEqual:
                        _valStack.Push(SourceValue.IsLessOrEqual(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryGreaterEqual:
                        _valStack.Push(SourceValue.IsGreaterOrEqual(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryOr:
                    case OperationCode.BinaryAnd:
                    case OperationCode.BinaryXor:
                        ExecuteBitwise(instr.Code);
                        break;
                    case OperationCode.BinaryIn:
                        // TODO: Add 'in' to the LogicEvaluator
                        EvaluateIn(negate: false);
                        break;
                    case OperationCode.BinaryNotIn:
                        // TODO: Add 'not in' to the LogicEvaluator
                        EvaluateIn(negate: true);
                        break;
                    case OperationCode.BinaryIs:
                        _valStack.Push(SourceValue.IsIdentical(_valStack.Pop(), _valStack.Pop()));
                        break;
                    case OperationCode.BinaryIsNot:
                        _valStack.Push(SourceValue.IsNotIdentical(_valStack.Pop(), _valStack.Pop()));
                        break;

                    // -- Unary Operations-------------------------------------------------------------
                    case OperationCode.UnaryNot:
                        _valStack.Push(SourceValue.Not(_valStack.Pop()));
                        break;
                    case OperationCode.UnaryNegate:
                        _valStack.Push(SourceValue.Negate(_valStack.Pop()));
                        break;

                    // -- Control Structure Operations ------------------------------------------------
                    case OperationCode.JumpIfFalseOrPop:
                        advance = ExecuteJumpIfFalseOrPop(instr.Operand);
                        break;
                    case OperationCode.JumpIfTrueOrPop:
                        advance = ExecuteJumpIfTrueOrPop(instr.Operand);
                        break;
                    case OperationCode.JumpIfFalse:
                        advance = ExecuteJumpIfFalse(instr.Operand);
                        break;
                    case OperationCode.JumpPastElseBranches:
                    case OperationCode.JumpToLoopStart:
                        advance = ExecuteJump(instr.Operand);
                        break;

                    // -- Variable Operations ---------------------------------------------------------
                    case OperationCode.AssignLocalSlot:
                        ExecuteAssignLocalSlot(instr.Operand);
                        break;
                    case OperationCode.PushLocalSlotValue:
                        ExecutePushLocalSlotValue(instr.Operand);
                        break;
                    case OperationCode.PushLocalValue:
                        ExecutePushLocalValue(instr.Operand);
                        break;
                    case OperationCode.AssignLocal:
                        ExecuteAssignVariable(instr.Operand);
                        break;
                    case OperationCode.PushVariableValue:
                        ExecutePushVariableValue(instr.Operand);
                        break;
                    case OperationCode.AssignGlobal:
                        ExecuteAssignGlobal(instr.Operand);
                        break;
                    case OperationCode.PushModuleValue:
                        ExecutePushModuleValue(instr.Operand);
                        break;
                    case OperationCode.PushBuiltInOrVariable:
                        ExecutePushBuiltInOrVariable(instr.Operand);
                        break;
                    case OperationCode.PushGlobalValue:
                        ExecutePushGlobalValue(instr.Operand);
                        break;
                    case OperationCode.AssignNonLocal:
                        ExecuteAssignNonLocal(instr.Operand);
                        break;
                    case OperationCode.PushNonLocalValue:
                        ExecutePushNonLocalValue(instr.Operand);
                        break;

                    // -- Attribute Operations --------------------------------------------------------
                    case OperationCode.AssignAttribute:
                        ExecuteAssignAttribute(instr.Operand);
                        break;
                    case OperationCode.PushAttributeValue:
                        ExecutePushAttribute(instr.Operand);
                        break;

                    // -- Collection Operations -------------------------------------------------------
                    case OperationCode.PushNewSourceList:
                        ExecutePushNewSourceList(instr.Operand);
                        break;
                    case OperationCode.PushNewSourceDictionary:
                        ExecutePushNewSourceDict(instr.Operand);
                        break;
                    case OperationCode.PushNewSourceSet:
                        ExecutePushNewSourceSet(instr.Operand);
                        break;
                    case OperationCode.PushNewSourceSetFromConstant:
                        ExecutePushNewSourceSetFromConstant(instr.Operand);
                        break;

                    // -- Iterator Operations ---------------------------------------------------------
                    case OperationCode.PushNewIteratorWithValue:
                        ExecutePushNewIterator();
                        break;
                    case OperationCode.JumpOrForIteratorNext:
                        advance = ExecuteJumpOrIterateFor(instr.Operand);
                        break;

                    // -- Subscript Operations ---------------------------------------------------------
                    case OperationCode.AssignSubscript:
                        ExecuteAssignSubscript();
                        break;
                    case OperationCode.PushSubscriptValue:
                        ExecutePushSubscriptValue();
                        break;
                    case OperationCode.PushSubscriptSliceValue:
                        ExecutePushSubscriptSliceValue();
                        break;

                    // -- Function Call Operations ----------------------------------------------------
                    case OperationCode.CallFunction:
                        // If false, the bytecodeChunk will have switched to the called closure's
                        advance = ExecuteCallFunction(instr.Operand);
                        break;
                    case OperationCode.PushReturnValue:
                        ExecuteReturn();
                        advance = StayAtInstruction;
                        break;
                    case OperationCode.PushNewSourceFunction:
                        ExecutePushNewSourceFunction(instr.Operand);
                        break;

                    // A class body runs as a frame of its own. BeginClass enters it and BuildClass,
                    // its last instruction, leaves it, so neither moves on to a next instruction.
                    case OperationCode.BeginClass:
                        ExecuteBeginClass(instr.Operand);
                        advance = StayAtInstruction;
                        break;
                    case OperationCode.BuildClass:
                        ExecuteBuildClass();
                        advance = StayAtInstruction;
                        break;
                    case OperationCode.PushClassBodyValue:
                        ExecutePushClassBodyValue(instr.Operand);
                        break;

                    // -- Import Operations -----------------------------------------------------------
                    // If false, the code of a module was started, and the instruction runs again after it.
                    case OperationCode.ImportModule:
                        advance = ExecuteImportModule(instr.Operand);
                        break;
                    case OperationCode.ImportSubmodule:
                        advance = ExecuteImportSubmodule(instr.Operand);
                        break;
                    case OperationCode.ImportFrom:
                        ExecuteImportFrom(instr.Operand);
                        break;

                    // -- Expression Evaluation Operations --------------------------------------------
                    // In the loop like the plain operators, since loops count with these two.
                    case OperationCode.InPlaceAdd:
                        _valStack.Push(SourceValue.Add(_valStack.Pop(), _valStack.Pop(), isInPlace: true));
                        break;
                    case OperationCode.InPlaceSubtract:
                        _valStack.Push(SourceValue.Subtract(_valStack.Pop(), _valStack.Pop(), isInPlace: true));
                        break;
                    case OperationCode.InPlaceOperation:
                        ExecuteInPlaceOperation((Operator)instr.Operand);
                        break;
                    case OperationCode.Duplicate:
                        ExecuteDuplicate(instr.Operand);
                        break;
                    case OperationCode.CoerceToStr:
                        _valStack.Push(new SourceValue(_valStack.Pop().ToString()));
                        break;
                    case OperationCode.PopExpressionStatementResult:
                        _exprStmntVal = _valStack.Count != 0 ? _valStack.Pop() : SourceValue.None;
                        break;
                    default:
                        throw new NotImplementedException($"Execution of {instr.Code} is not implemented.");
                }

                if (advance)
                {
                    _callStack.MoveToNextInstruction();
                }
            }
        }

        /// <summary>
        /// Calls <paramref name="callee"/> and runs it to completion, as though a
        /// <c>CallFunction</c> instruction had been reached. Lets the host invoke a Chow callable
        /// without a surrounding bytecode chunk to sit inside.
        /// </summary>
        /// <param name="callee">
        /// The value to call: a Chow closure, a bound method, a class, or a host delegate. Whether
        /// it is callable at all is decided by the same logic that runs a call in compiled code, so
        /// a non-callable raises the language's own error.
        /// </param>
        /// <param name="args">
        /// The arguments to pass to the call. If there aren't any, this parameter can be null.
        /// </param>
        /// <returns>The result of the call, which is None when the callee returns nothing.</returns>
        public SourceValue CallValue(SourceValue callee, SourceValue[] args)
        {
            var argCount = args?.Length ?? 0;

            _valStack.Push(callee);

            for (var i = 0; i < argCount; i++)
            {
                _valStack.Push(args[i]);
            }

            // A closure switches to its own frame rather than producing a value inline, so it has to
            // be run to its return before the result is on the stack.
            if (ExecuteCallFunction(argCount) == StayAtInstruction)
            {
                Execute();
            }

            // Every call path leaves exactly one value behind, so this always has one to take.
            return _valStack.Pop();
        }

        #region Binary Operations

        // Kept out of ExecuteInstructions' switch: written inline there, these three cases slowed every
        // instruction by about 10% in a Release build. That was measured while the switch's method was
        // entered once per instruction, and has not been measured again since the loop moved into it.
        void ExecuteBitwise(OperationCode code)
        {
            var r = _valStack.Pop();
            var l = _valStack.Pop();

            switch (code)
            {
                case OperationCode.BinaryOr:
                    _valStack.Push(SourceValue.BitwiseOr(r, l));
                    break;
                case OperationCode.BinaryAnd:
                    _valStack.Push(SourceValue.BitwiseAnd(r, l));
                    break;
                default:
                    _valStack.Push(SourceValue.BitwiseXor(r, l));
                    break;
            }
        }

        // The operator of an augmented assignment other than `+=` and `-=`, such as `*=`.
        void ExecuteInPlaceOperation(Operator op)
        {
            var r = _valStack.Pop();
            var l = _valStack.Pop();

            _valStack.Push(InPlaceEvaluator.Evaluate(op, ref r, ref l));
        }

        // Pushes the top one or two values again, in the same order.
        void ExecuteDuplicate(int count)
        {
            if (count == 1)
            {
                _valStack.Push(_valStack.Peek());
                return;
            }

            var top = _valStack.Pop();
            var below = _valStack.Peek();

            _valStack.Push(top);
            _valStack.Push(below);
            _valStack.Push(top);
        }

        void EvaluateIn(bool negate)
        {
            var container = _valStack.Pop();
            var needle = _valStack.Pop();
            bool found;

            switch (container.DataType)
            {
                case DataType.Dict:
                case DataType.List:
                case DataType.DictKeys:
                case DataType.DictValues:
                case DataType.Iterator:
                case DataType.Set:
                case DataType.FrozenSet:
                    found = container.ToISourceObject().Contains(needle);
                    break;
                default:
                    throw new DataTypeException(
                        $"argument of type '{DataTypeNames.GetTypeName(container)}' is not iterable");
            }

            _valStack.Push(new SourceValue(negate ? !found : found));
        }

        #endregion

        #region Control Structure Operations

        bool ExecuteJumpIfFalseOrPop(int jumpTarget)
        {
            var operand = _valStack.Peek();

            // TODO: Move this to SourceValue
            if (LogicEvaluator.ShouldShortCircuitAnd(ref operand))
            {
                // Leave the falsy value on the stack as the result of the short-circuited `and`
                _callStack.JumpToInstr(jumpTarget);
                return StayAtInstruction;
            }

            _valStack.Pop();
            return GoToNextInstruction;
        }

        bool ExecuteJumpIfTrueOrPop(int jumpTarget)
        {
            var operand = _valStack.Peek();

            if (LogicEvaluator.ShouldShortCircuitOr(ref operand))
            {
                // Leave the truthy value on the stack as the result of the short-circuited `or`
                _callStack.JumpToInstr(jumpTarget);
                return StayAtInstruction;
            }

            _valStack.Pop();
            return GoToNextInstruction;
        }

        bool ExecuteJumpIfFalse(int jumpTarget)
        {
            // Always pops; jumps past the branch body when the condition is false
            var operand = _valStack.Pop();

            if (!LogicEvaluator.ShouldShortCircuitAnd(ref operand))
            {
                return GoToNextInstruction;
            }

            _callStack.JumpToInstr(jumpTarget);
            return StayAtInstruction;

        }

        // Unconditional jump: set the instruction pointer and remain there (don't advance).
        bool ExecuteJump(int jumpTarget)
        {
            _callStack.JumpToInstr(jumpTarget);
            return StayAtInstruction;
        }

        #endregion

        #region Variable Operations

        void ExecuteAssignLocalSlot(int slot)
        {
            var assignVal = _valStack.Pop();

            _callStack.CurrentScope.AssignSlotValue(slot, ref assignVal);
        }

        // Out of line, which it always was before it became small enough for a runtime to inline: the
        // instruction loop is one large method, and is slower with more in it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void ExecutePushLocalSlotValue(int slot)
        {
            var scope = _callStack.CurrentScope;

            if (scope.IsSlotAssigned(slot))
            {
                _valStack.Push(scope.GetSlotValue(slot));
                return;
            }

            ThrowUnboundLocal(_callStack.CurrentBytecodeChunk.LocalSlots.GetName(slot));
        }

        // A local of a function that has too many of them for slots.
        void ExecutePushLocalValue(int operand)
        {
            var varName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (!_callStack.CurrentScope.TryGetVariableValue(varName, out var varValue))
            {
                ThrowUnboundLocal(varName);
            }

            _valStack.Push(varValue);
        }

        // Read before it was assigned. A variable of the same name outside the function doesn't count.
        void ThrowUnboundLocal(string name)
        {
            throw new UnboundLocalException(name, _callStack.CurrentLineNum);
        }

        void ExecuteAssignVariable(int operand)
        {
            // Operand -> name via BytecodeChunk; CallStack routes the assign to the current frame's scope.
            var name = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            var assignVal = _valStack.Pop();

            _callStack.AssignVariableValue(name, ref assignVal);
        }

        void ExecutePushVariableValue(int operand)
        {
            // Operand -> name via BytecodeChunk. A name that no scope has bound is a built-in, or else
            // undefined.
            var varName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (!_callStack.TryGetVariableValue(varName, out var varValue))
            {
                varValue = _callStack.GetBuiltIn(varName);
            }

            _valStack.Push(varValue);
        }

        void ExecuteAssignGlobal(int operand)
        {
            var name = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            var assignVal = _valStack.Pop();

            _callStack.AssignToGlobal(name, ref assignVal);
        }

        void ExecutePushModuleValue(int operand)
        {
            var varName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (!_callStack.TryGetModuleValue(varName, out var varValue))
            {
                varValue = _callStack.GetBuiltIn(varName);
            }

            _valStack.Push(varValue);
        }

        void ExecutePushBuiltInOrVariable(int builtInIdx)
        {
            _callStack.GetBuiltInOrVariable(builtInIdx, out var value);
            _valStack.Push(value);
        }

        // (CPython: LOAD_NAME) A name in a class body is the body's own if it has been assigned
        // there, or else the module's, or else a built-in. The functions around the class aren't
        // looked in.
        void ExecutePushClassBodyValue(int operand)
        {
            var varName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (!_callStack.TryGetModuleValue(varName, out var varValue)
                && !_callStack.TryGetGlobal(varName, out varValue))
            {
                varValue = _callStack.GetBuiltIn(varName);
            }

            _valStack.Push(varValue);
        }

        void ExecutePushGlobalValue(int operand)
        {
            var varName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (!_callStack.TryGetGlobal(varName, out var varValue))
            {
                varValue = _callStack.GetBuiltIn(varName);
            }

            _valStack.Push(varValue);
        }

        void ExecuteAssignNonLocal(int operand)
        {
            var name = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            var assignVal = _valStack.Pop();

            _callStack.AssignToNonlocal(name, ref assignVal);
        }

        void ExecutePushNonLocalValue(int operand)
        {
            // Semantic analysis guarantees an enclosing function binding exists; the CallStack
            // helper throws KeyNotFoundException if that invariant is violated.
            var varName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            _valStack.Push(_callStack.GetNonlocal(varName));
        }

        #endregion

        #region Attribute Operations

        void ExecuteAssignAttribute(int operand)
        {
            var attrName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            var value = _valStack.Pop();
            var target = _valStack.Pop();

            // User-defined classes, their instances and modules are the only types with a writable
            // attribute table; everything else rejects assignment, as it does in Python. A built-in
            // type rejects it itself.
            switch (target.DataType)
            {
                case DataType.Instance:
                case DataType.Class:
                case DataType.Scope:
                    target.ToISourceObject().SetAttribute(attrName, value);
                    break;
                default:
                    throw CreateAttributeAssignmentError(target, attrName, value);
            }
        }

        // Kept out of ExecuteAssignAttribute, which runs for every assignment to a field. With these
        // cases written there its two values stopped living in registers, and programs that use
        // objects ran 3 to 4% slower on .NET 10 (measured 2026-12-28).
        [MethodImpl(MethodImplOptions.NoInlining)]
        RuntimeException CreateAttributeAssignmentError(SourceValue target, string attrName, SourceValue value)
        {
            // Only an instance of a class that a script made can be given another class.
            if (attrName == TypeObjects.ClassAttribute)
            {
                return TypeObjects.CreateClassAssignmentError(value);
            }

            return new AttributeException(
                DataTypeNames.GetTypeName(target),
                attrName,
                _callStack.CurrentLineNum);
        }

        // (CPython: object.__class__) Every value has a __class__, whatever other attributes its type
        // has. For a type with none of its own this is the only attribute there is: a built-in
        // function or method has none yet. Kept out of ExecutePushAttribute for the reason given
        // above.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void PushOtherAttribute(SourceValue target, string attrName)
        {
            if (attrName != TypeObjects.ClassAttribute)
            {
                throw new AttributeException(
                    DataTypeNames.GetTypeName(target),
                    attrName,
                    _callStack.CurrentLineNum);
            }

            _valStack.Push(TypeObjects.Of(target));
        }

        // The error names a user-defined class and calls a built-in type 'type'. CPython names
        // both, as in "type object 'int' has no attribute 'x'".
        [MethodImpl(MethodImplOptions.NoInlining)]
        AttributeException CreateTypeAttributeError(SourceType type, string attrName)
        {
            return new AttributeException(
                type is SourceClass ? type.Name : type.TypeName,
                attrName,
                _callStack.CurrentLineNum);
        }

        void ExecutePushAttribute(int operand)
        {
            var attrName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            var target = _valStack.Pop();

            switch (target.DataType)
            {
                case DataType.Instance:
                {
                    // Pre-checked rather than letting the object throw, so the error carries the
                    // line number the access occurred on.
                    var instance = (SourceClassInstance)target.ToISourceObject();

                    if (!instance.TryGetAttribute(attrName, out var attrValue))
                    {
                        throw new AttributeException(
                            instance.TypeName,
                            attrName,
                            _callStack.CurrentLineNum);
                    }

                    _valStack.Push(attrValue);
                    break;
                }
                case DataType.Class:
                {
                    // A user-defined class or a built-in type.
                    var type = (SourceType)target.ToObjectReference();

                    if (!type.TryGetAttribute(attrName, out var attrValue))
                    {
                        throw CreateTypeAttributeError(type, attrName);
                    }

                    _valStack.Push(attrValue);
                    break;
                }
                case DataType.List:
                case DataType.Dict:
                case DataType.DictKeys:
                case DataType.Set:
                case DataType.FrozenSet:
                {
                    // The only attributes these types have are their built-in methods. The type's
                    // method table decides which names exist, so a frozenset has no add.
                    if (!target.ToISourceObject().TryGetMethod(attrName, out var method))
                    {
                        PushOtherAttribute(target, attrName);
                        break;
                    }

                    _valStack.Push(method);
                    break;
                }
                case DataType.Scope:
                    _valStack.Push(target.ToISourceObject().GetAttribute(attrName));
                    break;
                default:
                    PushOtherAttribute(target, attrName);
                    break;
            }
        }

        #endregion

        #region Collection Operations

        void ExecutePushNewSourceList(int elementCount)
        {
            // Pop N values; reverse so source order is preserved.
            var reversed = new SourceValue[elementCount];

            for (var i = elementCount - 1; i >= 0; i--)
            {
                reversed[i] = _valStack.Pop();
            }

            var list = SourceObjectFactory.CreateNewObject(DataType.List);

            for (var i = 0; i < elementCount; i++)
            {
                list.AppendItem(reversed[i]);
            }

            _valStack.Push(new SourceValue(list));
        }

        void ExecutePushNewSourceDict(int pairCount)
        {
            // Pop 2N values (value, key, value, key, ...); rebuild source order before insertion.
            var keys = new SourceValue[pairCount];
            var values = new SourceValue[pairCount];

            for (var i = pairCount - 1; i >= 0; i--)
            {
                values[i] = _valStack.Pop();
                keys[i] = _valStack.Pop();
            }

            // Built the way CPython compiles a literal, so the entry layout matches CPython.
            _valStack.Push(new SourceValue(SourceDict.FromLiteral(keys, values)));
        }

        void ExecutePushNewSourceSet(int elementCount)
        {
            // Pop N values; reverse so they're added in source order, as CPython's BUILD_SET does.
            var elements = new SourceValue[elementCount];

            for (var i = elementCount - 1; i >= 0; i--)
            {
                elements[i] = _valStack.Pop();
            }

            var set = new SourceSet(isFrozen: false);

            foreach (var element in elements)
            {
                set.Add(element);
            }

            _valStack.Push(new SourceValue(set));
        }

        void ExecutePushNewSourceSetFromConstant(int constIdx)
        {
            // BUILD_SET 0 + SET_UPDATE: a new set merged from the frozenset constant. The constant is
            // shared by every run of the program, so it is only ever read.
            var constant = (SourceSet)_callStack.CurrentBytecodeChunk.ReadConstant(constIdx).ToObject();
            var set = new SourceSet(isFrozen: false);
            set.Merge(constant);
            _valStack.Push(new SourceValue(set));
        }

        #endregion

        #region Iterator Operations

        void ExecutePushNewIterator()
        {
            var source = _valStack.Pop();
            var iter = IteratorFactory.GetIterator(source);
            _valStack.Push(new SourceValue(iter));
        }

        bool ExecuteJumpOrIterateFor(int jumpTarget)
        {
            // PeekType the iterator (kept on stack for the whole loop); push next value or jump to
            // exhaust target.
            var iter = (SourceIterator)_valStack.Peek().ToObject();

            if (iter.TryMoveNext(out var current))
            {
                _valStack.Push(current);
                return GoToNextInstruction;
            }

            _valStack.Pop();
            _callStack.JumpToInstr(jumpTarget);
            return StayAtInstruction;
        }

        #endregion

        #region Subscript Operations

        // TODO: Migrate to SourceObject.SetItem
        void ExecuteAssignSubscript()
        {
            var value = _valStack.Pop();
            var index = _valStack.Pop();
            var target = _valStack.Pop();

            switch (target.DataType)
            {
                case DataType.Dict:
                    target.ToISourceObject().SetItem(index, value);
                    break;
                case DataType.List:
                    target.ToISourceObject().SetItem(index, value);
                    break;
                default:
                    throw new DataTypeException(
                        $"'{DataTypeNames.GetTypeName(target)}'"
                        + " object does not support item assignment");
            }
        }

        // TODO: Migrate to SourceObject.SetItem
        void ExecutePushSubscriptValue()
        {
            var index = _valStack.Pop();
            var target = _valStack.Pop();

            switch (target.DataType)
            {
                // TODO: BinaryAdd a branch here for strings.
                case DataType.Dict:
                    try
                    {
                        _valStack.Push(target.ToISourceObject().GetItem(index));
                    }
                    catch (SubscriptException ex)
                    {
                        throw new SubscriptException(ex.KeyRepr, _callStack.CurrentLineNum);
                    }

                    break;
                case DataType.List:
                    _valStack.Push(target.ToISourceObject().GetItem(index));
                    break;
                default:
                    throw new DataTypeException(
                        $"'{DataTypeNames.GetTypeName(target)}' object is not subscriptable");
            }
        }

        void ExecutePushSubscriptSliceValue()
        {
            var step = _valStack.Pop();
            var stop = _valStack.Pop();
            var start = _valStack.Pop();
            var target = _valStack.Pop();

            // FUTURE: strings add a parallel slice branch.
            if (target.DataType != DataType.List)
            {
                throw new DataTypeException(
                    $"'{DataTypeNames.GetTypeName(target)}' object is not subscriptable");
            }

            var slice = new SourceValue(new SourceSlice(start, stop, step));
            _valStack.Push(target.ToISourceObject().GetItem(slice));
        }

        #endregion

        #region Function Call Operations

        bool ExecuteCallFunction(int argCount)
        {
            var args = new SourceValue[argCount];

            for (var i = argCount - 1; i >= 0; i--)
            {
                args[i] = _valStack.Pop();
            }

            var calleeValue = _valStack.Pop();

            // If the SourceValue is storing a closure inside (i.e., a function made up of bytecode)
            if (IsClosure(calleeValue))
            {
                // Switches to the closure's frame, so Run will next execute the first
                // instruction of the closure's bytecodeChunk.
                PushClosureStackFrame(argCount, calleeValue.ToISourceObject(), args);
                return StayAtInstruction;
            }

            // A built-in function or method. It runs no Chow code, so it needs none of the
            // bracketing a host delegate gets below. print, input and clear are the exception when
            // the run's console is one the host wrote.
            if (calleeValue.DataType == DataType.BuiltIn)
            {
                // Read with ToObjectReference, which is always inlined. ToObject isn't inlined in a
                // branch the JIT has seen no call take, and then calleeValue is kept on the stack
                // for every kind of call.
                var builtIn = (SourceBuiltIn)calleeValue.ToObjectReference();

                // Read once, for the argument count and for which way to call the built-in. Both a
                // type test and a flag stored on the built-in were measured and cost more: the
                // test in time on every built-in call, the flag in the size of every method object.
                var signature = builtIn.Signature;
                signature.ThrowIfArityMismatch(argCount);

                _valStack.Push(signature.UsesConsole
                    ? CallConsoleFunction((SourceBuiltInConsoleFunction)builtIn, args)
                    : builtIn.CallChecked(args));
                return GoToNextInstruction;
            }

            // (CPython: type_call) Calling a user-defined class constructs an instance of it.
            // Calling a built-in type runs the type's own code and no Chow code, as a built-in
            // function does.
            if (calleeValue.DataType == DataType.Class)
            {
                var type = calleeValue.ToObjectReference();

                if (type is SourceClass sourceClass)
                {
                    return ExecuteConstructInstance(sourceClass, args);
                }

                var builtInType = (SourceBuiltInType)type;
                builtInType.Signature.ThrowIfArityMismatch(argCount);

                _valStack.Push(builtInType.CallChecked(args));
                return GoToNextInstruction;
            }

            // The host may call back into Chow, which has to keep counting this call stack's frames.
            SourceValue result;
            _callStack.EnterHostCall();

            try
            {
                result = CallInteropFunction(calleeValue, args);
            }
            finally
            {
                _callStack.ExitHostCall();
            }

            // Pushed here rather than inside, so every interop shape leaves exactly one value behind.
            _valStack.Push(result);
            return GoToNextInstruction;
        }

        static bool IsClosure(SourceValue calleeValue)
        {
            return calleeValue.DataType == DataType.Function;
        }

        // Runs print, input or clear against the console of this run.
        SourceValue CallConsoleFunction(SourceBuiltInConsoleFunction consoleFunction, SourceValue[] args)
        {
            var console = _callStack.Console;

            // One of the library's own consoles: called as any other built-in is.
            if (!console.IsHostCode)
            {
                return consoleFunction.CallChecked(console, args);
            }

            // A console the host wrote may call back into Chow, which has to keep counting this
            // call stack's frames. The bracket is skipped above because it is not free: around
            // every print it cost 16 to 25 ns on Mono, .NET Framework and WebAssembly.
            _callStack.EnterHostCall();

            try
            {
                return consoleFunction.CallChecked(console, args);
            }
            finally
            {
                _callStack.ExitHostCall();
            }
        }

        /// <summary>
        /// Invokes a host-provided delegate and returns what the call evaluates to. Void delegates
        /// yield None, so every shape produces exactly one value for the caller to push — the
        /// operand stack stays balanced whether or not the host returned anything.
        /// </summary>
        // TODO: Refactor and move to a different class (thus, avoiding ChowObject dependency)
        static SourceValue CallInteropFunction(SourceValue calleeValue, SourceValue[] args)
        {
            var toObjVal = calleeValue.ToObject();

            switch (toObjVal)
            {
                // A host delegate that ChowObject's conversion operators wrapped has this shape. It is
                // tested first because none of the cases below can match it.
                case Func<SourceValue[], SourceValue> funcSourceParams:
                    return funcSourceParams.Invoke(args ?? Array.Empty<SourceValue>());
                case Action action:
                    ThrowIfArguments(calleeValue, args);
                    action.Invoke();
                    return SourceValue.None;
                // Return-type covariance makes a Func<ChowObject> match case Func<object>, so it has
                // to be tested first. Parameter contravariance runs the other way, which is why the
                // Action<object> cases stay ahead of their Action<ChowObject> counterparts.
                case Func<ChowObject> funcNoChowParams:
                    ThrowIfArguments(calleeValue, args);
                    return ToSourceValue(funcNoChowParams.Invoke());
                // TODO: Find a way around this dependency
                case Func<object> funcNoParams:
                    ThrowIfArguments(calleeValue, args);
                    return new SourceValue(funcNoParams.Invoke());
                case Action<object> actionOneObjectParam:
                    ThrowIfArgumentCount(calleeValue, args, 1);
                    actionOneObjectParam.Invoke(args[0].ToObject());
                    return SourceValue.None;
                case Action<object, object> actionTwoObjectParams:
                    ThrowIfArgumentCount(calleeValue, args, 2);
                    actionTwoObjectParams.Invoke(args[0].ToObject(), args[1].ToObject());
                    return SourceValue.None;
                case Action<object, object, object> actionThreeObjectParams:
                    ThrowIfArgumentCount(calleeValue, args, 3);
                    actionThreeObjectParams.Invoke(
                        args[0].ToObject(),
                        args[1].ToObject(),
                        args[2].ToObject());

                    return SourceValue.None;
                case Func<object, object> funcOneObjectParam:
                    ThrowIfArgumentCount(calleeValue, args, 1);
                    return new SourceValue(funcOneObjectParam.Invoke(args[0].ToObject()));
                case Func<object, object, object> funcTwoObjectParams:
                    ThrowIfArgumentCount(calleeValue, args, 2);
                    return new SourceValue(
                        funcTwoObjectParams.Invoke(args[0].ToObject(), args[1].ToObject()));
                case Func<object, object, object, object> funcThreeObjectParams:
                    ThrowIfArgumentCount(calleeValue, args, 3);
                    return new SourceValue(
                        funcThreeObjectParams.Invoke(
                            args[0].ToObject(),
                            args[1].ToObject(),
                            args[2].ToObject()));
                case Action<object[]> actionObjectArrayParam:
                    actionObjectArrayParam.Invoke(SourceValue.ToObjects(args ?? Array.Empty<SourceValue>()));
                    return SourceValue.None;
                case Func<object[], object> funcParams:
                    return new SourceValue(
                        funcParams.Invoke(SourceValue.ToObjects(args ?? Array.Empty<SourceValue>())));
                case Action<ChowObject> actionOneChowParam:
                    ThrowIfArgumentCount(calleeValue, args, 1);
                    actionOneChowParam.Invoke(ApiConverter.ConvertToClass(args[0]));
                    return SourceValue.None;
                case Action<ChowObject, ChowObject> actionTwoChowParams:
                    ThrowIfArgumentCount(calleeValue, args, 2);
                    actionTwoChowParams.Invoke(
                        ApiConverter.ConvertToClass(args[0]),
                        ApiConverter.ConvertToClass(args[1]));

                    return SourceValue.None;
                case Action<ChowObject, ChowObject, ChowObject> actionThreeChowParams:
                    ThrowIfArgumentCount(calleeValue, args, 3);
                    actionThreeChowParams.Invoke(
                        ApiConverter.ConvertToClass(args[0]),
                        ApiConverter.ConvertToClass(args[1]),
                        ApiConverter.ConvertToClass(args[2]));

                    return SourceValue.None;
                case Func<ChowObject, ChowObject> funcOneChowParam:
                    ThrowIfArgumentCount(calleeValue, args, 1);
                    return ToSourceValue(funcOneChowParam.Invoke(ApiConverter.ConvertToClass(args[0])));
                case Func<ChowObject, ChowObject, ChowObject> funcTwoChowParams:
                    ThrowIfArgumentCount(calleeValue, args, 2);
                    return ToSourceValue(
                        funcTwoChowParams.Invoke(
                            ApiConverter.ConvertToClass(args[0]),
                            ApiConverter.ConvertToClass(args[1])));
                case Func<ChowObject, ChowObject, ChowObject, ChowObject> funcThreeChowParams:
                    ThrowIfArgumentCount(calleeValue, args, 3);
                    return ToSourceValue(
                        funcThreeChowParams.Invoke(
                            ApiConverter.ConvertToClass(args[0]),
                            ApiConverter.ConvertToClass(args[1]),
                            ApiConverter.ConvertToClass(args[2])));
                case Action<ChowObject[]> actionChowArrayParam:
                    actionChowArrayParam.Invoke(ApiConverter.ConvertToClass(args));
                    return SourceValue.None;
                case Func<ChowObject[], ChowObject> funcChowParams:
                    return ToSourceValue(funcChowParams.Invoke(ApiConverter.ConvertToClass(args)));
                default:
                    // A host object that isn't a delegate is as uncallable as any Chow value.
                    throw new DataTypeException(
                        $"'{DataTypeNames.GetTypeName(calleeValue)}' object is not callable");
            }
        }

        // A host delegate returning null is treated as Chow's None, matching ChowObject's delegate
        // conversion operators.
        static SourceValue ToSourceValue(ChowObject result)
        {
            return result is null ? SourceValue.None : ApiConverter.Convert(result);
        }

        static void ThrowIfArguments(SourceValue calleeValue, SourceValue[] args)
        {
            if (args != null && args.Length != 0)
            {
                throw new DataTypeException(
                    $"'{DataTypeNames.GetTypeName(calleeValue)}' does not support arguments");
            }
        }

        static void ThrowIfArgumentCount(SourceValue calleeValue, SourceValue[] args, int expectedArgsCount)
        {
            var actualArgsCount = args?.Length ?? 0;
            if (actualArgsCount != expectedArgsCount)
            {
                throw new DataTypeException(
                    $"'{DataTypeNames.GetTypeName(calleeValue)}' expects {expectedArgsCount} "
                    + $"argument(s), got {actualArgsCount}");
            }
        }

        /// <summary>
        /// Builds an instance of <paramref name="sourceClass"/> and runs its constructor, if it
        /// declares one.
        /// </summary>
        /// <returns>
        /// Whether to advance past the call instruction. A class with a constructor enters that
        /// frame instead, so execution stays put.
        /// </returns>
        bool ExecuteConstructInstance(SourceClass sourceClass, SourceValue[] args)
        {
            var instance = new SourceValue(new SourceClassInstance(sourceClass));

            if (!sourceClass.TryGetInitializer(out var initializer))
            {
                if (args.Length != 0)
                {
                    throw new DataTypeException(string.Format(NoInitializerArityErrorFormat, sourceClass.Name));
                }

                _valStack.Push(instance);
                return GoToNextInstruction;
            }

            // (CPython: slot_tp_init) Whatever the class holds as __init__ is called. Only a function
            // takes the new instance as its first argument.
            if (initializer.DataType != DataType.Function)
            {
                return ConstructWithOtherInitializer(instance, initializer, args);
            }

            PushInitializerStackFrame(instance, initializer, args, isInitializerResult: false);
            return StayAtInstruction;
        }

        void PushInitializerStackFrame(
            SourceValue instance, SourceValue initializer, SourceValue[] args, bool isInitializerResult)
        {
            var function = (SourceFunction)initializer.ToObject();

            // A method that is already bound keeps the object it was taken from.
            PushClosureStackFrame(args.Length, function.HasReceiver ? function : function.Bind(instance), args);

            // The constructor returns None, so the frame carries the instance forward as what this
            // call site evaluates to.
            _callStack.SetConstructionResult(instance, isInitializerResult);
        }

        // An __init__ that isn't a function: a built-in, a class, a host function, or a value that
        // can't be called at all. It gets the arguments without the instance, and what it returns
        // has to be None, as for any __init__. Kept out of ExecuteConstructInstance, which runs
        // for every instance made.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool ConstructWithOtherInitializer(SourceValue instance, SourceValue initializer, SourceValue[] args)
        {
            // A class as __init__ makes an instance of its own, which is not None, so the call can
            // only end in an error. Which error is decided by the last class of the chain: by its
            // __init__ if that fails, and otherwise by the instance it made.
            var innermost = instance;
            var isInitializerResult = false;
            SourceClass passedClass = null;
            var stepsUntilNextMark = 1;
            var stepsSinceMark = 0;

            // Only a user-defined class goes round. A built-in type is called further down.
            while (initializer.DataType == DataType.Class && initializer.ToISourceObject() is SourceClass innerClass)
            {
                // No code runs between one class and the next, so a chain that comes back to a
                // class it has passed would go round for ever. (Brent's cycle detection.)
                if (ReferenceEquals(innerClass, passedClass))
                {
                    throw _callStack.CreateEndlessRecursionError();
                }

                if (++stepsSinceMark == stepsUntilNextMark)
                {
                    passedClass = innerClass;
                    stepsUntilNextMark *= 2;
                    stepsSinceMark = 0;
                }

                innermost = new SourceValue(new SourceClassInstance(innerClass));
                isInitializerResult = true;

                if (!innerClass.TryGetInitializer(out initializer))
                {
                    if (args.Length != 0)
                    {
                        throw new DataTypeException(string.Format(NoInitializerArityErrorFormat, innerClass.Name));
                    }

                    throw CreateInitializerReturnError(innermost);
                }
            }

            // Only the __init__ of a class that is itself an __init__ gets here as a function.
            if (initializer.DataType == DataType.Function)
            {
                PushInitializerStackFrame(innermost, initializer, args, isInitializerResult);
                return StayAtInstruction;
            }

            var returned = CallWithoutFrame(initializer, args);

            if (returned.DataType != DataType.None)
            {
                throw CreateInitializerReturnError(returned);
            }

            if (isInitializerResult)
            {
                throw CreateInitializerReturnError(innermost);
            }

            _valStack.Push(instance);
            return GoToNextInstruction;
        }

        // Calls a value that runs no frame of its own: a built-in function or method, a built-in
        // type or a host function. Anything else raises the error for a value that can't be
        // called. ExecuteCallFunction does the same for the calls a script writes, inline.
        SourceValue CallWithoutFrame(SourceValue callee, SourceValue[] args)
        {
            if (callee.DataType == DataType.Class && callee.ToISourceObject() is SourceBuiltInType builtInType)
            {
                return builtInType.Call(args);
            }

            if (callee.DataType == DataType.BuiltIn)
            {
                var builtIn = (SourceBuiltIn)callee.ToObject();
                var signature = builtIn.Signature;
                signature.ThrowIfArityMismatch(args.Length);

                return signature.UsesConsole
                    ? CallConsoleFunction((SourceBuiltInConsoleFunction)builtIn, args)
                    : builtIn.CallChecked(args);
            }

            _callStack.EnterHostCall();

            try
            {
                return CallInteropFunction(callee, args);
            }
            finally
            {
                _callStack.ExitHostCall();
            }
        }

        static DataTypeException CreateInitializerReturnError(SourceValue returned)
        {
            return new DataTypeException(
                string.Format(InitializerReturnErrorFormat, DataTypeNames.GetTypeName(returned)));
        }

        void ExecuteReturn()
        {
            var completedFrame = _callStack.ExitFunctionCall();

            if (completedFrame.HasConstructionResult)
            {
                FinishConstruction(completedFrame);
            }
        }

        // Kept out of ExecuteReturn, which runs for every return: the value handled here would cost
        // each of them stack space that has to be cleared first.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void FinishConstruction(StackFrame completedFrame)
        {
            // `Point(1, 2)` evaluates to the instance itself, and __init__ may only return None.
            var returned = _valStack.Pop();

            // An instance made because its class is another class's __init__ is what that __init__
            // returned, and it is not None either.
            if (returned.DataType == DataType.None && completedFrame.IsConstructionAnInitializerResult)
            {
                returned = completedFrame.ConstructionResult;
            }

            if (returned.DataType != DataType.None)
            {
                // The caller has already moved past the call, which is the line CPython reports.
                var error = CreateInitializerReturnError(returned);
                error.LineNumber = _callStack.PreviousLineNum;
                throw error;
            }

            _valStack.Push(completedFrame.ConstructionResult);
        }

        void PushClosureStackFrame(int argCount, ISourceObject function, SourceValue[] args)
        {
            // Checked while the caller's IP is still on the call, so these errors report its line.
            CallStack.ThrowIfArityMismatch(function, argCount);
            _callStack.ThrowIfRecursionLimitReached();

            // A bound method's receiver goes on first so it lands in the first parameter: the body
            // binds params in reverse, popping the last one off the top.
            if (function is SourceFunction sourceFunc && sourceFunc.HasReceiver)
            {
                _valStack.Push(sourceFunc.Receiver);
            }

            // Re-push args; function body's first ops are param-bind AssignLocal's, popping right-to-left.
            for (var i = 0; i < argCount; i++)
            {
                _valStack.Push(args[i]);
            }

            // Advance caller's IP BEFORE pushing the frame, so PushReturnValue lands at the next
            // caller instruction.
            _callStack.MoveToNextInstruction();
            _callStack.EnterFunctionCall(function);
        }

        void ExecutePushNewSourceFunction(int operand)
        {
            // Type guaranteed to be at top of stack
            var template = (FunctionDefinition)_valStack.Pop().ToObject();
            var closure = template.MakeClosure(GetDeclarationScope(operand));

            _valStack.Push(new SourceValue(closure));
        }

        // The scope a function or class declared here can read from. A class body's own scope is
        // passed over: its names are the class's attributes, and nothing declared in the body sees
        // them as variables.
        Scope GetDeclarationScope(int operand)
        {
            return operand == ClassDefinition.DeclaredInClassBody
                ? _callStack.CurrentScope.Parent
                : _callStack.CurrentScope;
        }

        void ExecuteBeginClass(int operand)
        {
            // The definition stays on the stack, under whatever the body puts there, for BuildClass.
            var definition = (ClassDefinition)_valStack.Peek().ToObject();

            // Checked while the class statement is still the current instruction, so the error
            // reports its line. A class body counts as a call, as it does in CPython.
            _callStack.ThrowIfRecursionLimitReached();

            var enclosing = GetDeclarationScope(operand);

            // Advance the caller's IP before pushing the frame, so that it goes on from the next
            // instruction once BuildClass has left the class on the stack.
            _callStack.MoveToNextInstruction();
            _callStack.EnterClassBody(definition.BodyChunk, enclosing, definition.VariableCount);

            if (!definition.IsSetByInstructions)
            {
                SetImplicitClassNames(definition);
            }
        }

        // (CPython: compiler_class) What a class body assigns before its first statement, in the
        // same order. __qualname__ is left out when the body's code can't tell: BuildClass takes it
        // from the definition.
        void SetImplicitClassNames(ClassDefinition definition)
        {
            var bodyScope = _callStack.CurrentScope;
            var value = GetModuleName();

            bodyScope.AssignVariableValue(SourceObjectConsts.ClassModuleAttribute, ref value);

            if (definition.BodyNamesQualifiedName)
            {
                value = new SourceValue(definition.QualifiedName);
                bodyScope.AssignVariableValue(SourceObjectConsts.QualifiedNameAttribute, ref value);
            }

            if (definition.Docstring != null)
            {
                value = new SourceValue(definition.Docstring);
                bodyScope.AssignVariableValue(SourceObjectConsts.ModuleDocVariable, ref value);
            }
        }

        void ExecuteBuildClass()
        {
            // The body's scope ends here and nothing else refers to it, so the class takes its
            // variables as they are.
            var bodyVariables = _callStack.CurrentScope.TakeVariables();

            // Every statement of the body has taken its values off again, so this is what
            // BeginClass left.
            var definition = (ClassDefinition)_valStack.Pop().ToObject();

            // (CPython: type_new) A body that sent its __module__ elsewhere, by declaring it global or
            // nonlocal, still makes a class that has one.
            if (definition.IsSetByInstructions
                && !bodyVariables.ContainsKey(SourceObjectConsts.ClassModuleAttribute))
            {
                bodyVariables.Add(SourceObjectConsts.ClassModuleAttribute, GetModuleName());
            }

            // Made while the body is still the current frame, so an error reports the class's line.
            var sourceClass = SourceClass.FromBody(definition, bodyVariables);

            _callStack.ExitFunctionCall();
            _valStack.Push(new SourceValue(sourceClass));
        }

        SourceValue GetModuleName()
        {
            return _callStack.TryGetGlobal(SourceObjectConsts.ModuleNameVariable, out var moduleName)
                ? moduleName
                : _callStack.GetBuiltIn(SourceObjectConsts.ModuleNameVariable);
        }

        #endregion

        #region Import Operations

        ModuleImporter GetOrCreateModuleImporter()
        {
            return _moduleImporter ?? (_moduleImporter = new ModuleImporter(_callStack));
        }

        bool ExecuteImportModule(int operand)
        {
            var moduleName = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (!GetOrCreateModuleImporter().TryImport(moduleName, ref _exprStmntVal, out var module))
            {
                return StayAtInstruction;
            }

            _valStack.Push(new SourceValue(module));
            return GoToNextInstruction;
        }

        // Leaves the package on the stack, for the ImportFrom that follows.
        bool ExecuteImportSubmodule(int operand)
        {
            var name = _callStack.CurrentBytecodeChunk.GetVariableName(operand);
            var package = (SourceScope)_valStack.Peek().ToObject();

            return GetOrCreateModuleImporter().TryImportSubmodule(package, name, ref _exprStmntVal);
        }

        void ExecuteImportFrom(int operand)
        {
            var name = _callStack.CurrentBytecodeChunk.GetVariableName(operand);

            if (_valStack.Peek().DataType == DataType.Scope)
            {
                _valStack.Push(ModuleImporter.ImportFrom((SourceScope)_valStack.Pop().ToObject(), name));
                return;
            }

            // `import a.b.c as d` reads c from whatever a.b is, and a script can have assigned
            // something other than a module to it.
            try
            {
                ExecutePushAttribute(operand);
            }
            catch (AttributeException)
            {
                throw new ImportErrorException(
                    $"cannot import name '{name}' from '<unknown module name>' (unknown location)");
            }
        }

        #endregion
    }
}
