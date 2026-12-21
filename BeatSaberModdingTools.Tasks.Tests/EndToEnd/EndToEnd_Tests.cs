using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BeatSaberModdingTools.Tasks.Tests.EndToEnd
{
    [TestClass]
    [TestCategory("EndToEnd")]
    [OSCondition(OperatingSystems.Windows)]
    public class EndToEnd_Tests
    {
        private const string Sha = "0123456789abcdef0123456789abcdef01234567";

        private static readonly string[] PluginFiles = ["Plugins/TestPlugin.dll", "Plugins/TestPlugin.pdb", "Plugins/TestPlugin.xml"];

        [TestMethod]
        public void Properties_HaveExpectedDefaults()
        {
            using var project = new TestProject();

            var properties = project.GetProperties("BSMTProjectType", "BeatSaberOutputType", "DebugType", "GitTagFormat", "GenerateDocumentationFile", "OutputPath", "PathMap");

            Assert.AreEqual("BSIPA", properties["BSMTProjectType"]);
            Assert.AreEqual("Plugin", properties["BeatSaberOutputType"]);
            Assert.AreEqual("portable", properties["DebugType"]);
            Assert.AreEqual("v{0}", properties["GitTagFormat"]);
            Assert.AreEqual("true", properties["GenerateDocumentationFile"]);
            Assert.AreEqual(@"bin\Release\", properties["OutputPath"]);
            Assert.AreEqual("", properties["PathMap"]);
        }

        [TestMethod]
        public void Properties_DirectoryBuildPropsOverridesDefaultsOnly()
        {
            using var project = new TestProject(directoryBuildProps: """
                <BeatSaberOutputType>Library</BeatSaberOutputType>
                <DebugType>embedded</DebugType>
                <GitTagFormat>release/{0}</GitTagFormat>
                <GenerateDocumentationFile>false</GenerateDocumentationFile>
                <AppendTargetFrameworkToOutputPath>true</AppendTargetFrameworkToOutputPath>
                <DisableImplicitFrameworkReferences>false</DisableImplicitFrameworkReferences>
                """);

            var properties = project.GetProperties("BeatSaberOutputType", "DebugType", "GitTagFormat", "GenerateDocumentationFile", "OutputPath", "DisableImplicitFrameworkReferences");

            Assert.AreEqual("Library", properties["BeatSaberOutputType"]);
            Assert.AreEqual("embedded", properties["DebugType"]);
            Assert.AreEqual("release/{0}", properties["GitTagFormat"]);
            Assert.AreEqual("false", properties["GenerateDocumentationFile"]);
            Assert.AreEqual(@"bin\Release\net472\", properties["OutputPath"]);
            Assert.AreEqual("true", properties["DisableImplicitFrameworkReferences"]);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow(@"\")]
        [DataRow("/")]
        public void BeatSaberDir_EndsWithSingleSeparator(string suffix)
        {
            using var project = new TestProject();
            project.Environment["BeatSaberDir"] = project.GameDirectory + suffix;

            string expected = project.GameDirectory + (suffix == "" ? @"\" : suffix);
            Assert.AreEqual(expected, project.GetProperties("BeatSaberDir")["BeatSaberDir"]);
        }

        [TestMethod]
        public void References_ResolveFromGameDirectory()
        {
            using var project = new TestProject();

            string[] references = project.GetReferencePaths();

            string managed = Path.Combine(project.GameDirectory, "Beat Saber_Data", "Managed");
            foreach (string name in (string[])["mscorlib.dll", "netstandard.dll", "System.dll", "System.Core.dll"])
                Assert.Contains(Path.Combine(managed, name), references);
        }

        [TestMethod]
        public void Plugin_EmbedsManifestAndInstallsToPlugins()
        {
            using var project = new TestProject(
                properties: """
                    <PluginIcon>TestPlugin.icon.png</PluginIcon>
                    <PluginHint>TestPlugin.Plugin</PluginHint>
                    <ProjectHome>https://example.com/home</ProjectHome>
                    <RepositoryUrl>https://example.com/source</RepositoryUrl>
                    <DonateUrl>https://example.com/donate</DonateUrl>
                    """,
                items: """
                    <DependsOn Include="BSIPA" Version="^4.3.0" />
                    <ConflictsWith Include="OtherMod" Version="^1.0.0" />
                    <RequiredFile Include="Libs/Library.dll" />
                    <LoadBefore Include="FirstMod" />
                    <LoadAfter Include="LastMod" />
                    """);

            project.Build();

            Assert.AreSequenceEqual(PluginFiles, TestProject.ListFiles(project.ArtifactDirectory));
            Assert.AreSequenceEqual(PluginFiles, project.ListInstalledFiles());

            JsonNode manifest = ReadEmbeddedManifest(project);
            Assert.AreEqual("TestPlugin", manifest["id"].GetValue<string>());
            Assert.AreEqual("Test Plugin", manifest["name"].GetValue<string>());
            Assert.AreEqual("Test Author", manifest["author"].GetValue<string>());
            Assert.AreEqual("Test description", manifest["description"].GetValue<string>());
            Assert.AreEqual("1.2.3+dev", manifest["version"].GetValue<string>());
            Assert.AreEqual("1.40.0", manifest["gameVersion"].GetValue<string>());
            Assert.AreEqual("TestPlugin.icon.png", manifest["icon"].GetValue<string>());
            Assert.AreEqual("^4.3.0", manifest["dependsOn"]["BSIPA"].GetValue<string>());
            Assert.AreEqual("^1.0.0", manifest["conflictsWith"]["OtherMod"].GetValue<string>());
            Assert.AreEqual("Libs/Library.dll", manifest["files"].AsArray().Single().GetValue<string>().Replace('\\', '/'));
            Assert.AreEqual("FirstMod", manifest["loadBefore"].AsArray().Single().GetValue<string>());
            Assert.AreEqual("LastMod", manifest["loadAfter"].AsArray().Single().GetValue<string>());
            Assert.AreEqual("https://example.com/home", manifest["links"]["project-home"].GetValue<string>());
            Assert.AreEqual("https://example.com/source", manifest["links"]["project-source"].GetValue<string>());
            Assert.AreEqual("https://example.com/donate", manifest["links"]["donate"].GetValue<string>());
            Assert.AreEqual("TestPlugin.Plugin", manifest["misc"]["plugin-hint"].GetValue<string>());
        }

        [TestMethod]
        public void Library_WritesSeparateManifestAndInstallsToLibs()
        {
            using var project = new TestProject(properties: "<BeatSaberOutputType>Library</BeatSaberOutputType>");

            project.Build();

            string[] expected = ["Libs/TestPlugin.dll", "Libs/TestPlugin.pdb", "Libs/TestPlugin.xml", "Plugins/TestPlugin.manifest"];
            Assert.AreSequenceEqual(expected, TestProject.ListFiles(project.ArtifactDirectory));
            Assert.AreSequenceEqual(expected, project.ListInstalledFiles());

            JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(project.ArtifactDirectory, "Plugins", "TestPlugin.manifest")));
            Assert.AreEqual("TestPlugin", manifest["id"].GetValue<string>());
            Assert.IsNull(ReadEmbeddedManifest(project));
        }

        [TestMethod]
        public void None_DoesNotGenerateManifestOrInstall()
        {
            using var project = new TestProject(properties: "<BeatSaberOutputType>None</BeatSaberOutputType>");

            project.Build();

            Assert.AreSequenceEqual((string[])["TestPlugin.dll", "TestPlugin.pdb", "TestPlugin.xml"], TestProject.ListFiles(project.ArtifactDirectory));
            Assert.IsEmpty(project.ListInstalledFiles());
            Assert.IsNull(ReadEmbeddedManifest(project));
        }

        [TestMethod]
        [DataRow("BeatSaberOutputType", "Plugn", "Invalid BeatSaberOutputType 'Plugn'")]
        [DataRow("BSMTProjectType", "Test", "Invalid BSMTProjectType 'Test'")]
        public void InvalidPropertyValue_FailsBuild(string property, string value, string expectedError)
        {
            using var project = new TestProject(properties: $"<{property}>{value}</{property}>");

            Assert.Contains(expectedError, project.BuildExpectingFailure());
        }

        [TestMethod]
        [DataRow("CI", "true", false)]
        [DataRow("CI", "false", true)]
        [DataRow("NCrunch", "1", false)]
        public void Install_DependsOnEnvironment(string variable, string value, bool shouldInstall)
        {
            using var project = new TestProject();
            project.Environment[variable] = value;

            project.Build();

            Assert.AreSequenceEqual(PluginFiles, TestProject.ListFiles(project.ArtifactDirectory));
            Assert.AreSequenceEqual(shouldInstall ? PluginFiles : [], project.ListInstalledFiles());
        }

        [TestMethod]
        [DataRow("branch", "main", "1.2.3+bs.1.40.0.git.sha." + Sha)]
        [DataRow("tag", "v1.2.3", "1.2.3+bs.1.40.0")]
        public void GitHubActions_SetsVersionMetadataAndOutputs(string refType, string refName, string expectedVersion)
        {
            using var project = new TestProject();
            string outputFile = project.GetPath("github_output.txt");
            project.Environment["CI"] = "true";
            project.Environment["GITHUB_ACTIONS"] = "true";
            project.Environment["GITHUB_SHA"] = Sha;
            project.Environment["GITHUB_REF_TYPE"] = refType;
            project.Environment["GITHUB_REF_NAME"] = refName;
            project.Environment["GITHUB_OUTPUT"] = outputFile;

            project.Build();

            Assert.AreEqual(expectedVersion, ReadEmbeddedManifest(project)["version"].GetValue<string>());
            string[] outputs = File.ReadAllLines(outputFile);
            Assert.Contains($"artifact-name=TestPlugin-v{expectedVersion}", outputs);
            Assert.Contains($@"artifact-path={project.ArtifactDirectory}\", outputs);
        }

        [TestMethod]
        [DataRow("", "v1.2.4", "v1.2.3")]
        [DataRow("<GitTagFormat>release/{0}</GitTagFormat>", "v1.2.3", "release/1.2.3")]
        public void Tag_NotMatchingVersionFailsBuild(string properties, string tag, string expectedTag)
        {
            using var project = new TestProject(properties);
            project.Environment["GITHUB_REF_TYPE"] = "tag";
            project.Environment["GITHUB_REF_NAME"] = tag;

            Assert.Contains($"Tag '{tag}' does not match version '{expectedTag}'", project.BuildExpectingFailure());
        }

        [TestMethod]
        public void PathMap_MapsProjectAndPackageSourcesInCI()
        {
            using var project = CreateProjectWithSourcePackage();
            project.Environment["CI"] = "true";

            project.Build();

            string[] documents = project.GetPdbDocuments();
            Assert.Contains(@"TestPlugin\Plugin.cs", documents);
            Assert.Contains(@"NuGet\bsmt.testsourcepackage\1.0.0\contentFiles\cs\any\FromPackage.cs", documents);
            Assert.IsEmpty(documents.Where(Path.IsPathRooted));
        }

        [TestMethod]
        public void PathMap_IsNotSetOutsideCI()
        {
            using var project = CreateProjectWithSourcePackage();

            project.Build();

            Assert.Contains(project.GetPath("Plugin.cs"), project.GetPdbDocuments());
        }

        [TestMethod]
        public void PathMap_KeepsExistingValue()
        {
            using var project = new TestProject(directoryBuildProps: "<PathMap>$(MSBuildProjectDirectory)=Custom</PathMap>");
            project.Environment["CI"] = "true";

            Assert.AreEqual($"{project.ProjectDirectory}=Custom", project.GetProperties("PathMap")["PathMap"]);
        }

        [TestMethod]
        public void Clean_RemovesArtifact()
        {
            using var project = new TestProject();
            project.Build();
            Assert.IsTrue(Directory.Exists(project.ArtifactDirectory));

            project.Clean();

            Assert.IsFalse(Directory.Exists(project.ArtifactDirectory));
        }

        private static TestProject CreateProjectWithSourcePackage()
            => new(items: $"""<PackageReference Include="{PackageFeed.SourcePackageId}" Version="1.0.0" />""");

        private static JsonNode ReadEmbeddedManifest(TestProject project)
        {
            // Loaded from memory so the file isn't locked.
            Assembly assembly = Assembly.Load(File.ReadAllBytes(Path.Combine(project.OutputDirectory, $"{TestProject.Name}.dll")));
            using Stream stream = assembly.GetManifestResourceStream($"{TestProject.Name}.manifest.json");
            return stream == null ? null : JsonNode.Parse(stream);
        }
    }
}
