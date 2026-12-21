using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BeatSaberModdingTools.Tasks.Tests.EndToEnd
{
    internal sealed class TestProject : IDisposable
    {
        public const string Name = "TestPlugin";

        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

        private static readonly string[] GameAssemblies =
        [
            "mscorlib", "System", "System.Core", "System.Data", "System.Drawing", "System.IO.Compression",
            "System.IO.Compression.FileSystem", "System.Net.Http", "System.Numerics", "System.Runtime.Serialization",
            "System.Xml", "System.Xml.Linq", "Facades/netstandard",
        ];

        // MSBuild exposes environment variables as properties, so anything not listed here is removed to avoid affecting the result.
        private static readonly string[] InheritedVariables =
        [
            "PATH", "PATHEXT", "COMSPEC", "SystemRoot", "SystemDrive", "windir", "TEMP", "TMP", "HOMEDRIVE", "HOMEPATH",
            "USERPROFILE", "APPDATA", "LOCALAPPDATA", "ProgramData", "ALLUSERSPROFILE", "PUBLIC",
            "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432", "CommonProgramFiles", "CommonProgramFiles(x86)", "CommonProgramW6432",
            "PROCESSOR_ARCHITECTURE", "NUMBER_OF_PROCESSORS", "OS", "DOTNET_ROOT", "HTTP_PROXY", "HTTPS_PROXY", "NO_PROXY",
        ];

        private readonly string _root = Directory.CreateTempSubdirectory("bsmt-test-").FullName;

        public TestProject(string properties = "", string items = "", string directoryBuildProps = "")
        {
            ProjectDirectory = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
            GameDirectory = Path.Combine(_root, "Beat Saber");
            Environment["BeatSaberDir"] = GameDirectory;

            string managed = Directory.CreateDirectory(Path.Combine(GameDirectory, "Beat Saber_Data", "Managed")).FullName;
            foreach (string assembly in GameAssemblies)
            {
                string source = Path.Combine(PackageFeed.GetMetadata("ReferenceAssembliesDirectory"), $"{assembly}.dll");
                File.Copy(source, Path.Combine(managed, Path.GetFileName(source)));
            }

            // Source mapping guarantees we never test a published version of the package.
            Write("nuget.config", $"""
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="local" value="{PackageFeed.FeedDirectory}" />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                  <disabledPackageSources>
                    <clear />
                  </disabledPackageSources>
                  <fallbackPackageFolders>
                    <clear />
                  </fallbackPackageFolders>
                  <packageSourceMapping>
                    <clear />
                    <packageSource key="local">
                      <package pattern="{PackageFeed.PackageId}" />
                      <package pattern="{PackageFeed.SourcePackageId}" />
                    </packageSource>
                    <packageSource key="nuget.org">
                      <package pattern="*" />
                    </packageSource>
                  </packageSourceMapping>
                </configuration>
                """);
            Write("Directory.Build.props", $"<Project><PropertyGroup>{directoryBuildProps}</PropertyGroup></Project>");
            Write("Directory.Build.targets", "<Project />");
            Write("Plugin.cs", "namespace TestPlugin { public class Plugin { } }");
            Write($"{Name}.csproj", $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net472</TargetFramework>
                    <Version>1.2.3</Version>
                    <Title>Test Plugin</Title>
                    <Authors>Test Author</Authors>
                    <Description>Test description</Description>
                    <GameVersion>1.40.0</GameVersion>
                    <NoWarn>$(NoWarn);CS1591</NoWarn>
                    {properties}
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="{PackageFeed.PackageId}" Version="[{PackageFeed.PackageVersion}]" PrivateAssets="all" IncludeAssets="runtime; build; native; contentfiles; analyzers; buildtransitive" />
                    {items}
                  </ItemGroup>
                </Project>
                """);
        }

        public string ProjectDirectory { get; }

        public string GameDirectory { get; }

        public string OutputDirectory => Path.Combine(ProjectDirectory, "bin", "Release");

        public string ArtifactDirectory => Path.Combine(OutputDirectory, "Artifact");

        public Dictionary<string, string> Environment { get; } = [];

        public string GetPath(string relativePath) => Path.Combine(ProjectDirectory, relativePath);

        public void Build()
        {
            RunSuccessfully("build", "-c", "Release");
        }

        public string BuildExpectingFailure()
        {
            (int exitCode, string output, string error) = Run("build", "-c", "Release");
            Assert.AreNotEqual(0, exitCode, output + error);
            return output;
        }

        public void Clean()
        {
            RunSuccessfully("clean", "-c", "Release");
        }

        public Dictionary<string, string> GetProperties(params string[] names)
        {
            Restore();
            // MSBuild only outputs JSON when more than one property is requested.
            JsonNode result = RunJson("msbuild", "-p:Configuration=Release", $"-getProperty:{string.Join(',', names.Append("MSBuildProjectName"))}");
            return names.ToDictionary(name => name, name => result["Properties"][name].GetValue<string>());
        }

        public string[] GetReferencePaths()
        {
            Restore();
            JsonNode result = RunJson("msbuild", "-p:Configuration=Release", "-t:ResolveAssemblyReferences", "-getItem:ReferencePath");
            return result["Items"]["ReferencePath"].AsArray().Select(item => item["FullPath"].GetValue<string>()).ToArray();
        }

        public string[] GetPdbDocuments()
        {
            using FileStream stream = File.OpenRead(Path.Combine(OutputDirectory, $"{Name}.pdb"));
            using MetadataReaderProvider provider = MetadataReaderProvider.FromPortablePdbStream(stream);
            MetadataReader reader = provider.GetMetadataReader();
            return reader.Documents.Select(handle => reader.GetString(reader.GetDocument(handle).Name)).ToArray();
        }

        public static string[] ListFiles(string directory)
        {
            if (!Directory.Exists(directory))
                return [];

            return Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/'))
                .Order(StringComparer.Ordinal)
                .ToArray();
        }

        public string[] ListInstalledFiles() => ListFiles(GameDirectory).Where(path => !path.StartsWith("Beat Saber_Data/")).ToArray();

        public void Dispose() => DeleteDirectory(_root);

        public static void DeleteDirectory(string path)
        {
            // Build processes can hold on to files for a short time after exiting.
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    Directory.Delete(path, true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(200);
                }
            }

            Console.WriteLine($"Failed to delete temporary directory '{path}'");
        }

        private void Write(string relativePath, string content) => File.WriteAllText(GetPath(relativePath), content);

        private void Restore()
        {
            RunSuccessfully("restore");
        }

        private JsonNode RunJson(params string[] arguments)
        {
            return JsonNode.Parse(RunSuccessfully(arguments));
        }

        private string RunSuccessfully(params string[] arguments)
        {
            (int exitCode, string output, string error) = Run(arguments);
            Assert.AreEqual(0, exitCode, output + error);
            return output;
        }

        private (int ExitCode, string Output, string Error) Run(params string[] arguments)
        {
            var startInfo = new ProcessStartInfo("dotnet", arguments)
            {
                WorkingDirectory = ProjectDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            foreach (string name in startInfo.Environment.Keys.Except(InheritedVariables, StringComparer.OrdinalIgnoreCase).ToArray())
                startInfo.Environment.Remove(name);

            startInfo.Environment["NUGET_PACKAGES"] = PackageFeed.PackagesDirectory;
            startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
            startInfo.Environment["DOTNET_NOLOGO"] = "1";
            // Lingering processes would lock files in the temporary directories.
            startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
            startInfo.Environment["UseSharedCompilation"] = "false";

            foreach ((string name, string value) in Environment)
                startInfo.Environment[name] = value;

            using Process process = Process.Start(startInfo);
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(Timeout))
            {
                process.Kill(true);
                Assert.Fail($"'dotnet {string.Join(' ', arguments)}' timed out:\n{output.Result}{error.Result}");
            }

            return (process.ExitCode, output.Result, error.Result);
        }
    }
}
