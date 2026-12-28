using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Chow.Bytecode;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.Interpreter.VM
{
    /// <summary>
    /// Owns the module frame plus a stack of function-call frames, and exposes scope-aware
    /// variable operations that route through the active frame. Implements the LEGB lookup
    /// chain (L → E* → G) via <see cref="Scope.Parent"/> walking, then B through
    /// <see cref="GetBuiltIn"/>; assignments always land in the current frame's scope (Python
    /// local-by-default).
    /// </summary>
    class CallStack
    {
        const string ArityErrorFormat = "{0}() takes {1} positional arguments but {2} were given";
        const string RecursionErrorFormat = "maximum recursion depth of {0} exceeded";
        const string EndlessRecursionError = "maximum recursion depth exceeded";

        // The Processor attaches the current instruction's line to errors raised here.
        const int NoLineNumber = -1;

        // The call frames on this thread held by call stacks that are waiting on a host call. A host
        // callback that calls back into Chow gets a new call stack, which starts from this count so
        // the recursion limit spans the whole chain.
        [ThreadStatic]
        static int t_hostCallerDepth;

        readonly StackFrame _moduleLvl;
        readonly Stack<StackFrame> _callFrames;
        readonly int _maxRecursionDepth;

        // Fixed for this call stack's lifetime: t_hostCallerDepth only changes while this call stack
        // is itself waiting on a host call, and is restored before it resumes.
        readonly int _callerDepth;

        // Cached active frame (module frame or top call frame); kept in sync by
        // EnterFunctionCall/ExitFunctionCall so per-instruction reads avoid Count/PeekType.

        /// <summary>
        /// The bytecodeChunk currently being executed (function bytecodeChunk if inside a call,
        /// module bytecodeChunk otherwise).
        /// </summary>
        public BytecodeChunk CurrentBytecodeChunk => CurrFrame.BytecodeChunk;

        /// <summary>The instruction at the current frame's pointer.</summary>
        public Instruction CurrentInstr => CurrFrame.CurrentInstr;

        /// <summary>True while the current frame has instructions remaining.</summary>
        public bool IsInstructionToExecute => CurrFrame.IsInstrToRun;

        /// <summary>The current frame's scope. Captured by <c>PushNewSourceFunction</c> at runtime.</summary>
        public Scope CurrentScope => CurrFrame.Scope;

        /// <summary>Source line number associated with the current frame's pointer.</summary>
        public int CurrentLineNum => CurrFrame.CurrentLineNum;

        /// <summary>
        /// The line of the instruction before the current one: the call, once a call has returned.
        /// It is <c>null</c> when the host made the call.
        /// </summary>
        public int? PreviousLineNum => CurrFrame.PreviousLineNum;

        /// <summary>
        /// The console <c>print</c>, <c>input</c> and <c>clear</c> act on while this call stack
        /// runs. Like the recursion limit it comes from the module scope's settings and is fixed
        /// for this call stack's lifetime, so a function defined under another scope still prints
        /// to the console of the run that called it.
        /// </summary>
        public ChowConsole Console { get; }

        StackFrame CurrFrame
        {
            get;
            set;
        }

        // The module-level scope the running code was defined in, which `global` names. It isn't
        // always the scope this call stack was made for: a function can be called from another scope
        // than its own.
        public Scope GlobalScope => CurrFrame.Scope.FindRoot();

        /// <summary>Creates a call stack rooted at a single module frame.</summary>
        /// <param name="moduleBytecodeChunk">The compiled bytecode for the module being executed.</param>
        /// <param name="moduleScope">
        /// The module scope to operate against; persists across
        /// <c>ChowState.ProcessInstructions</c> calls.
        /// </param>
        public CallStack(BytecodeChunk moduleBytecodeChunk, Scope moduleScope)
        {
            _moduleLvl = new StackFrame(moduleBytecodeChunk, moduleScope);
            _callFrames = new Stack<StackFrame>();
            CurrFrame = _moduleLvl;

            // A host call into a callee that carries no scope (e.g. a class) has no module scope,
            // and a scope that was never run has no settings, so both fall back to the defaults.
            var settings = moduleScope?.RunSettings ?? default(ChowRunSettings);

            _maxRecursionDepth = settings.MaxRecursionDepth;
            Console = settings.Console;
            _callerDepth = t_hostCallerDepth;
        }

        /// <summary>
        /// Binds <paramref name="name"/> to <paramref name="value"/> in the current frame's scope.
        /// At module level this writes to the module scope; inside a function call it writes to
        /// that call's local scope (Python local-by-default). The <c>global</c>/<c>nonlocal</c>
        /// targeted variants <see cref="AssignToGlobal"/> and <see cref="AssignToNonlocal"/>
        /// rebind enclosing or module names.
        /// </summary>
        public void AssignVariableValue(string name, ref SourceValue value)
        {
            CurrFrame.Scope.AssignVariableValue(name, ref value);
        }

        /// <summary>
        /// Binds <paramref name="name"/> to <paramref name="value"/> directly in the module scope the
        /// running code was defined in, bypassing the current frame's local scope. Used by the
        /// <c>global</c>-targeted opcodes.
        /// </summary>
        public void AssignToGlobal(string name, ref SourceValue value)
        {
            GlobalScope.AssignVariableValue(name, ref value);
        }

        /// <summary>
        /// Reads <paramref name="name"/> from the current frame's scope and no other. Only for module
        /// code, whose frame runs in the module scope itself.
        /// </summary>
        public bool TryGetModuleValue(string name, out SourceValue value)
        {
            return CurrFrame.Scope.TryGetVariableValue(name, out value);
        }

        /// <summary>
        /// Reads <paramref name="name"/> directly from the module scope the running code was defined
        /// in, bypassing any local or enclosing scopes. Used by the <c>global</c>-targeted read opcode.
        /// </summary>
        public bool TryGetGlobal(string name, out SourceValue value)
        {
            return GlobalScope.TryGetVariableValue(name, out value);
        }

        /// <summary>
        /// Returns the built-in called <paramref name="name"/>, for a name that no scope the running
        /// code can see has bound. Whether there are built-ins at all is up to the module scope the
        /// code was defined in, as it is in CPython. <c>__name__</c> is always there: an imported module
        /// has a variable of that name, so the code asking here belongs to the main script. Throws
        /// <see cref="UndefinedNameException"/> if there is no such built-in.
        /// </summary>
        // Kept out of line so that reading a variable, which never gets here, stays as small as it was.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public SourceValue GetBuiltIn(string name)
        {
            if (GlobalScope.HasBuiltIns && BuiltInFunctions.TryGetValue(name, out var value))
            {
                return value;
            }

            return name == SourceObjectConsts.ModuleNameVariable
                ? new SourceValue(SourceObjectConsts.MainModuleName)
                : throw new UndefinedNameException(name, CurrentLineNum);
        }

        /// <summary>
        /// Resolves the name of the built-in at <paramref name="builtInIdx"/> by walking Local →
        /// Enclosing(s) → Module, and gives the built-in itself if none of them binds the name. The
        /// same as <see cref="TryGetVariableValue"/> followed by <see cref="GetBuiltIn"/>, with one
        /// lookup by name less and one walk up the scopes less.
        /// </summary>
        // Inlined, with the walk and the error in methods of their own, because module code has only
        // the one scope to look in. Written as one method with a loop, using a built-in was 2 to 3%
        // slower on WebAssembly than it was when each scope held the built-ins.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GetBuiltInOrVariable(int builtInIdx, out SourceValue value)
        {
            var name = BuiltInFunctions.GetName(builtInIdx);
            var scope = CurrFrame.Scope;

            if (scope.Parent != null)
            {
                scope = FindBindingOrModuleScope(scope, name);
            }

            if (scope.TryGetVariableValue(name, out value))
            {
                return;
            }

            if (!scope.HasBuiltIns)
            {
                ThrowUndefinedName(name);
            }

            value = BuiltInFunctions.GetValue(builtInIdx);
        }

        // The nearest scope of a function that binds `name`, or else the module scope, whether or not
        // that binds it.
        static Scope FindBindingOrModuleScope(Scope scope, string name)
        {
            // Locals with slots are read by slot, so a name that gets here isn't bound in their scope.
            if (scope.HasSlots)
            {
                scope = scope.Parent;
            }

            while (scope.Parent != null && !scope.TryGetVariableValue(name, out _))
            {
                scope = scope.Parent;
            }

            return scope;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void ThrowUndefinedName(string name)
        {
            throw new UndefinedNameException(name, CurrentLineNum);
        }

        /// <summary>
        /// Binds <paramref name="name"/> to <paramref name="value"/> in the nearest enclosing
        /// function scope that already defines <paramref name="name"/>. The module scope is
        /// excluded from the walk. Throws <see cref="UndefinedNameException"/> if no such scope
        /// exists, which happens when the enclosing function has not bound the name yet.
        /// </summary>
        public void AssignToNonlocal(string name, ref SourceValue value)
        {
            var scope = FindNonlocalScope(name);
            scope.AssignVariableValue(name, ref value);
        }

        /// <summary>
        /// Reads <paramref name="name"/> from the nearest enclosing function scope that defines
        /// it. The module scope is excluded from the walk. Throws <see cref="UndefinedNameException"/>
        /// if the function that the name belongs to has not bound it yet.
        /// </summary>
        public SourceValue GetNonlocal(string name)
        {
            // The scope with no parent is the module scope.
            for (var s = CurrFrame.Scope.Parent; s?.Parent != null; s = s.Parent)
            {
                if (s.TryGetVariableValue(name, out var value))
                {
                    return value;
                }

                // Not assigned yet. A function further out may have a variable of the same name, but
                // it isn't the one meant.
                if (s.HasSlotFor(name))
                {
                    break;
                }
            }

            throw UndefinedNameException.ForFreeVariable(name, NoLineNumber);
        }

        // Walks up from CurrFrame.Scope, stopping before the module scope (the one with no parent),
        // and returns the first scope that defines `name`. Throws UndefinedNameException if none does.
        Scope FindNonlocalScope(string name)
        {
            for (var s = CurrFrame.Scope.Parent; s?.Parent != null; s = s.Parent)
            {
                if (s.TryGetVariableValue(name, out _))
                {
                    return s;
                }
            }

            throw new UndefinedNameException(name, NoLineNumber);
        }

        /// <summary>
        /// Resolves <paramref name="name"/> by walking Local → Enclosing(s) → Module with a single
        /// lookup per scope. Returns false if the name is unbound along the entire chain.
        /// </summary>
        public bool TryGetVariableValue(string name, out SourceValue value)
        {
            var current = CurrFrame.Scope;

            // Locals with slots are read by slot, so a name that gets here isn't bound in their scope.
            for (var s = current != null && current.HasSlots ? current.Parent : current; s != null; s = s.Parent)
            {
                if (s.TryGetVariableValue(name, out value))
                {
                    return true;
                }
            }

            value = SourceValue.None;
            return false;
        }

        /// <summary>
        /// Resolves <paramref name="name"/> by walking Local → Enclosing(s) → Module and returns
        /// the first binding found. A missing name surfaces as <see cref="KeyNotFoundException"/>
        /// (NameError translation is the VM's responsibility).
        /// </summary>
        public SourceValue GetVariableValue(string name)
        {
            return TryGetVariableValue(name, out var value) 
                ? value
                // Contract violation: callers must verify the name is defined first.
                // KeyNotFoundException here surfaces the bug; NameError translation belongs to the VM.
                : CurrFrame.Scope.GetVariableValue(name);

        }

        /// <summary>Advances the current frame's instruction pointer by one.</summary>
        public void MoveToNextInstruction()
        {
            CurrFrame.MoveToNextInstr();
        }

        /// <summary>Sets the current frame's instruction pointer.</summary>
        public void JumpToInstr(int instrIdx)
        {
            CurrFrame.JumpToInstr(instrIdx);
        }

        /// <summary>
        /// Throws a <see cref="DataTypeException"/> when <paramref name="argCount"/> does not match
        /// the number of arguments <paramref name="func"/> expects. Must be called before the
        /// caller's instruction pointer moves past the call, so the error reports the call's line.
        /// </summary>
        public static void ThrowIfArityMismatch(ISourceObject func, int argCount)
        {
            var sourceFunc = (SourceFunction)func;

            // A bound method absorbs its first parameter (self) from the receiver, so the call site
            // is expected to supply one fewer argument than the method declares.
            var expectedArgCount = sourceFunc.HasReceiver
                ? sourceFunc.ParamCount - 1 : sourceFunc.ParamCount;

            if (argCount != expectedArgCount)
            {
                throw new DataTypeException(
                    string.Format(ArityErrorFormat, sourceFunc.Name, expectedArgCount, argCount));
            }
        }

        /// <summary>
        /// Throws a <see cref="RecursionException"/> when entering another function call would
        /// exceed the recursion limit. Like <see cref="ThrowIfArityMismatch"/>, it must be called
        /// before the caller's instruction pointer moves past the call.
        /// </summary>
        public void ThrowIfRecursionLimitReached()
        {
            // Module frames aren't counted, so a limit of N allows N nested calls.
            if (_maxRecursionDepth != ChowRunSettings.NoRecursionLimit
                && _callerDepth + _callFrames.Count >= _maxRecursionDepth)
            {
                throw new RecursionException(string.Format(RecursionErrorFormat, _maxRecursionDepth));
            }
        }

        /// <summary>
        /// Marks this call stack as waiting on a host call, so any Chow code the host calls back into
        /// counts this call stack's frames toward its recursion limit. Must be paired with
        /// <see cref="ExitHostCall"/> in a <c>finally</c> block.
        /// </summary>
        public void EnterHostCall()
        {
            t_hostCallerDepth = _callerDepth + _callFrames.Count;
        }

        /// <summary>Undoes <see cref="EnterHostCall"/> once the host call has returned or thrown.</summary>
        public void ExitHostCall()
        {
            t_hostCallerDepth = _callerDepth;
        }

        /// <summary>
        /// Pushes a new function frame for <paramref name="func"/>, whose arity must already have
        /// been checked with <see cref="ThrowIfArityMismatch"/>. A fresh <see cref="Scope"/> is
        /// allocated with its parent set to the closure's captured enclosing scope, becoming the L of
        /// LEGB for the duration of the call.
        /// </summary>
        public void EnterFunctionCall(ISourceObject func)
        {
            var sourceFunc = (SourceFunction)func;
            var frameScope = new Scope(sourceFunc.Enclosing, sourceFunc.BytecodeChunk.LocalSlots);
            var newFrame = new StackFrame(sourceFunc.BytecodeChunk, frameScope);
            _callFrames.Push(newFrame);
            CurrFrame = newFrame;
        }

        /// <summary>
        /// Pushes a frame that runs the code of a module being imported in <paramref name="scope"/>,
        /// which holds the module's variables. Unlike a function's code it doesn't end by returning:
        /// it runs out of instructions, and whoever pushed the frame then takes it off with
        /// <see cref="ExitFunctionCall"/>.
        /// </summary>
        public void EnterModule(BytecodeChunk bytecodeChunk, Scope scope)
        {
            var newFrame = new StackFrame(bytecodeChunk, scope);
            _callFrames.Push(newFrame);
            CurrFrame = newFrame;
        }

        /// <summary>
        /// Starts a class body, whose variables go in a new scope inside
        /// <paramref name="enclosing"/>, sized for <paramref name="variableCount"/> of them. The scope
        /// lasts until the class is made of them.
        /// </summary>
        public void EnterClassBody(BytecodeChunk bodyChunk, Scope enclosing, int variableCount)
        {
            EnterModule(bodyChunk, new Scope(enclosing, variableCount));
        }

        /// <summary>
        /// Marks the frame entered most recently as a constructor call, so its caller receives
        /// <paramref name="instance"/> in place of the frame's return value. When the instance was
        /// asked for as another class's <c>__init__</c>, the caller gets a <c>TypeError</c> instead
        /// (<see cref="StackFrame.IsConstructionAnInitializerResult"/>).
        /// </summary>
        public void SetConstructionResult(SourceValue instance, bool isInitializerResult = false)
        {
            CurrFrame.SetConstructionResult(instance, isInitializerResult);
        }

        /// <summary>
        /// The error for calls that could never end, which no count of frames would notice because
        /// they push none.
        /// </summary>
        public RecursionException CreateEndlessRecursionError()
        {
            return new RecursionException(
                _maxRecursionDepth == ChowRunSettings.NoRecursionLimit
                    ? EndlessRecursionError
                    : string.Format(RecursionErrorFormat, _maxRecursionDepth));
        }

        /// <summary>
        /// Pops the current function frame and returns it, so the caller can inspect what the
        /// completed call should yield. The frame's local scope is dropped (kept alive only if a
        /// nested closure captured it).
        /// </summary>
        public StackFrame ExitFunctionCall()
        {
            var completedFrame = _callFrames.Pop();
            CurrFrame = _callFrames.Count == 0 ? _moduleLvl : _callFrames.Peek();

            return completedFrame;
        }
    }
}
