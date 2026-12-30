namespace HexaEngine.Dotnet
{
    using System.Diagnostics;
    using System.Text;
    using System.Xml;
    using System.Xml.Serialization;

    /// <summary>
    /// This Utility is used to use the dotnet cli
    /// </summary>
    public static class Dotnet
    {
        private static string Execute(string parameters)
        {
            ProcessStartInfo psi = new("dotnet", parameters);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            Process? p = Process.Start(psi);
            string? output = p?.StandardOutput.ReadToEnd();
            p?.WaitForExit();
            string result = "dotnet " + parameters + Environment.NewLine + output;
            Debug.WriteLine(result);
            return result;
        }

        public static string AddPackage(string name)
        {
            string parameter = $"add package {name}";
            return Execute(parameter);
        }

        public static string AddPackage(string name, string version)
        {
            string parameter = $"add package {name} --version {version}";
            return Execute(parameter);
        }

        public static string New(DotnetTemplate template, string outputPath)
        {
            string parameter = $"new {template.ToString().ToLower()} -o \"{outputPath}\"";
            return Execute(parameter);
        }

        public static string New(DotnetTemplate template, string outputPath, string name)
        {
            string parameter = $"new {template.ToString().ToLower()} -o \"{outputPath}\" -n \"{name}\"";
            return Execute(parameter);
        }

        public static string New(DotnetTemplate template, string outputPath, string name, string framework)
        {
            string parameter = $"new {template.ToString().ToLower()} -o \"{outputPath}\" -n \"{name}\" --framework {framework}";
            return Execute(parameter);
        }

        /// <summary>
        /// Creates a new XML based solution file (<c>.slnx</c>) named <paramref name="name"/> in <paramref name="outputPath"/>.
        /// </summary>
        public static string NewSolution(string outputPath, string name)
        {
            return Execute($"new sln -o \"{outputPath}\" -n \"{name}\" --format slnx");
        }

        public static string Sln(SlnCommand command, string solutionPath, string projectPath)
        {
            string parameter = $"sln \"{solutionPath}\" {command.ToString().ToLower()} \"{projectPath}\"";
            return Execute(parameter);
        }

        public static string AddDlls(string projectPath, IEnumerable<string> dllsPaths)
        {
            XmlDocument document = new();
            document.LoadXml(File.ReadAllText(projectPath));
            XmlNode? root = document?.DocumentElement;

            ItemGroup group = new();
            foreach (string dll in dllsPaths)
            {
                Reference reference = new();
                reference.Include = Path.GetFileNameWithoutExtension(dll);
                reference.HintPath = dll;
                group.Reference.Add(reference);
            }

            XmlSerializerNamespaces ns = new();
            XmlDocument xmlDocument = new();
            XmlSerializer serializer = new(typeof(ItemGroup));
            XmlWriter? writer = xmlDocument?.CreateNavigator()?.AppendChild();
            if (writer == null)
            {
                return string.Empty;
            }

            serializer.Serialize(writer, group, ns);
            writer.Flush();
            writer.Close();
            xmlDocument?.DocumentElement?.Attributes.RemoveAll();
            if (xmlDocument == null && xmlDocument?.DocumentElement == null)
            {
                return string.Empty;
            }
#nullable disable
            XmlNode importedNode = root?.OwnerDocument?.ImportNode(xmlDocument.DocumentElement, true);
#nullable enable
            if (importedNode == null)
            {
                return string.Empty;
            }

            root?.AppendChild(importedNode);

            document?.Save(projectPath);
            return string.Empty;
        }

        public static string AddDlls(string projectPath, params string[] dllsPaths)
        {
            XmlDocument document = new();
            document.LoadXml(File.ReadAllText(projectPath));
            XmlNode? root = document?.DocumentElement;

            ItemGroup group = new();
            foreach (string dll in dllsPaths)
            {
                Reference reference = new();
                reference.Include = Path.GetFileNameWithoutExtension(dll);
                reference.HintPath = dll;
                group.Reference.Add(reference);
            }

            XmlSerializerNamespaces ns = new();
            XmlDocument xmlDocument = new();
            XmlSerializer serializer = new(typeof(ItemGroup));
            XmlWriter? writer = xmlDocument?.CreateNavigator()?.AppendChild();
            if (writer == null)
            {
                return string.Empty;
            }

            serializer.Serialize(writer, group, ns);
            writer.Flush();
            writer.Close();
            xmlDocument?.DocumentElement?.Attributes.RemoveAll();
            if (xmlDocument == null && xmlDocument?.DocumentElement == null)
            {
                return string.Empty;
            }
#nullable disable
            XmlNode importedNode = root?.OwnerDocument?.ImportNode(xmlDocument.DocumentElement, true);
#nullable enable
            if (importedNode == null)
            {
                return string.Empty;
            }

            root?.AppendChild(importedNode);

            document?.Save(projectPath);
            return string.Empty;
        }

        public static void ChangeOutputType(string projectPath, string outputType)
        {
            XmlDocument document = new();
            document.LoadXml(File.ReadAllText(projectPath));

            XmlNode? root = document.DocumentElement;

            if (root is null)
            {
                throw new InvalidDataException();
            }

            XmlNode? target = null;
            Stack<XmlNode> stack = new();
            stack.Push(root);
            while (stack.Count != 0)
            {
                XmlNode node = stack.Pop();
                if (node.Name == "OutputType")
                {
                    target = node;
                }
                else
                {
                    for (int i = 0; i < node.ChildNodes.Count; i++)
                    {
                        XmlNode? childNode = node.ChildNodes[i];
                        if (childNode == null)
                        {
                            continue;
                        }

                        stack.Push(childNode);
                    }
                }
            }

            if (target is null)
            {
                throw new InvalidDataException();
            }

            if (target.FirstChild is null)
            {
                throw new InvalidDataException();
            }

            target.FirstChild.Value = outputType;

            document.Save(projectPath);
        }

        public static string Build(string path)
        {
            return Execute($"build \"{path}\"");
        }

        public static string Build(string path, string outputDirectory)
        {
            return Execute($"build \"{path}\" -o \"{outputDirectory}\" -a AMD64");
        }

        public static string Clean(string path)
        {
            return Execute($"clean \"{path}\"");
        }

        public static string Publish(string path, string outputDirectory)
        {
            return Execute($"publish \"{path}\"  -o \"{outputDirectory}\" -r win-x64 -c Release -f net7.0 --nologo --self-contained=true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:DebugType=None -p:DebugSymbols=false");
        }

        public static string Publish(string path, string outputDirectory, PublishOptions options)
        {
            StringBuilder sb = new();
            sb.Append($" -c {options.Profile}");
            sb.Append(options.RuntimeIdentifer != null ? $" -r {options.RuntimeIdentifer}" : string.Empty);
            sb.Append(options.Framework != null ? $" -f {options.Framework}" : string.Empty);
            sb.Append($" --self-contained={options.SelfContained}");
            sb.Append($" -p:PublishSingleFile={options.PublishSingleFile}");
            sb.Append($" -p:PublishReadyToRun={options.PublishReadyToRun}");
            sb.Append($" -p:DebugType={options.DebugType.ToString().ToLower()}");
            sb.Append($" -p:DebugSymbols={options.DebugSymbols}");

            return Execute($"publish \"{path}\"  -o \"{outputDirectory}\"" + sb);
        }
    }
}