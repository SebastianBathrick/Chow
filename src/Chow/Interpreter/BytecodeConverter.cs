using System;
using System.Collections.Generic;
using Chow.Bytecode;
using Chow.Interpreter.Compilation;
using Chow.Interpreter.Lexing;
using Chow.Interpreter.Semantics;
using Chow.Interpreter.Syntax;
using Chow.Syntax;
using Chow.Tokens;

namespace Chow.Interpreter
{
    static class BytecodeConverter
    {
        public static BytecodeChunk Compile(string sourceCode)
        {
            // Every identifier in the program. CPython interns them while parsing, which decides
            // how it builds some constant sets.
            var names = new HashSet<string>(StringComparer.Ordinal);

            var tokenStream = TokenizeSourceCode(sourceCode, names);

            // 2.) Syntax Analysis
            var parser = new Parser(tokenStream, names);
            var astRoot = parser.BuildAst();

            // Mutates abstract syntax tree for scope resolution
            AnalyzeAstSemantics(astRoot);

            // 4.) Bytecode Compilation
            // Which strings CPython has interned decides the order of a constant set and nothing
            // else, so a program with no set display is compiled without keeping track of them.
            var hasSetDisplay = parser.HasSetDisplay;
            var compiler = new Compiler(
                astRoot,
                names,
                hasSetDisplay ? parser.PrivateNames : null,
                hasSetDisplay ? parser.CreateConstantNames() : null);
            return compiler.CompileRoot();
        }

        // 1.) Lexical Analysis
        static ITokenStream TokenizeSourceCode(string sourceCode, HashSet<string> names)
        {

            var scanner = new Scanner(sourceCode, TokenStreamFactory.Create(), names);
            var tokenStream = scanner.TokenizeSourceCode();
            return tokenStream;
        }

        // 3.) Semantic Analysis
        static void AnalyzeAstSemantics(Node astRoot)
        {

            var semanticAnalyzer = new SemanticAnalyzer(astRoot);
            semanticAnalyzer.Analyze();
        }
    }
}
