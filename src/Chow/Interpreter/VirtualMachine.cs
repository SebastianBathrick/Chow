using System;
using System.Runtime.CompilerServices;
using Chow.Bytecode;
using Chow.Interpreter.Exceptions;
using Chow.Interpreter.VM;
using Chow.SourceData;

namespace Chow.Interpreter
{
    static class VirtualMachine
    {
        const string HostStackExhaustedMessage =
            "maximum recursion depth exceeded while calling into Chow from the host";

        public static BytecodeChunk Compile(string srcCode)
        {
            return BytecodeConverter.Compile(srcCode);
        }

        public static void Run(BytecodeChunk chunk, Scope globalScope, out SourceValue result)
        {
            ThrowIfHostStackExhausted();
            var processor = new Processor(globalScope, chunk);
            
            // Returns the result of the last expression statement to execute or SourceValue.None
            result = processor.Execute();
        }
        
        /// <summary>
        /// Runs the code of <paramref name="module"/>, whether or not it has been imported, and then its
        /// <c>__main__</c> module if it is a package with one, as <c>python -m</c> does.
        /// </summary>
        /// <param name="module">The module to run.</param>
        /// <param name="result">
        /// The value of the last expression statement of the last of the two to have any code.
        /// </param>
        public static void RunModule(SourceScope module, out SourceValue result)
        {
            result = SourceValue.None;

            var state = module.InternalInternalScope.ModuleState;

            if (state.Program != null)
            {
                var statusBefore = state.Status;
                var statusAfter = statusBefore;

                // The modules it imports may import it in turn, and have to get it as it is.
                state.Status = ModuleStatus.Importing;
                module.SetDocstring();

                try
                {
                    Run(state.Program, module.InternalInternalScope, out result);

                    // A host function can run a module whose import hasn't finished yet.
                    if (statusBefore != ModuleStatus.Importing)
                    {
                        statusAfter = ModuleStatus.Imported;
                    }
                }
                finally
                {
                    state.Status = statusAfter;
                }
            }

            var mainModule = module.FindMainModule();
            var mainProgram = mainModule?.InternalInternalScope.ModuleState.Program;

            if (mainProgram != null)
            {
                // It doesn't count as imported: CPython runs the module again for `import package.__main__`.
                mainModule.SetMainModuleName(state.FullName);
                mainModule.SetDocstring();
                Run(mainProgram, mainModule.InternalInternalScope, out result);
            }
        }

        public static void RunFunctionCall(ref SourceValue func, out SourceValue returnVal, SourceValue[] args)
        {
            // Built-in functions and methods (len, list.append and friends) run no Chow code, so
            // they are called directly instead of paying to stand up a Processor.
            if (func.DataType == DataType.BuiltIn)
            {
                returnVal = ((SourceBuiltIn)func.ToObject()).Call(args);
                return;
            }

            // Neither does a built-in type. A user-defined class goes on to a Processor below.
            if (func.DataType == DataType.Class && func.ToObject() is SourceBuiltInType builtInType)
            {
                returnVal = builtInType.Call(args);
                return;
            }

            // So is a host delegate that ChowObject's conversion operators wrapped.
            if (func.ToObject() is Func<SourceValue[], SourceValue> hostDelegate)
            {
                returnVal = hostDelegate.Invoke(args ?? Array.Empty<SourceValue>());
                return;
            }

            // Everything else — Chow closures, bound methods, classes, other host delegate shapes —
            // is run by a Processor, which applies the same call rules compiled code goes through.
            ThrowIfHostStackExhausted();
            var processor = new Processor(FindModuleScope(ref func));
            returnVal = processor.CallValue(func, args);
        }

        /// <summary>
        /// Throws a <see cref="RecursionException"/> when the C# stack is close to overflowing. Chow
        /// calls don't use the C# stack, but a host callback that calls back into Chow nests a new
        /// Processor on it each time, and an overflow would end the host's process instead of raising
        /// an error. The recursion limit can't rule this out, because the stack's size depends on the
        /// host's thread.
        /// </summary>
        static void ThrowIfHostStackExhausted()
        {
            try
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
            }
            catch (InsufficientExecutionStackException)
            {
                throw new RecursionException(HostStackExhaustedMessage);
            }
        }

        /// <summary>
        /// Finds the module scope a Chow callable was defined under by walking its captured scope
        /// chain to the root. A call made from the host has no surrounding frame to inherit one
        /// from, and its settings give the call its recursion limit and console.
        /// </summary>
        /// <returns>
        /// The module scope, or <c>null</c> for callees that carry no scope, such as host delegates.
        /// </returns>
        static Scope FindModuleScope(ref SourceValue func)
        {
            return (func.ToObject() as SourceFunction)?.Enclosing?.FindRoot();
        }
    }
}
