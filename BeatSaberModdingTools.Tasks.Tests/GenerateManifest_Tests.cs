using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BeatSaberModdingTools.Tasks.Tests
{
    [TestClass]
    [DoNotParallelize] // Changes the current directory
    public class GenerateManifest_Tests
    {
        public static readonly string OutputPath = Path.Combine("Output", "GenerateManifests");

        [TestMethod]
        public void Execute_WritesAllInputsAndOutputs()
        {
            string targetPath = Path.Combine(OutputPath, "nested", "manifest.json");
            var task = CreateValidTask(targetPath);
            task.Version = "1.2.3-beta.1+build.5";
            task.Icon = "icon.png";
            task.DependsOn = [new TaskItem("BSIPA", new Dictionary<string, string> { ["Version"] = "^4.3.0" })];
            task.ConflictsWith = [new TaskItem("OtherMod", new Dictionary<string, string> { ["Version"] = "=1.0.0" })];
            task.Files = ["mod.dll", "Libs/library.dll"];
            task.LoadBefore = ["FirstMod"];
            task.LoadAfter = ["LastMod"];
            task.ProjectHome = "https://example.com/home";
            task.ProjectSource = "https://example.com/source";
            task.Donate = "https://example.com/donate";
            task.Features = "{\"Feature\":{}}";
            task.Misc = "{\"custom\":\"value\"}";
            task.PluginHint = "Namespace.Plugin";

            Assert.IsTrue(task.Execute());
            JsonObject manifest = JsonNode.Parse(File.ReadAllText(targetPath)).AsObject();

            Assert.AreEqual("TestPlugin", manifest["id"].GetValue<string>());
            Assert.AreEqual("Test Plugin", manifest["name"].GetValue<string>());
            Assert.AreEqual("Zingabopp", manifest["author"].GetValue<string>());
            Assert.AreEqual("1.2.3-beta.1+build.5", manifest["version"].GetValue<string>());
            Assert.AreEqual("1.14.0", manifest["gameVersion"].GetValue<string>());
            Assert.AreEqual("Description", manifest["description"].GetValue<string>());
            Assert.AreEqual("icon.png", manifest["icon"].GetValue<string>());
            Assert.AreEqual("^4.3.0", manifest["dependsOn"]["BSIPA"].GetValue<string>());
            Assert.AreEqual("=1.0.0", manifest["conflictsWith"]["OtherMod"].GetValue<string>());
            CollectionAssert.AreEqual((string[])["mod.dll", "Libs/library.dll"], manifest["files"].AsArray().Select(value => value.GetValue<string>()).ToArray());
            CollectionAssert.AreEqual((string[])["FirstMod"], manifest["loadBefore"].AsArray().Select(value => value.GetValue<string>()).ToArray());
            CollectionAssert.AreEqual((string[])["LastMod"], manifest["loadAfter"].AsArray().Select(value => value.GetValue<string>()).ToArray());
            Assert.AreEqual("https://example.com/home", manifest["links"]["project-home"].GetValue<string>());
            Assert.AreEqual("https://example.com/source", manifest["links"]["project-source"].GetValue<string>());
            Assert.AreEqual("https://example.com/donate", manifest["links"]["donate"].GetValue<string>());
            Assert.IsNotNull(manifest["features"]["Feature"]);
            Assert.AreEqual("value", manifest["misc"]["custom"].GetValue<string>());
            Assert.AreEqual("Namespace.Plugin", manifest["misc"]["plugin-hint"].GetValue<string>());
            StringAssert.StartsWith(manifest["misc"]["generated-by"].GetValue<string>(), "BSMT.Tasks/");
            Assert.AreEqual("1.14.0", task.GameVersion);
            Assert.IsTrue(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("Features", "[]", "Features")]
        [DataRow("Misc", "true", "Misc")]
        [DataRow("Features", "{", "")]
        public void JsonObjectInputsRejectInvalidJson(string property, string value, string expectedMessage)
        {
            string targetPath = Path.Combine(OutputPath, nameof(JsonObjectInputsRejectInvalidJson) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "Features")
                task.Features = value;
            else
                task.Misc = value;

            Assert.IsFalse(task.Execute());
            string errorMessage = buildEngine.Errors.Single().Message;
            if (!string.IsNullOrEmpty(expectedMessage))
                StringAssert.Contains(errorMessage, expectedMessage);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("Id")]
        [DataRow("Version")]
        public void SchemaInvalidInputsFail(string property)
        {
            string targetPath = Path.Combine(OutputPath, nameof(SchemaInvalidInputsFail) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "Id")
                task.Id = null;
            else
                task.Version = "not-a-semver";

            Assert.IsFalse(task.Execute());
            StringAssert.Contains(buildEngine.Errors.Single().Message, "BSIPA metadata schema");
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("Files")]
        [DataRow("LoadBefore")]
        [DataRow("LoadAfter")]
        public void StringCollectionsRejectNullOrEmptyEntries(string property)
        {
            string targetPath = Path.Combine(OutputPath, nameof(StringCollectionsRejectNullOrEmptyEntries) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "Files")
                task.Files = ["mod.dll", " "];
            else if (property == "LoadBefore")
                task.LoadBefore = [null];
            else
                task.LoadAfter = [""];

            Assert.IsFalse(task.Execute());
            StringAssert.Contains(buildEngine.Errors.Single().Message, property);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        [DataRow("DependsOn")]
        [DataRow("ConflictsWith")]
        public void ModVersionItemsRequireVersions(string property)
        {
            string targetPath = Path.Combine(OutputPath, nameof(ModVersionItemsRequireVersions) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            if (property == "DependsOn")
                task.DependsOn = [new TaskItem("MissingVersion")];
            else
                task.ConflictsWith = [new TaskItem("MissingVersion")];

            Assert.IsFalse(task.Execute());
            StringAssert.Contains(buildEngine.Errors.Single().Message, property);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        public void InvalidConflictVersionRangeReportsSpecificSchemaError()
        {
            string targetPath = Path.Combine(OutputPath, nameof(InvalidConflictVersionRangeReportsSpecificSchemaError) + ".json");
            var buildEngine = new TestBuildEngine();
            var task = CreateValidTask(targetPath, buildEngine);
            task.ConflictsWith = [new TaskItem("Heck", new Dictionary<string, string> { ["Version"] = "< 1.8.4 abcdefg" })];

            Assert.IsFalse(task.Execute());
            Assert.AreEqual(
                "Manifest does not conform to the BSIPA metadata schema:" + Environment.NewLine +
                "/conflictsWith/Heck: The string value is not a match for the indicated regular expression",
                buildEngine.Errors.Single().Message);
            Assert.IsFalse(File.Exists(targetPath));
        }

        [TestMethod]
        public void ExecuteUsesManifestJsonWhenTargetPathIsMissing()
        {
            string previousDirectory = Directory.GetCurrentDirectory();
            string tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            try
            {
                Directory.SetCurrentDirectory(tempDirectory);
                var task = CreateValidTask(null);

                Assert.IsTrue(task.Execute());
                Assert.AreEqual("manifest.json", task.TargetPath);
                Assert.IsTrue(File.Exists(task.TargetPath));
                JsonObject manifest = JsonNode.Parse(File.ReadAllText(task.TargetPath)).AsObject();
                Assert.IsNull(manifest["icon"]);
                Assert.IsNull(manifest["dependsOn"]);
                Assert.IsNull(manifest["conflictsWith"]);
                Assert.IsNull(manifest["files"]);
                Assert.IsNull(manifest["loadBefore"]);
                Assert.IsNull(manifest["loadAfter"]);
                Assert.IsNull(manifest["links"]);
                Assert.IsNull(manifest["features"]);
                Assert.IsNull(manifest["misc"]?["plugin-hint"]);
                Assert.IsNotNull(manifest["misc"]?["generated-by"]);
            }
            finally
            {
                Directory.SetCurrentDirectory(previousDirectory);
                Directory.Delete(tempDirectory, true);
            }
        }

        [TestMethod]
        public void ExecuteLogsWriteFailures()
        {
            Directory.CreateDirectory(OutputPath);
            string blockingFile = Path.Combine(OutputPath, nameof(ExecuteLogsWriteFailures));
            File.WriteAllText(blockingFile, "not a directory");
            try
            {
                var buildEngine = new TestBuildEngine();
                var task = CreateValidTask(Path.Combine(blockingFile, "manifest.json"), buildEngine);

                Assert.IsFalse(task.Execute());
                StringAssert.Contains(buildEngine.Errors.Single().Message, "Failed to write manifest");
            }
            finally
            {
                File.Delete(blockingFile);
            }
        }

        private static GenerateManifest CreateValidTask(string targetPath, TestBuildEngine buildEngine = null)
        {
            return new GenerateManifest
            {
                BuildEngine = buildEngine ?? new TestBuildEngine(),
                Id = "TestPlugin",
                Name = "Test Plugin",
                Author = "Zingabopp",
                Version = "1.0.0",
                GameVersion = "1.14.0",
                Description = "Description",
                TargetPath = targetPath
            };
        }

        private sealed class TestBuildEngine : IBuildEngine
        {
            public List<BuildErrorEventArgs> Errors { get; } = new List<BuildErrorEventArgs>();

            public bool ContinueOnError => false;
            public int LineNumberOfTaskNode => 0;
            public int ColumnNumberOfTaskNode => 0;
            public string ProjectFileOfTaskNode => string.Empty;

            public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);
            public void LogWarningEvent(BuildWarningEventArgs e) { }
            public void LogMessageEvent(BuildMessageEventArgs e) { }
            public void LogCustomEvent(CustomBuildEventArgs e) { }

            public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs)
                => throw new NotSupportedException();
        }
    }
}
