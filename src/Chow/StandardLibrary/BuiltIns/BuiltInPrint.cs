using System.IO;
using System.Text;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>print()</c>, written to the run's <see cref="ChowConsole"/>.</summary>
    sealed class BuiltInPrint : SourceBuiltInConsoleFunction
    {
        const string BuiltInName = "print";
        const char Separator = ' ';
        const string SeparatorText = " ";
        const string LineEnd = "\n";

        public BuiltInPrint() : base(new BuiltInSignature(BuiltInName, BuiltInArity.Any))
        {
        }

        // Match Python: arguments are space-separated and the line is terminated with a single
        // newline. Zero-arg call still emits a blank line.
        protected override SourceValue Invoke(ChowConsole console, SourceValue[] args)
        {
            var writer = console.Writer;

            if (writer != null)
            {
                WritePieces(writer, args);
            }
            else
            {
                // A host's own console gets the line in one call, so one that logs line by line
                // never sees half of one.
                console.Write(JoinLine(args));
            }

            return SourceValue.None;
        }

        // Nothing is joined first, and the writer ends the line its own way.
        static void WritePieces(TextWriter writer, SourceValue[] args)
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (i > 0)
                {
                    writer.Write(Separator);
                }

                writer.Write(args[i].ToString());
            }

            writer.WriteLine();
        }

        static string JoinLine(SourceValue[] args)
        {
            switch (args.Length)
            {
                case 0:
                    return LineEnd;
                case 1:
                    return args[0].ToString() + LineEnd;
                case 2:
                    // The common multi-argument call, joined without a StringBuilder.
                    return string.Concat(args[0].ToString(), SeparatorText, args[1].ToString(), LineEnd);
            }

            var line = new StringBuilder();

            for (var i = 0; i < args.Length; i++)
            {
                if (i > 0)
                {
                    line.Append(Separator);
                }

                line.Append(args[i].ToString());
            }

            return line.Append(LineEnd).ToString();
        }
    }
}
