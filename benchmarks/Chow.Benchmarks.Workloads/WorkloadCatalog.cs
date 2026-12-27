using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Chow.Benchmarks.Workloads
{
    /// <summary>
    /// Every workload, read from <c>manifest.txt</c> and the <c>Scripts</c> folder, both embedded in
    /// this assembly.
    /// </summary>
    public static class WorkloadCatalog
    {
        static readonly List<Workload> Workloads = Load();

        /// <summary>Every workload, in manifest order.</summary>
        public static IReadOnlyList<Workload> All => Workloads;

        /// <summary>The workload called <paramref name="name"/>.</summary>
        public static Workload Get(string name)
        {
            foreach (var workload in Workloads)
            {
                if (workload.Name == name)
                {
                    return workload;
                }
            }

            throw new ArgumentException("No workload is named " + name, nameof(name));
        }

        /// <summary>The names of the workloads in <paramref name="category"/>, in manifest order.</summary>
        public static string[] NamesIn(WorkloadCategory category)
        {
            var names = new List<string>();

            foreach (var workload in Workloads)
            {
                if (workload.Category == category)
                {
                    names.Add(workload.Name);
                }
            }

            return names.ToArray();
        }

        static List<Workload> Load()
        {
            var workloads = new List<Workload>();

            foreach (var rawLine in ReadResource("manifest.txt").Split('\n'))
            {
                var line = rawLine.Trim();

                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                // name category driver iterations expected
                var fields = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

                if (fields.Length != 5)
                {
                    throw new InvalidDataException("manifest.txt: expected five fields in: " + line);
                }

                var name = fields[0];

                workloads.Add(new Workload(
                    name,
                    (WorkloadCategory)Enum.Parse(typeof(WorkloadCategory), fields[1]),
                    (WorkloadDriver)Enum.Parse(typeof(WorkloadDriver), fields[2]),
                    int.Parse(fields[3], CultureInfo.InvariantCulture),
                    long.Parse(fields[4], CultureInfo.InvariantCulture),
                    ReadResource(name + ".py"),
                    ReadResource(name + ".lua"),
                    ReadResource(name + ".js")));
            }

            return workloads;
        }

        static string ReadResource(string name)
        {
            var assembly = typeof(WorkloadCatalog).GetTypeInfo().Assembly;

            using (var stream = assembly.GetManifestResourceStream(name))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException("No embedded resource is named " + name);
                }

                using (var reader = new StreamReader(stream))
                {
                    // Scripts are checked out with either line ending. Every engine gets the same text.
                    return reader.ReadToEnd().Replace("\r\n", "\n");
                }
            }
        }
    }
}
