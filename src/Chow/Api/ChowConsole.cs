using System;
using System.IO;

namespace Chow
{
    /// <summary>
    /// Where a script's console built-ins go: <c>print</c> writes to it, <c>input</c> reads from it
    /// and <c>clear</c> clears it. Pass one to a run with <see cref="ChowRunSettings.WithConsole"/>.
    /// A run that names none uses <see cref="Default"/>.
    /// <para>
    /// Derive from this class to send a script's output somewhere of the host's own, such as a
    /// game's log or a page in a browser. Only <see cref="Write"/> has to be overridden. To use a
    /// <see cref="TextWriter"/> and a <see cref="TextReader"/> instead, call <see cref="Create"/>.
    /// </para>
    /// <para>
    /// An exception one of these methods throws ends the run and reaches the host unchanged, as
    /// one thrown by a host delegate does.
    /// </para>
    /// </summary>
    public abstract class ChowConsole
    {
        /// <summary>
        /// The console of the host's process: <see cref="Console.Out"/> and <see cref="Console.In"/>
        /// as they are when a script uses them, so redirecting either with
        /// <see cref="Console.SetOut"/> or <see cref="Console.SetIn"/> still works. <c>clear</c>
        /// does nothing when there is no console window to clear.
        /// </summary>
        public static ChowConsole Default { get; } = new SystemConsole();

        /// <summary>
        /// A console that discards everything written to it and has no input, so <c>print</c> and
        /// <c>clear</c> do nothing and <c>input</c> returns an empty string at once.
        /// </summary>
        public static ChowConsole Null { get; } = new NullConsole();

        /// <summary>
        /// Creates a console that writes to <paramref name="output"/> and reads from
        /// <paramref name="input"/>. Each line <c>print</c> writes ends with the writer's own
        /// <see cref="TextWriter.NewLine"/>. <c>clear</c> does nothing.
        /// </summary>
        /// <param name="output">The writer <c>print</c> and the prompt of <c>input</c> write to.</param>
        /// <param name="input">
        /// The reader <c>input</c> reads a line from. Without one the console has no input, and
        /// <c>input</c> returns an empty string at once.
        /// </param>
        /// <returns>The new console.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
        public static ChowConsole Create(TextWriter output, TextReader input = null)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            return new TextConsole(output, input);
        }

        /// <summary>
        /// Writes text a script printed. <c>print</c> passes a console the host derived its whole
        /// line in one call, ending with <c>"\n"</c>, so a console that logs line by line never
        /// receives part of a line.
        /// </summary>
        /// <param name="text">The text to write. Never null.</param>
        public abstract void Write(string text);

        /// <summary>
        /// Reads one line for <c>input</c>. The default writes <paramref name="prompt"/> with
        /// <see cref="Write"/> and reports the end of input, which suits a console that can only
        /// be written to.
        /// </summary>
        /// <param name="prompt">
        /// The text <c>input</c> was called with, or an empty string when it was called with none.
        /// An override decides how to show it: a terminal writes it without ending the line, a
        /// browser might put it in a dialog.
        /// </param>
        /// <returns>
        /// The line without its line end, or null at the end of input. <c>input</c> returns an empty
        /// string to the script for null.
        /// </returns>
        public virtual string ReadLine(string prompt)
        {
            if (!string.IsNullOrEmpty(prompt))
            {
                Write(prompt);
            }

            return null;
        }

        /// <summary>Clears the console for <c>clear</c>. The default does nothing.</summary>
        public virtual void Clear()
        {
        }

        // The TextWriter behind this console, for the library's own consoles over one. print writes
        // its pieces straight to it, with the same calls it has always made on Console.Out, so a
        // host that redirects Console.Out sees nothing change. Null for a host's own console, which
        // gets each printed line through Write instead.
        internal virtual TextWriter Writer => null;

        // Whether using this console runs code the host wrote, which may call back into Chow. The
        // VM then counts the call toward the recursion limit as it does a host delegate's. The
        // library's own consoles only reach a TextWriter and a TextReader, which is all print and
        // input did before consoles could be replaced, so they are called as other built-ins are.
        internal virtual bool IsHostCode => true;

        sealed class SystemConsole : ChowConsole
        {
            public override void Write(string text)
            {
                Console.Out.Write(text);
            }

            public override string ReadLine(string prompt)
            {
                if (!string.IsNullOrEmpty(prompt))
                {
                    Console.Out.Write(prompt);
                }

                return Console.In.ReadLine();
            }

            public override void Clear()
            {
                // There is nothing to clear when the output is a file or a pipe, or when the
                // platform has no console at all. Console.Clear throws in both cases.
                try
                {
                    if (!Console.IsOutputRedirected)
                    {
                        Console.Clear();
                    }
                }
                catch (IOException)
                {
                }
                catch (PlatformNotSupportedException)
                {
                }
            }

            internal override TextWriter Writer => Console.Out;

            internal override bool IsHostCode => false;
        }

        sealed class TextConsole : ChowConsole
        {
            readonly TextWriter _output;
            readonly TextReader _input;

            public TextConsole(TextWriter output, TextReader input)
            {
                _output = output;
                _input = input;
            }

            public override void Write(string text)
            {
                _output.Write(text);
            }

            public override string ReadLine(string prompt)
            {
                if (!string.IsNullOrEmpty(prompt))
                {
                    _output.Write(prompt);
                }

                if (_input == null)
                {
                    return null;
                }

                // A buffered writer would otherwise still be holding the prompt while the read waits.
                _output.Flush();

                return _input.ReadLine();
            }

            internal override TextWriter Writer => _output;

            internal override bool IsHostCode => false;
        }

        sealed class NullConsole : ChowConsole
        {
            public override void Write(string text)
            {
            }

            public override string ReadLine(string prompt)
            {
                return null;
            }

            internal override TextWriter Writer => TextWriter.Null;

            internal override bool IsHostCode => false;
        }
    }
}
